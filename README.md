<p align="center">
  <img src="assets/banner.png" alt="Nothing Link — 120 FPS Wireless Screen Mirroring &amp; Remote Hub" width="100%" />
</p>

<p align="center">
  <a href="https://github.com/Hrishikeshnihal/Nothing-Link/releases/download/v3.0.0-PRO/NothingLink-Setup.exe"><img src="https://img.shields.io/badge/Download-Windows%20Setup%20(.exe)-D71921?style=for-the-badge" alt="Download Windows Setup" /></a>
  <a href="https://github.com/Hrishikeshnihal/Nothing-Link/releases/download/v3.0.0-PRO/nothing-connect-companion.apk"><img src="https://img.shields.io/badge/Download-Companion%20APK-10B981?style=for-the-badge" alt="Download Companion APK" /></a>
  <img src="https://img.shields.io/badge/Android-12%E2%80%9316%20%7C%20Nothing%20OS-111116?style=for-the-badge" alt="Android 12-16" />
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011-181820?style=for-the-badge" alt="Windows 10/11" />
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-38BDF8?style=for-the-badge" alt="MIT License" /></a>
</p>

<p align="center">
  <strong>Zero-bloat, ultra-low latency 120 FPS screen-off mirroring, hands-free lockscreen auto-unlock, and Shizuku hotspot/ADB control built for Nothing OS &amp; Android + Windows.</strong><br/>
  <em>No Tailscale VPN. No paid subscriptions. Native Windows <code>.exe</code> UI + open-source Android companion.</em>
</p>

---

## ✨ Why Nothing Link?

Built for daily phone-to-laptop workflow (especially over direct mobile Wi-Fi Hotspot or USB), Nothing Link removes manual ADB commands, batch scripts, and heavy VPN overlays:

- **⚡ 120 FPS Screen-Off Mirroring**: Hardware H.265 / H.264 streaming via Scrcpy v3.3.4 while keeping your phone's OLED physically powered off (`--turn-screen-off --stay-awake --power-off-on-close`) so it stays cool and saves battery.
- **🔓 Universal Auto-Unlock**: Automatically wakes your phone, brings up the bouncer, and unlocks via **Pattern** (proportionally scaled to any phone screen size), **PIN**, **Password**, or **Swipe/None** before launching the stream.
- **📡 Smart Multi-Route Detection**: Connects automatically over **USB**, **Dynamic Mobile Hotspot Gateways** (auto-detects changing Android hotspot IPs like `10.x.x.x` / `192.168.43.1`), **Android 11+ Wireless Debugging (`mDNS`)**, or **5G Cloud WebRTC P2P**.
- **🛠️ Shizuku Wireless Control (No Root Required)**: Toggle Wi-Fi Hotspot or Android Wireless Debugging from the Nothing OS 5.0 companion app using Shizuku (`UID 2000`) shell permissions.
- **🖱️ PC-Friendly Navigation Handoff**: Temporarily switches on 3-button navigation while mirroring for fast mouse clicks, then restores full gesture navigation and locks/sleeps the display when you close the mirror window.
- **🖥️ Clean Native Windows `.exe` Apps**: Zero `.bat` files and zero extra `.NET` runtime installs required — runs natively on Windows 10 & 11 via built-in `.NET Framework 4.7.2`.

---

## 📥 Downloads & Quick Start

