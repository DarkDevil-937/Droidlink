package com.nothing.link.companion.service

import android.Manifest
import android.annotation.SuppressLint
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.net.wifi.WifiManager
import android.os.Binder
import android.os.IBinder
import android.os.Parcel
import android.os.Parcelable
import android.provider.Settings
import android.util.Log
import rikka.shizuku.Shizuku
import rikka.shizuku.ShizukuBinderWrapper
import rikka.shizuku.SystemServiceHelper
import java.io.BufferedReader
import java.io.InputStreamReader
import java.lang.reflect.Proxy
import java.net.Inet4Address
import java.net.NetworkInterface
import java.util.concurrent.CountDownLatch
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicBoolean
import java.util.concurrent.atomic.AtomicInteger

data class WirelessAdbState(
    val isPort5555Open: Boolean = false,
    val isWifiDebuggingOn: Boolean = false,
    val isUsbDebuggingOn: Boolean = false,
    val activePort: String = ""
) {
    val isAnyWirelessReady: Boolean
        get() = isPort5555Open || isWifiDebuggingOn
}

data class WirelessToggleResult(
    val success: Boolean,
    val state: WirelessAdbState,
    val needsPermissionOrShizuku: Boolean = false,
    val message: String
)

data class HotspotToggleResult(
    val success: Boolean,
    val isActive: Boolean = false,
    val needsWriteSettings: Boolean = false,
    val message: String
)

object ShizukuManager {
    private const val TAG = "DroidLinkCtrl"
    const val SHIZUKU_REQUEST_CODE = 1002

    private const val TETHERING_DESCRIPTOR = "android.net.ITetheringConnector"
    private const val INT_RESULT_LISTENER_DESCRIPTOR = "android.net.IIntResultListener"
    private const val TX_START_TETHERING_DEFAULT = 4
    private const val TX_STOP_TETHERING_DEFAULT = 5
    private const val TETHERING_WIFI = 0

    private val selfGrantAttempted = AtomicBoolean(false)

    fun isShizukuRunning(): Boolean {
        return try {
            Shizuku.pingBinder()
        } catch (e: Exception) {
            Log.w(TAG, "Shizuku ping failed: ${e.message}")
            false
        }
    }

    fun hasShizukuPermission(): Boolean {
        return try {
            if (!isShizukuRunning()) return false
            if (Shizuku.isPreV11()) {
                false
            } else {
                Shizuku.checkSelfPermission() == PackageManager.PERMISSION_GRANTED
            }
        } catch (e: Exception) {
            Log.w(TAG, "Shizuku permission check failed: ${e.message}")
            false
        }
    }

    fun requestShizukuPermission() {
        try {
            if (isShizukuRunning() && !hasShizukuPermission()) {
                Shizuku.requestPermission(SHIZUKU_REQUEST_CODE)
            }
        } catch (e: Exception) {
            Log.e(TAG, "Error requesting Shizuku permission: ${e.message}")
        }
    }

    fun hasWriteSettingsPermission(context: Context): Boolean {
        return try {
            Settings.System.canWrite(context)
        } catch (_: Exception) {
            false
        }
    }

    fun hasWriteSecureSettingsPermission(context: Context): Boolean {
        return try {
            context.checkSelfPermission(Manifest.permission.WRITE_SECURE_SETTINGS) == PackageManager.PERMISSION_GRANTED
        } catch (_: Exception) {
            false
        }
    }

    /**
     * When Shizuku is available, grants WRITE_SECURE_SETTINGS and WRITE_SETTINGS to DroidLink itself
     * so Wireless Debugging and standalone Hotspot toggling keep working across reboots even when Shizuku stops.
     */
    fun ensureSelfPermissionsViaShizuku(context: Context, force: Boolean = false) {
        if (!hasShizukuPermission()) return
        if (!force && hasWriteSecureSettingsPermission(context) && hasWriteSettingsPermission(context)) return
        if (!force && !selfGrantAttempted.compareAndSet(false, true)) return

        val pkg = context.packageName
        val cmd = "pm grant $pkg android.permission.WRITE_SECURE_SETTINGS 2>/dev/null; " +
            "appops set $pkg WRITE_SETTINGS allow 2>/dev/null; " +
            "pm grant $pkg android.permission.POST_NOTIFICATIONS 2>/dev/null; true"
        executeCommand(cmd)
    }

