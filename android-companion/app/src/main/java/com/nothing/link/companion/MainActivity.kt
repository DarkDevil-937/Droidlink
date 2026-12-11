package com.nothing.link.companion

import android.Manifest
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import android.util.Log
import android.view.KeyEvent
import androidx.activity.ComponentActivity
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.activityResultRegistry
import androidx.compose.foundation.Key
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.shownInView
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.google.firebase.auth.FirebaseAuth
import com.nothing.link.companion.service.CloudService
import com.nothing.link.companion.service.NothingAccessibilityService
import com.nothing.link.companion.service.ReleaseUpdateInfo
import com.nothing.link.companion.service.ShizukuManager
import com.nothing.link.companion.service.ScreenCaptureService
import kotlinx.coroutines.*

class MainActivity : ComponentActivity() {

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            if (checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED) {
                requestPermissions(arrayOf(Manifest.permission.POST_NOTIFICATIONS), 101)
            }
        }

        val serviceIntent = Intent(this, CloudService::class.java)
        startForegroundService(serviceIntent)

        setContent {
            // TV-optimized DroidLink app
            DroidLinkAppTv(this)
        }
    }

    // Handle D-pad/remote back press for TV
    override fun onKeyDown(keyCode: Int, event: KeyEvent?): Boolean {
        if (keyCode == KeyEvent.KEYCODE_BACK) {
            // In TV mode, go back/close rather than minimize
            finish()
            return true
        }
        return super.onKeyDown(keyCode, event)
    }
}

