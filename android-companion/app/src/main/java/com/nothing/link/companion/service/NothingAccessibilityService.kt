package com.nothing.link.companion.service

import android.accessibilityservice.AccessibilityService
import android.accessibilityservice.GestureDescription
import android.content.Context
import android.graphics.Path
import android.os.Handler
import android.os.Looper
import android.util.Log
import android.view.accessibility.AccessibilityEvent

class NothingAccessibilityService : AccessibilityService() {

    companion object {
        private const val TAG = "NothingLink:A11y"
        private const val PREFS_NAME = "nothing_link_prefs"
        private const val KEY_PATTERN = "unlock_pattern"

        var instance: NothingAccessibilityService? = null
            private set

        fun getSavedPattern(context: Context): String {
            return context.getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)
                .getString(KEY_PATTERN, "159873") ?: "159873"
        }

        fun savePattern(context: Context, pattern: String) {
            context.getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)
                .edit()
                .putString(KEY_PATTERN, pattern.filter { it in '1'..'9' }.ifEmpty { "159873" })
                .apply()
        }
    }

    private val handler = Handler(Looper.getMainLooper())

    override fun onServiceConnected() {
        super.onServiceConnected()
        instance = this
        Log.i(TAG, "Nothing Link Accessibility Service Connected.")
    }

    override fun onAccessibilityEvent(event: AccessibilityEvent?) {
        // Auto-detect keyguard / bouncer if needed
    }

    override fun onInterrupt() {
        Log.w(TAG, "Accessibility Service interrupted.")
    }

    /**
     * Finds and toggles the Wi-Fi Hotspot switch on screen automatically.
     */
    fun toggleHotspotSwitch(): Boolean {
        try {
            val root = rootInActiveWindow ?: return false
            val textQueries = listOf("Wi-Fi hotspot", "Portable hotspot", "Hotspot", "hotspot")
            for (query in textQueries) {
                val nodes = root.findAccessibilityNodeInfosByText(query)
                for (node in nodes) {
                    var targetNode: android.view.accessibility.AccessibilityNodeInfo? = node
                    while (targetNode != null && !targetNode.isClickable) {
                        targetNode = targetNode.parent
                    }
                    if (targetNode != null && targetNode.isClickable) {
                        Log.i(TAG, "Found clickable hotspot node: ${node.text}. Performing click...")
                        targetNode.performAction(android.view.accessibility.AccessibilityNodeInfo.ACTION_CLICK)
                        return true
                    }
                }
            }
        } catch (e: Exception) {
            Log.e(TAG, "Error in toggleHotspotSwitch: ${e.message}")
        }
        return false
    }

    override fun onDestroy() {
        super.onDestroy()
        if (instance == this) instance = null
        Log.i(TAG, "Accessibility Service destroyed.")
    }

    /**
     * Strokes configured 3x3 pattern (default 159873), proportionally scaled to screen resolution.
     */
    fun performAutoUnlock(onComplete: ((Boolean) -> Unit)? = null) {
        val pattern = getSavedPattern(this)
        Log.i(TAG, "Executing auto-unlock for pattern ($pattern)...")

        val metrics = resources.displayMetrics
        val scaleX = metrics.widthPixels / 1080f
        val scaleY = metrics.heightPixels / 2412f

        val dots = mapOf(
            '1' to Pair(247f * scaleX, 1163f * scaleY),
            '2' to Pair(540f * scaleX, 1163f * scaleY),
            '3' to Pair(833f * scaleX, 1163f * scaleY),
            '4' to Pair(247f * scaleX, 1456f * scaleY),
            '5' to Pair(540f * scaleX, 1456f * scaleY),
            '6' to Pair(833f * scaleX, 1456f * scaleY),
            '7' to Pair(247f * scaleX, 1750f * scaleY),
            '8' to Pair(540f * scaleX, 1750f * scaleY),
            '9' to Pair(833f * scaleX, 1750f * scaleY)
        )

        val validChars = pattern.filter { dots.containsKey(it) }
        if (validChars.length < 2) {
            onComplete?.invoke(false)
            return
        }

        val path = Path().apply {
            val start = dots[validChars[0]]!!
            moveTo(start.first, start.second)
            for (i in 1 until validChars.length) {
                val pt = dots[validChars[i]]!!
                lineTo(pt.first, pt.second)
            }
        }

        val stroke = GestureDescription.StrokeDescription(path, 0, 450)
        val gesture = GestureDescription.Builder().addStroke(stroke).build()

        dispatchGesture(gesture, object : GestureResultCallback() {
            override fun onCompleted(gestureDescription: GestureDescription?) {
                Log.i(TAG, "Pattern stroke successfully dispatched.")
                onComplete?.invoke(true)
            }

            override fun onCancelled(gestureDescription: GestureDescription?) {
                Log.w(TAG, "Pattern stroke was cancelled.")
                onComplete?.invoke(false)
            }
        }, handler)
    }
}
