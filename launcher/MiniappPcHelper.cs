using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace MiniappPcHelper
{
    internal static class NativeWin32
    {
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        public static void BringExistingToFront(string titlePrefix)
        {
            EnumWindows((hWnd, lParam) =>
            {
                if (!IsWindowVisible(hWnd)) return true;
                var sb = new StringBuilder(256);
                GetWindowText(hWnd, sb, sb.Capacity);
                if (sb.ToString().StartsWith(titlePrefix, StringComparison.Ordinal))
                {
                    ShowWindow(hWnd, 9); // SW_RESTORE
                    SetForegroundWindow(hWnd);
                    return false;
                }
                return true;
            }, IntPtr.Zero);
        }
    }

    internal static class PayloadManager
    {
        public const string ResourceName = "miniapp.payload.zip";

        public static string GetBaseCacheDir()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "miniapp-pc-helper"
            );
        }

        public static string GetAppDir()
        {
            return Path.Combine(GetBaseCacheDir(), "runtime-" + BuildMeta.PayloadId);
        }

        public static string GetReadyMarker(string appDir)
        {
            return Path.Combine(appDir, ".ready");
        }

        public static bool IsExtracted(string appDir)
        {
            return File.Exists(GetReadyMarker(appDir))
                && File.Exists(Path.Combine(appDir, "start-hema.ps1"))
                && File.Exists(Path.Combine(appDir, "runtime", "node.exe"))
                && File.Exists(Path.Combine(appDir, "dist", "index.js"));
        }

        public static int SmokeTest()
        {
            var required = new[]
            {
                "runtime/node.exe",
                "dist/index.js",
                "node_modules/frida/build/frida_binding.node",
                "start-hema.ps1",
                "stop-hema-debug.ps1",
                "hema-targets.json",
                "hema-watch.mjs",
                "frida/hook.js",
                "frida/config/win32/addresses.26073.json",
                "frida/config/win32/addresses.26308.json",
                "frida/config/win32/addresses.26318.json"
            };
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName))
            {
                if (stream == null) return 2;
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    foreach (var entry in archive.Entries)
                    {
                        string rel = StripRootFolder(entry.FullName);
                        if (!string.IsNullOrEmpty(rel)) found.Add(rel);
                    }
                }
            }

            foreach (var req in required)
            {
                if (!found.Contains(req)) return 3;
            }
            return 0;
        }

        public static string StripRootFolder(string fullName)
        {
            string normalized = fullName.Replace('\\', '/');
            int slash = normalized.IndexOf('/');
            if (slash < 0) return normalized;
            return normalized.Substring(slash + 1);
        }

        public static void ExtractPayload(string appDir, Action<int, string> onProgress)
        {
            string baseDir = GetBaseCacheDir();
            Directory.CreateDirectory(baseDir);

            string tempDir = Path.Combine(baseDir, "extract-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);

            try
            {
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName))
                {
                    if (stream == null)
                    {
                        throw new InvalidOperationException("内置运行环境资源缺失，请重新下载发布包。");
                    }
                    using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                    {
                        int total = Math.Max(1, archive.Entries.Count);
                        int done = 0;
                        string fullTempRoot = Path.GetFullPath(tempDir);
                        if (!fullTempRoot.EndsWith(Path.DirectorySeparatorChar.ToString()))
                        {
                            fullTempRoot += Path.DirectorySeparatorChar;
                        }

                        foreach (var entry in archive.Entries)
                        {
                            done++;
                            string rel = StripRootFolder(entry.FullName);
                            if (string.IsNullOrEmpty(rel)) continue;

                            string destPath = Path.GetFullPath(Path.Combine(tempDir, rel.Replace('/', Path.DirectorySeparatorChar)));
                            if (!destPath.StartsWith(fullTempRoot, StringComparison.OrdinalIgnoreCase))
                            {
                                throw new InvalidOperationException("检测到非法压缩包路径：" + rel);
                            }

                            if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
                            {
                                Directory.CreateDirectory(destPath);
                            }
                            else
                            {
                                string parent = Path.GetDirectoryName(destPath);
                                if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                                entry.ExtractToFile(destPath, true);
                            }

                            if (done % 12 == 0 || done == total)
                            {
                                int pct = Math.Min(99, (int)((done * 100L) / total));
                                onProgress(pct, string.Format("正在解压运行环境 ({0}%)…", pct));
                            }
                        }
                    }
                }

                File.WriteAllText(GetReadyMarker(tempDir), BuildMeta.PayloadId, Encoding.UTF8);

                if (Directory.Exists(appDir))
                {
                    try { Directory.Delete(appDir, true); }
                    catch
                    {
                        // Existing directory partially locked; move aside if possible.
                        string stale = appDir + ".old-" + Guid.NewGuid().ToString("N").Substring(0, 6);
                        Directory.Move(appDir, stale);
                    }
                }
                Directory.Move(tempDir, appDir);
                onProgress(100, "准备完成");

                // Best-effort cleanup of older runtime caches.
                CleanupOldCaches(baseDir, Path.GetFileName(appDir));
            }
            catch
            {
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
                throw;
            }
        }

        private static void CleanupOldCaches(string baseDir, string keepFolderName)
        {
            try
            {
                foreach (var pattern in new[] { "runtime-*", "extract-*" })
                {
                    foreach (var dir in Directory.GetDirectories(baseDir, pattern))
                    {
                        string name = Path.GetFileName(dir);
                        if (string.Equals(name, keepFolderName, StringComparison.OrdinalIgnoreCase)) continue;
                        try { Directory.Delete(dir, true); } catch { }
                    }
                }
            }
            catch { }
        }
    }

    internal sealed class ExtractSplashForm : Form
    {
        private readonly Label _label;
        private readonly ProgressBar _bar;
        private readonly string _appDir;
        public Exception Error { get; private set; }

        public ExtractSplashForm(string appDir, Icon appIcon)
        {
            _appDir = appDir;
            Text = "小程序电脑端助手 " + BuildMeta.AppVersion;
            if (appIcon != null) Icon = appIcon;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ControlBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            ClientSize = new Size(420, 128);

            _label = new Label
            {
                Location = new Point(22, 24),
                Size = new Size(376, 28),
                Text = "首次启动正在初始化运行环境，请稍候…"
            };
            _bar = new ProgressBar
            {
                Location = new Point(22, 62),
                Size = new Size(376, 24),
                Minimum = 0,
                Maximum = 100,
                Style = ProgressBarStyle.Continuous
            };
            Controls.Add(_label);
            Controls.Add(_bar);

            Shown += OnShownAsync;
        }

        private async void OnShownAsync(object sender, EventArgs e)
        {
            try
            {
                await Task.Run(() =>
                {
                    PayloadManager.ExtractPayload(_appDir, (pct, msg) =>
                    {
                        if (IsDisposed) return;
                        try
                        {
                            BeginInvoke((Action)(() =>
                            {
                                if (IsDisposed) return;
                                _bar.Value = Math.Max(0, Math.Min(100, pct));
                                _label.Text = msg;
                            }));
                        }
                        catch { }
                    });
                });
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                Error = ex;
                DialogResult = DialogResult.Abort;
            }
            finally
            {
                Close();
            }
        }
    }

    internal sealed class ControlPanelForm : Form
    {
        private readonly string _appDir;
        private readonly Label _status;
        private readonly Button _startBtn;
        private readonly Button _stopBtn;
        private readonly Button _logsBtn;
        private readonly System.Windows.Forms.Timer _timer;
        private bool _busy;

        public ControlPanelForm(string appDir, Icon appIcon)
        {
            _appDir = appDir;
            Text = "小程序电脑端助手 " + BuildMeta.AppVersion;
            if (appIcon != null) Icon = appIcon;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(540, 355);

            _status = new Label
            {
                Location = new Point(22, 18),
                Size = new Size(496, 60),
                Font = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.DarkSlateGray,
                Text = "正在检测当前运行状态…"
            };

            var help = new Label
            {
                Location = new Point(22, 86),
                Size = new Size(496, 114),
                Text =
                    "使用步骤：\r\n" +
                    "1. 登录官方电脑微信，进入“发现 → 小程序”列表。\r\n" +
                    "2. 点击下方“启动 / 修复”，然后打开盒马鲜生、超盒算 NB 或山姆会员商店。\r\n" +
                    "3. 若首次仍被挡住，点小程序右上角“…” → “重新进入小程序”。\r\n" +
                    "多个目标一次只开一个；切换目标前请先用右上角圆形按钮关闭当前目标。"
            };

            _startBtn = new Button
            {
                Text = "启动 / 修复",
                Location = new Point(22, 212),
                Size = new Size(156, 42)
            };
            _stopBtn = new Button
            {
                Text = "停止辅助",
                Location = new Point(192, 212),
                Size = new Size(134, 42)
            };
            _logsBtn = new Button
            {
                Text = "打开日志目录",
                Location = new Point(340, 212),
                Size = new Size(178, 42)
            };

            var note = new Label
            {
                Location = new Point(22, 268),
                Size = new Size(496, 42),
                ForeColor = Color.DimGray,
                Text = "修复可能关闭当前调试中的目标小程序窗口，之后重新进入即可。\r\n关闭此窗口不会停止后台辅助；需要停止时请点击“停止辅助”。"
            };

            var openDirLink = new LinkLabel
            {
                Location = new Point(22, 320),
                AutoSize = true,
                Text = "查看运行目录"
            };
            openDirLink.LinkClicked += (s, e) => OpenFolder(_appDir);

            var versionLabel = new Label
            {
                Location = new Point(260, 320),
                Size = new Size(258, 22),
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Color.Gray,
                Text = "已验证 WMPF：26073 / 26308 / 26318"
            };

            _startBtn.Click += async (s, e) => await RunHelperScriptAsync("start-hema.ps1", "-Repair", "正在启动 / 修复，请稍候…", "启动未完成");
            _stopBtn.Click += async (s, e) => await RunHelperScriptAsync("stop-hema-debug.ps1", "", "正在停止辅助程序…", "停止未完成");
            _logsBtn.Click += (s, e) => OpenFolder(Path.Combine(_appDir, "logs"));

            Controls.AddRange(new Control[] { _status, help, _startBtn, _stopBtn, _logsBtn, note, openDirLink, versionLabel });

            _timer = new System.Windows.Forms.Timer { Interval = 3000 };
            _timer.Tick += (s, e) => RefreshStatus();

            Shown += (s, e) =>
            {
                Activate();
                RefreshStatus();
                _timer.Start();
            };
            FormClosed += (s, e) =>
            {
                _timer.Stop();
                _timer.Dispose();
            };
        }

        private static void OpenFolder(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
                Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "无法打开目录", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static bool IsLocalPortListening(int port)
        {
            try
            {
                var listeners = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
                foreach (var ep in listeners)
                {
                    if (ep.Port == port && (IPAddress.Loopback.Equals(ep.Address) || IPAddress.Any.Equals(ep.Address)))
                    {
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static bool IsNodeProcessAlive(int pid)
        {
            if (pid <= 0) return false;
            try
            {
                using (var proc = Process.GetProcessById(pid))
                {
                    return !proc.HasExited && string.Equals(proc.ProcessName, "node", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
                return false;
            }
        }

        private void RefreshStatus()
        {
            if (_busy || IsDisposed) return;
            try
            {
                if (!IsLocalPortListening(62000))
                {
                    SetStatus("辅助程序未运行。请点击“启动 / 修复”。", Color.DarkSlateGray);
                    return;
                }

                string statePath = Path.Combine(_appDir, "hema-watch-status.json");
                if (!File.Exists(statePath))
                {
                    SetStatus("调试端口已监听，但未找到当前状态文件。可点击“启动 / 修复”。", Color.DarkOrange);
                    return;
                }

                var serializer = new JavaScriptSerializer();
                var data = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(statePath, Encoding.UTF8));
                int pid = data != null && data.ContainsKey("pid") ? Convert.ToInt32(data["pid"]) : 0;
                string state = data != null && data.ContainsKey("state") && data["state"] != null ? data["state"].ToString() : "";
                string name = data != null && data.ContainsKey("name") && data["name"] != null ? data["name"].ToString() : "";

                if (!IsNodeProcessAlive(pid))
                {
                    SetStatus("自动放行程序未运行或端口被其他实例占用。请点击“启动 / 修复”。", Color.DarkOrange);
                    return;
                }

                switch (state)
                {
                    case "patched":
                        SetStatus("已放行：" + name + "。若页面仍受限，请选“重新进入小程序”。", Color.DarkGreen);
                        break;
                    case "patch_failed":
                        SetStatus("本次放行失败。可尝试点击“启动 / 修复”；仍失败请查看日志。", Color.DarkRed);
                        break;
                    case "unsupported_module_signature":
                        SetStatus("小程序代码签名已变化，需要更新适配。", Color.DarkRed);
                        break;
                    default:
                        SetStatus("辅助已启动，等待目标小程序连接（盒马 / NB / 山姆）。", Color.FromArgb(12, 108, 186));
                        break;
                }
            }
            catch (Exception ex)
            {
                SetStatus("读取状态异常：" + ex.Message, Color.DarkRed);
            }
        }

        private void SetStatus(string text, Color color)
        {
            _status.Text = text;
            _status.ForeColor = color;
        }

        private async Task RunHelperScriptAsync(string scriptName, string extraArgs, string progressText, string errorTitle)
        {
            if (_busy) return;
            _busy = true;
            _startBtn.Enabled = false;
            _stopBtn.Enabled = false;
            SetStatus(progressText, Color.DarkSlateGray);

            string tempLog = Path.Combine(Path.GetTempPath(), "miniapp-pc-helper-" + Guid.NewGuid().ToString("N") + ".log");
            try
            {
                string scriptPath = Path.Combine(_appDir, scriptName);
                string psPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");
                string safeScript = scriptPath.Replace("'", "''");
                string safeLog = tempLog.Replace("'", "''");
                string psCmd =
                    "try { & '" + safeScript + "' " + extraArgs + " | Out-File -LiteralPath '" + safeLog + "' -Encoding UTF8 } " +
                    "catch { ($_ | Out-String) | Out-File -LiteralPath '" + safeLog + "' -Encoding UTF8 -Append; exit 1 }";

                int exitCode = await Task.Run(() =>
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = psPath,
                        Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"" + psCmd.Replace("\"", "\\\"") + "\"",
                        WorkingDirectory = _appDir,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = false,
                        RedirectStandardError = false
                    };
                    using (var proc = Process.Start(psi))
                    {
                        if (!proc.WaitForExit(45000))
                        {
                            try { proc.Kill(); } catch { }
                            return -1;
                        }
                        return proc.ExitCode;
                    }
                });

                if (exitCode != 0)
                {
                    string detail = File.Exists(tempLog) ? File.ReadAllText(tempLog, Encoding.UTF8).Trim() : "";
                    if (string.IsNullOrWhiteSpace(detail))
                    {
                        detail = exitCode == -1 ? "操作超时（超过 45 秒），请打开日志目录查看详情。" : ("脚本返回退出码 " + exitCode);
                    }
                    MessageBox.Show(this, detail, errorTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, errorTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                try { if (File.Exists(tempLog)) File.Delete(tempLog); } catch { }
                _busy = false;
                _startBtn.Enabled = true;
                _stopBtn.Enabled = true;
                RefreshStatus();
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args != null && args.Length > 0 && string.Equals(args[0], "--smoke-test", StringComparison.OrdinalIgnoreCase))
            {
                return PayloadManager.SmokeTest();
            }

            try { NativeWin32.SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool created;
            using (var mutex = new Mutex(true, "Local\\HemaDesktopControlPanel", out created))
            {
                if (!created)
                {
                    NativeWin32.BringExistingToFront("小程序电脑端助手");
                    return 0;
                }

                Icon appIcon = null;
                try { appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

                string appDir = PayloadManager.GetAppDir();
                if (!PayloadManager.IsExtracted(appDir))
                {
                    using (var splash = new ExtractSplashForm(appDir, appIcon))
                    {
                        var res = splash.ShowDialog();
                        if (res != DialogResult.OK)
                        {
                            string msg = splash.Error != null ? splash.Error.Message : "初始化被取消。";
                            MessageBox.Show(msg, "初始化失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return 1;
                        }
                    }
                }

                Application.Run(new ControlPanelForm(appDir, appIcon));
                try { mutex.ReleaseMutex(); } catch { }
                return 0;
            }
        }
    }
}
