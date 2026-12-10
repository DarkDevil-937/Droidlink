<p align="center">
  <img src="assets/banner.png" alt="DroidLink — Universal 120 FPS Android Screen-Off Mirroring &amp; Remote Hub" width="100%" />
</p>

<p align="center">
  <a href="https://github.com/Hrishikeshnihal/DroidLink/releases/latest/download/DroidLink-Setup.exe"><img src="https://img.shields.io/badge/Download-Windows%20Setup%20(.exe)-0284C7?style=for-the-badge" alt="Download Windows Setup" /></a>
  <a href="https://github.com/Hrishikeshnihal/DroidLink/releases/latest/download/droidlink-companion.apk"><img src="https://img.shields.io/badge/Download-Companion%20APK-10B981?style=for-the-badge" alt="Download Companion APK" /></a>
  <img src="https://img.shields.io/badge/Android-12%E2%80%9316-0F172A?style=for-the-badge" alt="Android 12-16" />
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011-1E293B?style=for-the-badge" alt="Windows 10/11" />
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-14B8A6?style=for-the-badge" alt="MIT License" /></a>
</p>

<p align="center">
  <strong>Zero-bloat, ultra-low latency 120 FPS screen-off mirroring, resolution-scaled auto-unlock, adaptive Light/Dark UI, and Shizuku wireless control — built for every Android 12–16 device + Windows PC.</strong><br/>
  <em>No Tailscale VPN. No paid subscriptions. Native Windows <code>.exe</code> hub + open-source Android companion with built-in GitHub Release update alerts.</em>
</p>

---

## ✨ Why DroidLink?

Built for daily Android-to-PC workflow across Pixel, Samsung, Nothing, OnePlus, Motorola, Xiaomi, and any Android 12–16 phone — DroidLink replaces manual ADB commands, batch files, and paid mirroring tools:

- **⚡ 120 FPS Screen-Off Mirroring**: Hardware H.265 / H.264 streaming via Scrcpy v3.3.4 while keeping your phone's display physically powered off (`--turn-screen-off --stay-awake --power-off-on-close`) so your phone stays cool and saves battery.
- **🔓 Universal Auto-Unlock**: Queries your exact display size (`wm size`) and unlocks via **Pattern** (proportionally scaled to any phone resolution), **PIN**, **Password**, or **Swipe/None** before launching the stream.
- **📡 Smart 4-Route Discovery**: Connects automatically over **USB**, **Dynamic Mobile Hotspot Gateways** (auto-detects changing Android hotspot IPs like `10.x.x.x` / `192.168.43.1`), **Android 11+ Wireless Debugging (`mDNS`)**, or **5G Cloud WebRTC P2P**.
- **🎨 Adaptive Light & Dark Slate UI**: Automatically matches Windows & Android Light/Dark system themes (with an instant manual toggle in both apps) in crisp steel & cyan-teal.
- **🔔 GitHub Update Notifications**: Both **DroidLink Desktop (`DroidLink.exe`)** and the **Android Companion** automatically check `releases/latest` on GitHub and pop native OS update notifications + in-app upgrade prompts whenever a new release ships.
- **🛠️ Shizuku Wireless Control (No Root Required)**: Toggle Wi-Fi Hotspot or Android Wireless Debugging from the Android companion app using Shizuku (`UID 2000`) shell permissions.
- **🖱️ PC-Friendly Navigation Handoff**: Temporarily switches on 3-button navigation while mirroring for fast mouse clicks, then restores gesture navigation and sleeps the display when you close the mirror window.

---

## 📥 Downloads & Quick Start

