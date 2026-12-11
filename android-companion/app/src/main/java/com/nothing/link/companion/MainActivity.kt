package com.nothing.link.companion

import android.Manifest
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import android.widget.Toast
import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.isSystemInDarkTheme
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
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.google.firebase.auth.FirebaseAuth
import com.nothing.link.companion.service.CloudService
import com.nothing.link.companion.service.NothingAccessibilityService
import com.nothing.link.companion.service.ReleaseUpdateInfo
import com.nothing.link.companion.service.ShizukuManager
import com.nothing.link.companion.service.UpdateChecker
import kotlinx.coroutines.*

data class DroidLinkPalette(
    val isDark: Boolean,
    val background: Color,
    val card: Color,
    val subCard: Color,
    val border: Color,
    val textPrimary: Color,
    val textMuted: Color,
    val primaryAccent: Color,
    val secondaryTeal: Color,
    val success: Color,
    val warning: Color,
    val danger: Color
)

fun droidLinkPalette(dark: Boolean): DroidLinkPalette {
    return if (dark) {
        DroidLinkPalette(
            isDark = true,
            background = Color(0xFF0B1117),
            card = Color(0xFF131C26),
            subCard = Color(0xFF182330),
            border = Color(0xFF233242),
            textPrimary = Color(0xFFF1F5F9),
            textMuted = Color(0xFF94A3B8),
            primaryAccent = Color(0xFF0EA5E9),
            secondaryTeal = Color(0xFF14B8A6),
            success = Color(0xFF10B981),
            warning = Color(0xFFF59E0B),
            danger = Color(0xFFF43F5E)
        )
    } else {
        DroidLinkPalette(
            isDark = false,
            background = Color(0xFFF3F6FA),
            card = Color(0xFFFFFFFF),
            subCard = Color(0xFFEBF1F6),
            border = Color(0xFFCBD5E1),
            textPrimary = Color(0xFF0F172A),
            textMuted = Color(0xFF475569),
            primaryAccent = Color(0xFF0284C7),
            secondaryTeal = Color(0xFF0D9488),
            success = Color(0xFF059669),
            warning = Color(0xFFD97706),
            danger = Color(0xFFDC2626)
        )
    }
}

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
            DroidLinkApp(this)
        }
    }
}