    fun executeCommand(command: String): Result<String> {
        if (!hasShizukuPermission()) {
            return Result.failure(IllegalStateException("Shizuku permission not granted."))
        }
        return try {
            val process = Shizuku.newProcess(arrayOf("sh", "-c", command), null, null)
            val output = BufferedReader(InputStreamReader(process.inputStream)).use { it.readText() }
            val error = BufferedReader(InputStreamReader(process.errorStream)).use { it.readText() }
            val exitCode = process.waitFor()

            if (exitCode == 0) {
                Result.success(output.trim())
            } else {
                Result.failure(RuntimeException("Command failed (exit $exitCode): $error"))
            }
        } catch (e: Exception) {
            Log.e(TAG, "Error executing Shizuku command: ${e.message}", e)
            Result.failure(e)
        }
    }

    @SuppressLint("WifiManagerPotentialLeak")
    fun isHotspotCurrentlyActive(context: Context? = null): Boolean {
        // 1. Check WifiManager SoftAP state directly (works without Shizuku on many ROMs)
        if (context != null) {
            try {
                val wifiMgr = context.applicationContext.getSystemService(Context.WIFI_SERVICE) as? WifiManager
                if (wifiMgr != null) {
                    val mEnabled = wifiMgr.javaClass.getMethod("isWifiApEnabled")
                    val enabled = mEnabled.invoke(wifiMgr) as? Boolean
                    if (enabled == true) return true
                }
            } catch (_: Throwable) {}
        }

        // 2. Check active local SoftAP network interfaces directly (works cleanly on Android 12-16 without Shizuku)
        try {
            val hotspotIfaceRegex = Regex("^(ap\\d+|ap_br_ap\\d+|softap\\d+|swlan\\d+|wlan[12])$")
            val ifaces = NetworkInterface.getNetworkInterfaces()
            while (ifaces != null && ifaces.hasMoreElements()) {
                val iface = ifaces.nextElement()
                if (!iface.isUp || iface.isLoopback) continue
                if (!hotspotIfaceRegex.matches(iface.name)) continue
                val addrs = iface.inetAddresses
                while (addrs.hasMoreElements()) {
                    val addr = addrs.nextElement()
                    if (!addr.isLoopbackAddress && addr is Inet4Address) {
                        return true
                    }
                }
            }
        } catch (_: Exception) {}

        // 3. Fallback check via Shizuku if running
        if (hasShizukuPermission()) {
            val check = executeCommand("dumpsys tethering | grep -E '(ap|softap|swlan)[0-9].*TetheredState'")
            if (check.isSuccess && !check.getOrNull().isNullOrBlank()) {
                return true
            }
        }
        return false
    }

