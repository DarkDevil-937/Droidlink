package com.nothing.link.companion.service

import android.content.Context
import android.content.pm.PackageManager
import android.provider.Settings
import android.util.Log
import rikka.shizuku.Shizuku
import java.io.BufferedReader
import java.io.InputStreamReader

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
    val message: String
)

object ShizukuManager {
    private const val TAG = "NothingLink:Shizuku"
    const val SHIZUKU_REQUEST_CODE = 1002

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

    fun isHotspotCurrentlyActive(): Boolean {
        val check = executeCommand("dumpsys tethering | grep -E 'ap[0-9].*TetheredState'")
        return check.isSuccess && !check.getOrNull().isNullOrBlank()
    }

    fun setHotspotEnabled(enabled: Boolean): Result<String> {
        val action = if (enabled) "enabled" else "disabled"
        Log.i(TAG, "Setting hotspot -> $action via Shizuku...")

        val currentlyActive = isHotspotCurrentlyActive()
        if (currentlyActive == enabled) {
            Log.i(TAG, "Hotspot is already $action.")
            return Result.success("Already $action")
        }

        val cmd = if (enabled) {
            "cmd connectivity set-wifi-tethering enabled 2>/dev/null || " +
                "(input keyevent 224; am start -a android.settings.TETHER_SETTINGS; sleep 0.6; input tap 948 1066; sleep 0.4; input keyevent 3)"
        } else {
            "cmd connectivity set-wifi-tethering disabled 2>/dev/null || " +
                "(input keyevent 224; am start -a android.settings.TETHER_SETTINGS; sleep 0.6; input tap 948 1066; sleep 0.4; input keyevent 3)"
        }
        return executeCommand(cmd)
    }

    fun getWirelessAdbState(context: Context): WirelessAdbState {
        var usbOn = false
        var wifiOn = false
        try {
            usbOn = Settings.Global.getInt(context.contentResolver, Settings.Global.ADB_ENABLED, 0) == 1
            wifiOn = Settings.Global.getInt(context.contentResolver, "adb_wifi_enabled", 0) == 1
        } catch (_: Exception) {}

        var port5555 = false
        var activePort = ""
        if (hasShizukuPermission()) {
            val probe = executeCommand(
                "printf 'TCP=%s|TLS=%s|L5555=%s' " +
                    "\"$(getprop service.adb.tcp.port)\" " +
                    "\"$(getprop service.adb.tls.port)\" " +
                    "\"$( (ss -tln 2>/dev/null || netstat -tln 2>/dev/null) | grep -E ':5555([[:space:]]|\$)' )\""
            ).getOrNull() ?: ""

            val tcpProp = Regex("TCP=([^|]*)").find(probe)?.groupValues?.get(1)?.trim() ?: ""
            val tlsProp = Regex("TLS=([^|]*)").find(probe)?.groupValues?.get(1)?.trim() ?: ""
            val listen5555 = Regex("L5555=(.*)").find(probe)?.groupValues?.get(1)?.trim() ?: ""

            if (tcpProp == "5555" || listen5555.isNotEmpty()) {
                port5555 = true
                activePort = "5555"
            } else if (wifiOn && tlsProp.isNotEmpty() && tlsProp != "0") {
                activePort = tlsProp
            } else if (wifiOn) {
                // Fallback: extract port from dumpsys adb if tls prop isn't set on Nothing OS
                val dumpsysPort = executeCommand("dumpsys adb | grep -oE '[0-9]{4,5}' | head -n 1").getOrNull()?.trim() ?: ""
                if (dumpsysPort.length in 4..5) {
                    activePort = dumpsysPort
                }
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
     * Enables or disables Wireless Debugging cleanly under Shizuku (uid 2000 shell) without failing on root-only `stop adbd`.
     * Uses `settings put global adb_wifi_enabled`, and only attempts `stop adbd && start adbd` if running with UID 0 (root).
     */
    fun setWirelessAdbEnabled(context: Context, enable: Boolean): WirelessToggleResult {
        if (!hasShizukuPermission()) {
            return WirelessToggleResult(
                success = false,
                state = getWirelessAdbState(context),
                message = "Shizuku permission is required."
            )
        }

        Log.i(TAG, "Setting Wireless ADB enabled=$enable via Shizuku...")

        val cmd = if (enable) {
            // 1. Check if already rooted (uid 0). Only root can restart adbd for static port 5555.
            // 2. For standard non-root Shizuku (uid 2000 shell), WRITE_SECURE_SETTINGS toggles adb_enabled + adb_wifi_enabled.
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
        val newState = getWirelessAdbState(context)

        if (enable) {
            if (newState.isPort5555Open) {
                return WirelessToggleResult(true, newState, "Wireless ADB Port 5555 is active!")
            }
            if (newState.isWifiDebuggingOn) {
                val portInfo = if (newState.activePort.isNotEmpty()) " (Port ${newState.activePort})" else ""
                return WirelessToggleResult(true, newState, "Wireless Debugging turned ON$portInfo!")
            }
            // If adb_wifi_enabled bounced back to 0, Android typically requires a Wi-Fi client connection (or USB once for Port 5555).
            return WirelessToggleResult(
                success = false,
                state = newState,
                message = if (res.isFailure) {
                    "Could not enable Wireless Debugging (${res.exceptionOrNull()?.message})."
                } else {
                    "Connect to a Wi-Fi network for Wireless Debugging, or plug USB once (Run Setup) for Hotspot Port 5555."
                }
            )
        } else {
            return WirelessToggleResult(
                success = !newState.isWifiDebuggingOn,
                state = newState,
                message = if (!newState.isWifiDebuggingOn) "Wireless Debugging turned OFF." else "Port 5555 remains active until reboot."
            )
        }
    }

    fun enableAdbTcpip(): Result<String> {
        Log.i(TAG, "Legacy enableAdbTcpip wrapper called -> toggling via shell-compatible settings...")
        val res = executeCommand("settings put global development_settings_enabled 1 && settings put global adb_enabled 1 && settings put global adb_wifi_enabled 1")
        return res
    }
}