@Composable
fun DroidLinkApp(context: Context) {
    val systemDark = isSystemInDarkTheme()
    // 0 = Auto (Follow System), 1 = Light Slate, 2 = Dark Slate
    var themeMode by remember { mutableStateOf(0) }
    val useDark = when (themeMode) {
        1 -> false
        2 -> true
        else -> systemDark
    }
    val palette = droidLinkPalette(useDark)

    // TV / Fire Stick detection: larger screen => use bigger spacing for D-pad viewing distance.
    val isTv = context.resources.configuration.smallestScreenWidthDp >= 720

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
    val view = LocalView.current

    DisposableEffect(useDark, awayModeBlackScreen) {
        val activity = view.context as? ComponentActivity
        val isLightAppearance = !useDark && !awayModeBlackScreen
        if (activity != null && !view.isInEditMode) {
            activity.enableEdgeToEdge(
                statusBarStyle = if (isLightAppearance) {
                    SystemBarStyle.light(
                        android.graphics.Color.TRANSPARENT,
                        android.graphics.Color.TRANSPARENT
                    )
                } else {
                    SystemBarStyle.dark(android.graphics.Color.TRANSPARENT)
                },
                navigationBarStyle = if (isLightAppearance) {
                    SystemBarStyle.light(
                        android.graphics.Color.TRANSPARENT,
                        android.graphics.Color.TRANSPARENT
                    )
                } else {
                    SystemBarStyle.dark(android.graphics.Color.TRANSPARENT)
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
            delay(1500)
        }
    }

    Box(
        modifier = Modifier
            .fillMaxSize()
            .background(palette.background)
    ) {
        Column(
            modifier = Modifier
                .fillMaxSize()
                .windowInsetsPadding(WindowInsets.systemBars.union(WindowInsets.displayCutout))
                .verticalScroll(rememberScrollState())
                .padding(
                    horizontal = if (isTv) 48.dp else 18.dp,
                    vertical = if (isTv) 24.dp else 14.dp
                ),
            verticalArrangement = Arrangement.spacedBy(if (isTv) 22.dp else 14.dp)
        ) {
            // Header Pill
            Row(
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.SpaceBetween,
                modifier = Modifier
                    .fillMaxWidth()
                    .clip(RoundedCornerShape(20.dp))
                    .background(palette.card)
                    .border(1.dp, palette.border, RoundedCornerShape(20.dp))
                    .padding(horizontal = 16.dp, vertical = 13.dp)
            ) {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Box(
                        modifier = Modifier
                            .size(10.dp)
                            .clip(CircleShape)
                            .background(palette.primaryAccent)
                    )
                    Spacer(modifier = Modifier.width(10.dp))
                    Column {
                        Text(
                            text = "DROIDLINK",
                            color = palette.textPrimary,
                            fontFamily = FontFamily.Monospace,
                            fontWeight = FontWeight.Bold,
                            fontSize = 14.sp
                        )
                        Text(
                            text = "Android Companion • v$installedVersion",
                            color = palette.textMuted,
                            fontSize = 11.sp
                        )
                    }
                }

                Box(
                    modifier = Modifier
                        .clip(CircleShape)
                        .background(palette.subCard)
                        .border(1.dp, palette.border, CircleShape)
                        .clickable { themeMode = (themeMode + 1) % 3 }
                        .padding(horizontal = 12.dp, vertical = 6.dp)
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
                        fontSize = 11.sp
                    )
                }
            }

            // Update Available Notification Banner (when newer GitHub Release exists)
            availableUpdate?.let { upd ->
                Box(
                    modifier = Modifier
                        .fillMaxWidth()
                        .clip(RoundedCornerShape(20.dp))
                        .background(
                            Brush.linearGradient(
                                listOf(palette.primaryAccent, palette.secondaryTeal)
                            )
                        )
                        .clickable { showUpdateDialog = true }
                        .padding(16.dp)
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
                                fontSize = 11.sp
                            )
                            Text(
                                text = "Tap to download the latest DroidLink release.",
                                color = Color.White.copy(alpha = 0.92f),
                                fontSize = 13.sp,
                                fontWeight = FontWeight.Medium
                            )
                        }
                        Text(
                            text = "UPDATE",
                            color = Color.White,
                            fontFamily = FontFamily.Monospace,
                            fontWeight = FontWeight.Bold,
                            fontSize = 12.sp
                        )
                    }
                }
            }

            // Cloud Presence Card (Tap to Sign In / Switch Account)
            Box(
                modifier = Modifier
                    .fillMaxWidth()
                    .clip(RoundedCornerShape(22.dp))
                    .background(palette.card)
                    .border(1.dp, palette.border, RoundedCornerShape(22.dp))
                    .clickable { showLoginDialog = true }
                    .padding(18.dp)
            ) {
                Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Text(
                            text = if (isSignedInWithEmail) "CLOUD LINK • $cloudEmail" else "CLOUD LINK • TAP TO SIGN IN",
                            color = if (isSignedInWithEmail) palette.success else palette.warning,
                            fontFamily = FontFamily.Monospace,
                            fontSize = 11.sp,
                            fontWeight = FontWeight.Bold
                        )
                    }
                    Text(
                        text = "Device: ${CloudService.currentDeviceId}",
                        color = palette.textPrimary,
                        fontSize = 16.sp,
                        fontWeight = FontWeight.SemiBold
                    )
                    Text(
                        text = "Transport: ${CloudService.currentTransport} • IP: ${CloudService.currentLocalIp}",
                        color = palette.textMuted,
                        fontFamily = FontFamily.Monospace,
                        fontSize = 12.sp
                    )
                }
            }

            // ONE-TAP HOTSPOT CARD
            Box(
                modifier = Modifier
                    .fillMaxWidth()
                    .clip(RoundedCornerShape(22.dp))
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
                    .padding(20.dp)
            ) {
                Column(verticalArrangement = Arrangement.spacedBy(5.dp)) {
                    Text(
                        text = "1-TAP HOTSPOT CONTROL",
                        color = Color.White.copy(alpha = 0.85f),
                        fontFamily = FontFamily.Monospace,
                        fontSize = 11.sp,
                        fontWeight = FontWeight.Bold
                    )
                    Text(
                        text = if (isHotspotOn) "HOTSPOT ACTIVE • 2ms LATENCY" else "TURN ON WI-FI HOTSPOT",
                        color = Color.White,
                        fontSize = 18.sp,
                        fontWeight = FontWeight.Bold
                    )
                    Text(
                        text = if (isHotspotOn) "Tap to turn off. PC can connect directly to hotspot." else "Enables mobile hotspot remotely with zero root.",
                        color = Color.White.copy(alpha = 0.9f),
                        fontSize = 12.sp
                    )
                }
            }

            // Permissions, Wireless ADB & Updates Card
            Box(
                modifier = Modifier
                    .fillMaxWidth()
                    .clip(RoundedCornerShape(22.dp))
                    .background(palette.card)
                    .border(1.dp, palette.border, RoundedCornerShape(22.dp))
                    .padding(18.dp)
            ) {
                Column(verticalArrangement = Arrangement.spacedBy(14.dp)) {
                    // Shizuku / Standalone System Control Row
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
                                fontSize = 15.sp,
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
                                fontSize = 12.sp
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
                            fontSize = 12.sp
                        )
                    }

                    HorizontalDivider(color = palette.border)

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
                                                context.startActivity(Intent(Settings.ACTION_APPLICATION_DEVELOPMENT_SETTINGS))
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
                                fontSize = 15.sp,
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
                                fontSize = 12.sp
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
                            fontSize = 12.sp
                        )
                    }

                    HorizontalDivider(color = palette.border)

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
                                fontSize = 15.sp,
                                fontWeight = FontWeight.Medium
                            )
                            Text(
                                text = if (hasA11y) "Active • Tap to change pattern" else "Tap to enable in Accessibility Settings",
                                color = palette.textMuted,
                                fontSize = 12.sp
                            )
                        }
                        Text(
                            text = if (hasA11y) "ACTIVE" else "ENABLE",
                            color = if (hasA11y) palette.success else palette.primaryAccent,
                            fontFamily = FontFamily.Monospace,
                            fontWeight = FontWeight.Bold,
                            fontSize = 12.sp
                        )
                    }

                    HorizontalDivider(color = palette.border)

                    // Manual / Live GitHub Update Check Row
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
                                fontSize = 15.sp,
                                fontWeight = FontWeight.Medium
                            )
                            Text(
                                text = if (availableUpdate != null) "New version ${availableUpdate!!.tagName} ready" else "Installed: v$installedVersion • Tap to check GitHub",
                                color = palette.textMuted,
                                fontSize = 12.sp
                            )
                        }
                        Text(
                            text = if (isCheckingUpdates) "..." else if (availableUpdate != null) "UPDATE" else "CHECK",
                            color = if (availableUpdate != null) palette.secondaryTeal else palette.primaryAccent,
                            fontFamily = FontFamily.Monospace,
                            fontWeight = FontWeight.Bold,
                            fontSize = 12.sp
                        )
                    }
                }
            }

            // OLED Away Mode (Screen Off Display)
            Box(
                modifier = Modifier
                    .fillMaxWidth()
                    .clip(RoundedCornerShape(22.dp))
                    .background(palette.card)
                    .border(1.dp, palette.border, RoundedCornerShape(22.dp))
                    .clickable { awayModeBlackScreen = true }
                    .padding(18.dp)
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
                            fontSize = 15.sp,
                            fontWeight = FontWeight.Medium
                        )
                        Text(
                            text = "Turns display pure black while mirroring to PC",
                            color = palette.textMuted,
                            fontSize = 12.sp
                        )
                    }
                    Text(
                        text = "BLACKOUT",
                        color = palette.textMuted,
                        fontFamily = FontFamily.Monospace,
                        fontWeight = FontWeight.Bold,
                        fontSize = 11.sp
                    )
                }
            }
        }

        // Full Screen Black Overlay (Away Mode)
        if (awayModeBlackScreen) {
            Box(
                contentAlignment = Alignment.Center,
                modifier = Modifier
                    .fillMaxSize()
                    .background(Color.Black)
                    .clickable { awayModeBlackScreen = false }
            ) {
                Text(
                    text = "AWAY MODE ACTIVE • TAP ANYWHERE TO WAKE",
                    color = Color.White.copy(alpha = 0.25f),
                    fontFamily = FontFamily.Monospace,
                    fontSize = 11.sp
                )
            }
        }
    }

    // Update Available Dialog
    if (showUpdateDialog && availableUpdate != null) {
        val upd = availableUpdate!!
        AlertDialog(
            onDismissRequest = { showUpdateDialog = false },
            containerColor = palette.card,
            titleContentColor = palette.textPrimary,
            textContentColor = palette.textPrimary,
            title = {
                Text("DroidLink Update (${upd.tagName})", fontFamily = FontFamily.Monospace, fontSize = 16.sp, fontWeight = FontWeight.Bold)
            },
            text = {
                Text(
                    "A new release (${upd.title}) is available on GitHub.\n\nInstalled: v$installedVersion\nLatest: ${upd.tagName}\n\nTap Download to get the latest Android APK.",
                    fontSize = 13.sp,
                    color = palette.textMuted
                )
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

    // Cloud Sign-In Dialog (Preserves exact FirebaseAuth behavior)
    if (showLoginDialog) {
        var emailInput by remember { mutableStateOf(if (isSignedInWithEmail) cloudEmail else "nihalhrishikesh@gmail.com") }
        var passInput by remember { mutableStateOf("") }
        var authStatus by remember { mutableStateOf("") }

        AlertDialog(
            onDismissRequest = { showLoginDialog = false },
            containerColor = palette.card,
            titleContentColor = palette.textPrimary,
            textContentColor = palette.textPrimary,
            title = { Text("Cloud Remote Sign-In", fontFamily = FontFamily.Monospace, fontSize = 16.sp) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    Text(
                        "Sign in with the same account used on your PC Web Dashboard for 5G cross-network sync.",
                        fontSize = 12.sp,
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
                        Text(authStatus, color = palette.danger, fontSize = 12.sp)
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
            title = { Text("Set Auto-Unlock Pattern", fontFamily = FontFamily.Monospace, fontSize = 16.sp) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Text(
                        "Enter 3x3 grid digits (1-9):\n1 2 3\n4 5 6\n7 8 9",
                        fontSize = 12.sp,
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