    /**
     * Toggles Wi-Fi Hotspot directly via Android's ITetheringConnector system Binder.
     * - With Shizuku (useShizuku = true): executes as UID 2000 shell with TETHER_PRIVILEGED + entitlement bypass.
     * - Standalone (useShizuku = false): executes directly under companion UID using WRITE_SETTINGS permission.
     * Never opens Settings UI or simulates taps.
     */
    @SuppressLint("PrivateApi")
    private fun toggleHotspotViaBinder(
        context: Context,
        enabled: Boolean,
        useShizuku: Boolean
    ): Result<String> {
        return try {
            val rawBinder = SystemServiceHelper.getSystemService("tethering")
                ?: return Result.failure(IllegalStateException("Tethering system service not accessible."))

            val binder: IBinder = if (useShizuku) ShizukuBinderWrapper(rawBinder) else rawBinder
            val callerPkg = if (useShizuku) "com.android.shell" else context.packageName

            val latch = CountDownLatch(1)
            val resultCode = AtomicInteger(-1)
            val listener = object : Binder() {
                override fun onTransact(code: Int, data: Parcel, reply: Parcel?, flags: Int): Boolean {
                    if (code == FIRST_CALL_TRANSACTION) {
                        data.enforceInterface(INT_RESULT_LISTENER_DESCRIPTOR)
                        resultCode.set(data.readInt())
                        latch.countDown()
                        return true
                    }
                    return super.onTransact(code, data, reply, flags)
                }
            }

            if (enabled) {
                val builderCls = Class.forName("android.net.TetheringManager\$TetheringRequest\$Builder")
                val builder = builderCls.getConstructor(Int::class.javaPrimitiveType).newInstance(TETHERING_WIFI)
                try {
                    builderCls.getMethod("setShouldShowEntitlementUi", Boolean::class.javaPrimitiveType)
                        .invoke(builder, false)
                } catch (_: Throwable) {}
                if (useShizuku) {
                    try {
                        builderCls.getMethod("setExemptFromEntitlementCheck", Boolean::class.javaPrimitiveType)
                            .invoke(builder, true)
                    } catch (_: Throwable) {}
                }

                val requestObj = builderCls.getMethod("build").invoke(builder) as Parcelable
                val temp = Parcel.obtain()
                val data = Parcel.obtain()
                try {
                    requestObj.writeToParcel(temp, 0)
                    temp.setDataPosition(0)
                    val parcelClassName = temp.readString()
                    if (parcelClassName.isNullOrBlank()) {
                        return Result.failure(IllegalStateException("Could not serialize TetheringRequestParcel."))
                    }
                    val payloadStart = temp.dataPosition()
                    val payloadLen = temp.dataSize() - payloadStart

                    val txStart = try {
                        SystemServiceHelper.getTransactionCode(
                            "$TETHERING_DESCRIPTOR\$Stub",
                            "TRANSACTION_startTethering"
                        ) ?: TX_START_TETHERING_DEFAULT
                    } catch (_: Throwable) {
                        TX_START_TETHERING_DEFAULT
                    }

                    data.writeInterfaceToken(TETHERING_DESCRIPTOR)
                    data.writeInt(1)
                    data.appendFrom(temp, payloadStart, payloadLen)
                    data.writeString(callerPkg)
                    data.writeString(null)
                    data.writeStrongBinder(listener)

                    val sent = binder.transact(txStart, data, null, IBinder.FLAG_ONEWAY)
                    if (!sent) {
                        return Result.failure(IllegalStateException("Binder transact failed for startTethering."))
                    }
                } finally {
                    temp.recycle()
                    data.recycle()
                }
            } else {
                val data = Parcel.obtain()
                try {
                    val txStop = try {
                        SystemServiceHelper.getTransactionCode(
                            "$TETHERING_DESCRIPTOR\$Stub",
                            "TRANSACTION_stopTethering"
                        ) ?: TX_STOP_TETHERING_DEFAULT
                    } catch (_: Throwable) {
                        TX_STOP_TETHERING_DEFAULT
                    }

                    data.writeInterfaceToken(TETHERING_DESCRIPTOR)
                    data.writeInt(TETHERING_WIFI)
                    data.writeString(callerPkg)
                    data.writeString(null)
                    data.writeStrongBinder(listener)

                    val sent = binder.transact(txStop, data, null, IBinder.FLAG_ONEWAY)
                    if (!sent) {
                        return Result.failure(IllegalStateException("Binder transact failed for stopTethering."))
                    }
                } finally {
                    data.recycle()
                }
            }

            val completed = latch.await(3000, TimeUnit.MILLISECONDS)
            val code = resultCode.get()
            if (!completed) {
                return Result.failure(IllegalStateException("Timed out waiting for tethering service."))
            }
            if (code == 0) {
                Result.success(if (enabled) "Wi-Fi Hotspot activated!" else "Wi-Fi Hotspot turned off!")
            } else {
                Result.failure(IllegalStateException("Tethering error code $code"))
            }
        } catch (t: Throwable) {
            Log.w(TAG, "Direct binder hotspot toggle failed (useShizuku=$useShizuku): ${t.message}")
            Result.failure(t)
        }
    }

