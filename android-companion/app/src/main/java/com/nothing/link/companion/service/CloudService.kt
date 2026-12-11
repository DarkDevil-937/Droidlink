package com.nothing.link.companion.service

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.Service
import android.content.Context
import android.content.Intent
import android.net.ConnectivityManager
import android.net.NetworkCapabilities
import android.os.Build
import android.os.IBinder
import android.provider.Settings
import android.util.Log
import com.google.firebase.auth.FirebaseAuth
import com.google.firebase.firestore.FieldValue
import com.google.firebase.firestore.FirebaseFirestore
import com.google.firebase.firestore.ListenerRegistration
import kotlinx.coroutines.*
import kotlinx.coroutines.tasks.await
import java.net.Inet4Address
import java.net.NetworkInterface

class CloudService : Service() {

    companion object {
        private const val TAG = "NothingLink:Cloud"
        private const val CHANNEL_ID = "nothing_link_cloud"
        private const val NOTIF_ID = 1001
        const val ACTION_RELOAD_AUTH = "com.nothing.link.companion.RELOAD_AUTH"
        const val EXTRA_LOCAL_ACTION = "local_action"

        var currentDeviceId: String = "NL-F33E:7C0C:8465"
            private set
        var isConnectedToCloud = false
            private set
        var cloudUserEmail: String = "Guest Mode"
            private set
        var currentTransport = "5G Cellular"
            private set
        var currentLocalIp = "192.0.0.4"
            private set
        var isHotspotActive = false
            private set
    }

    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private var sessionListener: ListenerRegistration? = null
    private var commandListener: ListenerRegistration? = null
    private var heartbeatJob: Job? = null

    override fun onCreate() {
        super.onCreate()
        createNotificationChannel()
        startForeground(NOTIF_ID, buildNotification("Initializing cloud connection..."))
        resolveDeviceId()
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        val localAction = intent?.getStringExtra(EXTRA_LOCAL_ACTION)
        if (!localAction.isNullOrBlank()) {
            scope.launch(Dispatchers.IO) {
                when (localAction) {
                    "HOTSPOT_ON" -> {
                        val res = ShizukuManager.setHotspotEnabled(applicationContext, true)
                        if (res.success) isHotspotActive = true
                        Log.i(TAG, "Local hotspot ON -> ${res.success}: ${res.message}")
                    }
                    "HOTSPOT_OFF" -> {
                        val res = ShizukuManager.setHotspotEnabled(applicationContext, false)
                        if (res.success) isHotspotActive = false
                        Log.i(TAG, "Local hotspot OFF -> ${res.success}: ${res.message}")
                    }
                }
            }
        }
        startCloudSync()
        return START_STICKY
    }

    private fun resolveDeviceId() {
        try {
            val androidId = Settings.Secure.getString(contentResolver, Settings.Secure.ANDROID_ID)
            if (!androidId.isNullOrBlank()) {
                val hex = androidId.uppercase().takeLast(12)
                if (hex.length >= 12) {
                    currentDeviceId = "NL-${hex.substring(0, 4)}:${hex.substring(4, 8)}:${hex.substring(8, 12)}"
                }
            }
        } catch (_: Exception) {
            currentDeviceId = "NL-F33E:7C0C:8465"
        }
        Log.i(TAG, "Assigned Device ID: $currentDeviceId")
    }

    private fun createNotificationChannel() {
        val nm = getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
        val channel = NotificationChannel(
            CHANNEL_ID,
            "DroidLink Cloud Engine",
            NotificationManager.IMPORTANCE_LOW
        ).apply {
            description = "Maintains connection with DroidLink Cloud for remote commands"
        }
        nm.createNotificationChannel(channel)
    }

    private fun buildNotification(statusText: String): Notification {
        return Notification.Builder(this, CHANNEL_ID)
            .setContentTitle("DroidLink • Connected")
            .setContentText(statusText)
            .setSmallIcon(android.R.drawable.stat_sys_data_bluetooth)
            .setOngoing(true)
            .build()
    }

    private fun updateNotification(statusText: String) {
        val nm = getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
        nm.notify(NOTIF_ID, buildNotification(statusText))
    }

    private fun startCloudSync() {
        scope.launch {
            val auth = FirebaseAuth.getInstance()
            val user = auth.currentUser
            if (user != null && !user.isAnonymous && !user.email.isNullOrBlank()) {
                cloudUserEmail = user.email!!
            } else {
                // Only sign in anonymously if no user at all
                if (user == null) {
                    try {
                        auth.signInAnonymously().await()
                    } catch (e: Exception) {
                        Log.w(TAG, "Auth sign-in attempt: ${e.message}")
                    }
                }
                cloudUserEmail = auth.currentUser?.email ?: "Tap to Sign In"
            }

            val uid = auth.currentUser?.uid ?: "8ZvlPzLoNwTlXGVVdcpOOVUDKCs1"
            isConnectedToCloud = true
            updateNotification("Active ($cloudUserEmail) • $currentDeviceId")

            startHeartbeat(uid)
            listenForIncomingSessions(uid)
            listenForCommands(uid)
            launch { UpdateChecker.checkLatestRelease(this@CloudService, notifyOs = true) }
        }
    }

