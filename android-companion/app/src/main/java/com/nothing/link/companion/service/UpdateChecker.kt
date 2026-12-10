package com.nothing.link.companion.service

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.net.Uri
import android.util.Log
import org.json.JSONObject
import java.io.BufferedReader
import java.io.InputStreamReader
import java.net.HttpURLConnection
import java.net.URL

data class ReleaseUpdateInfo(
    val tagName: String,
    val title: String,
    val downloadUrl: String,
    val releasePageUrl: String
)

object UpdateChecker {
    private const val TAG = "DroidLink:Update"
    private const val LATEST_RELEASE_API = "https://api.github.com/repos/Hrishikeshnihal/DroidLink/releases/latest"
    private const val CHANNEL_ID = "droidlink_updates"
    private const val NOTIF_ID = 3001
    private const val PREFS_NAME = "droidlink_update_prefs"
    private const val KEY_NOTIFIED_TAG = "last_notified_tag"

    fun getCurrentVersionName(context: Context): String {
        return try {
            @Suppress("DEPRECATION")
            context.packageManager.getPackageInfo(context.packageName, 0).versionName ?: "4.0.0"
        } catch (_: Exception) {
            "4.0.0"
        }
    }

    private fun parseVersionParts(rawTag: String): List<Int> {
        val cleaned = rawTag.trim().removePrefix("v").removePrefix("V")
        val nums = Regex("\\d+").findAll(cleaned).mapNotNull { it.value.toIntOrNull() }.take(3).toList()
        return listOf(
            nums.getOrElse(0) { 0 },
            nums.getOrElse(1) { 0 },
            nums.getOrElse(2) { 0 }
        )
    }

    fun isRemoteNewer(remoteTag: String, currentVersion: String): Boolean {
        val r = parseVersionParts(remoteTag)
        val c = parseVersionParts(currentVersion)
        for (i in 0..2) {
            if (r[i] > c[i]) return true
            if (r[i] < c[i]) return false
        }
        return false
    }

    fun checkLatestRelease(context: Context, notifyOs: Boolean): ReleaseUpdateInfo? {
        var conn: HttpURLConnection? = null
        return try {
            val url = URL(LATEST_RELEASE_API)
            conn = (url.openConnection() as HttpURLConnection).apply {
                requestMethod = "GET"
                connectTimeout = 8000
                readTimeout = 8000
                setRequestProperty("Accept", "application/vnd.github+json")
                setRequestProperty("User-Agent", "DroidLink-Android/${getCurrentVersionName(context)}")
            }
            if (conn.responseCode !in 200..299) {
                return null
            }
            val body = BufferedReader(InputStreamReader(conn.inputStream)).use { it.readText() }
            val json = JSONObject(body)
            val tag = json.optString("tag_name", "").trim()
            if (tag.isEmpty()) return null

            val currentVer = getCurrentVersionName(context)
            if (!isRemoteNewer(tag, currentVer)) {
                return null
            }

            val htmlUrl = json.optString("html_url", "https://github.com/Hrishikeshnihal/DroidLink/releases/latest")
            val releaseTitle = json.optString("name", tag).ifBlank { tag }
            var apkDownloadUrl = htmlUrl

            val assets = json.optJSONArray("assets")
            if (assets != null) {
                for (i in 0 until assets.length()) {
                    val asset = assets.optJSONObject(i) ?: continue
                    val name = asset.optString("name", "")
                    if (name.endsWith(".apk", ignoreCase = true)) {
                        apkDownloadUrl = asset.optString("browser_download_url", htmlUrl)
                        break
                    }
                }
            }

            val info = ReleaseUpdateInfo(tag, releaseTitle, apkDownloadUrl, htmlUrl)
            if (notifyOs) {
                showUpdateNotificationIfNeeded(context, info)
            }
            info
        } catch (e: Exception) {
            Log.w(TAG, "GitHub update check skipped: ${e.message}")
            null
        } finally {
            conn?.disconnect()
        }
    }

    fun showUpdateNotificationIfNeeded(context: Context, info: ReleaseUpdateInfo, force: Boolean = false) {
        try {
            val prefs = context.getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE)
            if (!force && prefs.getString(KEY_NOTIFIED_TAG, "") == info.tagName) {
                return
            }

            val nm = context.getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
            val channel = NotificationChannel(
                CHANNEL_ID,
                "DroidLink App Updates",
                NotificationManager.IMPORTANCE_HIGH
            ).apply {
                description = "Alerts when a new DroidLink release is published on GitHub"
            }
            nm.createNotificationChannel(channel)

            val viewIntent = Intent(Intent.ACTION_VIEW, Uri.parse(info.downloadUrl)).apply {
                addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            }
            val pi = PendingIntent.getActivity(
                context,
                0,
                viewIntent,
                PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE
            )

            val notif = Notification.Builder(context, CHANNEL_ID)
                .setContentTitle("DroidLink Update Available (${info.tagName})")
                .setContentText("Tap to download the latest Companion APK from GitHub.")
                .setSmallIcon(android.R.drawable.stat_sys_download_done)
                .setContentIntent(pi)
                .setAutoCancel(true)
                .build()

            nm.notify(NOTIF_ID, notif)
            prefs.edit().putString(KEY_NOTIFIED_TAG, info.tagName).apply()
        } catch (e: Exception) {
            Log.w(TAG, "Could not show update notification: ${e.message}")
        }
    }
}