Everything is distributed cleanly via **[GitHub Releases (`v3.0.0-PRO`)](https://github.com/Hrishikeshnihal/Nothing-Link/releases/tag/v3.0.0-PRO)** with just two downloads — **one Windows Setup Wizard** and **one Android Companion APK**:

### 1. Windows PC — Single Setup Wizard ([`NothingLink-Setup.exe`](https://github.com/Hrishikeshnihal/Nothing-Link/releases/download/v3.0.0-PRO/NothingLink-Setup.exe))

Download and run **`NothingLink-Setup.exe`** (no cloning, ZIP files, or separate PC `.exe` downloads required):

1. **Choose Install Folder**: Pick your preferred path (defaults to `%LocalAppData%\Programs\Nothing Link`).
2. **Automatic Web Download**: The wizard automatically downloads `NothingLink.exe`, web dashboard & helper scripts, portable **Scrcpy v3.3.4 + ADB**, and optionally the **Companion APK** with live download progress.
3. **Desktop Shortcut & Config**: Saves your Auto-Unlock method (`Pattern` / `PIN` / `Password` / `None`) and creates a **Desktop shortcut (`Nothing Link`)** automatically.
4. **Launch**: Open **Nothing Link** from your Desktop shortcut and click **`MIRROR (SCREEN OFF)`**.

### 2. Android Phone — Companion App ([`nothing-connect-companion.apk`](https://github.com/Hrishikeshnihal/Nothing-Link/releases/download/v3.0.0-PRO/nothing-connect-companion.apk))

- **Option A (Automatic via USB)**: Plug your phone in via USB with *USB Debugging* enabled (*Settings → System → Developer options*) during setup (or click **`1-Click Phone Setup`** inside Nothing Link) to install the APK, start **Shizuku**, and open Wireless ADB Port `5555`.
- **Option B (Direct Phone Install / Wireless Pair)**: Download **`nothing-connect-companion.apk`** directly on your phone from **[GitHub Releases](https://github.com/Hrishikeshnihal/Nothing-Link/releases/tag/v3.0.0-PRO)**, enable **Wireless debugging** in *Developer options* (or tap **Wireless Debugging / ADB** inside the app via Shizuku), tap **Pair device with pairing code**, and enter the `IP:Port` + 6-digit code inside Nothing Link (`Pair`).

---

## ⚙️ Configuration (`settings.ini`)

You can configure everything visually inside `NothingLink.exe` / `NothingLink-Setup.exe`, or edit `settings.ini` directly:

```ini
[Network]
; Auto-updated whenever a working Hotspot gateway is detected
WirelessIp=10.38.115.80
HotspotSsid=Your Phone Hotspot Name

[Display]
MaxFps=120
VideoCodec=h265

[Security]
; Options: pattern, pin, password, or none
LockType=pattern

; Used when LockType=pin or LockType=password
LockCode=

; 3x3 Pattern Grid Sequence (digits 1 to 9):
; 1  2  3
; 4  5  6
; 7  8  9
Pattern=159873
```

---

## 🕹️ Mirroring Shortcuts & Controls

`MOD` defaults to `Left Alt` or `Right Alt`:

| Shortcut | Action |
|---|---|
| `MOD + f` | Toggle Fullscreen |
| `MOD + h` / Middle-Click | Home Screen |
| `MOD + b` / Right-Click | Back |
| `MOD + s` | Recent Apps Switcher |
| `MOD + p` | Toggle Phone Screen Power |
| `MOD + n` | Expand Notification Shade |
| `MOD + Shift + v` | Paste PC Clipboard to Phone |

---

## 🌐 Optional 5G / Different-Network Cloud Mode

Want to control hotspot activation or mirror when your PC and phone are on completely separate networks (e.g., home Wi-Fi + 5G cellular)?

1. Install [Node.js](https://nodejs.org/) on your PC (the setup wizard runs `npm install` in `server/` automatically).
2. Click **`Open Cloud Web Dashboard (5G + Local)`** inside `NothingLink.exe` — it starts the local Node bridge (`http://localhost:3000`) and opens the web UI.
3. Sign in with the same Firebase email/password inside both the **Web Dashboard** and the **Nothing Link Android App** (tap the top Cloud Link card) to establish a peer-to-peer WebRTC ADB data tunnel (`server.js` + `ScreenCaptureService.kt` + `AdbTunnelRelay.kt`).

---

## 🛠️ Build From Source

Prefer auditing and compiling everything yourself? Every component builds directly with standard tools:

- **Windows Apps (`NothingLink.exe` & `NothingLink-Setup.exe`)** — built with Windows' built-in .NET Framework 4.7.2 MSBuild (`0` external NuGet dependencies):
  ```powershell
  C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe windows-app\NothingLink.csproj /p:Configuration=Release
  C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe windows-setup\NothingLinkSetup.csproj /p:Configuration=Release
  ```
- **Android Companion App (`app-release.apk`)**:
  ```powershell
  cd android-companion
  copy keystore.properties.example keystore.properties   # add your own release keystore credentials
  .\gradlew assembleRelease
  ```

---

## 🔒 Security & Transparency Notes

- **Open Source**: Full C# WPF desktop source (`windows-app/`, `windows-setup/`), Kotlin/Compose Android companion source (`android-companion/`), and Node.js WebRTC bridge (`server/`) are in this repository.
- **Play Protect & Windows SmartScreen**: Prebuilt release binaries are compiled from this repository's exact source. Because prebuilt `.exe` binaries are not signed with a paid CA Authenticode certificate and the Android APK is sideloaded outside the Google Play Store, Windows SmartScreen or Play Protect may show an unknown-publisher warning — you can always verify and compile locally from source using the commands above.
- **Minimal Permissions**: Unused `FOREGROUND_SERVICE_MEDIA_PROJECTION`, `CHANGE_WIFI_STATE`, and `CHANGE_WIFI_MULTICAST_STATE` permissions were removed so the companion app only requests networking, foreground data-sync notifications, Shizuku API access, and optional Accessibility auto-unlock/hotspot fallback.

---

## 📁 Project Structure

```text
├── assets/                   # App logos, icons & README banner
├── dist/                     # Compiled NothingLink.exe fetched by the web setup wizard
├── windows-app/              # NothingLink.exe WPF Control Hub source (.NET 4.7.2)
├── windows-setup/            # NothingLink-Setup.exe Download & Install Wizard source (.NET 4.7.2)
├── android-companion/        # Nothing OS 5.0 Companion App (Kotlin + Jetpack Compose + Shizuku + Firebase)
├── server/                   # Node.js WebSocket & Firebase Cloud WebRTC ADB Dashboard
├── core/                     # Standalone PowerShell helpers
├── settings.ini              # Default runtime settings template (Network, Display, Security)
└── NothingLink-Setup.exe     # Single Windows Download & Install Wizard executable
```

---

## 🔧 Troubleshooting

| Issue | Fix |
|---|---|
| **Phone not detected over Hotspot** | Connect PC Wi-Fi to phone Hotspot first, then click **`Scan Now`** in `NothingLink.exe`. If port `5555` closed after a phone reboot, plug USB once and click **`1-Click Phone Setup`**, or use Wireless Debugging + **`Pair`**. |
| **Phone screen stays black after closing Scrcpy** | Expected in Screen-Off mode (`--power-off-on-close`). Double-tap the display or press the phone's power button once to wake it. |
| **Video stutter or black frames** | Switch `Codec` from `h265` to `h264` or lower `FPS` to `60` in `NothingLink.exe` → Click **`Save All`**. |
| **Shizuku stopped after phone reboot** | Plug USB (or connect Wireless ADB) and click **`Start Shizuku`** inside `NothingLink.exe`. |

---

## 👤 Author

**Hrishikesh Nihal** — GitHub: [@Hrishikeshnihal](https://github.com/Hrishikeshnihal)
If you found Nothing Link useful, consider dropping a ⭐ on GitHub!
