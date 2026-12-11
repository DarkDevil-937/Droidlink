using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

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
        private string _installDir = "";
        private string _adbPath = "";
        private string _scrcpyPath = "";
        private string _apkPath = "";
        private string _iniPath = "";
        private string _appExePath = "";
        private string _serverDir = "";

        private int _currentPage = 1;
        private bool _isInstalling = false;
        private bool _installSucceeded = false;
        private bool _usbSetupDone = false;
        private bool _isLightTheme = false;
        private CancellationTokenSource _cts = null;

        private const string REPO_ZIP_URL = "https://github.com/Hrishikeshnihal/DroidLink/archive/refs/heads/main.zip";
        private const string APP_EXE_RAW_URL = "https://raw.githubusercontent.com/Hrishikeshnihal/DroidLink/main/dist/DroidLink.exe";
        private const string SCRCPY_ZIP_URL = "https://github.com/Genymobile/scrcpy/releases/download/v3.3.4/scrcpy-win64-v3.3.4.zip";
        private const string APK_RELEASE_URL = "https://github.com/Hrishikeshnihal/DroidLink/releases/latest/download/droidlink-companion.apk";
        private const string RELEASES_PAGE_URL = "https://github.com/Hrishikeshnihal/DroidLink/releases/latest";

        public SetupWindow()
        {
            InitializeComponent();
            ConfigureSecurityProtocol();
            ApplyTheme(IsWindowsLightTheme());

            _installDir = GetDefaultInstallPath();
            TxtInstallPath.Text = _installDir;
            UpdatePathsFromInstallDir(_installDir);
            LoadExistingSettings();
            UpdateDiskSpaceInfo();
            ShowPage(1);

            Closing += SetupWindow_Closing;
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
                Resources["BrushSuccessBg"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ECFDF5"));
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
                Resources["BrushSuccessBg"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0F2622"));
                BtnThemeToggle.Content = "Light Mode";
            }
            UpdateStepBadge(BadgeStep1, TxtStep1, _currentPage, 1);
            UpdateStepBadge(BadgeStep2, TxtStep2, _currentPage, 2);
            UpdateStepBadge(BadgeStep3, TxtStep3, _currentPage, 3);
            UpdateStepBadge(BadgeStep4, TxtStep4, _currentPage, 4);
        }

        private void BtnThemeToggle_Click(object sender, RoutedEventArgs e)
        {
            ApplyTheme(!_isLightTheme);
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

        private string GetDefaultInstallPath()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "Programs", "DroidLink");
        }

        private void UpdatePathsFromInstallDir(string dir)
        {
            string clean = (dir ?? "").Trim().TrimEnd('\\');
            if (string.IsNullOrEmpty(clean)) clean = GetDefaultInstallPath();
            _installDir = clean;
            _adbPath = Path.Combine(_installDir, "bin", "scrcpy", "adb.exe");
            _scrcpyPath = Path.Combine(_installDir, "bin", "scrcpy", "scrcpy.exe");
            _apkPath = Path.Combine(_installDir, "companion", "droidlink-companion.apk");
            _iniPath = Path.Combine(_installDir, "settings.ini");
            _appExePath = Path.Combine(_installDir, "DroidLink.exe");
            _serverDir = Path.Combine(_installDir, "server");
        }

        private void SetupWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_isInstalling)
            {
                var r = MessageBox.Show(
                    "DroidLink download & installation is still in progress.\n\nDo you want to cancel and exit setup?",
                    "Cancel Setup",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                if (r != MessageBoxResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
                if (_cts != null)
                {
                    try { _cts.Cancel(); } catch { }
                }
            }
        }

        private void ShowPage(int page)
        {
            _currentPage = page;
            PageWelcome.Visibility = (page == 1) ? Visibility.Visible : Visibility.Collapsed;
            PageLocation.Visibility = (page == 2) ? Visibility.Visible : Visibility.Collapsed;
            PageProgress.Visibility = (page == 3) ? Visibility.Visible : Visibility.Collapsed;
            PageFinish.Visibility = (page == 4) ? Visibility.Visible : Visibility.Collapsed;

            UpdateStepBadge(BadgeStep1, TxtStep1, page, 1);
            UpdateStepBadge(BadgeStep2, TxtStep2, page, 2);
            UpdateStepBadge(BadgeStep3, TxtStep3, page, 3);
            UpdateStepBadge(BadgeStep4, TxtStep4, page, 4);

            if (page == 1)
            {
                BtnBack.Visibility = Visibility.Collapsed;
                BtnNext.Visibility = Visibility.Visible;
                BtnNext.IsEnabled = true;
                BtnNext.Content = "Next >";
                BtnCancel.Visibility = Visibility.Visible;
                BtnCancel.IsEnabled = true;
                BtnCancel.Content = "Cancel";
            }
            else if (page == 2)
            {
                BtnBack.Visibility = Visibility.Visible;
                BtnBack.IsEnabled = true;
                BtnNext.Visibility = Visibility.Visible;
                BtnNext.IsEnabled = true;
                BtnNext.Content = "Install & Download >";
                BtnCancel.Visibility = Visibility.Visible;
                BtnCancel.IsEnabled = true;
                BtnCancel.Content = "Cancel";
            }
            else if (page == 3)
            {
                BtnBack.Visibility = Visibility.Collapsed;
                BtnNext.Visibility = Visibility.Collapsed;
                BtnCancel.Visibility = Visibility.Visible;
                BtnCancel.IsEnabled = true;
                BtnCancel.Content = "Cancel";
            }
            else if (page == 4)
            {
                BtnBack.Visibility = Visibility.Collapsed;
                BtnNext.Visibility = Visibility.Visible;
                BtnNext.IsEnabled = true;
                BtnNext.Content = "Finish";
                BtnCancel.Visibility = Visibility.Collapsed;
            }
        }

        private void UpdateStepBadge(Border badge, TextBlock text, int currentPage, int stepNum)
        {
            if (currentPage > stepNum)
            {
                badge.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10B981"));
                text.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10B981"));
                text.FontWeight = FontWeights.SemiBold;
            }
            else if (currentPage == stepNum)
            {
                badge.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(_isLightTheme ? "#0284C7" : "#0EA5E9"));
                text.Foreground = (Brush)Resources["BrushText"];
                text.FontWeight = FontWeights.Bold;
            }
            else
            {
                badge.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(_isLightTheme ? "#CBD5E1" : "#334155"));
                text.Foreground = (Brush)Resources["BrushMuted"];
                text.FontWeight = FontWeights.Normal;
            }
        }

        private void Log(string msg)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                TxtLog.AppendText(string.Format("[{0}] {1}\n", DateTime.Now.ToString("HH:mm:ss"), msg));
                LogScroller.ScrollToEnd();
            }));
        }

        private void SetOverallProgress(int pct, string statusText)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                int clamped = Math.Max(0, Math.Min(100, pct));
                PbOverall.Value = clamped;
                LblOverallPct.Text = clamped + "%";
                if (!string.IsNullOrEmpty(statusText)) LblOverallStatus.Text = statusText;
            }));
        }

        private void SetCurrentProgress(bool indeterminate, int pct, string statusText, string sizeText)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                PbCurrent.IsIndeterminate = indeterminate;
                if (!indeterminate) PbCurrent.Value = Math.Max(0, Math.Min(100, pct));
                LblCurrentStatus.Text = statusText ?? "";
                LblCurrentSize.Text = sizeText ?? "";
            }));
        }

        private void SetRowState(System.Windows.Shapes.Ellipse dot, TextBlock label, string colorHex, string text)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                dot.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex));
                label.Text = text;
                label.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex == "#555565" ? "#888898" : colorHex));
            }));
        }

        private void UpdateDiskSpaceInfo()
        {
            try
            {
                string raw = (TxtInstallPath.Text ?? "").Trim();
                if (raw.Length < 2)
                {
                    LblSpaceInfo.Text = "Required space: ~85 MB";
                    return;
                }
                string root = Path.GetPathRoot(raw);
                if (string.IsNullOrEmpty(root))
                {
                    LblSpaceInfo.Text = "Required space: ~85 MB";
                    return;
                }
                DriveInfo di = new DriveInfo(root);
                if (di.IsReady)
                {
                    double freeGb = di.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                    LblSpaceInfo.Text = string.Format("Required space: ~85 MB   |   Available on {0}: {1:F1} GB", root.TrimEnd('\\'), freeGb);
                    return;
                }
            }
            catch { }
            LblSpaceInfo.Text = "Required space: ~85 MB";
        }

        private void TxtInstallPath_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!IsLoaded) return;
            UpdatePathsFromInstallDir(TxtInstallPath.Text);
            UpdateDiskSpaceInfo();
            if (File.Exists(_iniPath)) LoadExistingSettings();
        }

        private void BtnBrowsePath_Click(object sender, RoutedEventArgs e)
        {
            using (var dlg = new WinForms.FolderBrowserDialog())
            {
                dlg.Description = "Choose folder to install DroidLink";
                dlg.ShowNewFolderButton = true;
                try
                {
                    string cur = (TxtInstallPath.Text ?? "").Trim();
                    if (Directory.Exists(cur)) dlg.SelectedPath = cur;
                    else
                    {
                        string parent = Path.GetDirectoryName(cur);
                        if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent)) dlg.SelectedPath = parent;
                    }
                }
                catch { }

                if (dlg.ShowDialog() == WinForms.DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
                {
                    string chosen = dlg.SelectedPath.TrimEnd('\\');
                    string leaf = Path.GetFileName(chosen) ?? "";
                    bool alreadyContainsApp = File.Exists(Path.Combine(chosen, "DroidLink.exe")) ||
                                              File.Exists(Path.Combine(chosen, "NothingLink.exe")) ||
                                              File.Exists(Path.Combine(chosen, "settings.ini"));
                    if (!alreadyContainsApp &&
                        leaf.IndexOf("DroidLink", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        chosen = Path.Combine(chosen, "DroidLink");
                    }
                    TxtInstallPath.Text = chosen;
                }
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
                    "HotspotSsid=Android Phone Hotspot\r\n\r\n" +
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

        private static string FormatBytes(long bytes)
        {
            if (bytes >= 1048576) return string.Format("{0:F2} MB", bytes / 1048576.0);
            if (bytes >= 1024) return string.Format("{0:F0} KB", bytes / 1024.0);
            return bytes + " B";
        }

        private async Task DownloadFileWithProgressAsync(string url, string destPath, string label, int basePct, int spanPct, CancellationToken ct)
        {
            string parentDir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(parentDir)) Directory.CreateDirectory(parentDir);

            string partPath = destPath + ".part";
            if (File.Exists(partPath)) { try { File.Delete(partPath); } catch { } }

            using (var wc = new WebClient())
            {
                wc.Headers.Add("User-Agent", "DroidLink-Setup/4.0");
                CancellationTokenRegistration reg = ct.Register(delegate
                {
                    try { wc.CancelAsync(); } catch { }
                });

                try
                {
                    wc.DownloadProgressChanged += delegate(object s, DownloadProgressChangedEventArgs ev)
                    {
                        if (ct.IsCancellationRequested) return;
                        if (ev.TotalBytesToReceive > 0)
                        {
                            int pct = ev.ProgressPercentage;
                            string sizeTxt = string.Format("{0} / {1} ({2}%)", FormatBytes(ev.BytesReceived), FormatBytes(ev.TotalBytesToReceive), pct);
                            SetCurrentProgress(false, pct, label, sizeTxt);
                            SetOverallProgress(basePct + (int)(spanPct * (pct / 100.0)), label);
                        }
                        else
                        {
                            string sizeTxt = string.Format("{0} downloaded...", FormatBytes(ev.BytesReceived));
                            SetCurrentProgress(true, 0, label, sizeTxt);
                        }
                    };

                    await wc.DownloadFileTaskAsync(new Uri(url), partPath);
                }
                finally
                {
                    reg.Dispose();
                }
            }

            if (ct.IsCancellationRequested)
            {
                if (File.Exists(partPath)) { try { File.Delete(partPath); } catch { } }
                throw new OperationCanceledException(ct);
            }

            if (File.Exists(destPath)) File.Delete(destPath);
            File.Move(partPath, destPath);
        }

        private static string SanitizeRelativePath(string rootDir, string relPath)
        {
            string combined = Path.GetFullPath(Path.Combine(rootDir, relPath.Replace('/', Path.DirectorySeparatorChar)));
            string fullRoot = Path.GetFullPath(rootDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!combined.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Blocked unsafe path in archive: " + relPath);
            return combined;
        }

        private void ExtractRepoPayloadFromZip(string zipPath, string installDir)
        {
            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;

                    string full = entry.FullName.Replace('\\', '/');
                    int slashIdx = full.IndexOf('/');
                    if (slashIdx < 0) continue;

                    string rel = full.Substring(slashIdx + 1);
                    if (string.IsNullOrEmpty(rel)) continue;

                    string targetRel = null;
                    if (rel.Equals("dist/DroidLink.exe", StringComparison.OrdinalIgnoreCase) ||
                        rel.Equals("DroidLink.exe", StringComparison.OrdinalIgnoreCase) ||
                        rel.Equals("dist/NothingLink.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        targetRel = "DroidLink.exe";
                    }
                    else if (rel.StartsWith("core/", StringComparison.OrdinalIgnoreCase) ||
                             rel.StartsWith("server/", StringComparison.OrdinalIgnoreCase) ||
                             rel.StartsWith("assets/", StringComparison.OrdinalIgnoreCase) ||
                             rel.Equals("LICENSE", StringComparison.OrdinalIgnoreCase))
                    {
                        targetRel = rel;
                    }

                    if (targetRel == null) continue;

                    string destFile = SanitizeRelativePath(installDir, targetRel);
                    string dir = Path.GetDirectoryName(destFile);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    entry.ExtractToFile(destFile, true);
                }
            }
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
                            WorkingDirectory = workDir ?? _installDir,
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

        private void CreateShortcutFile(string lnkPath, string targetExe, string workingDir, string iconLoc, string desc)
        {
            string dir = Path.GetDirectoryName(lnkPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            dynamic shell = Activator.CreateInstance(shellType);
            dynamic shortcut = shell.CreateShortcut(lnkPath);
            shortcut.TargetPath = targetExe;
            shortcut.WorkingDirectory = workingDir;
            shortcut.IconLocation = iconLoc;
            shortcut.Description = desc;
            shortcut.Save();
        }

        private string CreateShortcuts()
        {
            if (!File.Exists(_appExePath)) return "Skipped (DroidLink.exe missing)";
            List<string> created = new List<string>();

            if (ChkDesktopShortcut.IsChecked == true)
            {
                try
                {
                    string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    string lnk = Path.Combine(desktop, "DroidLink.lnk");
                    CreateShortcutFile(lnk, _appExePath, _installDir, _appExePath + ",0", "DroidLink 120 FPS Android Screen Mirroring & Remote Control");
                    Log("Desktop shortcut saved: " + lnk);
                    created.Add("Desktop");
                }
                catch (Exception ex)
                {
                    Log("[WARN] Could not create Desktop shortcut: " + ex.Message);
                }
            }

            if (ChkStartMenuShortcut.IsChecked == true)
            {
                try
                {
                    string startPrograms = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                    string smLnk = Path.Combine(startPrograms, "DroidLink", "DroidLink.lnk");
                    CreateShortcutFile(smLnk, _appExePath, _installDir, _appExePath + ",0", "DroidLink 120 FPS Android Screen Mirroring & Remote Control");
                    Log("Start Menu shortcut saved: " + smLnk);
                    created.Add("Start Menu");
                }
                catch (Exception ex)
                {
                    Log("[WARN] Could not create Start Menu shortcut: " + ex.Message);
                }
            }

            return created.Count > 0 ? string.Join(" & ", created.ToArray()) + " shortcut(s) created" : "No shortcuts selected";
        }

        private async Task<bool> SetupConnectedPhoneAsync()
        {
            if (!File.Exists(_adbPath))
            {
                Log("[NOTICE] ADB engine missing; cannot scan USB yet.");
                return false;
            }

            string phoneId = "";
            bool unauthorized = false;
            var devRes = await RunProcessAsync(_adbPath, "devices", _installDir, 6000);
            foreach (string raw in devRes.Output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string l = raw.Trim();
                if (l.EndsWith("\tdevice")) { phoneId = l.Split('\t')[0].Trim(); break; }
                if (l.EndsWith("\tunauthorized")) { unauthorized = true; }
            }

            if (string.IsNullOrEmpty(phoneId))
            {
                if (unauthorized)
                {
                    Log("[NOTICE] Phone found via USB, tap 'Allow USB debugging' on your Android phone.");
                }
                else
                {
                    Log("[NOTICE] No USB phone plugged in right now (you can run '1-Click Phone Setup' anytime later).");
                }
                return false;
            }

            Log("USB Phone detected: " + phoneId);
            if (File.Exists(_apkPath))
            {
                Log("Installing Companion APK to " + phoneId + "...");
                var inst = await RunProcessAsync(_adbPath, string.Format("-s {0} install -r -d \"{1}\"", phoneId, _apkPath), _installDir, 45000);
                string instMsg = (inst.Output + " " + inst.Error).Trim();
                if (instMsg.Contains("INSTALL_FAILED_UPDATE_INCOMPATIBLE") || instMsg.Contains("INSTALL_FAILED_VERSION_DOWNGRADE"))
                {
                    Log("Migrating from old debug-signed companion build to Release-signed APK...");
                    await RunProcessAsync(_adbPath, "-s " + phoneId + " uninstall com.nothing.link.companion", _installDir, 12000);
                    inst = await RunProcessAsync(_adbPath, string.Format("-s {0} install -r \"{1}\"", phoneId, _apkPath), _installDir, 45000);
                    instMsg = (inst.Output + " " + inst.Error).Trim();
                }
                Log("APK Install: " + instMsg);
            }
            else
            {
                Log("[NOTICE] Companion APK not cached locally; skipping USB APK push.");
            }

            Log("Granting permissions & battery optimization whitelist...");
            foreach (string pkg in new[] { "com.nothing.link.companion", "com.nothing.link.companion.debug" })
            {
                await RunProcessAsync(_adbPath, "-s " + phoneId + " shell pm grant " + pkg + " android.permission.POST_NOTIFICATIONS");
                await RunProcessAsync(_adbPath, "-s " + phoneId + " shell pm grant " + pkg + " android.permission.WRITE_SECURE_SETTINGS");
                await RunProcessAsync(_adbPath, "-s " + phoneId + " shell appops set " + pkg + " WRITE_SETTINGS allow");
                await RunProcessAsync(_adbPath, "-s " + phoneId + " shell pm grant " + pkg + " moe.shizuku.manager.permission.API_V23");
                await RunProcessAsync(_adbPath, "-s " + phoneId + " shell dumpsys deviceidle whitelist +" + pkg);
            }
            await RunProcessAsync(_adbPath, "-s " + phoneId + " shell settings put secure enabled_accessibility_services com.nothing.link.companion/com.nothing.link.companion.service.NothingAccessibilityService");
            await RunProcessAsync(_adbPath, "-s " + phoneId + " shell settings put secure accessibility_enabled 1");

            Log("Starting Shizuku service dynamically...");
            string shizukuShell = "p=$(pm path moe.shizuku.privileged.api | head -n 1 | cut -d: -f2); if [ x$p != x ]; then d=$(dirname $p); if [ -f $d/lib/arm64/libshizuku.so ]; then $d/lib/arm64/libshizuku.so; elif [ -f $d/lib/arm/libshizuku.so ]; then $d/lib/arm/libshizuku.so; else sh /sdcard/Android/data/moe.shizuku.privileged.api/starter.sh; fi; else echo SHIZUKU_NOT_INSTALLED; fi";
            var shRes = await RunProcessAsync(_adbPath, "-s " + phoneId + " shell \"" + shizukuShell + "\"", _installDir, 10000);
            if (shRes.Output.Contains("SHIZUKU_NOT_INSTALLED")) Log("[NOTICE] Shizuku app not installed on phone yet.");
            else if (!string.IsNullOrEmpty(shRes.Output)) Log("Shizuku: " + shRes.Output);

            Log("Opening Wireless ADB Port 5555...");
            await RunProcessAsync(_adbPath, "-s " + phoneId + " tcpip 5555");
            await RunProcessAsync(_adbPath, "-s " + phoneId + " shell monkey -p com.nothing.link.companion -c android.intent.category.LAUNCHER 1");
            Log("Phone companion setup complete!");
            return true;
        }

        private async Task RunInstallPipelineAsync()
        {
            _isInstalling = true;
            _installSucceeded = false;
            _usbSetupDone = false;
            _cts = new CancellationTokenSource();
            CancellationToken ct = _cts.Token;

            TxtLog.Clear();
            SetRowState(DotCore, LblCore, "#555565", "Pending");
            SetRowState(DotEngine, LblEngine, "#555565", "Pending");
            SetRowState(DotApk, LblApk, "#555565", "Pending");
            SetRowState(DotFinishStep, LblFinishStep, "#555565", "Pending");
            SetOverallProgress(2, "Initializing installation...");
            SetCurrentProgress(false, 0, "Preparing folders...", "");

            try
            {
                Directory.CreateDirectory(_installDir);
                Log("Install directory: " + _installDir);

                // STEP 1: Download DroidLink core package (DroidLink.exe, core/, server/, assets/)
                SetRowState(DotCore, LblCore, "#0EA5E9", "Downloading...");
                Log("Downloading DroidLink PC runtime from GitHub...");
                string repoZipTmp = Path.Combine(Path.GetTempPath(), "droidlink_main_" + DateTime.Now.Ticks + ".zip");
                await DownloadFileWithProgressAsync(REPO_ZIP_URL, repoZipTmp, "Downloading DroidLink Core Package...", 5, 20, ct);

                SetOverallProgress(26, "Extracting DroidLink files...");
                SetCurrentProgress(true, 0, "Extracting DroidLink.exe, core scripts & web dashboard...", "");
                await Task.Run(delegate
                {
                    ExtractRepoPayloadFromZip(repoZipTmp, _installDir);
                    try { File.Delete(repoZipTmp); } catch { }
                }, ct);

                if (!File.Exists(_appExePath))
                {
                    Log("Downloading DroidLink.exe payload directly...");
                    await DownloadFileWithProgressAsync(APP_EXE_RAW_URL, _appExePath, "Downloading DroidLink.exe...", 26, 4, ct);
                }

                // Copy Setup executable into InstallDir so in-app Setup button works
                try
                {
                    string selfExe = Process.GetCurrentProcess().MainModule.FileName;
                    string dstSetup = Path.Combine(_installDir, "DroidLink-Setup.exe");
                    if (!string.IsNullOrEmpty(selfExe) &&
                        !string.Equals(Path.GetFullPath(selfExe), Path.GetFullPath(dstSetup), StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(selfExe, dstSetup, true);
                    }
                }
                catch { }

                SetRowState(DotCore, LblCore, "#10B981", "Installed OK");
                Log("DroidLink.exe, core scripts & web server installed.");

                // STEP 2: Download Scrcpy v3.3.4 & ADB
                if (!File.Exists(_adbPath) || !File.Exists(_scrcpyPath))
                {
                    SetRowState(DotEngine, LblEngine, "#38BDF8", "Downloading...");
                    Log("Downloading Portable Scrcpy v3.3.4 & ADB Engine...");
                    string scrcpyDir = Path.Combine(_installDir, "bin", "scrcpy");
                    string zipTmp = Path.Combine(Path.GetTempPath(), "scrcpy-win64-v3.3.4.zip");
                    string extTmp = Path.Combine(Path.GetTempPath(), "scrcpy_setup_" + DateTime.Now.Ticks);

                    await DownloadFileWithProgressAsync(SCRCPY_ZIP_URL, zipTmp, "Downloading Scrcpy v3.3.4 & ADB...", 30, 30, ct);

                    SetCurrentProgress(true, 0, "Extracting Scrcpy & ADB engine...", "");
                    await Task.Run(delegate
                    {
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
                    }, ct);
                    Log("Portable Scrcpy & ADB installed.");
                }
                else
                {
                    Log("Scrcpy & ADB already present in target folder.");
                }
                SetRowState(DotEngine, LblEngine, File.Exists(_adbPath) ? "#10B981" : "#EF4444", File.Exists(_adbPath) ? "Installed OK" : "Missing");

                // STEP 3: Android Companion APK + Node Server packages
                bool wantApk = (ChkDownloadApk.IsChecked == true);
                if (wantApk && !File.Exists(_apkPath))
                {
                    SetRowState(DotApk, LblApk, "#38BDF8", "Downloading APK...");
                    Log("Downloading Android Companion APK from GitHub Releases...");
                    try
                    {
                        await DownloadFileWithProgressAsync(APK_RELEASE_URL, _apkPath, "Downloading Companion APK (GitHub)...", 60, 25, ct);
                        Log("Companion APK saved: " + _apkPath);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception apkEx)
                    {
                        Log("[WARN] Could not download Companion APK right now: " + apkEx.Message);
                        Log("[TIP] Download droidlink-companion.apk separately from GitHub Releases onto your phone.");
                    }
                }
                else if (!wantApk)
                {
                    Log("Companion APK download unchecked (download separately on phone from GitHub Releases).");
                }

                if (File.Exists(Path.Combine(_serverDir, "package.json")))
                {
                    var nodeChk = await RunProcessAsync("cmd.exe", "/c node -v", _installDir, 4000);
                    if (nodeChk.ExitCode == 0)
                    {
                        SetOverallProgress(86, "Installing Cloud Web Server packages...");
                        SetCurrentProgress(true, 0, "Running npm install for Web Dashboard...", nodeChk.Output);
                        Log("Node.js " + nodeChk.Output + " detected. Installing Cloud Web Dashboard modules...");
                        await RunProcessAsync("cmd.exe", "/c npm install --no-audit --no-fund --silent", _serverDir, 60000);
                    }
                    else
                    {
                        Log("Node.js not found (optional for 5G Web Dashboard — USB/Hotspot mirroring needs no Node.js).");
                    }
                }

                if (File.Exists(_apkPath)) SetRowState(DotApk, LblApk, "#10B981", "APK Ready");
                else if (!wantApk) SetRowState(DotApk, LblApk, "#888898", "Separate APK on GitHub");
                else SetRowState(DotApk, LblApk, "#EAB308", "Download from GitHub");

                // STEP 4: Settings, Desktop Shortcut & Optional USB Setup
                SetRowState(DotFinishStep, LblFinishStep, "#38BDF8", "Finalizing...");
                SetOverallProgress(92, "Saving settings & creating shortcuts...");
                SetCurrentProgress(true, 0, "Configuring settings.ini & Desktop shortcut...", "");

                SaveSecurityToIni();
                Log("Saved Auto-Unlock configuration to settings.ini.");
                string shortcutStatus = CreateShortcuts();

                SetOverallProgress(96, "Checking USB phone connection...");
                _usbSetupDone = await SetupConnectedPhoneAsync();

                SetRowState(DotFinishStep, LblFinishStep, "#10B981", "Done");
                SetCurrentProgress(false, 100, "All installation steps finished.", "");
                SetOverallProgress(100, "Installation Complete!");

                _installSucceeded = true;

                // Populate Finish page
                LblFinalPath.Text = "Install Folder: " + _installDir;
                LblShortcutSummary.Text = "Shortcuts: " + shortcutStatus;
                if (_usbSetupDone)
                {
                    DotUsbFinish.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10B981"));
                    LblUsbFinish.Text = "Companion APK, permissions, Shizuku & Wireless ADB are already configured on your plugged-in phone!";
                    BtnSetupPhoneNow.Visibility = Visibility.Collapsed;
                }
                else
                {
                    DotUsbFinish.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EAB308"));
                    LblUsbFinish.Text = "No USB phone detected during setup. Plug in via USB anytime or grab droidlink-companion.apk from GitHub Releases.";
                    BtnSetupPhoneNow.Visibility = Visibility.Visible;
                }

                Log("=== INSTALLATION COMPLETED SUCCESSFULLY ===");
                _isInstalling = false;
                ShowPage(4);
            }
            catch (OperationCanceledException)
            {
                Log("[CANCELLED] Installation cancelled by user.");
                SetOverallProgress(0, "Installation cancelled");
                SetCurrentProgress(false, 0, "Cancelled", "");
                _isInstalling = false;
                ShowPage(2);
            }
            catch (Exception ex)
            {
                Log("[ERROR] Setup failed: " + ex.Message);
                SetCurrentProgress(false, 0, "Error: " + ex.Message, "");
                _isInstalling = false;
                BtnCancel.Content = "Close";
                MessageBox.Show("Installation failed:\n" + ex.Message, "Setup Error", MessageBoxButton.OK, MessageBoxImage.Error);
                ShowPage(2);
            }
            finally
            {
                _isInstalling = false;
                if (_cts != null) { _cts.Dispose(); _cts = null; }
            }
        }

        private void BtnBack_Click(object sender, RoutedEventArgs e)
        {
            if (_currentPage == 2) ShowPage(1);
        }

        private async void BtnNext_Click(object sender, RoutedEventArgs e)
        {
            if (_currentPage == 1)
            {
                ShowPage(2);
                return;
            }

            if (_currentPage == 2)
            {
                string rawPath = (TxtInstallPath.Text ?? "").Trim();
                if (string.IsNullOrEmpty(rawPath))
                {
                    MessageBox.Show("Please enter or browse a valid installation folder.", "Install Path Required", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                try
                {
                    rawPath = Path.GetFullPath(rawPath);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Invalid installation path:\n" + ex.Message, "Invalid Path", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                UpdatePathsFromInstallDir(rawPath);
                ShowPage(3);
                await RunInstallPipelineAsync();
                return;
            }

            if (_currentPage == 4)
            {
                if (_installSucceeded && ChkLaunchAfterFinish.IsChecked == true && File.Exists(_appExePath))
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo { FileName = _appExePath, WorkingDirectory = _installDir });
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Could not launch DroidLink:\n" + ex.Message, "Launch Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
                Close();
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            if (_isInstalling && _cts != null)
            {
                BtnCancel.IsEnabled = false;
                BtnCancel.Content = "Cancelling...";
                try { _cts.Cancel(); } catch { }
                return;
            }
            Close();
        }

        private void BtnOpenInstallDir_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (Directory.Exists(_installDir))
                    Process.Start(new ProcessStartInfo { FileName = _installDir, UseShellExecute = true });
            }
            catch { }
        }

        private void BtnOpenReleases_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = RELEASES_PAGE_URL, UseShellExecute = true });
            }
            catch { }
        }

        private async void BtnSetupPhoneNow_Click(object sender, RoutedEventArgs e)
        {
            BtnSetupPhoneNow.IsEnabled = false;
            BtnSetupPhoneNow.Content = "Checking USB...";
            bool ok = await SetupConnectedPhoneAsync();
            if (ok)
            {
                DotUsbFinish.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10B981"));
                LblUsbFinish.Text = "Phone setup complete! Companion APK, permissions, Shizuku & Wireless ADB are ready.";
                BtnSetupPhoneNow.Visibility = Visibility.Collapsed;
            }
            else
            {
                BtnSetupPhoneNow.IsEnabled = true;
                BtnSetupPhoneNow.Content = "Retry USB Phone Setup";
                MessageBox.Show(
                    "No authorized phone detected via USB.\n\nEnsure USB Debugging is enabled in Developer Options and tap 'Allow USB debugging' on your Android phone.",
                    "USB Phone Not Found",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }
    }
}
