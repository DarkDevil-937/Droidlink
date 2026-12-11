using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace NothingLink
{
    public class AdbResult
    {
        public int ExitCode;
        public string Output;
        public string Error;
    }

    public partial class MainWindow : Window
    {
        private string _rootDir = "";
        private string _adbPath = "";
        private string _scrcpyPath = "";
        private string _iniPath = "";
        private string _apkPath = "";
        private string _setupExePath = "";
        private string _serverDir = "";

        private string _connectedTarget = "";
        private bool _isScanning = false;
        private Process _serverProcess = null;
        private DispatcherTimer _pollTimer;

        private bool _isLightTheme = false;
        private WinForms.NotifyIcon _trayIcon = null;
        private string _latestUpdateTag = "";
        private string _latestUpdateTitle = "";
        private string _latestUpdatePageUrl = "";
        private string _latestUpdateExeUrl = "";

        private const string CURRENT_APP_VERSION = "4.0.0";
        private const string LATEST_RELEASE_API = "https://api.github.com/repos/Hrishikeshnihal/DroidLink/releases/latest";
        private const string RELEASES_PAGE_URL = "https://github.com/Hrishikeshnihal/DroidLink/releases/latest";
        private const string SCRCPY_ZIP_URL = "https://github.com/Genymobile/scrcpy/releases/download/v3.3.4/scrcpy-win64-v3.3.4.zip";
        private const string APK_RELEASE_URL = "https://github.com/Hrishikeshnihal/DroidLink/releases/latest/download/droidlink-companion.apk";

        public MainWindow()
        {
            InitializeComponent();
            ConfigureSecurityProtocol();
            Environment.SetEnvironmentVariable("ADB_MDNS_OPENSCREEN", "1");

            ApplyTheme(IsWindowsLightTheme());
            ResolvePaths();
            EnsureDefaultSettingsIni();
            LoadSettings();

            Log("DroidLink Desktop Control Hub v" + CURRENT_APP_VERSION + " initialized.");
            Log("Workspace: " + _rootDir);

            if (!File.Exists(_adbPath) || !File.Exists(_scrcpyPath))
            {
                Log("[NOTICE] Scrcpy/ADB binaries missing in bin\\scrcpy\\. Click 'Download / Repair ADB & Companion APK' or 'Setup Wizard'.");
            }

            _pollTimer = new DispatcherTimer();
            _pollTimer.Interval = TimeSpan.FromSeconds(2.5);
            _pollTimer.Tick += PollTimer_Tick;
            _pollTimer.Start();

            Loaded += MainWindow_Loaded;
            Closing += MainWindow_Closing;
        }

        private void ConfigureSecurityProtocol()
        {
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)3072 | (SecurityProtocolType)12288;
            }
            catch
            {
                try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; } catch { }
            }
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            var updateTask = CheckForGitHubUpdatesAsync(false);
            if (!File.Exists(_adbPath) || !File.Exists(_scrcpyPath))
            {
                var r = MessageBox.Show(
                    "Portable Scrcpy & ADB engine was not found in:\n" + Path.Combine(_rootDir, "bin", "scrcpy") +
                    "\n\nWould you like DroidLink to download it automatically now (~16 MB)?",
                    "DroidLink // First Run",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                if (r == MessageBoxResult.Yes)
                {
                    await DownloadRuntimeDependenciesAsync();
                }
            }
            await ScanDeviceAsync(true);
            await updateTask;
        }

        private void MainWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            try
            {
                if (_serverProcess != null && !_serverProcess.HasExited)
                {
                    _serverProcess.Kill();
                }
            }
            catch { }

            try
            {
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                    _trayIcon = null;
                }
            }
            catch { }
        }

        private bool IsWindowsLightTheme()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AppsUseLightTheme");
                        if (val != null) return Convert.ToInt32(val) == 1;
                    }
                }
            }
            catch { }
            return false;
        }

        private void ApplyTheme(bool isLight)
        {
            _isLightTheme = isLight;
            if (isLight)
            {
                Resources["BrushBg"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F3F6FA"));
                Resources["BrushCard"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFFFFF"));
                Resources["BrushSubCard"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EBF1F6"));
                Resources["BrushConsole"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E2E8F0"));
                Resources["BrushBorder"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#CBD5E1"));
                Resources["BrushInputBg"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F8FAFC"));
                Resources["BrushInputBorder"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#94A3B8"));
                Resources["BrushText"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0F172A"));
                Resources["BrushMuted"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#475569"));
                Resources["BrushConsoleText"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E293B"));
                Resources["BrushAccent"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0284C7"));
                Resources["BrushAccentHover"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0369A1"));
                Resources["BrushTeal"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0D9488"));
                Resources["BrushBtnHover"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E2E8F0"));
                BtnThemeToggle.Content = "Dark Mode";
            }
            else
            {
                Resources["BrushBg"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0B1117"));
                Resources["BrushCard"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#131C26"));
                Resources["BrushSubCard"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#182330"));
                Resources["BrushConsole"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#080D12"));
                Resources["BrushBorder"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#233242"));
                Resources["BrushInputBg"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#182330"));
                Resources["BrushInputBorder"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2E4156"));
                Resources["BrushText"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F1F5F9"));
                Resources["BrushMuted"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#94A3B8"));
                Resources["BrushConsoleText"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#CBD5E1"));
                Resources["BrushAccent"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0EA5E9"));
                Resources["BrushAccentHover"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#38BDF8"));
                Resources["BrushTeal"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#14B8A6"));
                Resources["BrushBtnHover"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E2C3B"));
                BtnThemeToggle.Content = "Light Mode";
            }
        }

        private void BtnThemeToggle_Click(object sender, RoutedEventArgs e)
        {
            ApplyTheme(!_isLightTheme);
        }

        private async void PollTimer_Tick(object sender, EventArgs e)
        {
            await ScanDeviceAsync(false);
        }

        private void ResolvePaths()
        {
            string current = AppDomain.CurrentDomain.BaseDirectory;
            DirectoryInfo dir = new DirectoryInfo(current);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "settings.ini")) ||
                    File.Exists(Path.Combine(dir.FullName, "DroidLink.exe")) ||
                    Directory.Exists(Path.Combine(dir.FullName, "bin", "scrcpy")) ||
                    Directory.Exists(Path.Combine(dir.FullName, "server")))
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
            _iniPath = Path.Combine(_rootDir, "settings.ini");
            string newApk = Path.Combine(_rootDir, "companion", "droidlink-companion.apk");
            string oldApk = Path.Combine(_rootDir, "companion", "nothing-connect-companion.apk");
            _apkPath = (!File.Exists(newApk) && File.Exists(oldApk)) ? oldApk : newApk;
            string newSetup = Path.Combine(_rootDir, "DroidLink-Setup.exe");
            string oldSetup = Path.Combine(_rootDir, "NothingLink-Setup.exe");
            _setupExePath = (!File.Exists(newSetup) && File.Exists(oldSetup)) ? oldSetup : newSetup;
            _serverDir = Path.Combine(_rootDir, "server");
        }

        private void EnsureDefaultSettingsIni()
        {
            if (File.Exists(_iniPath)) return;
            try
            {
                string defaultIni =
                    "[Network]\r\n" +
                    "WirelessIp=10.38.115.80\r\n" +
                    "HotspotSsid=Android Phone Hotspot\r\n\r\n" +
                    "[Display]\r\n" +
                    "VirtualResolution=1920x1080\r\n" +
                    "MaxFps=120\r\n" +
                    "VideoCodec=h265\r\n\r\n" +
                    "[Security]\r\n" +
                    "LockType=pattern\r\n" +
                    "LockCode=\r\n" +
                    "Pattern=159873\r\n";
                File.WriteAllText(_iniPath, defaultIni);
            }
            catch { }
        }

        private void Log(string message)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                string stamp = DateTime.Now.ToString("HH:mm:ss");
                TxtLog.AppendText(string.Format("[{0}] {1}\n", stamp, message));
                LogScroller.ScrollToEnd();
            }));
        }

        #region INI Management

        private Dictionary<string, Dictionary<string, string>> ParseIni(string path)
        {
            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path)) return result;

            string currentSection = "";
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.StartsWith(";") || line.StartsWith("#") || string.IsNullOrWhiteSpace(line)) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    currentSection = line.Substring(1, line.Length - 2).Trim();
                    if (!result.ContainsKey(currentSection))
                        result[currentSection] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                }
                else if (!string.IsNullOrEmpty(currentSection) && line.Contains("="))
                {
                    string[] parts = line.Split(new[] { '=' }, 2);
                    result[currentSection][parts[0].Trim()] = parts[1].Trim();
                }
            }
            return result;
        }

        private string GetIniValue(Dictionary<string, Dictionary<string, string>> ini, string section, string key, string fallback)
        {
            Dictionary<string, string> sec;
            string val;
            if (ini.TryGetValue(section, out sec) && sec.TryGetValue(key, out val))
                return val;
            return fallback;
        }

        private void SetIniValues(string section, Dictionary<string, string> updates)
        {
            EnsureDefaultSettingsIni();
            List<string> lines = new List<string>(File.ReadAllLines(_iniPath));
            bool inSec = false;
            bool secFound = false;
            HashSet<string> written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < lines.Count; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                {
                    if (inSec)
                    {
                        foreach (var kv in updates)
                        {
                            if (!written.Contains(kv.Key))
                            {
                                lines.Insert(i, kv.Key + "=" + kv.Value);
                                i++;
                                written.Add(kv.Key);
                            }
                        }
                    }
                    inSec = trimmed.Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase);
                    if (inSec) secFound = true;
                }
                else if (inSec && trimmed.Contains("=") && !trimmed.StartsWith(";") && !trimmed.StartsWith("#"))
                {
                    string key = trimmed.Split(new[] { '=' }, 2)[0].Trim();
                    string newVal;
                    if (updates.TryGetValue(key, out newVal))
                    {
                        lines[i] = key + "=" + newVal;
                        written.Add(key);
                    }
                }
            }

            if (inSec)
            {
                foreach (var kv in updates)
                {
                    if (!written.Contains(kv.Key))
                    {
                        lines.Add(kv.Key + "=" + kv.Value);
                        written.Add(kv.Key);
                    }
                }
            }
            else if (!secFound)
            {
                lines.Add("");
                lines.Add("[" + section + "]");
                foreach (var kv in updates)
                {
                    lines.Add(kv.Key + "=" + kv.Value);
                }
            }

            File.WriteAllLines(_iniPath, lines);
        }

        private void LoadSettings()
        {
            var ini = ParseIni(_iniPath);
            string lockType = GetIniValue(ini, "Security", "LockType", "pattern").ToLower();
            string lockCode = GetIniValue(ini, "Security", "LockCode", "");
            string pattern = GetIniValue(ini, "Security", "Pattern", "159873");
            string maxFps = GetIniValue(ini, "Display", "MaxFps", "120");
            string codec = GetIniValue(ini, "Display", "VideoCodec", "h265").ToLower();
            string savedIp = GetIniValue(ini, "Network", "WirelessIp", "10.38.115.80");

            RbPattern.IsChecked = (lockType == "pattern");
            RbPin.IsChecked = (lockType == "pin");
            RbPassword.IsChecked = (lockType == "password");
            RbNone.IsChecked = (lockType == "none");

            if (lockType == "pattern")
            {
                TxtLockCode.Text = pattern;
                TxtLockHint.Text = "Pattern sequence 1-9 (e.g. 159873). Grid: 123 top, 456 mid, 789 btm.";
            }
            else if (lockType == "pin")
            {
                TxtLockCode.Text = lockCode;
                TxtLockHint.Text = "Enter numeric PIN (e.g. 1234).";
            }
            else if (lockType == "password")
            {
                TxtLockCode.Text = lockCode;
                TxtLockHint.Text = "Enter alphanumeric password.";
            }
            else
            {
                TxtLockCode.Text = "";
                TxtLockHint.Text = "Auto-Unlock is set to None / Swipe (no code needed).";
            }

            foreach (ComboBoxItem item in CmbFps.Items)
            {
                if (item.Content.ToString() == maxFps) { CmbFps.SelectedItem = item; break; }
            }
            foreach (ComboBoxItem item in CmbCodec.Items)
            {
                if (item.Content.ToString() == codec) { CmbCodec.SelectedItem = item; break; }
            }
            TxtSavedIp.Text = savedIp;
            if (string.IsNullOrWhiteSpace(TxtQuickIp.Text) && !string.IsNullOrWhiteSpace(savedIp))
            {
                TxtQuickIp.Text = savedIp.Contains(":") ? savedIp : savedIp + ":5555";
            }
        }

        private void SaveSettings()
        {
            string lockType = "pattern";
            if (RbPin.IsChecked == true) lockType = "pin";
            else if (RbPassword.IsChecked == true) lockType = "password";
            else if (RbNone.IsChecked == true) lockType = "none";

            string code = TxtLockCode.Text.Trim();
            string fps = CmbFps.SelectedItem != null ? ((ComboBoxItem)CmbFps.SelectedItem).Content.ToString() : "120";
            string codec = CmbCodec.SelectedItem != null ? ((ComboBoxItem)CmbCodec.SelectedItem).Content.ToString() : "h265";
            string ip = TxtSavedIp.Text.Trim();

            try
            {
                var secUpdates = new Dictionary<string, string>();
                secUpdates["LockType"] = lockType;
                secUpdates["LockCode"] = (lockType == "pin" || lockType == "password") ? code : "";
                secUpdates["Pattern"] = (lockType == "pattern") ? (string.IsNullOrEmpty(code) ? "159873" : code) : "";
                SetIniValues("Security", secUpdates);

                var dispUpdates = new Dictionary<string, string>();
                dispUpdates["MaxFps"] = fps;
                dispUpdates["VideoCodec"] = codec;
                SetIniValues("Display", dispUpdates);

                if (!string.IsNullOrEmpty(ip))
                {
                    var netUpdates = new Dictionary<string, string>();
                    netUpdates["WirelessIp"] = ip;
                    SetIniValues("Network", netUpdates);
                }

                Log(string.Format("Settings saved: LockType={0}, FPS={1}, Codec={2}", lockType, fps, codec));
            }
            catch (Exception ex)
            {
                Log("Error saving settings: " + ex.Message);
            }
        }

        #endregion

        #region ADB & Network Helpers

        private async Task<AdbResult> RunAdbAsync(string args, int timeoutMs = 10000)
        {
            if (!File.Exists(_adbPath))
            {
                return new AdbResult { ExitCode = -1, Output = "", Error = "ADB not found at: " + _adbPath };
            }

            return await Task.Run(delegate
            {
                try
                {
                    using (var p = new Process())
                    {
                        p.StartInfo = new ProcessStartInfo
                        {
                            FileName = _adbPath,
                            Arguments = args,
                            RedirectStandardOutput = true,
                            RedirectStandardError = true,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        };

                        p.Start();
                        string output = p.StandardOutput.ReadToEnd();
                        string error = p.StandardError.ReadToEnd();
                        if (!p.WaitForExit(timeoutMs))
                        {
                            try { p.Kill(); } catch { }
                            return new AdbResult { ExitCode = -2, Output = output, Error = "ADB command timed out." };
                        }
                        return new AdbResult
                        {
                            ExitCode = p.ExitCode,
                            Output = output != null ? output.Trim() : "",
                            Error = error != null ? error.Trim() : ""
                        };
                    }
                }
                catch (Exception ex)
                {
                    return new AdbResult { ExitCode = -3, Output = "", Error = ex.Message };
                }
            });
        }

        private async Task<bool> TestPortFastAsync(string host, int port, int timeoutMs = 250)
        {
            if (string.IsNullOrWhiteSpace(host) || host == "0.0.0.0") return false;
            return await Task.Run(delegate
            {
                try
                {
                    using (var client = new TcpClient())
                    {
                        var task = client.ConnectAsync(host, port);
                        return task.Wait(timeoutMs) && client.Connected;
                    }
                }
                catch
                {
                    return false;
                }
            });
        }

        private List<string> GetActiveGateways()
        {
            var gws = new List<string>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    IPInterfaceProperties props = ni.GetIPProperties();
                    foreach (GatewayIPAddressInformation gw in props.GatewayAddresses)
                    {
                        if (gw.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string ip = gw.Address.ToString();
                            if (ip != "0.0.0.0" && !gws.Contains(ip))
                            {
                                gws.Add(ip);
                            }
                        }
                    }
                }
            }
            catch { }
            return gws;
        }

        #endregion

        #region Device Scanning

        private async Task ScanDeviceAsync(bool verbose)
        {
            if (_isScanning) return;
            _isScanning = true;
            try
            {
                if (!File.Exists(_adbPath))
                {
                    UpdateStatus("#EF4444", "ADB Engine Missing", "Click 'Download / Repair ADB & Companion APK' to install runtime.");
                    return;
                }

                var res = await RunAdbAsync("devices", 5000);
                if (res.ExitCode != 0)
                {
                    UpdateStatus("#EF4444", "ADB Error", res.Error);
                    return;
                }

                string target = "";
                string unauthorizedSerial = "";
                string[] lines = res.Output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

                // Pass 1: Prefer USB 'device' or check unauthorized
                foreach (string rawLine in lines)
                {
                    string line = rawLine.Trim();
                    if (line.StartsWith("List of")) continue;
                    if (line.EndsWith("\tdevice") && !line.Contains(":"))
                    {
                        target = line.Split('\t')[0].Trim();
                        break;
                    }
                    if (line.EndsWith("\tunauthorized"))
                    {
                        unauthorizedSerial = line.Split('\t')[0].Trim();
                    }
                }

                // Pass 2: Active Hotspot Gateways / Wireless IPs via fast TCP probe BEFORE calling adb connect
                List<string> activeGws = GetActiveGateways();
                if (activeGws.Count > 0)
                {
                    var _ui1 = Dispatcher.BeginInvoke(new Action(delegate
                    {
                        TxtHotspotHint.Text = "Gateway detected: " + activeGws[0];
                    }));
                }

                if (string.IsNullOrEmpty(target))
                {
                    var candidates = new List<string>();
                    foreach (string gw in activeGws)
                    {
                        if (gw != "192.168.1.1" && !candidates.Contains(gw)) candidates.Add(gw);
                    }
                    var ini = ParseIni(_iniPath);
                    string savedIp = GetIniValue(ini, "Network", "WirelessIp", "");
                    if (!string.IsNullOrEmpty(savedIp) && !candidates.Contains(savedIp)) candidates.Add(savedIp);
                    foreach (string fb in new[] { "192.168.43.1", "192.168.137.1" })
                    {
                        if (!candidates.Contains(fb)) candidates.Add(fb);
                    }

                    foreach (string ip in candidates)
                    {
                        string host = ip.Contains(":") ? ip.Split(':')[0] : ip;
                        int port = 5555;
                        if (ip.Contains(":")) int.TryParse(ip.Split(':')[1], out port);

                        if (await TestPortFastAsync(host, port, 250))
                        {
                            string ipPort = host + ":" + port;
                            var connRes = await RunAdbAsync("connect " + ipPort, 3000);
                            if (connRes.Output.Contains("connected"))
                            {
                                target = ipPort;
                                // Auto-save new hotspot IP to settings.ini if changed
                                if (host != savedIp && port == 5555)
                                {
                                    var netUpd = new Dictionary<string, string>();
                                    netUpd["WirelessIp"] = host;
                                    SetIniValues("Network", netUpd);
                                    var _ui2 = Dispatcher.BeginInvoke(new Action(delegate { TxtSavedIp.Text = host; }));
                                }
                                break;
                            }
                        }
                    }
                }

                // Pass 3: Already connected wireless entry in adb devices (including mDNS ports)
                if (string.IsNullOrEmpty(target))
                {
                    foreach (string rawLine in lines)
                    {
                        string line = rawLine.Trim();
                        if (line.EndsWith("\tdevice") && line.Contains(":"))
                        {
                            string candidate = line.Split('\t')[0].Trim();
                            string[] hp = candidate.Split(':');
                            int p;
                            if (hp.Length == 2 && int.TryParse(hp[1], out p) && await TestPortFastAsync(hp[0], p, 250))
                            {
                                target = candidate;
                                break;
                            }
                        }
                    }
                }

                // Pass 3.5: mDNS Auto-Discovery for Android 11+ Wireless Debugging (_adb-tls-connect._tcp)
                if (string.IsNullOrEmpty(target))
                {
                    var mdnsRes = await RunAdbAsync("mdns services", 3000);
                    if (mdnsRes.ExitCode == 0 && !string.IsNullOrEmpty(mdnsRes.Output))
                    {
                        foreach (Match m in Regex.Matches(mdnsRes.Output, @"_adb-tls-connect\._tcp\.?\s+(\d+\.\d+\.\d+\.\d+:\d+)"))
                        {
                            string ep = m.Groups[1].Value;
                            string[] hp = ep.Split(':');
                            int p;
                            if (hp.Length == 2 && int.TryParse(hp[1], out p) && await TestPortFastAsync(hp[0], p, 250))
                            {
                                var cRes = await RunAdbAsync("connect " + ep, 3000);
                                if (cRes.Output.Contains("connected"))
                                {
                                    target = ep;
                                    break;
                                }
                            }
                        }
                    }
                }

                // Pass 4: Active 5G Cloud Tunnel on localhost:5556
                if (string.IsNullOrEmpty(target) && await TestPortFastAsync("127.0.0.1", 5556, 200))
                {
                    await RunAdbAsync("connect 127.0.0.1:5556", 2000);
                    target = "127.0.0.1:5556";
                }

                if (!string.IsNullOrEmpty(target))
                {
                    bool changed = (_connectedTarget != target);
                    _connectedTarget = target;

                    var modelRes = await RunAdbAsync("-s " + target + " shell getprop ro.product.model", 3000);
                    string model = string.IsNullOrEmpty(modelRes.Output) ? "Android Phone" : modelRes.Output;
                    string modeText = target == "127.0.0.1:5556"
                        ? "5G Cloud P2P Tunnel"
                        : (target.Contains(":") ? "Wi-Fi Hotspot / Wireless" : "USB High-Speed");

                    UpdateStatus("#10B981", model + " Connected", string.Format("Target: {0}  |  Mode: {1}", target, modeText));
                    if (verbose || changed) Log(string.Format("Connected: {0} ({1} - {2})", model, target, modeText));
                }
                else if (!string.IsNullOrEmpty(unauthorizedSerial))
                {
                    _connectedTarget = "";
                    UpdateStatus("#F97316", "Phone Detected (UNAUTHORIZED)", "Look at your phone screen and tap 'Allow USB debugging'!");
                    if (verbose) Log("Device " + unauthorizedSerial + " needs USB debugging authorization on phone.");
                }
                else
                {
                    _connectedTarget = "";
                    string sub = activeGws.Count > 0
                        ? string.Format("Gateway {0} active, but port 5555 closed. Plug USB once & click '1-Click Phone Setup' or enable Wireless ADB.", activeGws[0])
                        : "Plug in USB cable OR connect PC Wi-Fi to your phone's Hotspot.";
                    UpdateStatus("#EAB308", "Scanning for Android phone...", sub);
                }
            }
            finally
            {
                _isScanning = false;
            }
        }

        private void UpdateStatus(string hexColor, string title, string details)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                StatusDot.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hexColor));
                StatusTitle.Text = title;
                StatusDetails.Text = details;
            }));
        }

        #endregion

        #region Auto-Unlock Logic

        private async Task<bool> UnlockDeviceAsync(string target)
        {
            Log("Checking lockscreen state...");
            var policyRes = await RunAdbAsync("-s " + target + " shell dumpsys window policy", 5000);
            bool isShowing = policyRes.Output.Contains("showing=true") && !policyRes.Output.Contains("mKeyguardUnlocked=true");

            if (!isShowing)
            {
                Log("Device is already unlocked.");
                return true;
            }

            var ini = ParseIni(_iniPath);
            string lockType = GetIniValue(ini, "Security", "LockType", "pattern").ToLower();
            string lockCode = GetIniValue(ini, "Security", "LockCode", "");
            string pattern = GetIniValue(ini, "Security", "Pattern", "159873");

            Log("Executing auto-unlock (" + lockType.ToUpper() + ")...");

            if (lockType == "none")
            {
                await RunAdbAsync("-s " + target + " shell input keyevent 224");
                await Task.Delay(150);
                await RunAdbAsync("-s " + target + " shell input keyevent 82");
                await Task.Delay(250);
                await RunAdbAsync("-s " + target + " shell input swipe 540 1800 540 500 150");
                return true;
            }
            else if (lockType == "pin" || lockType == "password")
            {
                if (string.IsNullOrEmpty(lockCode))
                {
                    Log("[WARN] PIN/Password is empty! Enter it under Lock Screen settings and click Save All.");
                    return false;
                }
                await RunAdbAsync("-s " + target + " shell input keyevent 224");
                await Task.Delay(150);
                await RunAdbAsync("-s " + target + " shell input keyevent 82");
                await Task.Delay(300);
                await RunAdbAsync("-s " + target + " shell input swipe 540 1800 540 500 150");
                await Task.Delay(300);
                await RunAdbAsync("-s " + target + " shell input text \"" + lockCode.Replace("\"", "\\\"") + "\"");
                await Task.Delay(150);
                await RunAdbAsync("-s " + target + " shell input keyevent 66");
                await Task.Delay(300);
                return true;
            }
            else
            {
                var wmRes = await RunAdbAsync("-s " + target + " shell wm size", 4000);
                double scaleX = 1.0, scaleY = 1.0;
                Match match = Regex.Match(wmRes.Output, @"(\d+)x(\d+)");
                if (match.Success)
                {
                    double w = double.Parse(match.Groups[1].Value);
                    double h = double.Parse(match.Groups[2].Value);
                    scaleX = w / 1080.0;
                    scaleY = h / 2412.0;
                }

                var dotMap = new Dictionary<char, int[]>();
                dotMap['1'] = new[] { (int)(247 * scaleX), (int)(1163 * scaleY) };
                dotMap['2'] = new[] { (int)(540 * scaleX), (int)(1163 * scaleY) };
                dotMap['3'] = new[] { (int)(833 * scaleX), (int)(1163 * scaleY) };
                dotMap['4'] = new[] { (int)(247 * scaleX), (int)(1456 * scaleY) };
                dotMap['5'] = new[] { (int)(540 * scaleX), (int)(1456 * scaleY) };
                dotMap['6'] = new[] { (int)(833 * scaleX), (int)(1456 * scaleY) };
                dotMap['7'] = new[] { (int)(247 * scaleX), (int)(1750 * scaleY) };
                dotMap['8'] = new[] { (int)(540 * scaleX), (int)(1750 * scaleY) };
                dotMap['9'] = new[] { (int)(833 * scaleX), (int)(1750 * scaleY) };

                var scriptLines = new List<string>
                {
                    "#!/system/bin/sh",
                    "cmd input keyevent 224",
                    "sleep 0.15",
                    "cmd input keyevent 82",
                    "sleep 0.25",
                    "cmd input swipe " + (int)(540 * scaleX) + " " + (int)(1800 * scaleY) + " " + (int)(540 * scaleX) + " " + (int)(500 * scaleY) + " 150",
                    "sleep 0.35"
                };

                if (pattern.Length > 0 && dotMap.ContainsKey(pattern[0]))
                {
                    int[] first = dotMap[pattern[0]];
                    scriptLines.Add(string.Format("cmd input motionevent DOWN {0} {1}", first[0], first[1]));

                    for (int i = 0; i < pattern.Length - 1; i++)
                    {
                        if (dotMap.ContainsKey(pattern[i]) && dotMap.ContainsKey(pattern[i + 1]))
                        {
                            int[] p1 = dotMap[pattern[i]];
                            int[] p2 = dotMap[pattern[i + 1]];
                            for (int step = 1; step <= 4; step++)
                            {
                                int ix = (int)(p1[0] + (p2[0] - p1[0]) * (step / 4.0));
                                int iy = (int)(p1[1] + (p2[1] - p1[1]) * (step / 4.0));
                                scriptLines.Add(string.Format("cmd input motionevent MOVE {0} {1}", ix, iy));
                            }
                        }
                    }
                    int[] last = dotMap[pattern[pattern.Length - 1]];
                    scriptLines.Add(string.Format("cmd input motionevent UP {0} {1}", last[0], last[1]));
                }

                string tmp = Path.Combine(Path.GetTempPath(), "droidlink_unlock.sh");
                // IMPORTANT: Write pure Unix LF (\n) line endings so Android /system/bin/sh executes cleanly
                string unixScript = string.Join("\n", scriptLines) + "\n";
                await Task.Run(delegate { File.WriteAllText(tmp, unixScript, Encoding.ASCII); });

                await RunAdbAsync(string.Format("-s {0} push \"{1}\" /data/local/tmp/unlock.sh", target, tmp));
                await RunAdbAsync("-s " + target + " shell chmod 755 /data/local/tmp/unlock.sh");
                try { File.Delete(tmp); } catch { }

                await RunAdbAsync("-s " + target + " shell sh /data/local/tmp/unlock.sh");
                await Task.Delay(350);

                // Verify unlock; retry pattern stroke once if needed
                var postRes = await RunAdbAsync("-s " + target + " shell dumpsys window policy", 4000);
                if (postRes.Output.Contains("showing=true") && !postRes.Output.Contains("mKeyguardUnlocked=true"))
                {
                    await RunAdbAsync("-s " + target + " shell sh /data/local/tmp/unlock.sh");
                    await Task.Delay(300);
                }

                Log("Pattern unlock routine executed.");
                return true;
            }
        }

        #endregion

        #region Primary Action Handlers

        private async void BtnMirrorScreenOff_Click(object sender, RoutedEventArgs e)
        {
            await LaunchMirroringAsync(true);
        }

        private async void BtnMirrorScreenOn_Click(object sender, RoutedEventArgs e)
        {
            await LaunchMirroringAsync(false);
        }

        private async void BtnUnlockNow_Click(object sender, RoutedEventArgs e)
        {
            await ScanDeviceAsync(false);
            if (string.IsNullOrEmpty(_connectedTarget))
            {
                MessageBox.Show("No phone detected. Connect USB or phone Hotspot first.", "DroidLink", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            await UnlockDeviceAsync(_connectedTarget);
        }

        private async Task LaunchMirroringAsync(bool screenOff)
        {
            if (string.IsNullOrEmpty(_connectedTarget))
            {
                await ScanDeviceAsync(true);
                if (string.IsNullOrEmpty(_connectedTarget))
                {
                    MessageBox.Show(
                        "No Android phone detected.\n\nPlease either:\n1. Plug in USB cable (enable USB Debugging), OR\n2. Connect PC Wi-Fi to your phone Hotspot (and click 1-Click Setup once via USB).",
                        "DroidLink // Phone Not Connected",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }
            }

            if (!File.Exists(_scrcpyPath))
            {
                Log("[ERROR] Scrcpy not found at: " + _scrcpyPath);
                MessageBox.Show("Scrcpy engine not found. Click 'Download / Repair ADB & Companion APK' first.", "Scrcpy Missing", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            string target = _connectedTarget;
            Log(string.Format("Starting Mirror session on {0} (ScreenOff={1})...", target, screenOff));

            // 1. Auto-Unlock phone
            await UnlockDeviceAsync(target);

            // 2. Enable 3-button nav for convenient mouse clicking
            await RunAdbAsync("-s " + target + " shell cmd overlay disable com.android.internal.systemui.navbar.gestural");
            await RunAdbAsync("-s " + target + " shell cmd overlay enable com.android.internal.systemui.navbar.threebutton");
            await RunAdbAsync("-s " + target + " shell settings put secure navigation_mode 0");

            // 3. Read display preferences from settings.ini
            var ini = ParseIni(_iniPath);
            string maxFps = GetIniValue(ini, "Display", "MaxFps", "120");
            string videoCodec = GetIniValue(ini, "Display", "VideoCodec", "h265");

            bool isRemote5G = (target == "127.0.0.1:5556");
            string scrcpyArgs;
            if (isRemote5G)
            {
                scrcpyArgs = string.Format("-s {0} --max-fps=60 --video-codec=h264 --video-bit-rate=4M --max-size=1200 --no-audio --shortcut-mod=lalt,ralt --window-title=\"DroidLink // 5G Cloud\"", target);
            }
            else
            {
                scrcpyArgs = string.Format("-s {0} --max-fps={1} --video-codec={2} --shortcut-mod=lalt,ralt --window-title=\"DroidLink // {1} FPS\"", target, maxFps, videoCodec);
            }

            if (screenOff)
            {
                scrcpyArgs += " --turn-screen-off --stay-awake --power-off-on-close";
            }
            else
            {
                scrcpyArgs += " --stay-awake";
            }

            Log("Launching Scrcpy: " + scrcpyArgs);

            try
            {
                var p = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = _scrcpyPath,
                        Arguments = scrcpyArgs,
                        WorkingDirectory = Path.GetDirectoryName(_scrcpyPath),
                        UseShellExecute = false,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    }
                };
                p.Start();
                Log("Mirror stream started cleanly!");

                // Monitor exit in background to restore gesture navigation & sleep display when finished
                await Task.Run(delegate
                {
                    string err = p.StandardError.ReadToEnd();
                    p.WaitForExit();
                    if (p.ExitCode != 0 && !string.IsNullOrWhiteSpace(err))
                    {
                        Log("[Scrcpy] Exit code " + p.ExitCode + ": " + err.Trim());
                    }
                    else
                    {
                        Log("Mirror session ended. Restoring phone gesture navigation...");
                    }
                });

                await RunAdbAsync("-s " + target + " shell cmd overlay disable com.android.internal.systemui.navbar.threebutton", 3000);
                await RunAdbAsync("-s " + target + " shell cmd overlay enable com.android.internal.systemui.navbar.gestural", 3000);
                await RunAdbAsync("-s " + target + " shell settings put secure navigation_mode 2", 3000);
                if (screenOff)
                {
                    await RunAdbAsync("-s " + target + " shell input keyevent 223", 3000);
                }
            }
            catch (Exception ex)
            {
                Log("Failed to launch Scrcpy: " + ex.Message);
            }
        }

        private async void BtnToggleHotspot_Click(object sender, RoutedEventArgs e)
        {
            await ScanDeviceAsync(false);
            if (string.IsNullOrEmpty(_connectedTarget))
            {
                MessageBox.Show("No connected phone found via ADB. Connect USB once or open the Cloud Web Dashboard for 5G remote hotspot.", "DroidLink", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string target = _connectedTarget;
            Log("Checking current Hotspot state...");
            var dump = await RunAdbAsync("-s " + target + " shell dumpsys tethering", 4000);
            bool isOn = Regex.IsMatch(dump.Output, @"(ap|softap|swlan)\d+\s+-\s+TetheredState");

            Log(isOn ? "Turning Hotspot OFF directly..." : "Turning Hotspot ON directly...");
            string localAction = isOn ? "HOTSPOT_OFF" : "HOTSPOT_ON";
            await RunAdbAsync("-s " + target + " shell appops set com.nothing.link.companion WRITE_SETTINGS allow", 3000);
            await RunAdbAsync("-s " + target + " shell am start-foreground-service -n com.nothing.link.companion/.service.CloudService --es local_action " + localAction, 5000);
            await Task.Delay(1200);

            // Re-verify silently; fallback to settings UI toggle only if companion isn't installed or carrier requires UI
            var verify = await RunAdbAsync("-s " + target + " shell dumpsys tethering", 4000);
            bool nowOn = Regex.IsMatch(verify.Output, @"(ap|softap|swlan)\d+\s+-\s+TetheredState");
            if (nowOn == isOn)
            {
                await UnlockDeviceAsync(target);
                string uiCmd = "am start -a android.settings.TETHER_SETTINGS; sleep 0.6; input tap 948 1066; sleep 0.5; input keyevent 3";
                await RunAdbAsync("-s " + target + " shell \"" + uiCmd + "\"", 8000);
            }
            Log(isOn ? "Hotspot toggle OFF command sent." : "Hotspot toggle ON command sent.");
        }

        private async void BtnQuickConnect_Click(object sender, RoutedEventArgs e)
        {
            string ipPort = TxtQuickIp.Text.Trim();
            if (string.IsNullOrEmpty(ipPort)) return;
            if (!ipPort.Contains(":")) ipPort += ":5555";

            Log("Connecting wirelessly to " + ipPort + "...");
            var res = await RunAdbAsync("connect " + ipPort, 5000);
            Log("ADB connect: " + res.Output + " " + res.Error);
            await ScanDeviceAsync(true);
        }

        private async void BtnPairDevice_Click(object sender, RoutedEventArgs e)
        {
            string ipPort = TxtQuickIp.Text.Trim();
            string code = TxtPairCode.Text.Trim();
            if (string.IsNullOrEmpty(ipPort) || string.IsNullOrEmpty(code) || !ipPort.Contains(":"))
            {
                MessageBox.Show("Enter the pairing IP:Port (from Developer Options -> Wireless debugging -> Pair device with pairing code) and the 6-digit Pair Code.", "Wireless ADB Pair", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Log("Pairing wirelessly with " + ipPort + "...");
            var res = await RunAdbAsync(string.Format("pair {0} {1}", ipPort, code), 10000);
            Log("ADB pair: " + (res.Output + " " + res.Error).Trim());
            await ScanDeviceAsync(true);
        }

        private async void BtnSetupDevice_Click(object sender, RoutedEventArgs e)
        {
            if (!File.Exists(_adbPath) || !File.Exists(_apkPath))
            {
                await DownloadRuntimeDependenciesAsync();
            }

            await ScanDeviceAsync(true);
            if (string.IsNullOrEmpty(_connectedTarget))
            {
                MessageBox.Show(
                    "Please plug your Android phone via USB cable with USB Debugging enabled first.\n(Also tap 'Allow USB debugging' if prompted on your phone screen!)",
                    "Phone Not Detected",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            string target = _connectedTarget;
            Log("=== Starting 1-Click Setup on " + target + " ===");

            if (File.Exists(_apkPath))
            {
                Log("Installing DroidLink Companion APK...");
                var instRes = await RunAdbAsync(string.Format("-s {0} install -r -d \"{1}\"", target, _apkPath), 30000);
                string instMsg = (instRes.Output + " " + instRes.Error).Trim();
                if (instMsg.Contains("INSTALL_FAILED_UPDATE_INCOMPATIBLE") || instMsg.Contains("INSTALL_FAILED_VERSION_DOWNGRADE"))
                {
                    Log("Replacing old debug-signed companion build with Release-signed APK...");
                    await RunAdbAsync("-s " + target + " uninstall com.nothing.link.companion", 10000);
                    instRes = await RunAdbAsync(string.Format("-s {0} install -r \"{1}\"", target, _apkPath), 30000);
                    instMsg = (instRes.Output + " " + instRes.Error).Trim();
                }
                Log("APK Install: " + instMsg);
            }
            else
            {
                Log("[WARN] Companion APK missing at " + _apkPath);
            }

            Log("Granting permissions (Notifications, Shizuku, Accessibility, Battery Whitelist)...");
            foreach (string pkg in new[] { "com.nothing.link.companion", "com.nothing.link.companion.debug" })
            {
                await RunAdbAsync("-s " + target + " shell pm grant " + pkg + " android.permission.POST_NOTIFICATIONS");
                await RunAdbAsync("-s " + target + " shell pm grant " + pkg + " android.permission.WRITE_SECURE_SETTINGS");
                await RunAdbAsync("-s " + target + " shell appops set " + pkg + " WRITE_SETTINGS allow");
                await RunAdbAsync("-s " + target + " shell pm grant " + pkg + " moe.shizuku.manager.permission.API_V23");
                await RunAdbAsync("-s " + target + " shell dumpsys deviceidle whitelist +" + pkg);
            }
            await RunAdbAsync("-s " + target + " shell settings put secure enabled_accessibility_services com.nothing.link.companion/com.nothing.link.companion.service.NothingAccessibilityService");
            await RunAdbAsync("-s " + target + " shell settings put secure accessibility_enabled 1");

            Log("Starting Shizuku server on phone...");
            string shizukuShell = "p=$(pm path moe.shizuku.privileged.api | head -n 1 | cut -d: -f2); if [ x$p != x ]; then d=$(dirname $p); if [ -f $d/lib/arm64/libshizuku.so ]; then $d/lib/arm64/libshizuku.so; elif [ -f $d/lib/arm/libshizuku.so ]; then $d/lib/arm/libshizuku.so; else sh /sdcard/Android/data/moe.shizuku.privileged.api/starter.sh; fi; else echo SHIZUKU_NOT_INSTALLED; fi";
            var shRes = await RunAdbAsync("-s " + target + " shell \"" + shizukuShell + "\"", 10000);
            if (shRes.Output.Contains("SHIZUKU_NOT_INSTALLED"))
            {
                Log("[NOTICE] Shizuku app is not installed on the phone yet.");
            }
            else
            {
                Log("Shizuku output: " + shRes.Output);
            }

            Log("Enabling Wireless ADB on port 5555...");
            var tcpRes = await RunAdbAsync("-s " + target + " tcpip 5555", 5000);
            Log("TCP/IP 5555: " + tcpRes.Output);

            await RunAdbAsync("-s " + target + " shell monkey -p com.nothing.link.companion -c android.intent.category.LAUNCHER 1");
            Log("=== 1-Click Phone Setup Completed! ===");
            MessageBox.Show("Phone Setup Complete!\n\nWireless ADB is open on port 5555.\nYou can now unplug USB and mirror wirelessly over your phone's Hotspot.", "Setup Complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async void BtnStartShizuku_Click(object sender, RoutedEventArgs e)
        {
            await ScanDeviceAsync(false);
            if (string.IsNullOrEmpty(_connectedTarget))
            {
                MessageBox.Show("Connect your phone via USB or Hotspot first.", "Device Missing", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            Log("Starting Shizuku service via ADB...");
            string shizukuShell = "p=$(pm path moe.shizuku.privileged.api | head -n 1 | cut -d: -f2); if [ x$p != x ]; then d=$(dirname $p); if [ -f $d/lib/arm64/libshizuku.so ]; then $d/lib/arm64/libshizuku.so; elif [ -f $d/lib/arm/libshizuku.so ]; then $d/lib/arm/libshizuku.so; else sh /sdcard/Android/data/moe.shizuku.privileged.api/starter.sh; fi; else echo SHIZUKU_NOT_INSTALLED; fi";
            var res = await RunAdbAsync("-s " + _connectedTarget + " shell \"" + shizukuShell + "\"", 10000);

            if (res.Output.Contains("SHIZUKU_NOT_INSTALLED"))
            {
                Log("[ERROR] Shizuku app is not installed on your phone.");
                MessageBox.Show("Shizuku app is not installed on your Android phone.\nInstall Shizuku from Play Store or GitHub first.", "Shizuku Missing", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            Log("Shizuku response: " + res.Output + " " + res.Error);
            MessageBox.Show("Shizuku Server Started Successfully!", "Shizuku Active", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async void BtnOpenDashboard_Click(object sender, RoutedEventArgs e)
        {
            Log("Checking Web Cloud Dashboard on http://localhost:3000 ...");
            bool isRunning = await TestPortFastAsync("127.0.0.1", 3000, 300);

            if (!isRunning)
            {
                string serverJs = Path.Combine(_serverDir, "server.js");
                if (!File.Exists(serverJs))
                {
                    MessageBox.Show("Server files missing at:\n" + _serverDir, "Dashboard Missing", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // Check node.exe
                bool hasNode = await Task.Run(delegate
                {
                    try
                    {
                        using (var p = new Process())
                        {
                            p.StartInfo = new ProcessStartInfo { FileName = "node", Arguments = "-v", UseShellExecute = false, CreateNoWindow = true };
                            p.Start();
                            p.WaitForExit(3000);
                            return p.ExitCode == 0;
                        }
                    }
                    catch { return false; }
                });

                if (!hasNode)
                {
                    MessageBox.Show("Node.js is required for the 5G Cloud Web Dashboard.\nInstall Node.js from nodejs.org, or use the direct Hotspot/USB mirror buttons above (no Node.js needed).", "Node.js Required", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                // Ensure node_modules installed
                if (!Directory.Exists(Path.Combine(_serverDir, "node_modules")))
                {
                    Log("Installing Cloud Server dependencies (npm install)...");
                    await Task.Run(delegate
                    {
                        using (var p = new Process())
                        {
                            p.StartInfo = new ProcessStartInfo
                            {
                                FileName = "cmd.exe",
                                Arguments = "/c npm install --no-audit --no-fund",
                                WorkingDirectory = _serverDir,
                                UseShellExecute = false,
                                CreateNoWindow = true
                            };
                            p.Start();
                            p.WaitForExit(60000);
                        }
                    });
                }

                Log("Starting Node Cloud Engine server...");
                _serverProcess = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "node",
                        Arguments = "\"" + serverJs + "\"",
                        WorkingDirectory = _serverDir,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };
                _serverProcess.Start();

                for (int i = 0; i < 15; i++)
                {
                    if (await TestPortFastAsync("127.0.0.1", 3000, 300)) break;
                    await Task.Delay(250);
                }
            }

            try
            {
                Process.Start(new ProcessStartInfo { FileName = "http://localhost:3000", UseShellExecute = true });
                Log("Opened Cloud Web Dashboard at http://localhost:3000");
            }
            catch (Exception ex)
            {
                Log("Could not open browser: " + ex.Message);
            }
        }

        private async void BtnDownloadDeps_Click(object sender, RoutedEventArgs e)
        {
            await DownloadRuntimeDependenciesAsync();
        }

        private async Task DownloadRuntimeDependenciesAsync()
        {
            try
            {
                if (!File.Exists(_adbPath) || !File.Exists(_scrcpyPath))
                {
                    Log("Downloading Scrcpy v3.3.4 & ADB engine from GitHub...");
                    string binDir = Path.Combine(_rootDir, "bin");
                    string scrcpyDir = Path.Combine(binDir, "scrcpy");
                    string zipTmp = Path.Combine(Path.GetTempPath(), "scrcpy-win64-v3.3.4.zip");
                    string extTmp = Path.Combine(Path.GetTempPath(), "scrcpy_extract_" + DateTime.Now.Ticks);

                    await Task.Run(delegate
                    {
                        using (var wc = new WebClient())
                        {
                            wc.Headers.Add("User-Agent", "DroidLink-App/4.0");
                            wc.DownloadFile(SCRCPY_ZIP_URL, zipTmp);
                        }
                        if (Directory.Exists(extTmp)) Directory.Delete(extTmp, true);
                        ZipFile.ExtractToDirectory(zipTmp, extTmp);
                        Directory.CreateDirectory(scrcpyDir);

                        string innerDir = Path.Combine(extTmp, "scrcpy-win64-v3.3.4");
                        string sourceDir = Directory.Exists(innerDir) ? innerDir : extTmp;
                        foreach (string file in Directory.GetFiles(sourceDir))
                        {
                            File.Copy(file, Path.Combine(scrcpyDir, Path.GetFileName(file)), true);
                        }
                        try { File.Delete(zipTmp); } catch { }
                        try { Directory.Delete(extTmp, true); } catch { }
                    });
                    Log("Scrcpy & ADB installed successfully!");
                }
                else
                {
                    Log("Scrcpy & ADB binaries verified OK.");
                }

                if (!File.Exists(_apkPath))
                {
                    Log("Downloading Companion APK from GitHub Releases...");
                    Directory.CreateDirectory(Path.Combine(_rootDir, "companion"));
                    await Task.Run(delegate
                    {
                        using (var wc = new WebClient())
                        {
                            wc.Headers.Add("User-Agent", "DroidLink-App/4.0");
                            wc.DownloadFile(APK_RELEASE_URL, _apkPath);
                        }
                    });
                    Log("Companion APK downloaded successfully!");
                }
                else
                {
                    Log("Companion APK verified OK.");
                }
            }
            catch (Exception ex)
            {
                Log("[ERROR] Download failed: " + ex.Message);
                MessageBox.Show("Download failed:\n" + ex.Message, "Download Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnOpenSetupWizard_Click(object sender, RoutedEventArgs e)
        {
            if (File.Exists(_setupExePath))
            {
                Process.Start(new ProcessStartInfo { FileName = _setupExePath, WorkingDirectory = _rootDir });
            }
            else
            {
                BtnSetupDevice_Click(sender, e);
            }
        }

        private void LockType_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            if (RbPattern.IsChecked == true)
                TxtLockHint.Text = "Pattern sequence 1-9 (e.g. 159873). Grid: 123 top, 456 mid, 789 btm.";
            else if (RbPin.IsChecked == true)
                TxtLockHint.Text = "Enter numeric PIN (e.g. 1234).";
            else if (RbPassword.IsChecked == true)
                TxtLockHint.Text = "Enter alphanumeric password.";
            else
                TxtLockHint.Text = "Auto-Unlock is set to None / Swipe (no code needed).";
        }

        private void BtnSaveSettings_Click(object sender, RoutedEventArgs e)
        {
            SaveSettings();
            MessageBox.Show("Settings saved to settings.ini!", "DroidLink", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnScan_Click(object sender, RoutedEventArgs e)
        {
            var _ = ScanDeviceAsync(true);
        }

        private void BtnClearLog_Click(object sender, RoutedEventArgs e)
        {
            TxtLog.Clear();
        }

        #endregion

        #region GitHub Release Update Checker

        private static int[] ParseSemVer(string raw)
        {
            int[] parts = new int[] { 0, 0, 0 };
            if (string.IsNullOrWhiteSpace(raw)) return parts;
            MatchCollection ms = Regex.Matches(raw, @"\d+");
            for (int i = 0; i < Math.Min(3, ms.Count); i++)
            {
                int v;
                if (int.TryParse(ms[i].Value, out v)) parts[i] = v;
            }
            return parts;
        }

        private static bool IsRemoteNewer(string remoteTag, string localVer)
        {
            int[] r = ParseSemVer(remoteTag);
            int[] l = ParseSemVer(localVer);
            for (int i = 0; i < 3; i++)
            {
                if (r[i] > l[i]) return true;
                if (r[i] < l[i]) return false;
            }
            return false;
        }

        private async Task CheckForGitHubUpdatesAsync(bool manual)
        {
            try
            {
                string json = await Task.Run(delegate
                {
                    using (var wc = new WebClient())
                    {
                        wc.Headers.Add("User-Agent", "DroidLink-Desktop/" + CURRENT_APP_VERSION);
                        wc.Headers.Add("Accept", "application/vnd.github+json");
                        return wc.DownloadString(LATEST_RELEASE_API);
                    }
                });

                Match tagM = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                if (!tagM.Success)
                {
                    if (manual) MessageBox.Show("Could not read latest GitHub release tag.", "Update Check", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                string remoteTag = tagM.Groups[1].Value.Trim();
                Match titleM = Regex.Match(json, "\"name\"\\s*:\\s*\"([^\"]+)\"");
                Match htmlM = Regex.Match(json, "\"html_url\"\\s*:\\s*\"([^\"]+)\"");
                Match exeM = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]*Setup\\.exe)\"", RegexOptions.IgnoreCase);
                if (!exeM.Success)
                    exeM = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]*\\.exe)\"", RegexOptions.IgnoreCase);

                if (IsRemoteNewer(remoteTag, CURRENT_APP_VERSION))
                {
                    _latestUpdateTag = remoteTag;
                    _latestUpdateTitle = titleM.Success ? titleM.Groups[1].Value.Trim() : remoteTag;
                    _latestUpdatePageUrl = htmlM.Success ? htmlM.Groups[1].Value : RELEASES_PAGE_URL;
                    _latestUpdateExeUrl = exeM.Success ? exeM.Groups[1].Value : "";

                    TxtUpdateHeadline.Text = "DroidLink Update Available: " + _latestUpdateTag + " (Current: v" + CURRENT_APP_VERSION + ")";
                    TxtUpdateDetails.Text = "Release: " + _latestUpdateTitle + " • Click Download & Update to install the newest version.";
                    UpdateBanner.Visibility = Visibility.Visible;
                    Log("[UPDATE] New GitHub release detected: " + _latestUpdateTag);

                    ShowUpdateTrayBalloon(_latestUpdateTag, _latestUpdateTitle);

                    if (manual)
                    {
                        PromptAndInstallUpdate();
                    }
                }
                else
                {
                    UpdateBanner.Visibility = Visibility.Collapsed;
                    if (manual)
                    {
                        MessageBox.Show("DroidLink v" + CURRENT_APP_VERSION + " is already up to date!", "No Updates Found", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                if (manual)
                {
                    MessageBox.Show("Could not check GitHub updates:\n" + ex.Message, "Update Check", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void ShowUpdateTrayBalloon(string tag, string title)
        {
            try
            {
                if (_trayIcon == null)
                {
                    _trayIcon = new WinForms.NotifyIcon();
                    string selfExe = Process.GetCurrentProcess().MainModule.FileName;
                    _trayIcon.Icon = Drawing.Icon.ExtractAssociatedIcon(selfExe);
                    _trayIcon.Text = "DroidLink Update Ready";
                    _trayIcon.BalloonTipClicked += delegate { Dispatcher.BeginInvoke(new Action(PromptAndInstallUpdate)); };
                }
                _trayIcon.Visible = true;
                _trayIcon.ShowBalloonTip(
                    6000,
                    "DroidLink Update Available (" + tag + ")",
                    "New release \"" + title + "\" is live on GitHub. Click here to update.",
                    WinForms.ToolTipIcon.Info);
            }
            catch { }
        }

        private void PromptAndInstallUpdate()
        {
            if (string.IsNullOrEmpty(_latestUpdateTag)) return;
            var res = MessageBox.Show(
                "A new DroidLink release is available on GitHub!\n\nInstalled: v" + CURRENT_APP_VERSION +
                "\nLatest: " + _latestUpdateTag +
                "\n\nClick YES to download & launch the latest setup installer, or NO to view the release page.",
                "DroidLink Update Available",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Information);

            if (res == MessageBoxResult.Yes)
            {
                if (!string.IsNullOrEmpty(_latestUpdateExeUrl))
                {
                    var _ = DownloadAndLaunchInstallerUpdateAsync(_latestUpdateExeUrl, _latestUpdateTag);
                }
                else
                {
                    Process.Start(new ProcessStartInfo { FileName = _latestUpdatePageUrl, UseShellExecute = true });
                }
            }
            else if (res == MessageBoxResult.No)
            {
                Process.Start(new ProcessStartInfo { FileName = _latestUpdatePageUrl, UseShellExecute = true });
            }
        }

        private async Task DownloadAndLaunchInstallerUpdateAsync(string url, string tag)
        {
            try
            {
                BtnInstallUpdate.IsEnabled = false;
                BtnInstallUpdate.Content = "Downloading...";
                string setupTmp = Path.Combine(Path.GetTempPath(), "DroidLink-Setup-" + tag + ".exe");
                await Task.Run(delegate
                {
                    using (var wc = new WebClient())
                    {
                        wc.Headers.Add("User-Agent", "DroidLink-Updater/4.0");
                        wc.DownloadFile(url, setupTmp);
                    }
                });
                Process.Start(new ProcessStartInfo { FileName = setupTmp, UseShellExecute = true });
                Close();
            }
            catch (Exception ex)
            {
                BtnInstallUpdate.IsEnabled = true;
                BtnInstallUpdate.Content = "Download & Update";
                MessageBox.Show("Failed to download update:\n" + ex.Message, "Update Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnCheckUpdates_Click(object sender, RoutedEventArgs e)
        {
            BtnCheckUpdates.IsEnabled = false;
            BtnCheckUpdates.Content = "Checking...";
            await CheckForGitHubUpdatesAsync(true);
            BtnCheckUpdates.IsEnabled = true;
            BtnCheckUpdates.Content = "Check Updates";
        }

        private void BtnInstallUpdate_Click(object sender, RoutedEventArgs e)
        {
            PromptAndInstallUpdate();
        }

        #endregion
    }
}