Everything is distributed cleanly via **[GitHub Releases](https://github.com/Hrishikeshnihal/DroidLink/releases/latest)** with just two downloads — **one Windows Setup Wizard** and **one Android Companion APK**:

### 1. Windows PC — Single Setup Wizard ([`DroidLink-Setup.exe`](https://github.com/Hrishikeshnihal/DroidLink/releases/latest/download/DroidLink-Setup.exe))

Download and run **`DroidLink-Setup.exe`** (no cloning, ZIP files, or separate PC `.exe` downloads required):

1. **Choose Install Folder**: Pick your preferred path (defaults to `%LocalAppData%\Programs\DroidLink`).
2. **Automatic Web Download**: The wizard downloads `DroidLink.exe`, web dashboard & helper scripts, portable **Scrcpy v3.3.4 + ADB**, and optionally the **Companion APK** with live download progress.
3. **Desktop Shortcut & Config**: Saves your Auto-Unlock method (`Pattern` / `PIN` / `Password` / `None`) and creates **Desktop & Start Menu shortcuts (`DroidLink`)** automatically.
4. **Launch**: Open **DroidLink** from your Desktop shortcut and click **`MIRROR (SCREEN OFF)`**.

### 2. Android Phone — Companion App ([`droidlink-companion.apk`](https://github.com/Hrishikeshnihal/DroidLink/releases/latest/download/droidlink-companion.apk))

- **Option A (Automatic via USB)**: Plug any Android phone in via USB with *USB Debugging* enabled (*Settings → System → Developer options*) during setup (or click **`1-Click Phone Setup`** inside DroidLink) to install the APK, start **Shizuku**, and open Wireless ADB Port `5555`.
- **Option B (Direct Phone Install / Wireless Pair)**: Download **`droidlink-companion.apk`** directly on your phone from **[GitHub Releases](https://github.com/Hrishikeshnihal/DroidLink/releases/latest)**, enable **Wireless debugging** in *Developer options* (or tap **Wireless Debugging / ADB** inside the app via Shizuku), tap **Pair device with pairing code**, and enter the `IP:Port` + 6-digit code inside DroidLink (`Pair`).

---

## ⚙️ Configuration (`settings.ini`)

You can configure everything visually inside `DroidLink.exe` / `DroidLink-Setup.exe`, or edit `settings.ini` directly:

```ini
[Network]
; Auto-updated whenever a working Hotspot gateway is detected
WirelessIp=10.38.115.80
HotspotSsid=Android Phone Hotspot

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
2. Click **`Open Cloud Web Dashboard (5G + Local)`** inside `DroidLink.exe` — it starts the local Node bridge (`http://localhost:3000`) and opens the web UI.
3. Sign in with the same Firebase account inside both the **Web Dashboard** and the **DroidLink Android App** (tap the top Cloud Link card) to establish a peer-to-peer WebRTC ADB data tunnel (`server.js` + `ScreenCaptureService.kt` + `AdbTunnelRelay.kt`).

---

## 🛠️ Build From Source

Prefer auditing and compiling everything yourself? Every component builds directly with standard tools:

- **Windows Apps (`DroidLink.exe` & `DroidLink-Setup.exe`)** — built with Windows' built-in .NET Framework 4.7.2 MSBuild (`0` external NuGet dependencies):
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

- **Open Source**: Full C# WPF desktop source (`windows-app/`, `windows-setup/`), Kotlin/Compose Android companion source (`android-companion/`), and Node.js WebRTC bridge (`server/`) are in this repository under the MIT License.
- **Play Protect & Windows SmartScreen**: Prebuilt release binaries are compiled from this repository's exact source. Because prebuilt `.exe` binaries are not signed with a paid CA Authenticode certificate and the Android APK is sideloaded outside the Google Play Store, Windows SmartScreen or Play Protect may show an unknown-publisher warning — tap **More details → Install anyway** (or build directly from source above).
- **Minimal Permissions**: Only networking, foreground data-sync & update notifications, Shizuku API access, and optional Accessibility hotspot/auto-unlock fallback are requested.

---

## 📁 Project Structure

```text
├── assets/                   # Universal DroidLink logos, icons & banner
├── dist/                     # Compiled DroidLink.exe fetched by the web setup wizard
├── windows-app/              # DroidLink.exe WPF Control Hub source (.NET 4.7.2)
├── windows-setup/            # DroidLink-Setup.exe Download & Install Wizard source (.NET 4.7.2)
├── android-companion/        # Universal Android Companion App (Kotlin + Jetpack Compose + Shizuku + Firebase)
├── server/                   # Node.js WebSocket & Firebase Cloud WebRTC ADB Dashboard
├── core/                     # Standalone PowerShell helpers
├── settings.ini              # Default runtime settings template (Network, Display, Security)
└── DroidLink-Setup.exe       # Single Windows Download & Install Wizard executable
```

---

## 🔧 Troubleshooting

| Issue | Fix |
|---|---|
| **Phone not detected over Hotspot** | Connect PC Wi-Fi to phone Hotspot first, then click **`Scan Now`** in `DroidLink.exe`. If port `5555` closed after a phone reboot, plug USB once and click **`1-Click Phone Setup`**, or use Wireless Debugging + **`Pair`**. |
| **Phone screen stays black after closing Scrcpy** | Expected in Screen-Off mode (`--power-off-on-close`). Double-tap the display or press the phone's power button once to wake it. |
| **Video stutter or black frames** | Switch `Codec` from `h265` to `h264` or lower `FPS` to `60` in `DroidLink.exe` → Click **`Save All`**. |
| **Shizuku stopped after phone reboot** | Plug USB (or connect Wireless ADB) and click **`Start Shizuku`** inside `DroidLink.exe`. |

---

## 👤 Author

**Hrishikesh Nihal** — GitHub: [@Hrishikeshnihal](https://github.com/Hrishikeshnihal)  
Found an issue or have a feature request? Open an issue at **[github.com/Hrishikeshnihal/DroidLink/issues](https://github.com/Hrishikeshnihal/DroidLink/issues)**!