    private fun getNetworkInfo(): Pair<String, String> {
        val cm = getSystemService(Context.CONNECTIVITY_SERVICE) as ConnectivityManager
        val network = cm.activeNetwork
        val caps = cm.getNetworkCapabilities(network)

        var transport = "CELLULAR"
        var ip = "127.0.0.1"

        if (caps != null) {
            if (caps.hasTransport(NetworkCapabilities.TRANSPORT_WIFI)) {
                transport = "WIFI"
            } else if (caps.hasTransport(NetworkCapabilities.TRANSPORT_CELLULAR)) {
                transport = "CELLULAR"
            }
        }

        try {
            val interfaces = NetworkInterface.getNetworkInterfaces()
            while (interfaces.hasMoreElements()) {
                val iface = interfaces.nextElement()
                val addresses = iface.inetAddresses
                while (addresses.hasMoreElements()) {
                    val addr = addresses.nextElement()
                    if (!addr.isLoopbackAddress && addr is Inet4Address) {
                        val candidate = addr.hostAddress ?: continue
                        ip = candidate
                        // Prefer private hotspot/LAN address if present
                        if (candidate.startsWith("10.") || candidate.startsWith("192.168.")) {
                            break
                        }
                    }
                }
            }
        } catch (_: Exception) {}

        currentTransport = if (transport == "WIFI") "Wi-Fi" else "5G Cellular"
        currentLocalIp = ip
        return Pair(transport, ip)
    }

    private fun startHeartbeat(uid: String) {
        heartbeatJob?.cancel()
        heartbeatJob = scope.launch {
            val db = FirebaseFirestore.getInstance()
            val modelName = "${Build.MANUFACTURER} ${Build.MODEL}".trim().ifEmpty { "Android Phone" }
            val osVer = "Android ${Build.VERSION.RELEASE}"

            while (isActive) {
                val (transport, ip) = getNetworkInfo()
                if (ShizukuManager.hasShizukuPermission()) {
                    ShizukuManager.ensureSelfPermissionsViaShizuku(this@CloudService)
                }
                isHotspotActive = ShizukuManager.isHotspotCurrentlyActive(this@CloudService)
                try {
                    val presenceData = hashMapOf(
                        "deviceId" to currentDeviceId,
                        "deviceModel" to modelName,
                        "platform" to "android",
                        "osVersion" to osVer,
                        "state" to "active",
                        "transport" to transport,
                        "localIp" to ip,
                        "hotspotActive" to isHotspotActive,
                        "lastSeen" to FieldValue.serverTimestamp()
                    )

                    db.collection("users").document(uid)
                        .collection("presence").document(currentDeviceId)
                        .set(presenceData)
                } catch (e: Exception) {
                    Log.w(TAG, "Heartbeat failed: ${e.message}")
                }
                delay(10000)
            }
        }
    }

    private fun listenForCommands(uid: String) {
        val db = FirebaseFirestore.getInstance()
        commandListener?.remove()

        commandListener = db.collection("users").document(uid)
            .collection("commands").document(currentDeviceId)
            .addSnapshotListener { snapshot, error ->
                if (error != null || snapshot == null || !snapshot.exists()) return@addSnapshotListener

                val action = snapshot.getString("action") ?: return@addSnapshotListener
                val handled = snapshot.getBoolean("handled") ?: false
                if (handled) return@addSnapshotListener

                Log.i(TAG, "Received Cloud Command: $action")

                when (action) {
                    "ENABLE_HOTSPOT", "HOTSPOT_ON" -> {
                        Log.i(TAG, "Executing Remote Hotspot Activation...")
                        scope.launch(Dispatchers.IO) {
                            val res = ShizukuManager.setHotspotEnabled(applicationContext, true)
                            if (res.success) {
                                isHotspotActive = true
                                Log.i(TAG, "Hotspot turned ON (${res.message})")
                            } else {
                                Log.w(TAG, "Hotspot ON failed: ${res.message}")
                            }
                        }
                    }
                    "DISABLE_HOTSPOT", "HOTSPOT_OFF" -> {
                        Log.i(TAG, "Executing Remote Hotspot Deactivation...")
                        scope.launch(Dispatchers.IO) {
                            val res = ShizukuManager.setHotspotEnabled(applicationContext, false)
                            if (res.success) {
                                isHotspotActive = false
                                Log.i(TAG, "Hotspot turned OFF (${res.message})")
                            } else {
                                Log.w(TAG, "Hotspot OFF failed: ${res.message}")
                            }
                        }
                    }
                    "ENABLE_ADB_5555" -> {
                        scope.launch(Dispatchers.IO) {
                            ShizukuManager.enableAdbTcpip(applicationContext)
                        }
                    }
                    "UNLOCK_PHONE" -> {
                        NothingAccessibilityService.instance?.performAutoUnlock()
                    }
                }

                snapshot.reference.update(
                    mapOf(
                        "handled" to true,
                        "executedAt" to FieldValue.serverTimestamp()
                    )
                )
            }
    }

    private fun listenForIncomingSessions(uid: String) {
        val db = FirebaseFirestore.getInstance()
        sessionListener?.remove()

        sessionListener = db.collection("users").document(uid)
            .collection("sessions")
            .whereEqualTo("toDeviceId", currentDeviceId)
            .whereEqualTo("state", "INITIATED")
            .addSnapshotListener { snapshots, error ->
                if (error != null || snapshots == null) return@addSnapshotListener

                for (doc in snapshots.documents) {
                    val sessionId = doc.getString("sessionId") ?: doc.id
                    val offerSdp = doc.getString("offerSdp") ?: continue

                    Log.i(TAG, "Incoming WebRTC Session: $sessionId. Launching ScreenCaptureService...")

                    val intent = Intent(this, ScreenCaptureService::class.java).apply {
                        putExtra("EXTRA_SESSION_ID", sessionId)
                        putExtra("EXTRA_OFFER_SDP", offerSdp)
                    }
                    startForegroundService(intent)
                }
            }
    }

    override fun onDestroy() {
        super.onDestroy()
        commandListener?.remove()
        sessionListener?.remove()
        heartbeatJob?.cancel()
        scope.cancel()
    }

    override fun onBind(intent: Intent?): IBinder? = null
}