    /**
     * Toggles Wi-Fi Hotspot without touching the phone screen whenever possible:
     * 1. Shizuku direct system Binder (zero UI, works even when locked & bypasses carrier checks).
     * 2. Standalone direct system Binder via WRITE_SETTINGS (zero UI, NO Shizuku needed!).
     * 3. Optional Accessibility fallback only if direct system APIs aren't permitted yet.
     */
    fun setHotspotEnabled(context: Context, enabled: Boolean): HotspotToggleResult {
        val actionLabel = if (enabled) "activated" else "turned off"
        if (isHotspotCurrentlyActive(context) == enabled) {
            return HotspotToggleResult(
                success = true,
                isActive = enabled,
                message = "Wi-Fi Hotspot is already $actionLabel."
            )
        }

        // 1. Direct Binder via Shizuku (zero Settings UI, zero screen taps, bypasses carrier checks)
        if (hasShizukuPermission()) {
            ensureSelfPermissionsViaShizuku(context)
            val shizukuBinderRes = toggleHotspotViaBinder(context, enabled, useShizuku = true)
            if (shizukuBinderRes.isSuccess) {
                return HotspotToggleResult(
                    success = true,
                    isActive = enabled,
                    message = if (enabled) "Hotspot ON directly via Shizuku!" else "Hotspot OFF directly via Shizuku!"
                )
            }
        }

        // 2. Direct TetheringManager / Binder standalone without Shizuku (requires "Modify system settings" / WRITE_SETTINGS)
        val hasWriteSettings = hasWriteSettingsPermission(context)
        if (hasWriteSettings) {
            val publicRes = toggleHotspotViaPublicTetheringManager(context, enabled)
            if (publicRes.isSuccess) {
                return HotspotToggleResult(
                    success = true,
                    isActive = enabled,
                    message = if (enabled) "Hotspot ON (no Shizuku needed)!" else "Hotspot OFF (no Shizuku needed)!"
                )
            }
            val standaloneRes = toggleHotspotViaBinder(context, enabled, useShizuku = false)
            if (standaloneRes.isSuccess) {
                return HotspotToggleResult(
                    success = true,
                    isActive = enabled,
                    message = if (enabled) "Hotspot ON (no Shizuku needed)!" else "Hotspot OFF (no Shizuku needed)!"
                )
            }
        }

        // 3. Optional Accessibility fallback if user enabled Accessibility and direct Binder isn't available yet
        val a11y = NothingAccessibilityService.instance
        if (a11y != null) {
            try {
                val tetherIntent = Intent("android.settings.TETHER_SETTINGS").apply {
                    addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
                }
                a11y.startActivity(tetherIntent)
                Thread.sleep(650)
                val clicked = a11y.toggleHotspotSwitch()
                Thread.sleep(450)
                val homeIntent = Intent(Intent.ACTION_MAIN).apply {
                    addCategory(Intent.CATEGORY_HOME)
                    addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
                }
                a11y.startActivity(homeIntent)
                if (clicked) {
                    return HotspotToggleResult(
                        success = true,
                        isActive = enabled,
                        message = if (enabled) "Hotspot toggled ON via Accessibility!" else "Hotspot toggled OFF via Accessibility!"
                    )
                }
            } catch (e: Exception) {
                Log.w(TAG, "Accessibility hotspot fallback error: ${e.message}")
            }
        }

        return HotspotToggleResult(
            success = false,
            isActive = isHotspotCurrentlyActive(context),
            needsWriteSettings = !hasWriteSettings,
            message = if (!hasWriteSettings) {
                "Allow 'Modify system settings' once for 1-tap silent Hotspot without Shizuku."
            } else {
                "Carrier requires Shizuku or Accessibility for Hotspot control."
            }
        )
    }