@Composable
fun DroidLinkAppTv(context: Context) {
    val systemDark = isSystemInDarkTheme()
    // 0 = Auto (Follow System), 1 = Light Slate, 2 = Dark Slate
    var themeMode by remember { mutableStateOf(0) }
    val useDark = when (themeMode) {
        1 -> false
        2 -> true
        else -> systemDark
    }
    val palette = droidLinkPalette(useDark)

    var hasShizuku by remember { mutableStateOf(ShizukuManager.hasShizukuPermission()) }
    var isShizukuRunning by remember { mutableStateOf(ShizukuManager.isShizukuRunning()) }
    var hasWriteSettings by remember { mutableStateOf(ShizukuManager.hasWriteSettingsPermission(context)) }
    var hasWriteSecure by remember { mutableStateOf(ShizukuManager.hasWriteSecureSettingsPermission(context)) }
    var hasA11y by remember { mutableStateOf(NothingAccessibilityService.instance != null) }
    var isHotspotOn by remember { mutableStateOf(CloudService.isHotspotActive || ShizukuManager.isHotspotCurrentlyActive(context)) }
    var wirelessAdbState by remember { mutableStateOf(ShizukuManager.getWirelessAdbState(context)) }
    var awayModeBlackScreen by remember { mutableStateOf(false) }

    var cloudEmail by remember { mutableStateOf(CloudService.cloudUserEmail) }
    var isSignedInWithEmail by remember {
        val u = FirebaseAuth.getInstance().currentUser
        mutableStateOf(u != null && !u.isAnonymous && !u.email.isNullOrBlank())
    }
    var showLoginDialog by remember { mutableStateOf(false) }
    var showPatternDialog by remember { mutableStateOf(false) }
    var savedPattern by remember { mutableStateOf(NothingAccessibilityService.getSavedPattern(context)) }

    var availableUpdate by remember { mutableStateOf<ReleaseUpdateInfo?>(null) }
    var showUpdateDialog by remember { mutableStateOf(false) }
    var isCheckingUpdates by remember { mutableStateOf(false) }
    val installedVersion = remember { UpdateChecker.getCurrentVersionName(context) }

    val scope = rememberCoroutineScope()

    // TV Inset handling - adjust for system bars
    val view = LocalView.current
    val isTvDevice = context.resources.configuration.smallestScreenWidthDp >= 720 // TV minimum

    DisposableEffect(useDark, awayModeBlackScreen) {
        val activity = view.context as? ComponentActivity
        val isLightAppearance = !useDark && !awayModeBlackScreen
        if (activity != null && !view.isInEditMode) {
            activity.enableEdgeToEdge(
                statusBarStyle = if (isLightAppearance) {
                    androidx.activity.enableEdgeToEdge
                        .SystemBarStyle.light(
                            android.graphics.Color.TRANSPARENT,
                            android.graphics.Color.TRANSPARENT
                        )
                } else {
                    androidx.activity.enableEdgeToEdge
                        .SystemBarStyle.dark(android.graphics.Color.TRANSPARENT)
                },
                navigationBarStyle = if (isLightAppearance) {
                    androidx.activity.enableEdgeToEdge
                        .SystemBarStyle.light(
                            android.graphics.Color.TRANSPARENT,
                            android.graphics.Color.TRANSPARENT
                        )
                } else {
                    androidx.activity.enableEdgeToEdge
                        .SystemBarStyle.dark(android.graphics.Color.TRANSPARENT)
                }
            )
        }
        onDispose {}
    }

    LaunchedEffect(Unit) {
        // Automatic GitHub Release update check cleanly off the main thread
        launch(Dispatchers.IO) {
            val info = UpdateChecker.checkLatestRelease(context, notifyOs = true)
            if (info != null) {
                withContext(Dispatchers.Main) {
                    availableUpdate = info
                    showUpdateDialog = true
                }
            }
        }

        while (true) {
            hasShizuku = ShizukuManager.hasShizukuPermission()
            isShizukuRunning = ShizukuManager.isShizukuRunning()
            if (hasShizuku) {
                withContext(Dispatchers.IO) { ShizukuManager.ensureSelfPermissionsViaShizuku(context) }
            }
            hasWriteSettings = ShizukuManager.hasWriteSettingsPermission(context)
            hasWriteSecure = ShizukuManager.hasWriteSecureSettingsPermission(context)
            hasA11y = NothingAccessibilityService.instance != null
            isHotspotOn = withContext(Dispatchers.IO) {
                ShizukuManager.isHotspotCurrentlyActive(context)
            } || CloudService.isHotspotActive
            wirelessAdbState = withContext(Dispatchers.IO) { ShizukuManager.getWirelessAdbState(context) }
            val u = FirebaseAuth.getInstance().currentUser
            isSignedInWithEmail = (u != null && !u.isAnonymous && !u.email.isNullOrBlank())
            cloudEmail = if (isSignedInWithEmail) u!!.email!! else CloudService.cloudUserEmail
            delay(2000) // Slightly longer poll interval for TV
        }
    }

    // TV Column layout with proper focus navigation
    Box(
        modifier = Modifier
            .fillMaxSize()
            .background(palette.background)
            .pointerInput(Unit) { } // Disable touch, use D-pad
    ) {
        Column(
            modifier = Modifier
                .fillMaxSize()
                .verticalScroll(rememberScrollState())
                .focusNavigationGroup(focusRef = remember { FocusRef() }),
            verticalArrangement = Arrangement.spacedBy(16.dp),
            horizontalAlignment = Alignment.CenterStart,
            // TV padding for 1080p/4K displays
            padding = if (isTvDevice) {
                dp(24.dp) // TV safe area
            } else {
                dp(18.dp)
            }
        ) {
            // ========== HEADER SECTION ==========
            // Header Pill with TV-optimized dimensions
            Box(
                modifier = Modifier
                    .fillMaxWidth()
                    .height(isTvDevice ? 56.dp : 48.dp)
                    .clip(RoundedCornerShape(24.dp))
                    .background(palette.card)
                    .border(1.5.dp, palette.border, RoundedCornerShape(24.dp))
                    .focusAlignedEnd() // Better focus management for TV
                    .padding(horizontal = if (isTvDevice) 24.dp else 16.dp, vertical = 12.dp)
            ) {
                Row(
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.SpaceBetween,
                    modifier = Modifier.focusable().focusGroup()
                ) {
                    Box(
                        modifier = Modifier
                            .size(isTvDevice ? 32.dp : 28.dp)
                            .clip(CircleShape)
                            .background(palette.primaryAccent)
                            .contentDescription("DroidLink indicator")
                    )
                    Spacer(modifier = Modifier.width(if (isTvDevice) 12.dp else 10.dp))
                    Column(
                        verticalAlignment = Alignment.CenterVertically,
                        modifier = Modifier.focusable().focusGroup(),
                        // Text sizes optimized for TV (~1080p viewing distance)
                        arrangement = Arrangement.Center,
                        contentPadding = if (isTvDevice) {
                            arr(vertical = 4.dp)
                        } else {
                            arr(vertical = 2.dp)
                        }
                    ) {
                        Text(
                            text = "DROIDLINK",
                            color = palette.textPrimary,
                            fontFamily = FontFamily.Monospace,
                            fontWeight = FontWeight.Bold,
                            fontSize = if (isTvDevice) 18.sp else 14.sp
                        )
                        Text(
                            text = "Android Companion • v$installedVersion",
                            color = palette.textMuted,
                            fontSize = if (isTvDevice) 12.sp else 11.sp
                        )
                    }
                    Box(
                        modifier = Modifier
                            .clip(CircleShape)
                            .background(palette.subCard)
                            .border(1.dp, palette.border, CircleShape)
                            .clickable { themeMode = (themeMode + 1) % 3 }
                            .padding(horizontal = if (isTvDevice) 16.dp else 12.dp, vertical = 6.dp)
                            .focusAlignedStart(),
                        contentDescription = "Theme toggle"
                    ) {
                        Text(
                            text = when (themeMode) {
                                1 -> "LIGHT"
                                2 -> "DARK"
                                else -> "AUTO"
                            },
                            color = palette.primaryAccent,
                            fontFamily = FontFamily.Monospace,
                            fontWeight = FontWeight.Bold,
                            fontSize = if (isTvDevice) 11.sp else 10.sp
                        )
                    }
                }
            }

            // ========== UPDATE BANNER ==========
            availableUpdate?.let { upd ->
                Box(
                    modifier = Modifier
                        .fillMaxWidth()
                        .height(isTvDevice ? 40.dp : 36.dp)
                        .clip(RoundedCornerShape(20.dp))
                        .background(
                            Brush.linearGradient(
                                listOf(palette.primaryAccent, palette.secondaryTeal)
                            )
                        )
                        .clickable { showUpdateDialog = true }
                        .padding(horizontal = if (isTvDevice) 20.dp else 16.dp, vertical = 8.dp)
                        .focusAlignedEnd()
                ) {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Column(modifier = Modifier.weight(1f)) {
                            Text(
                                text = "GITHUB UPDATE AVAILABLE • ${upd.tagName}",
                                color = Color.White,
                                fontFamily = FontFamily.Monospace,
                                fontWeight = FontWeight.Bold,
                                fontSize = if (isTvDevice) 13.sp else 11.sp
                            )
                            Text(
                                text = "Tap to download the latest DroidLink release.",
                                color = Color.White.copy(alpha = 0.92f),
                                fontSize = if (isTvDevice) 15.sp else 13.sp,
                                fontWeight = FontWeight.Medium
                            )
                        }
                        Text(
                            text = "UPDATE",
                            color = Color.White,
                            fontFamily = FontFamily.Monospace,
                            fontWeight = FontWeight.Bold,
                            fontSize = if (isTvDevice) 14.sp else 12.sp
                        )
                    }
                }
            }

            // ========== CLOUD PRESENCE CARD ==========
            Box(
                modifier = Modifier
                    .fillMaxWidth()
                    .height(isTvDevice ? 72.dp : 64.dp)
                    .clip(RoundedCornerShape(24.dp))
                    .background(palette.card)
                    .border(1.dp, palette.border, RoundedCornerShape(24.dp))
                    .padding(horizontal = if (isTvDevice) 24.dp else 18.dp, vertical = 12.dp)
                    .focusAlignedEnd()
            ) {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Text(
                            text = if (isSignedInWithEmail) "CLOUD LINK • $cloudEmail" else "CLOUD LINK • TAP TO SIGN IN",
                            color = if (isSignedInWithEmail) palette.success else palette.warning,
                            fontFamily = FontFamily.Monospace,
                            fontSize = if (isTvDevice) 14.sp else 11.sp,
                            fontWeight = FontWeight.Bold
                        )
                        Text(
                            text = "Device: ${CloudService.currentDeviceId}",
                            color = palette.textPrimary,
                            fontSize = if (isTvDevice) 18.sp else 16.sp,
                            fontWeight = FontWeight.SemiBold
                        )
                        Text(
                            text = "Transport: ${CloudService.currentTransport} • IP: ${CloudService.currentLocalIp}",
                            color = palette.textMuted,
                            fontFamily = FontFamily.Monospace,
                            fontSize = if (isTvDevice) 13.sp else 12.sp
                        )
                    }
                }
            }

            // ========== 1-TAP HOTSPOT CARD (PROMINENT ON TV) ==========
            Box(
                modifier = Modifier
                    .fillMaxWidth()
                    .height(isTvDevice ? 96.dp : 80.dp)
                    .clip(RoundedCornerShape(28.dp))
                    .background(
                        Brush.linearGradient(
                            if (isHotspotOn) {
                                listOf(palette.success, palette.secondaryTeal)
                            } else {
                                listOf(palette.primaryAccent, palette.secondaryTeal)
                            }
                        )
                    )
                    .clickable {
                        val targetState = !isHotspotOn
                        scope.launch(Dispatchers.IO) {
                            val res = ShizukuManager.setHotspotEnabled(context, targetState)
                            withContext(Dispatchers.Main) {
                                hasWriteSettings = ShizukuManager.hasWriteSettingsPermission(context)
                                if (res.success) {
                                    isHotspotOn = res.isActive
                                    Toast.makeText(context, res.message, Toast.LENGTH_SHORT).show()
                                } else {
                                    Toast.makeText(context, res.message, Toast.LENGTH_LONG).show()
                                    if (res.needsWriteSettings) {
                                        try {
                                            context.startActivity(
                                                Intent(
                                                    Settings.ACTION_MANAGE_WRITE_SETTINGS,
                                                    Uri.parse("package:${context.packageName}")
                                                )
                                            )
                                        } catch (_: Exception) {}
                                    }
                                }
                            }
                        }
                    }
                    .padding(horizontal = if (isTvDevice) 24.dp else 20.dp, vertical = if (isTvDevice) 16.dp else 12.dp)
                    .focusAlignedEnd()
            ) {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Text(
                        text = "1-TAP HOTSPOT CONTROL",
                        color = Color.White.copy(alpha = 0.85f),
                        fontFamily = FontFamily.Monospace,
                        fontSize = if (isTvDevice) 14.sp else 11.sp,
                        fontWeight = FontWeight.Bold
                    )
                    Text(
                        text = if (isHotspotOn) "HOTSPOT ACTIVE • 2ms LATENCY" else "TURN ON WI-FI HOTSPOT",
                        color = Color.White,
                        fontSize = if (isTvDevice) 22.sp else 18.sp,
                        fontWeight = FontWeight.Bold
                    )
                    Text(
                        text = if (isHotspotOn) "Tap to turn off. PC can connect directly to hotspot." else "Enables mobile hotspot remotely with zero root.",
                        color = Color.White.copy(alpha = 0.9f),
                        fontSize = if (isTvDevice) 14.sp else 12.sp
                    )
                }
            }

            // ========== PERMISSIONS & WIRELESS ADB CARD ==========
            Box(
                modifier = Modifier
                    .fillMaxWidth()
                    .height(isTvDevice ? 144.dp : 128.dp)
                    .clip(RoundedCornerShape(24.dp))
                    .background(palette.card)
                    .border(1.dp, palette.border, RoundedCornerShape(24.dp))
                    .padding(horizontal = if (isTvDevice) 24.dp else 18.dp, vertical = if (isTvDevice) 16.dp else 12.dp)
                    .focusAlignedEnd()
            ) {
                Column(verticalArrangement = Arrangement.spacedBy(16.dp)) {
                    // Shizuku / System Control Row
                    Row(
                        modifier = Modifier
                            .fillMaxWidth()
                            .clickable {
                                if (!hasShizuku && isShizukuRunning) {
                                    ShizukuManager.requestShizukuPermission()
                                } else if (!hasWriteSettings) {
                                    try {
                                        Toast.makeText(context, "Enable 'Allow modifying system settings' for Shizuku-free Hotspot.", Toast.LENGTH_LONG).show()
                                        context.startActivity(
                                            Intent(
                                                Settings.ACTION_MANAGE_WRITE_SETTINGS,
                                                Uri.parse("package:${context.packageName}")
                                            )
                                        )
                                    } catch (_: Exception) {}
                                } else {
                                    Toast.makeText(context, "All features ready — works with or without Shizuku!", Toast.LENGTH_SHORT).show()
                                }
                            },
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Column(modifier = Modifier.weight(1f)) {
                            Text(
                                text = "Shizuku / System Access",
                                color = palette.textPrimary,
                                fontSize = if (isTvDevice) 16.sp else 15.sp,
                                fontWeight = FontWeight.Medium
                            )
                            Text(
                                text = when {
                                    hasShizuku -> "Shizuku Active • Direct background Binder enabled"
                                    hasWriteSettings && hasWriteSecure -> "Standalone Ready • All features work without Shizuku"
                                    hasWriteSettings -> "Standalone Hotspot Ready • Optional Shizuku"
                                    isShizukuRunning -> "Shizuku running • Tap to grant (or use System Settings)"
                                    else -> "Optional • Tap to allow System Settings (no Shizuku)"
                                },
                                color = palette.textMuted,
                                fontSize = if (isTvDevice) 13.sp else 12.sp
                            )
                        }
                        Text(
                            text = when {
                                hasShizuku -> "ACTIVE"
                                hasWriteSettings && hasWriteSecure -> "READY"
                                hasWriteSettings -> "STANDALONE"
                                isShizukuRunning -> "GRANT"
                                else -> "ALLOW"
                            },
                            color = if (hasShizuku || hasWriteSettings) palette.success else palette.primaryAccent,
                            fontFamily = FontFamily.Monospace,
                            fontWeight = FontWeight.Bold,
                            fontSize = if (isTvDevice) 14.sp else 12.sp
                        )
                    }

                    HorizontalDivider(color = palette.border, height = 8.dp)

                    // Wireless Debugging / ADB Row
                    Row(
                        modifier = Modifier
                            .fillMaxWidth()
                            .clickable {
                                val turnOn = !wirelessAdbState.isWifiDebuggingOn
                                scope.launch(Dispatchers.IO) {
                                    val res = ShizukuManager.setWirelessAdbEnabled(context, turnOn)
                                    withContext(Dispatchers.Main) {
                                        wirelessAdbState = res.state
                                        Toast.makeText(context, res.message, Toast.LENGTH_LONG).show()
                                        if (res.needsPermissionOrShizuku) {
                                            try {
                                                context.startActivity(Intent(Settings.APPLICATION_DEVELOPMENT_SETTINGS))
                                            } catch (_: Exception) {}
                                        }
                                    }
                                }
                            },
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Column(modifier = Modifier.weight(1f)) {
                            Text(
                                text = "Wireless Debugging / ADB",
                                color = palette.textPrimary,
                                fontSize = if (isTvDevice) 16.sp else 15.sp,
                                fontWeight = FontWeight.Medium
                            )
                            Text(
                                text = when {
                                    wirelessAdbState.isPort5555Open -> "Port 5555 active • Ready for Hotspot & Wi-Fi"
                                    wirelessAdbState.isWifiDebuggingOn && wirelessAdbState.activePort.isNotEmpty() ->
                                        "Wireless Debugging ON • Port ${wirelessAdbState.activePort}"
                                    wirelessAdbState.isWifiDebuggingOn -> "Wireless Debugging ON • Ready via Wi-Fi"
                                    else -> "Tap to turn ON Wireless Debugging"
                                },
                                color = palette.textMuted,
                                fontSize = if (isTvDevice) 13.sp else 12.sp
                            )
                        }
                        Text(
                            text = when {
                                wirelessAdbState.isPort5555Open -> "5555"
                                wirelessAdbState.isWifiDebuggingOn -> "ACTIVE"
                                else -> "ENABLE"
                            },
                            color = if (wirelessAdbState.isAnyWirelessReady) palette.success else palette.primaryAccent,
                            fontFamily = FontFamily.Monospace,
                            fontWeight = FontWeight.Bold,
                            fontSize = if (isTvDevice) 14.sp else 12.sp
                        )
                    }

                    HorizontalDivider(color = palette.border, height = 8.dp)

                    // Accessibility Row
                    Row(
                        modifier = Modifier
                            .fillMaxWidth()
                            .clickable {
                                if (hasA11y) {
                                    showPatternDialog = true
                                } else {
                                    context.startActivity(Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS))
                                }
                            },
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Column(modifier = Modifier.weight(1f)) {
                            Text(
                                text = "Auto-Unlock (Pattern $savedPattern)",
                                color = palette.textPrimary,
                                fontSize = if (isTvDevice) 16.sp else 15.sp,
                                fontWeight = FontWeight.Medium
                            )
                            Text(
                                text = if (hasA11y) "Active • Tap to change pattern" else "Tap to enable in Accessibility Settings",
                                color = palette.textMuted,
                                fontSize = if (isTvDevice) 13.sp else 12.sp
                            )
                        }
                        Text(
                            text = if (hasA11y) "ACTIVE" else "ENABLE",
                            color = if (hasA11y) palette.success else palette.primaryAccent,
                            fontFamily = FontFamily.Monospace,
                            fontWeight = FontWeight.Bold,
                            fontSize = if (isTvDevice) 14.sp else 12.sp
                        )
                    }

                    HorizontalDivider(color = palette.border, height = 8.dp)

                    // GitHub Updates Row
                    Row(
                        modifier = Modifier
                            .fillMaxWidth()
                            .clickable(enabled = !isCheckingUpdates) {
                                isCheckingUpdates = true
                                scope.launch(Dispatchers.IO) {
                                    val info = UpdateChecker.checkLatestRelease(context, notifyOs = false)
                                    withContext(Dispatchers.Main) {
                                        isCheckingUpdates = false
                                        if (info != null) {
                                            availableUpdate = info
                                            UpdateChecker.showUpdateNotificationIfNeeded(context, info, force = true)
                                            showUpdateDialog = true
                                        } else {
                                            Toast.makeText(context, "DroidLink v$installedVersion is up to date!", Toast.LENGTH_SHORT).show()
                                        }
                                    }
                                }
                            },
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Column(modifier = Modifier.weight(1f)) {
                            Text(
                                text = "GitHub Release Updates",
                                color = palette.textPrimary,
                                fontSize = if (isTvDevice) 16.sp else 15.sp,
                                fontWeight = FontWeight.Medium
                            )
                            Text(
                                text = if (availableUpdate != null) "New version ${availableUpdate!!.tagName} ready" else "Installed: v$installedVersion • Tap to check GitHub",
                                color = palette.textMuted,
                                fontSize = if (isTvDevice) 13.sp else 12.sp
                            )
                        }
                        Text(
                            text = if (isCheckingUpdates) "..." else if (availableUpdate != null) "UPDATE" else "CHECK",
                            color = if (availableUpdate != null) palette.secondaryTeal else palette.primaryAccent,
                            fontFamily = FontFamily.Monospace,
                            fontWeight = FontWeight.Bold,
                            fontSize = if (isTvDevice) 14.sp else 12.sp
                        )
                    }
                }
            }

            // ========== AWAY MODE CARD ==========
            Box(
                modifier = Modifier
                    .fillMaxWidth()
                    .height(isTvDevice ? 48.dp : 44.dp)
                    .clip(RoundedCornerShape(20.dp))
                    .background(palette.card)
                    .border(1.dp, palette.border, RoundedCornerShape(20.dp))
                    .padding(horizontal = if (isTvDevice) 24.dp else 18.dp, vertical = 8.dp)
                    .focusAlignedEnd()
            ) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column(modifier = Modifier.weight(1f)) {
                        Text(
                            text = "Away Mode (Black Screen)",
                            color = palette.textPrimary,
                            fontSize = if (isTvDevice) 15.sp else 14.sp,
                            fontWeight = FontWeight.Medium
                        )
                        Text(
                            text = "Turns display pure black while mirroring to PC",
                            color = palette.textMuted,
                            fontSize = if (isTvDevice) 12.sp else 11.sp
                        )
                    }
                    Text(
                        text = "BLACKOUT",
                        color = palette.textMuted,
                        fontFamily = FontFamily.Monospace,
                        fontWeight = FontWeight.Bold,
                        fontSize = if (isTvDevice) 13.sp else 11.sp
                    )
                    Box(
                        modifier = Modifier
                            .size(isTvDevice ? 24.dp : 20.dp)
                            .clip(CircleShape)
                            .background(palette.subCard)
                            .border(1.dp, palette.border, CircleShape)
                            .clickable { awayModeBlackScreen = true }
                            .padding(8.dp)
                    )
                }
            }

            // Full Screen Black Overlay (Away Mode)
            if (awayModeBlackScreen) {
                Box(
                    contentAlignment = Alignment.Center,
                    modifier = Modifier
                        .fillMaxSize()
                        .background(Color.Black)
                        .pointerInput(Unit) { }
                        .focusAlignedEnd(),
                    onClick = { awayModeBlackScreen = false }
                ) {
                    Text(
                        text = "AWAY MODE ACTIVE • PRESS BACK TO WAKE",
                        color = Color.White.copy(alpha = 0.25f),
                        fontFamily = FontFamily.Monospace,
                        fontSize = 11.sp
                    )
                }
            }
        }
    }

    // Update Available Dialog (TV adapted)
    if (showUpdateDialog && availableUpdate != null) {
        val upd = availableUpdate!!
        AlertDialog(
            onDismissRequest = { showUpdateDialog = false },
            containerColor = palette.card,
            titleContentColor = palette.textPrimary,
            textContentColor = palette.textPrimary,
            title = {
                Text("DroidLink Update (${upd.tagName})", fontFamily = FontFamily.Monospace, fontSize = if (isTvDevice) 18.sp else 16.sp, fontWeight = FontWeight.Bold)
            },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    Text(
                        "A new release (${upd.title}) is available on GitHub.\n\nInstalled: v$installedVersion\nLatest: ${upd.tagName}\n\nTap Download to get the latest Android APK.",
                        fontSize = if (isTvDevice) 14.sp else 13.sp,
                        color = palette.textMuted
                    )
                }
            },
            confirmButton = {
                TextButton(onClick = {
                    showUpdateDialog = false
                    try {
                        context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(upd.downloadUrl)))
                    } catch (_: Exception) {}
                }) {
                    Text("DOWNLOAD APK", color = palette.primaryAccent, fontWeight = FontWeight.Bold)
                }
            },
            dismissButton = {
                TextButton(onClick = { showUpdateDialog = false }) {
                    Text("LATER", color = palette.textMuted)
                }
            }
        )
    }

    // Cloud Sign-In Dialog
    if (showLoginDialog) {
        var emailInput by remember { mutableStateOf(if (isSignedInWithEmail) cloudEmail else "nihalhrishikesh@gmail.com") }
        var passInput by remember { mutableStateOf("") }
        var authStatus by remember { mutableStateOf("") }

        AlertDialog(
            onDismissRequest = { showLoginDialog = false },
            containerColor = palette.card,
            titleContentColor = palette.textPrimary,
            textContentColor = palette.textPrimary,
            title = { Text("Cloud Remote Sign-In", fontFamily = FontFamily.Monospace, fontSize = if (isTvDevice) 18.sp else 16.sp) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    Text(
                        "Sign in with the same account used on your PC Web Dashboard for 5G cross-network sync.",
                        fontSize = if (isTvDevice) 13.sp else 12.sp,
                        color = palette.textMuted
                    )
                    OutlinedTextField(
                        value = emailInput,
                        onValueChange = { emailInput = it },
                        label = { Text("Email") },
                        singleLine = true,
                        colors = OutlinedTextFieldDefaults.colors(
                            focusedTextColor = palette.textPrimary,
                            unfocusedTextColor = palette.textPrimary,
                            focusedBorderColor = palette.primaryAccent
                        )
                    )
                    OutlinedTextField(
                        value = passInput,
                        onValueChange = { passInput = it },
                        label = { Text("Password") },
                        singleLine = true,
                        visualTransformation = PasswordVisualTransformation(),
                        colors = OutlinedTextFieldDefaults.colors(
                            focusedTextColor = palette.textPrimary,
                            unfocusedTextColor = palette.textPrimary,
                            focusedBorderColor = palette.primaryAccent
                        )
                    )
                    if (authStatus.isNotEmpty()) {
                        Text(authStatus, color = palette.danger, fontSize = if (isTvDevice) 12.sp else 11.sp)
                    }
                }
            },
            confirmButton = {
                TextButton(onClick = {
                    val em = emailInput.trim()
                    val pw = passInput
                    if (em.isEmpty() || pw.isEmpty()) {
                        authStatus = "Enter email and password."
                        return@TextButton
                    }
                    FirebaseAuth.getInstance().signInWithEmailAndPassword(em, pw)
                        .addOnSuccessListener {
                            context.startForegroundService(Intent(context, CloudService::class.java))
                            Toast.makeText(context, "Signed in as $em", Toast.LENGTH_SHORT).show()
                            showLoginDialog = false
                        }
                        .addOnFailureListener { err ->
                            authStatus = err.message ?: "Sign in failed."
                        }
                }) {
                    Text("SIGN IN", color = palette.success, fontWeight = FontWeight.Bold)
                }
            },
            dismissButton = {
                TextButton(onClick = { showLoginDialog = false }) {
                    Text("CANCEL", color = palette.textMuted)
                }
            }
        )
    }

    // Pattern Editor Dialog
    if (showPatternDialog) {
        var patInput by remember { mutableStateOf(savedPattern) }
        AlertDialog(
            onDismissRequest = { showPatternDialog = false },
            containerColor = palette.card,
            titleContentColor = palette.textPrimary,
            textContentColor = palette.textPrimary,
            title = { Text("Set Auto-Unlock Pattern", fontFamily = FontFamily.Monospace, fontSize = if (isTvDevice) 18.sp else 16.sp) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Text(
                        "Enter 3x3 grid digits (1-9):\n1 2 3\n4 5 6\n7 8 9",
                        fontSize = if (isTvDevice) 14.sp else 12.sp,
                        fontFamily = FontFamily.Monospace,
                        color = palette.textMuted
                    )
                    OutlinedTextField(
                        value = patInput,
                        onValueChange = { patInput = it.filter { c -> c in '1'..'9' } },
                        label = { Text("Pattern Sequence") },
                        singleLine = true,
                        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number),
                        colors = OutlinedTextFieldDefaults.colors(
                            focusedTextColor = palette.textPrimary,
                            unfocusedTextColor = palette.textPrimary,
                            focusedBorderColor = palette.primaryAccent
                        )
                    )
                }
            },
            confirmButton = {
                TextButton(onClick = {
                    NothingAccessibilityService.savePattern(context, patInput)
                    savedPattern = NothingAccessibilityService.getSavedPattern(context)
                    Toast.makeText(context, "Pattern updated: $savedPattern", Toast.LENGTH_SHORT).show()
                    showPatternDialog = false
                }) {
                    Text("SAVE", color = palette.success, fontWeight = FontWeight.Bold)
                }
            },
            dismissButton = {
                TextButton(onClick = { showPatternDialog = false }) {
                    Text("CLOSE", color = palette.textMuted)
                }
            }
        )
    }
}