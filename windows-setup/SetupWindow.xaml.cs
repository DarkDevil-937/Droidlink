using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace NothingLinkSetup
{
    public class CmdResult
    {
        public int ExitCode;
        public string Output;
        public string Error;
    }

    public partial class SetupWindow : Window
    {
        private string _rootDir = "";
        private string _adbPath = "";
        private string _scrcpyPath = "";
        private string _apkPath = "";
        private string _iniPath = "";
        private string _appExePath = "";
        private string _serverDir = "";

        private DispatcherTimer _pollTimer;
        private bool _isRunningSetup = false;

        private const string SCRCPY_ZIP_URL = "https://github.com/Genymobile/scrcpy/releases/download/v3.3.4/scrcpy-win64-v3.3.4.zip";
        private const string APK_RELEASE_URL = "https://github.com/Hrishikeshnihal/Nothing-Link/releases/download/v3.0.0-PRO/nothing-connect-companion.apk";

        public SetupWindow()
        {
            InitializeComponent();
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)3072;

            ResolvePaths();
            LoadExistingSettings();

            Log("Nothing Link Setup Wizard ready.");
            Log("Install directory: " + _rootDir);

            Loaded += SetupWindow_Loaded;
            _pollTimer = new DispatcherTimer();
            _pollTimer.Interval = TimeSpan.FromSeconds(2);
            _pollTimer.Tick += async delegate { if (!_isRunningSetup) await RefreshStatusAsync(); };
            _pollTimer.Start();
        }

        private async void SetupWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await RefreshStatusAsync();
        }

        private void ResolvePaths()
        {
            string current = AppDomain.CurrentDomain.BaseDirectory;
            DirectoryInfo dir = new DirectoryInfo(current);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "settings.ini")) ||
                    File.Exists(Path.Combine(dir.FullName, "NothingLink.exe")) ||
                    Directory.Exists(Path.Combine(dir.FullName, "core")))
                {
                    _rootDir = dir.FullName;
                    break;
                }
                dir = dir.Parent;
            }

            if (string.IsNullOrEmpty(_rootDir))
            {
                _rootDir = current.TrimEnd('\\');
            }

            _adbPath = Path.Combine(_rootDir, "bin", "scrcpy", "adb.exe");
            _scrcpyPath = Path.Combine(_rootDir, "bin", "scrcpy", "scrcpy.exe");
            _apkPath = Path.Combine(_rootDir, "companion", "nothing-connect-companion.apk");
            _iniPath = Path.Combine(_rootDir, "settings.ini");
            _appExePath = Path.Combine(_rootDir, "NothingLink.exe");
            _serverDir = Path.Combine(_rootDir, "server");
        }

        private void Log(string msg)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                TxtLog.AppendText(string.Format("[{0}] {1}\n", DateTime.Now.ToString("HH:mm:ss"), msg));
                LogScroller.ScrollToEnd();
            }));
        }

        private void SetStep(System.Windows.Shapes.Ellipse dot, System.Windows.Controls.TextBlock label, string colorHex, string text)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                dot.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex));
                label.Text = text;
                label.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex == "#555565" ? "#888898" : colorHex));
            }));
        }

        private async Task<CmdResult> RunProcessAsync(string file, string args, string workDir = null, int timeoutMs = 15000)
        {
            return await Task.Run(delegate
            {
                try
                {
                    using (var p = new Process())
                    {
                        p.StartInfo = new ProcessStartInfo
                        {
                            FileName = file,
                            Arguments = args,
                            WorkingDirectory = workDir ?? _rootDir,
                            RedirectStandardOutput = true,
                            RedirectStandardError = true,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        };
                        p.Start();
                        string stdout = p.StandardOutput.ReadToEnd();
                        string stderr = p.StandardError.ReadToEnd();
                        if (!p.WaitForExit(timeoutMs))
                        {
                            try { p.Kill(); } catch { }
                            return new CmdResult { ExitCode = -2, Output = stdout, Error = "Command timed out." };
                        }
                        return new CmdResult
                        {
                            ExitCode = p.ExitCode,
                            Output = stdout != null ? stdout.Trim() : "",
                            Error = stderr != null ? stderr.Trim() : ""
                        };
                    }
                }
                catch (Exception ex)
                {
                    return new CmdResult { ExitCode = -1, Output = "", Error = ex.Message };
                }
            });
        }

        private async Task RefreshStatusAsync()
        {
            bool hasBinaries = File.Exists(_adbPath) && File.Exists(_scrcpyPath);
            bool hasApk = File.Exists(_apkPath);

            if (hasBinaries && hasApk)
                SetStep(DotEngine, LblEngine, "#10B981", "Ready");
            else if (hasBinaries || hasApk)
                SetStep(DotEngine, LblEngine, "#EAB308", hasBinaries ? "APK will download" : "ADB will download");
            else
                SetStep(DotEngine, LblEngine, "#EAB308", "Will auto-download");

            bool hasNodeModules = Directory.Exists(Path.Combine(_serverDir, "node_modules"));
            if (hasNodeModules)
                SetStep(DotServer, LblServer, "#10B981", "Installed");
            else
                SetStep(DotServer, LblServer, "#888898", "Ready to check");

            if (File.Exists(_adbPath))
            {
                var devRes = await RunProcessAsync(_adbPath, "devices", _rootDir, 4000);
                string phoneId = "";
                bool unauthorized = false;
                foreach (string raw in devRes.Output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string line = raw.Trim();
                    if (line.EndsWith("\tdevice")) { phoneId = line.Split('\t')[0].Trim(); break; }
                    if (line.EndsWith("\tunauthorized")) { unauthorized = true; }
                }

                if (!string.IsNullOrEmpty(phoneId))
                    SetStep(DotPhone, LblPhone, "#10B981", "Ready: " + phoneId);
                else if (unauthorized)
                    SetStep(DotPhone, LblPhone, "#F97316", "Tap 'Allow USB debugging' on phone!");
                else
                    SetStep(DotPhone, LblPhone, "#EAB308", "Plug USB cable (optional)");
            }
            else
            {
                SetStep(DotPhone, LblPhone, "#888898", "Pending ADB download");
            }
        }

        private void LoadExistingSettings()
        {
            if (!File.Exists(_iniPath))
            {
                TxtLockCode.Text = "159873";
                return;
            }
            try
            {
                string lockType = "pattern";
                string lockCode = "";
                string pattern = "159873";
                string sec = "";
                foreach (string raw in File.ReadAllLines(_iniPath))
                {
                    string l = raw.Trim();
                    if (l.StartsWith("[") && l.EndsWith("]")) sec = l.Substring(1, l.Length - 2).Trim();
                    else if (sec.Equals("Security", StringComparison.OrdinalIgnoreCase) && l.Contains("="))
                    {
                        string[] kv = l.Split(new[] { '=' }, 2);
                        if (kv[0].Trim().Equals("LockType", StringComparison.OrdinalIgnoreCase)) lockType = kv[1].Trim().ToLower();
                        if (kv[0].Trim().Equals("LockCode", StringComparison.OrdinalIgnoreCase)) lockCode = kv[1].Trim();
                        if (kv[0].Trim().Equals("Pattern", StringComparison.OrdinalIgnoreCase)) pattern = kv[1].Trim();
                    }
                }
                RbPattern.IsChecked = (lockType == "pattern");
                RbPin.IsChecked = (lockType == "pin");
                RbPassword.IsChecked = (lockType == "password");
                RbNone.IsChecked = (lockType == "none");
                TxtLockCode.Text = (lockType == "pattern") ? pattern : lockCode;
            }
            catch { TxtLockCode.Text = "159873"; }
        }

        private void SaveSecurityToIni()
        {
            string lockType = "pattern";
            if (RbPin.IsChecked == true) lockType = "pin";
            else if (RbPassword.IsChecked == true) lockType = "password";
            else if (RbNone.IsChecked == true) lockType = "none";

            string code = TxtLockCode.Text.Trim();
            string patternVal = (lockType == "pattern") ? (string.IsNullOrEmpty(code) ? "159873" : code) : "159873";
            string codeVal = (lockType == "pin" || lockType == "password") ? code : "";

            if (!File.Exists(_iniPath))
            {
                string iniText =
                    "[Network]\r\n" +
                    "WirelessIp=10.38.115.80\r\n" +
                    "HotspotSsid=Nothing phone (2a) Plus\r\n\r\n" +
                    "[Display]\r\n" +
                    "VirtualResolution=1920x1080\r\n" +
                    "MaxFps=120\r\n" +
                    "VideoCodec=h265\r\n\r\n" +
                    "[Security]\r\n" +
                    "LockType=" + lockType + "\r\n" +
                    "LockCode=" + codeVal + "\r\n" +
                    "Pattern=" + patternVal + "\r\n";
                File.WriteAllText(_iniPath, iniText);
                return;
            }

            List<string> lines = new List<string>(File.ReadAllLines(_iniPath));
            bool inSec = false;
            bool wType = false, wCode = false, wPat = false;
            for (int i = 0; i < lines.Count; i++)
            {
                string t = lines[i].Trim();
                if (t.StartsWith("[") && t.EndsWith("]"))
                {
                    inSec = t.Equals("[Security]", StringComparison.OrdinalIgnoreCase);
                }
                else if (inSec && !t.StartsWith(";"))
                {
                    if (t.StartsWith("LockType=", StringComparison.OrdinalIgnoreCase)) { lines[i] = "LockType=" + lockType; wType = true; }
                    else if (t.StartsWith("LockCode=", StringComparison.OrdinalIgnoreCase)) { lines[i] = "LockCode=" + codeVal; wCode = true; }
                    else if (t.StartsWith("Pattern=", StringComparison.OrdinalIgnoreCase)) { lines[i] = "Pattern=" + patternVal; wPat = true; }
                }
            }
            if (!wType) lines.Add("LockType=" + lockType);
            if (!wCode) lines.Add("LockCode=" + codeVal);
            if (!wPat) lines.Add("Pattern=" + patternVal);
            File.WriteAllLines(_iniPath, lines);
        }

        private void CreateDesktopShortcut()
        {
            if (ChkShortcut.IsChecked != true || !File.Exists(_appExePath)) return;
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string lnk = Path.Combine(desktop, "Nothing Link.lnk");
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic shortcut = shell.CreateShortcut(lnk);
                shortcut.TargetPath = _appExePath;
                shortcut.WorkingDirectory = _rootDir;
                shortcut.Description = "Nothing Link 120 FPS Screen Mirroring & Remote Control";
                shortcut.Save();
                Log("Desktop shortcut created: " + lnk);
            }
            catch (Exception ex)
            {
                Log("[WARN] Could not create Desktop shortcut: " + ex.Message);
            }
        }

        private async void BtnStartSetup_Click(object sender, RoutedEventArgs e)
        {
            if (_isRunningSetup) return;
            _isRunningSetup = true;
            BtnStartSetup.IsEnabled = false;

            try
            {
                Log("=== STARTING NOTHING LINK FULL SETUP ===");
                SaveSecurityToIni();
                Log("Saved Auto-Unlock configuration to settings.ini.");

                // 1. Download Scrcpy & ADB if missing
                if (!File.Exists(_adbPath) || !File.Exists(_scrcpyPath))
                {
                    SetStep(DotEngine, LblEngine, "#38BDF8", "Downloading Scrcpy...");
                    Log("Downloading portable Scrcpy v3.3.4 & ADB from GitHub...");
                    string scrcpyDir = Path.Combine(_rootDir, "bin", "scrcpy");
                    string zipTmp = Path.Combine(Path.GetTempPath(), "scrcpy-win64-v3.3.4.zip");
                    string extTmp = Path.Combine(Path.GetTempPath(), "scrcpy_setup_" + DateTime.Now.Ticks);

                    await Task.Run(delegate
                    {
                        using (var wc = new WebClient())
                        {
                            wc.Headers.Add("User-Agent", "NothingLink-Setup");
                            wc.DownloadFile(SCRCPY_ZIP_URL, zipTmp);
                        }
                        if (Directory.Exists(extTmp)) Directory.Delete(extTmp, true);
                        ZipFile.ExtractToDirectory(zipTmp, extTmp);
                        Directory.CreateDirectory(scrcpyDir);
                        string inner = Path.Combine(extTmp, "scrcpy-win64-v3.3.4");
                        string src = Directory.Exists(inner) ? inner : extTmp;
                        foreach (string f in Directory.GetFiles(src))
                        {
                            File.Copy(f, Path.Combine(scrcpyDir, Path.GetFileName(f)), true);
                        }
                        try { File.Delete(zipTmp); } catch { }
                        try { Directory.Delete(extTmp, true); } catch { }
                    });
                    Log("Portable Scrcpy & ADB installed.");
                }

                // 2. Download Companion APK if missing
                if (!File.Exists(_apkPath))
                {
                    SetStep(DotEngine, LblEngine, "#38BDF8", "Downloading APK...");
                    Log("Downloading Companion APK from GitHub Releases...");
                    Directory.CreateDirectory(Path.Combine(_rootDir, "companion"));
                    try
                    {
                        await Task.Run(delegate
                        {
                            using (var wc = new WebClient())
                            {
                                wc.Headers.Add("User-Agent", "NothingLink-Setup");
                                wc.DownloadFile(APK_RELEASE_URL, _apkPath);
                            }
                        });
                        Log("Companion APK downloaded.");
                    }
                    catch (Exception apkEx)
                    {
                        Log("[WARN] Could not download APK: " + apkEx.Message);
                    }
                }
                SetStep(DotEngine, LblEngine, File.Exists(_adbPath) ? "#10B981" : "#EF4444", File.Exists(_adbPath) ? "Installed OK" : "Missing");

                // 3. Install Node server modules if Node.js exists
                if (File.Exists(Path.Combine(_serverDir, "package.json")))
                {
                    var nodeChk = await RunProcessAsync("cmd.exe", "/c node -v", _rootDir, 3000);
                    if (nodeChk.ExitCode == 0)
                    {
                        SetStep(DotServer, LblServer, "#38BDF8", "Installing npm...");
                        Log("Node.js " + nodeChk.Output + " detected. Installing Cloud Dashboard packages...");
                        await RunProcessAsync("cmd.exe", "/c npm install --no-audit --no-fund --silent", _serverDir, 60000);
                        SetStep(DotServer, LblServer, "#10B981", "Ready");
                        Log("Cloud Server dependencies ready.");
                    }
                    else
                    {
                        SetStep(DotServer, LblServer, "#888898", "Skipped (No Node.js)");
                        Log("Node.js not detected (optional for 5G Web Dashboard). Direct USB/Hotspot mirroring works without Node.js.");
                    }
                }

                // 4. Phone detection & setup
                string phoneId = "";
                var devRes = await RunProcessAsync(_adbPath, "devices", _rootDir, 5000);
                foreach (string raw in devRes.Output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string l = raw.Trim();
                    if (l.EndsWith("\tdevice")) { phoneId = l.Split('\t')[0].Trim(); break; }
                }

                if (string.IsNullOrEmpty(phoneId))
                {
                    SetStep(DotPhone, LblPhone, "#EAB308", "Not plugged in");
                    SetStep(DotPhoneSetup, LblPhoneSetup, "#888898", "Skipped (Plug USB later)");
                    Log("[NOTICE] No phone detected right now. PC setup is finished! When ready, plug USB and click '1-Click Phone Setup' inside NothingLink.exe.");
                }
                else
                {
                    SetStep(DotPhone, LblPhone, "#10B981", "Connected: " + phoneId);
                    SetStep(DotPhoneSetup, LblPhoneSetup, "#38BDF8", "Installing APK...");

                    if (File.Exists(_apkPath))
                    {
                        Log("Installing Companion APK to " + phoneId + "...");
                        var inst = await RunProcessAsync(_adbPath, string.Format("-s {0} install -r -d \"{1}\"", phoneId, _apkPath), _rootDir, 30000);
                        string instMsg = (inst.Output + " " + inst.Error).Trim();
                        if (instMsg.Contains("INSTALL_FAILED_UPDATE_INCOMPATIBLE") || instMsg.Contains("INSTALL_FAILED_VERSION_DOWNGRADE"))
                        {
                            Log("Migrating from old debug-signed companion build to Release-signed APK...");
                            await RunProcessAsync(_adbPath, "-s " + phoneId + " uninstall com.nothing.link.companion", _rootDir, 10000);
                            inst = await RunProcessAsync(_adbPath, string.Format("-s {0} install -r \"{1}\"", phoneId, _apkPath), _rootDir, 30000);
                            instMsg = (inst.Output + " " + inst.Error).Trim();
                        }
                        Log("APK Install: " + instMsg);
                    }

                    Log("Granting permissions & battery optimization whitelist...");
                    foreach (string pkg in new[] { "com.nothing.link.companion", "com.nothing.link.companion.debug" })
                    {
                        await RunProcessAsync(_adbPath, "-s " + phoneId + " shell pm grant " + pkg + " android.permission.POST_NOTIFICATIONS");
                        await RunProcessAsync(_adbPath, "-s " + phoneId + " shell pm grant " + pkg + " moe.shizuku.manager.permission.API_V23");
                        await RunProcessAsync(_adbPath, "-s " + phoneId + " shell dumpsys deviceidle whitelist +" + pkg);
                    }
                    await RunProcessAsync(_adbPath, "-s " + phoneId + " shell settings put secure enabled_accessibility_services com.nothing.link.companion/com.nothing.link.companion.service.NothingAccessibilityService");
                    await RunProcessAsync(_adbPath, "-s " + phoneId + " shell settings put secure accessibility_enabled 1");

                    Log("Starting Shizuku server dynamically...");
                    string shizukuShell = "p=$(pm path moe.shizuku.privileged.api | head -n 1 | cut -d: -f2); if [ x$p != x ]; then d=$(dirname $p); if [ -f $d/lib/arm64/libshizuku.so ]; then $d/lib/arm64/libshizuku.so; elif [ -f $d/lib/arm/libshizuku.so ]; then $d/lib/arm/libshizuku.so; else sh /sdcard/Android/data/moe.shizuku.privileged.api/starter.sh; fi; else echo SHIZUKU_NOT_INSTALLED; fi";
                    var shRes = await RunProcessAsync(_adbPath, "-s " + phoneId + " shell \"" + shizukuShell + "\"", _rootDir, 10000);
                    if (shRes.Output.Contains("SHIZUKU_NOT_INSTALLED")) Log("[NOTICE] Shizuku app not installed on phone yet.");
                    else if (!string.IsNullOrEmpty(shRes.Output)) Log("Shizuku: " + shRes.Output);

                    Log("Opening Wireless ADB Port 5555...");
                    await RunProcessAsync(_adbPath, "-s " + phoneId + " tcpip 5555");

                    await RunProcessAsync(_adbPath, "-s " + phoneId + " shell monkey -p com.nothing.link.companion -c android.intent.category.LAUNCHER 1");
                    SetStep(DotPhoneSetup, LblPhoneSetup, "#10B981", "Completed OK");
                    Log("Phone companion setup complete!");
                }

                CreateDesktopShortcut();

                Log("=== SETUP COMPLETED SUCCESSFULLY! ===");
                var resMsg = MessageBox.Show(
                    "Nothing Link Setup is complete!\n\nClick OK to launch NothingLink.exe now.",
                    "Setup Complete",
                    MessageBoxButton.OKCancel,
                    MessageBoxImage.Information);

                if (resMsg == MessageBoxResult.OK && File.Exists(_appExePath))
                {
                    Process.Start(new ProcessStartInfo { FileName = _appExePath, WorkingDirectory = _rootDir });
                    Close();
                }
            }
            catch (Exception ex)
            {
                Log("[ERROR] Setup failed: " + ex.Message);
                MessageBox.Show("Setup encountered an error:\n" + ex.Message, "Setup Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _isRunningSetup = false;
                BtnStartSetup.IsEnabled = true;
            }
        }

        private void BtnLaunchApp_Click(object sender, RoutedEventArgs e)
        {
            SaveSecurityToIni();
            if (File.Exists(_appExePath))
            {
                Process.Start(new ProcessStartInfo { FileName = _appExePath, WorkingDirectory = _rootDir });
                Close();
            }
            else
            {
                MessageBox.Show("NothingLink.exe was not found at:\n" + _appExePath, "Not Found", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void LockType_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            if (RbPattern.IsChecked == true)
                TxtLockHint.Text = "Grid: 123 top, 456 mid, 789 btm (e.g. 159873)";
            else if (RbPin.IsChecked == true)
                TxtLockHint.Text = "Enter numeric PIN (e.g. 1234)";
            else if (RbPassword.IsChecked == true)
                TxtLockHint.Text = "Enter alphanumeric password";
            else
                TxtLockHint.Text = "No code needed (Swipe unlock)";
        }
    }
}