    /**
     * Toggles Wi-Fi Hotspot without Shizuku via public SDK/SystemApi TetheringManager on Android 11-16.
     * Avoids hidden ServiceManager reflection completely when WRITE_SETTINGS is granted.
     */
    private fun toggleHotspotViaPublicTetheringManager(context: Context, enabled: Boolean): Result<String> {
        return try {
            val tm = context.applicationContext.getSystemService("tethering")
                ?: return Result.failure(IllegalStateException("TetheringManager service unavailable."))
            val tmCls = tm.javaClass

            if (enabled) {
                val builderCls = Class.forName("android.net.TetheringManager\$TetheringRequest\$Builder")
                val builder = builderCls.getConstructor(Int::class.javaPrimitiveType).newInstance(TETHERING_WIFI)
                try {
                    builderCls.getMethod("setShouldShowEntitlementUi", Boolean::class.javaPrimitiveType)
                        .invoke(builder, false)
                } catch (_: Throwable) {}
                val reqCls = Class.forName("android.net.TetheringManager\$TetheringRequest")
                val request = builderCls.getMethod("build").invoke(builder)

                val cbCls = Class.forName("android.net.TetheringManager\$StartTetheringCallback")
                val latch = CountDownLatch(1)
                val errCode = AtomicInteger(-1)
                val callback = Proxy.newProxyInstance(cbCls.classLoader, arrayOf(cbCls)) { _, method, args ->
                    when (method.name) {
                        "onTetheringStarted" -> {
                            errCode.set(0)
                            latch.countDown()
                        }
                        "onTetheringFailed" -> {
                            errCode.set((args?.firstOrNull() as? Int) ?: -1)
                            latch.countDown()
                        }
                    }
                    null
                }
                val startMethod = tmCls.getMethod(
                    "startTethering",
                    reqCls,
                    java.util.concurrent.Executor::class.java,
                    cbCls
                )
                val directExec = java.util.concurrent.Executor { runnable -> runnable.run() }
                startMethod.invoke(tm, request, directExec, callback)

                val done = latch.await(3000, TimeUnit.MILLISECONDS)
                val code = errCode.get()
                if (!done) return Result.failure(IllegalStateException("Timed out waiting for TetheringManager."))
                if (code == 0) Result.success("Hotspot ON via TetheringManager")
                else Result.failure(IllegalStateException("TetheringManager failed with code $code"))
            } else {
                val stopMethod = tmCls.getMethod("stopTethering", Int::class.javaPrimitiveType)
                stopMethod.invoke(tm, TETHERING_WIFI)
                for (i in 0 until 8) {
                    Thread.sleep(250)
                    if (!isHotspotCurrentlyActive(context)) {
                        return Result.success("Hotspot OFF via TetheringManager")
                    }
                }
                Result.failure(IllegalStateException("Hotspot still active after stopTethering"))
            }
        } catch (t: Throwable) {
            Log.w(TAG, "Public TetheringManager toggle failed: ${t.cause?.message ?: t.message}")
            Result.failure(t)
        }
    }

    @SuppressLint("PrivateApi")
    private fun readSystemProperty(name: String): String {
        return try {
            val sp = Class.forName("android.os.SystemProperties")
            val get = sp.getMethod("get", String::class.java, String::class.java)
            (get.invoke(null, name, "") as? String)?.trim() ?: ""
        } catch (_: Throwable) {
            ""
        }
    }

    fun getWirelessAdbState(context: Context): WirelessAdbState {
        var usbOn = false
        var wifiOn = false
        try {
            usbOn = Settings.Global.getInt(context.contentResolver, Settings.Global.ADB_ENABLED, 0) == 1
            wifiOn = Settings.Global.getInt(context.contentResolver, "adb_wifi_enabled", 0) == 1
        } catch (_: Exception) {}

        var tcpProp = readSystemProperty("service.adb.tcp.port")
        var tlsProp = ""
        var listen5555 = ""

        if (hasShizukuPermission()) {
            val probe = executeCommand(
                "printf 'TCP=%s|TLS=%s|L5555=%s' " +
                    "\"$(getprop service.adb.tcp.port)\" " +
                    "\"$(getprop service.adb.tls.port)\" " +
                    "\"$( (ss -tln 2>/dev/null || netstat -tln 2>/dev/null) | grep -E ':5555([[:space:]]|\$)' )\""
            ).getOrNull() ?: ""

            tcpProp = Regex("TCP=([^|]*)").find(probe)?.groupValues?.get(1)?.trim()?.ifEmpty { tcpProp } ?: tcpProp
            tlsProp = Regex("TLS=([^|]*)").find(probe)?.groupValues?.get(1)?.trim()?.ifEmpty { tlsProp } ?: tlsProp
            listen5555 = Regex("L5555=(.*)").find(probe)?.groupValues?.get(1)?.trim() ?: ""
        }

        var port5555 = false
        var activePort = ""
        if (tcpProp == "5555" || listen5555.isNotEmpty()) {
            port5555 = true
            activePort = "5555"
        } else if (wifiOn && tlsProp.isNotEmpty() && tlsProp != "0") {
            activePort = tlsProp
        } else if (wifiOn && hasShizukuPermission()) {
            val dumpsysPort = executeCommand("dumpsys adb | grep -oE '[0-9]{4,5}' | head -n 1").getOrNull()?.trim() ?: ""
            if (dumpsysPort.length in 4..5) {
                activePort = dumpsysPort
            }
        }

        return WirelessAdbState(
            isPort5555Open = port5555,
            isWifiDebuggingOn = wifiOn,
            isUsbDebuggingOn = usbOn,
            activePort = activePort
        )
    }

    /**
     * Enables or disables Wireless Debugging cleanly:
     * 1. Standalone via WRITE_SECURE_SETTINGS (works even with Shizuku stopped/not running!).
     * 2. Via Shizuku UID 2000 shell (also auto-grants WRITE_SECURE_SETTINGS for future reboots).
     */
    fun setWirelessAdbEnabled(context: Context, enable: Boolean): WirelessToggleResult {
        val hasSecure = hasWriteSecureSettingsPermission(context)
        val hasShizuku = hasShizukuPermission()

        if (!hasSecure && !hasShizuku) {
            return WirelessToggleResult(
                success = false,
                state = getWirelessAdbState(context),
                needsPermissionOrShizuku = true,
                message = "Opening Developer Options (run Setup via USB or Shizuku once for 1-tap toggle without Shizuku)."
            )
        }

        Log.i(TAG, "Setting Wireless ADB enabled=$enable (hasSecure=$hasSecure, hasShizuku=$hasShizuku)...")

        var opFailedMsg: String? = null
        if (hasSecure) {
            try {
                Settings.Global.putInt(context.contentResolver, Settings.Global.DEVELOPMENT_SETTINGS_ENABLED, 1)
                Settings.Global.putInt(context.contentResolver, Settings.Global.ADB_ENABLED, 1)
                Settings.Global.putInt(context.contentResolver, "adb_wifi_enabled", if (enable) 1 else 0)
                Thread.sleep(450)
            } catch (e: Exception) {
                opFailedMsg = e.message
            }
        } else if (hasShizuku) {
            ensureSelfPermissionsViaShizuku(context)
            val cmd = if (enable) {
                "if [ \"\$(id -u)\" = \"0\" ]; then " +
                    "setprop service.adb.tcp.port 5555; stop adbd; start adbd; " +
                    "fi; " +
                    "settings put global development_settings_enabled 1; " +
                    "settings put global adb_enabled 1; " +
                    "settings put global adb_wifi_enabled 1; " +
                    "sleep 0.6"
            } else {
                "settings put global adb_wifi_enabled 0; sleep 0.4"
            }
            val res = executeCommand(cmd)
            if (res.isFailure) {
                opFailedMsg = res.exceptionOrNull()?.message
            }
        }

        val newState = getWirelessAdbState(context)

        return if (enable) {
            when {
                newState.isPort5555Open -> WirelessToggleResult(true, newState, false, "Wireless ADB Port 5555 is active!")
                newState.isWifiDebuggingOn -> {
                    val portInfo = if (newState.activePort.isNotEmpty()) " (Port ${newState.activePort})" else ""
                    WirelessToggleResult(true, newState, false, "Wireless Debugging turned ON$portInfo!")
                }
                else -> WirelessToggleResult(
                    success = false,
                    state = newState,
                    needsPermissionOrShizuku = opFailedMsg != null,
                    message = if (opFailedMsg != null) {
                        "Could not enable Wireless Debugging ($opFailedMsg)."
                    } else {
                        "Connect to a Wi-Fi network for Wireless Debugging, or plug USB once (Run Setup) for Hotspot Port 5555."
                    }
                )
            }
        } else {
            WirelessToggleResult(
                success = !newState.isWifiDebuggingOn,
                state = newState,
                needsPermissionOrShizuku = false,
                message = if (!newState.isWifiDebuggingOn) "Wireless Debugging turned OFF." else "Port 5555 remains active until reboot."
            )
        }
    }

    fun enableAdbTcpip(context: Context? = null): Result<String> {
        Log.i(TAG, "enableAdbTcpip -> toggling adb_wifi_enabled...")
        if (context != null && hasWriteSecureSettingsPermission(context)) {
            return try {
                Settings.Global.putInt(context.contentResolver, Settings.Global.DEVELOPMENT_SETTINGS_ENABLED, 1)
                Settings.Global.putInt(context.contentResolver, Settings.Global.ADB_ENABLED, 1)
                Settings.Global.putInt(context.contentResolver, "adb_wifi_enabled", 1)
                Result.success("Enabled")
            } catch (e: Exception) {
                Result.failure(e)
            }
        }
        return executeCommand("settings put global development_settings_enabled 1 && settings put global adb_enabled 1 && settings put global adb_wifi_enabled 1")
    }
}
