using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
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

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int RegisterWindowMessage(string lpString);

        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

        public static readonly IntPtr HWND_BROADCAST = (IntPtr)0xffff;
        public static readonly int ShowMainWindowMessage = RegisterWindowMessage("MiniappPcHelper_ShowMainWindow_v1");

        public static void NotifyExistingInstance()
        {
            if (ShowMainWindowMessage != 0)
            {
                PostMessage(HWND_BROADCAST, ShowMainWindowMessage, IntPtr.Zero, IntPtr.Zero);
            }
            BringExistingToFront("小程序电脑端助手");
        }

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

    internal static class UiHelpers
    {
        public const string LogoResourceName = "miniapp.logo.png";

        public static Image LoadEmbeddedLogo(Icon fallbackIcon)
        {
            try
            {
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(LogoResourceName))
                {
                    if (stream != null)
                    {
                        using (var loaded = Image.FromStream(stream))
                        {
                            return new Bitmap(loaded);
                        }
                    }
                }
            }
            catch { }

            if (fallbackIcon != null)
            {
                try { return fallbackIcon.ToBitmap(); } catch { }
            }
            return null;
        }

        public static GraphicsPath CreateRoundedRectPath(RectangleF bounds, float radius)
        {
            var path = new GraphicsPath();
            float r = Math.Max(0f, Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2f));
            if (r <= 0.5f)
            {
                path.AddRectangle(bounds);
                return path;
            }
            float d = r * 2f;
            path.AddArc(bounds.X, bounds.Y, d, d, 180f, 90f);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270f, 90f);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0f, 90f);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static void ConfigureHighQuality(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }
    }

    internal sealed class ModernButton : Control
    {
        private bool _hover;
        private bool _pressed;
        private bool _isPrimary;
        private float _dpiScale = 1f;

        public ModernButton(bool isPrimary, float dpiScale)
        {
            _isPrimary = isPrimary;
            _dpiScale = dpiScale;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.Selectable
                | ControlStyles.SupportsTransparentBackColor,
                true
            );
            TabStop = true;
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
            Font = new Font("Microsoft YaHei UI", 9.5f, isPrimary ? FontStyle.Bold : FontStyle.Regular);
        }

        private int Scale(int px)
        {
            return (int)Math.Round(px * _dpiScale);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            if (!Enabled)
            {
                _hover = false;
                _pressed = false;
                Cursor = Cursors.Default;
            }
            else
            {
                Cursor = Cursors.Hand;
            }
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (Enabled) { _hover = true; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            _pressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (Enabled && e.Button == MouseButtons.Left)
            {
                Focus();
                _pressed = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_pressed)
            {
                _pressed = false;
                Invalidate();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiHelpers.ConfigureHighQuality(e.Graphics);

            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            float radius = Scale(10);

            using (var path = UiHelpers.CreateRoundedRectPath(rect, radius))
            {
                if (_isPrimary)
                {
                    Color topColor;
                    Color bottomColor;
                    if (!Enabled)
                    {
                        topColor = Color.FromArgb(147, 197, 253);
                        bottomColor = Color.FromArgb(147, 197, 253);
                    }
                    else if (_pressed)
                    {
                        topColor = Color.FromArgb(30, 58, 138);
                        bottomColor = Color.FromArgb(30, 64, 175);
                    }
                    else if (_hover)
                    {
                        topColor = Color.FromArgb(29, 78, 216);
                        bottomColor = Color.FromArgb(30, 64, 175);
                    }
                    else
                    {
                        topColor = Color.FromArgb(37, 99, 235);
                        bottomColor = Color.FromArgb(29, 78, 216);
                    }

                    using (var brush = new LinearGradientBrush(rect, topColor, bottomColor, LinearGradientMode.Vertical))
                    {
                        e.Graphics.FillPath(brush, path);
                    }

                    if (Focused && Enabled)
                    {
                        using (var focusPen = new Pen(Color.FromArgb(191, 219, 254), 1.5f))
                        {
                            e.Graphics.DrawPath(focusPen, path);
                        }
                    }
                }
                else
                {
                    Color fillColor;
                    Color borderColor;
                    if (!Enabled)
                    {
                        fillColor = Color.FromArgb(248, 250, 252);
                        borderColor = Color.FromArgb(226, 232, 240);
                    }
                    else if (_pressed)
                    {
                        fillColor = Color.FromArgb(226, 232, 240);
                        borderColor = Color.FromArgb(148, 163, 184);
                    }
                    else if (_hover)
                    {
                        fillColor = Color.FromArgb(241, 245, 249);
                        borderColor = Color.FromArgb(148, 163, 184);
                    }
                    else
                    {
                        fillColor = Color.White;
                        borderColor = Color.FromArgb(203, 213, 225);
                    }

                    using (var brush = new SolidBrush(fillColor))
                    {
                        e.Graphics.FillPath(brush, path);
                    }
                    using (var pen = new Pen(Focused && Enabled ? Color.FromArgb(37, 99, 235) : borderColor, 1f))
                    {
                        e.Graphics.DrawPath(pen, path);
                    }
                }

                Color textColor = _isPrimary
                    ? Color.White
                    : (Enabled ? Color.FromArgb(51, 65, 85) : Color.FromArgb(148, 163, 184));

                using (var textBrush = new SolidBrush(textColor))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    e.Graphics.DrawString(Text, Font, textBrush, rect, sf);
                }
            }
        }
    }

    internal sealed class StatusPillControl : Control
    {
        private Color _pillBack = Color.FromArgb(226, 232, 240);
        private Color _pillText = Color.FromArgb(71, 85, 105);
        private Color _dotColor = Color.FromArgb(148, 163, 184);
        private float _dpiScale = 1f;

        public StatusPillControl(float dpiScale)
        {
            _dpiScale = dpiScale;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.SupportsTransparentBackColor,
                true
            );
            BackColor = Color.Transparent;
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
        }

        private int Scale(int px)
        {
            return (int)Math.Round(px * _dpiScale);
        }

        public void SetState(string text, Color pillBack, Color pillText, Color dotColor)
        {
            Text = text;
            _pillBack = pillBack;
            _pillText = pillText;
            _dotColor = dotColor;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiHelpers.ConfigureHighQuality(e.Graphics);

            var rect = new RectangleF(0f, 0f, Width - 1f, Height - 1f);
            using (var path = UiHelpers.CreateRoundedRectPath(rect, Scale(11)))
            using (var backBrush = new SolidBrush(_pillBack))
            {
                e.Graphics.FillPath(backBrush, path);
            }

            float dotSize = Scale(9);
            float dotX = Scale(13);
            float dotY = (Height - dotSize) / 2f;
            using (var dotBrush = new SolidBrush(_dotColor))
            {
                e.Graphics.FillEllipse(dotBrush, dotX, dotY, dotSize, dotSize);
            }

            float textLeft = dotX + dotSize + Scale(9);
            var textRect = new RectangleF(textLeft, 0f, Math.Max(10f, Width - textLeft - Scale(10)), Height);
            using (var textBrush = new SolidBrush(_pillText))
            using (var sf = new StringFormat
            {
                Alignment = StringAlignment.Near,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            })
            {
                e.Graphics.DrawString(Text ?? "", Font, textBrush, textRect, sf);
            }
        }
    }

    internal sealed class TargetRowControl : Control
    {
        private bool _active;
        private readonly float _dpiScale;
        private readonly Font _boldFont;
        private readonly Font _badgeFont;

        public TargetRowControl(string targetName, float dpiScale)
        {
            _dpiScale = dpiScale;
            Text = targetName;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.SupportsTransparentBackColor,
                true
            );
            BackColor = Color.Transparent;
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
            _boldFont = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            _badgeFont = new Font("Microsoft YaHei UI", 7.8f, FontStyle.Bold);
        }

        private int Scale(int px)
        {
            return (int)Math.Round(px * _dpiScale);
        }

        public void SetActive(bool active)
        {
            if (_active != active)
            {
                _active = active;
                Invalidate();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _boldFont.Dispose();
                _badgeFont.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiHelpers.ConfigureHighQuality(e.Graphics);

            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = UiHelpers.CreateRoundedRectPath(rect, Scale(10)))
            {
                Color bg = _active ? Color.White : Color.FromArgb(238, 243, 249);
                using (var backBrush = new SolidBrush(bg))
                {
                    e.Graphics.FillPath(backBrush, path);
                }
                if (_active)
                {
                    using (var borderPen = new Pen(Color.FromArgb(203, 213, 225), 1f))
                    {
                        e.Graphics.DrawPath(borderPen, path);
                    }
                }
            }

            float dotSize = Scale(8);
            float dotX = Scale(14);
            float dotY = (Height - dotSize) / 2f;
            using (var dotBrush = new SolidBrush(_active ? Color.FromArgb(16, 185, 129) : Color.FromArgb(203, 213, 225)))
            {
                e.Graphics.FillEllipse(dotBrush, dotX, dotY, dotSize, dotSize);
            }

            int badgeWidth = _active ? Scale(54) : 0;
            float textLeft = dotX + dotSize + Scale(10);
            float textWidth = Math.Max(10f, Width - textLeft - badgeWidth - Scale(12));
            var textRect = new RectangleF(textLeft, 0f, textWidth, Height);
            using (var textBrush = new SolidBrush(_active ? Color.FromArgb(15, 23, 42) : Color.FromArgb(71, 85, 105)))
            using (var sf = new StringFormat
            {
                Alignment = StringAlignment.Near,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            })
            {
                e.Graphics.DrawString(Text ?? "", _active ? _boldFont : Font, textBrush, textRect, sf);
            }

            if (_active)
            {
                float bw = Scale(48);
                float bh = Scale(22);
                var badgeRect = new RectangleF(Width - bw - Scale(10), (Height - bh) / 2f, bw, bh);
                using (var badgePath = UiHelpers.CreateRoundedRectPath(badgeRect, bh / 2f))
                using (var badgeFill = new SolidBrush(Color.FromArgb(236, 253, 245)))
                using (var badgeBrush = new SolidBrush(Color.FromArgb(4, 120, 87)))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    e.Graphics.FillPath(badgeFill, badgePath);
                    e.Graphics.DrawString("使用中", _badgeFont, badgeBrush, badgeRect, sf);
                }
            }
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
                                onProgress(pct, string.Format("正在初始化运行环境 ({0}%)…", pct));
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
                        string stale = appDir + ".old-" + Guid.NewGuid().ToString("N").Substring(0, 6);
                        Directory.Move(appDir, stale);
                    }
                }
                Directory.Move(tempDir, appDir);
                onProgress(100, "准备完成");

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
        private readonly string _appDir;
        private readonly Image _logoImage;
        private string _message = "首次启动正在准备运行环境，请稍候…";
        private int _percent = 5;
        private float _dpiScale = 1f;
        public Exception Error { get; private set; }

        public ExtractSplashForm(string appDir, Icon appIcon)
        {
            _appDir = appDir;
            _logoImage = UiHelpers.LoadEmbeddedLogo(appIcon);

            Text = "小程序电脑端助手 " + BuildMeta.AppVersion;
            if (appIcon != null) Icon = appIcon;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            ControlBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            BackColor = Color.White;
            Font = new Font("Microsoft YaHei UI", 9.5f);

            using (var g = CreateGraphics())
            {
                _dpiScale = Math.Max(1f, g.DpiX / 96f);
            }
            ClientSize = new Size(S(440), S(148));

            Shown += OnShownAsync;
            FormClosed += (s, e) =>
            {
                if (_logoImage != null) _logoImage.Dispose();
            };
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _dpiScale);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            UiHelpers.ConfigureHighQuality(e.Graphics);

            if (_logoImage != null)
            {
                e.Graphics.DrawImage(_logoImage, new Rectangle(S(24), S(24), S(42), S(42)));
            }

            using (var titleFont = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold))
            using (var subFont = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular))
            using (var titleBrush = new SolidBrush(Color.FromArgb(15, 23, 42)))
            using (var subBrush = new SolidBrush(Color.FromArgb(100, 116, 139)))
            {
                e.Graphics.DrawString("小程序电脑端助手", titleFont, titleBrush, new PointF(S(78), S(24)));
                e.Graphics.DrawString(_message, subFont, subBrush, new PointF(S(78), S(48)));
            }

            var trackRect = new RectangleF(S(24), S(96), S(392), S(12));
            using (var trackPath = UiHelpers.CreateRoundedRectPath(trackRect, S(6)))
            using (var trackBrush = new SolidBrush(Color.FromArgb(226, 232, 240)))
            {
                e.Graphics.FillPath(trackBrush, trackPath);
            }

            float fillWidth = Math.Max(S(14), trackRect.Width * Math.Max(0, Math.Min(100, _percent)) / 100f);
            var fillRect = new RectangleF(trackRect.X, trackRect.Y, fillWidth, trackRect.Height);
            using (var fillPath = UiHelpers.CreateRoundedRectPath(fillRect, S(6)))
            using (var fillBrush = new LinearGradientBrush(fillRect, Color.FromArgb(37, 99, 235), Color.FromArgb(14, 165, 233), LinearGradientMode.Horizontal))
            {
                e.Graphics.FillPath(fillBrush, fillPath);
            }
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
                                _percent = Math.Max(0, Math.Min(100, pct));
                                _message = msg;
                                Invalidate();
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
        private readonly Image _logoImage;
        private readonly float _dpiScale = 1f;
        private readonly StatusPillControl _statusPill;
        private readonly TargetRowControl[] _targetRows;
        private readonly string[] _targetNames = new[] { "盒马鲜生", "超盒算 NB", "山姆会员商店" };
        private readonly ModernButton _startBtn;
        private readonly ModernButton _stopBtn;
        private readonly ModernButton _logsBtn;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly NotifyIcon _trayIcon;
        private readonly ContextMenuStrip _trayMenu;
        private readonly ToolStripMenuItem _trayStatusItem;
        private readonly ToolStripMenuItem _trayShowItem;
        private readonly ToolStripMenuItem _trayStartItem;
        private readonly ToolStripMenuItem _trayStopItem;
        private readonly ToolStripMenuItem _trayExitItem;
        private string _hintMessage = "正在检测当前运行状态，请稍候…";
        private bool _busy;
        private bool _allowClose;
        private bool _trayTipShown;
        private bool _helperRunning;

        public ControlPanelForm(string appDir, Icon appIcon)
        {
            _appDir = appDir;
            _logoImage = UiHelpers.LoadEmbeddedLogo(appIcon);

            Text = "小程序电脑端助手 " + BuildMeta.AppVersion;
            if (appIcon != null) Icon = appIcon;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;

            using (var g = CreateGraphics())
            {
                _dpiScale = Math.Max(1f, g.DpiX / 96f);
            }
            ClientSize = new Size(S(740), S(456));

            // Left sidebar: Status pill + target rows
            _statusPill = new StatusPillControl(_dpiScale)
            {
                Location = new Point(S(24), S(94)),
                Size = new Size(S(220), S(40))
            };
            _statusPill.SetState("正在检测状态…", Color.FromArgb(226, 232, 240), Color.FromArgb(71, 85, 105), Color.FromArgb(148, 163, 184));
            Controls.Add(_statusPill);

            _targetRows = new TargetRowControl[_targetNames.Length];
            int[] rowY = new[] { 182, 234, 286 };
            for (int i = 0; i < _targetNames.Length; i++)
            {
                var row = new TargetRowControl(_targetNames[i], _dpiScale)
                {
                    Location = new Point(S(24), S(rowY[i])),
                    Size = new Size(S(220), S(42))
                };
                _targetRows[i] = row;
                Controls.Add(row);
            }

            // Right workspace: Action buttons + Footer link
            _startBtn = new ModernButton(true, _dpiScale)
            {
                Text = "启动 / 修复",
                Location = new Point(S(296), S(334)),
                Size = new Size(S(164), S(44))
            };
            _stopBtn = new ModernButton(false, _dpiScale)
            {
                Text = "停止辅助",
                Location = new Point(S(472), S(334)),
                Size = new Size(S(112), S(44))
            };
            _logsBtn = new ModernButton(false, _dpiScale)
            {
                Text = "打开日志目录",
                Location = new Point(S(596), S(334)),
                Size = new Size(S(116), S(44))
            };

            var openDirLink = new LinkLabel
            {
                Location = new Point(S(296), S(408)),
                AutoSize = true,
                Text = "查看运行目录",
                Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular),
                LinkColor = Color.FromArgb(37, 99, 235),
                ActiveLinkColor = Color.FromArgb(29, 78, 216),
                VisitedLinkColor = Color.FromArgb(37, 99, 235),
                LinkBehavior = LinkBehavior.HoverUnderline,
                BackColor = Color.White
            };
            openDirLink.LinkClicked += (s, e) => OpenFolder(_appDir);

            _startBtn.Click += async (s, e) => await RunHelperScriptAsync("start-hema.ps1", "-Repair", "正在启动 / 修复…", "启动未完成");
            _stopBtn.Click += async (s, e) => await RunHelperScriptAsync("stop-hema-debug.ps1", "", "正在停止辅助…", "停止未完成");
            _logsBtn.Click += (s, e) => OpenFolder(Path.Combine(_appDir, "logs"));

            Controls.AddRange(new Control[] { _startBtn, _stopBtn, _logsBtn, openDirLink });

            _trayMenu = new ContextMenuStrip();
            _trayMenu.Font = new Font("Microsoft YaHei UI", 9f);
            _trayStatusItem = new ToolStripMenuItem("状态：正在检测…") { Enabled = false };
            _trayShowItem = new ToolStripMenuItem("打开主窗口");
            _trayShowItem.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            _trayShowItem.Click += (s, e) => RestoreFromTray();
            _trayStartItem = new ToolStripMenuItem("启动 / 修复");
            _trayStartItem.Click += async (s, e) => await RunHelperScriptAsync("start-hema.ps1", "-Repair", "正在启动 / 修复…", "启动未完成", false);
            _trayStopItem = new ToolStripMenuItem("停止辅助");
            _trayStopItem.Click += async (s, e) => await RunHelperScriptAsync("stop-hema-debug.ps1", "", "正在停止辅助…", "停止未完成", false);
            _trayExitItem = new ToolStripMenuItem("停止辅助并退出");
            _trayExitItem.Click += async (s, e) => await ExitAndStopAsync();

            _trayMenu.Items.AddRange(new ToolStripItem[]
            {
                _trayStatusItem,
                new ToolStripSeparator(),
                _trayShowItem,
                _trayStartItem,
                _trayStopItem,
                new ToolStripSeparator(),
                _trayExitItem
            });

            _trayIcon = new NotifyIcon
            {
                Icon = appIcon ?? SystemIcons.Application,
                Text = "小程序电脑端助手",
                ContextMenuStrip = _trayMenu,
                Visible = true
            };
            _trayIcon.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    RestoreFromTray();
                }
            };

            _timer = new System.Windows.Forms.Timer { Interval = 3000 };
            _timer.Tick += (s, e) => RefreshStatus();

            Shown += (s, e) =>
            {
                Activate();
                RefreshStatus();
                _timer.Start();
            };
            FormClosing += (s, e) =>
            {
                if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    Hide();
                    if (!_trayTipShown)
                    {
                        _trayTipShown = true;
                        string tipText = _helperRunning
                            ? "后台辅助继续运行；点击托盘图标可重新打开，右键可停止辅助或退出。"
                            : "已最小化到系统托盘；点击托盘图标可重新打开，右键可随时退出。";
                        _trayIcon.ShowBalloonTip(2500, "小程序电脑端助手已最小化到托盘", tipText, ToolTipIcon.Info);
                    }
                }
            };
            FormClosed += (s, e) =>
            {
                _timer.Stop();
                _timer.Dispose();
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
                if (_trayMenu != null)
                {
                    _trayMenu.Dispose();
                }
                if (_logoImage != null) _logoImage.Dispose();
            };
        }

        protected override void WndProc(ref Message m)
        {
            if (NativeWin32.ShowMainWindowMessage != 0 && m.Msg == NativeWin32.ShowMainWindowMessage)
            {
                RestoreFromTray();
                return;
            }
            base.WndProc(ref m);
        }

        private void RestoreFromTray()
        {
            if (IsDisposed) return;
            if (!Visible)
            {
                Show();
            }
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            Activate();
            BringToFront();
            NativeWin32.SetForegroundWindow(Handle);
            RefreshStatus();
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _dpiScale);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            UiHelpers.ConfigureHighQuality(e.Graphics);

            int sidebarWidth = S(268);

            // 1. Left sidebar surface & divider
            using (var sideBrush = new SolidBrush(Color.FromArgb(244, 247, 251)))
            {
                e.Graphics.FillRectangle(sideBrush, 0, 0, sidebarWidth, ClientSize.Height);
            }
            using (var divPen = new Pen(Color.FromArgb(226, 232, 240), 1f))
            {
                e.Graphics.DrawLine(divPen, sidebarWidth - 1, 0, sidebarWidth - 1, ClientSize.Height);
            }

            // 2. Brand lockup (Logo 2 + title + friendly version)
            if (_logoImage != null)
            {
                e.Graphics.DrawImage(_logoImage, new Rectangle(S(24), S(26), S(44), S(44)));
            }
            using (var brandFont = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold))
            using (var verFont = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular))
            using (var darkBrush = new SolidBrush(Color.FromArgb(15, 23, 42)))
            using (var mutedBrush = new SolidBrush(Color.FromArgb(100, 116, 139)))
            {
                e.Graphics.DrawString("小程序电脑端助手", brandFont, darkBrush, new PointF(S(78), S(27)));
                e.Graphics.DrawString("桌面版 · " + BuildMeta.AppVersion, verFont, mutedBrush, new PointF(S(79), S(51)));

                // Section label above targets
                e.Graphics.DrawString("支持的小程序", verFont, mutedBrush, new PointF(S(26), S(156)));

                // Sidebar bottom divider & clean non-technical footer
                using (var footLinePen = new Pen(Color.FromArgb(226, 232, 240), 1f))
                {
                    e.Graphics.DrawLine(footLinePen, S(24), S(396), S(244), S(396));
                }
                e.Graphics.DrawString("仅作用于以上小程序 · 不修改微信", verFont, mutedBrush, new PointF(S(24), S(412)));
            }

            // 3. Right workspace: Friendly status hint card
            var hintRect = new RectangleF(S(296), S(26), S(416), S(78));
            using (var hintPath = UiHelpers.CreateRoundedRectPath(hintRect, S(12)))
            using (var cardFill = new SolidBrush(Color.FromArgb(248, 250, 252)))
            using (var cardBorder = new Pen(Color.FromArgb(226, 232, 240), 1f))
            {
                e.Graphics.FillPath(cardFill, hintPath);
                e.Graphics.DrawPath(cardBorder, hintPath);
            }
            var hintTextRect = new RectangleF(S(314), S(36), S(380), S(58));
            using (var hintFont = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular))
            using (var hintBrush = new SolidBrush(Color.FromArgb(71, 85, 105)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
            {
                e.Graphics.DrawString(_hintMessage, hintFont, hintBrush, hintTextRect, sf);
            }

            // 4. Right workspace: Spacious 3-step guide card
            var guideRect = new RectangleF(S(296), S(122), S(416), S(190));
            using (var guidePath = UiHelpers.CreateRoundedRectPath(guideRect, S(12)))
            using (var cardFill = new SolidBrush(Color.FromArgb(248, 250, 252)))
            using (var cardBorder = new Pen(Color.FromArgb(226, 232, 240), 1f))
            {
                e.Graphics.FillPath(cardFill, guidePath);
                e.Graphics.DrawPath(cardBorder, guidePath);
            }

            using (var headerFont = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold))
            using (var badgeFont = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold))
            using (var stepFont = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular))
            using (var headerBrush = new SolidBrush(Color.FromArgb(15, 23, 42)))
            using (var badgeFill = new SolidBrush(Color.FromArgb(219, 234, 254)))
            using (var badgeTextBrush = new SolidBrush(Color.FromArgb(29, 78, 216)))
            using (var stepBrush = new SolidBrush(Color.FromArgb(51, 65, 85)))
            using (var centerSf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                e.Graphics.DrawString("使用步骤", headerFont, headerBrush, new PointF(S(314), S(140)));

                string[] steps = new[]
                {
                    "登录电脑微信，进入「发现 → 小程序」列表。",
                    "点击下方「启动 / 修复」，随后打开要用的小程序。",
                    "一次只开一个目标，切换前请先点右上角关闭当前窗口。"
                };
                int[] stepY = new[] { 178, 222, 266 };
                float badgeSize = S(20);
                for (int i = 0; i < steps.Length; i++)
                {
                    var circleRect = new RectangleF(S(314), S(stepY[i]) + S(1), badgeSize, badgeSize);
                    e.Graphics.FillEllipse(badgeFill, circleRect);
                    e.Graphics.DrawString((i + 1).ToString(), badgeFont, badgeTextBrush, circleRect, centerSf);
                    e.Graphics.DrawString(steps[i], stepFont, stepBrush, new RectangleF(S(344), S(stepY[i]), S(354), S(38)));
                }
            }

            // 5. Right workspace bottom right note
            using (var noteFont = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular))
            using (var noteBrush = new SolidBrush(Color.FromArgb(100, 116, 139)))
            using (var rightSf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Near })
            {
                e.Graphics.DrawString("关闭窗口将最小化到右下角托盘", noteFont, noteBrush, new RectangleF(S(460), S(408), S(252), S(24)), rightSf);
            }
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

        private void UpdateActiveTarget(string activeName)
        {
            for (int i = 0; i < _targetNames.Length; i++)
            {
                bool match = !string.IsNullOrEmpty(activeName)
                    && string.Equals(_targetNames[i], activeName, StringComparison.OrdinalIgnoreCase);
                _targetRows[i].SetActive(match);
            }
        }

        private void SetUiState(string pillText, Color pillBack, Color pillFore, Color dotColor, string hint, string activeTarget)
        {
            _statusPill.SetState(pillText, pillBack, pillFore, dotColor);
            UpdateActiveTarget(activeTarget);
            if (!string.Equals(_hintMessage, hint, StringComparison.Ordinal))
            {
                _hintMessage = hint;
                Invalidate(new Rectangle(S(294), S(24), S(420), S(82)));
            }
            if (_trayStatusItem != null)
            {
                _trayStatusItem.Text = "状态：" + pillText;
            }
            if (_trayExitItem != null)
            {
                _trayExitItem.Text = _helperRunning ? "停止辅助并退出" : "退出助手";
            }
            if (_trayIcon != null)
            {
                string tip = "小程序电脑端助手 · " + pillText;
                if (tip.Length > 63) tip = tip.Substring(0, 62) + "…";
                _trayIcon.Text = tip;
            }
        }

        private void RefreshStatus()
        {
            if (_busy || IsDisposed) return;
            try
            {
                if (!IsLocalPortListening(62000))
                {
                    _helperRunning = false;
                    SetUiState(
                        "尚未启动",
                        Color.FromArgb(226, 232, 240),
                        Color.FromArgb(71, 85, 105),
                        Color.FromArgb(148, 163, 184),
                        "请先登录电脑微信并停留在小程序列表，再点击下方「启动 / 修复」开启辅助。",
                        null
                    );
                    return;
                }

                _helperRunning = true;

                string statePath = Path.Combine(_appDir, "hema-watch-status.json");
                if (!File.Exists(statePath))
                {
                    SetUiState(
                        "检测到旧实例运行中",
                        Color.FromArgb(254, 243, 199),
                        Color.FromArgb(180, 83, 9),
                        Color.FromArgb(245, 158, 11),
                        "后台已有运行中的旧版辅助，建议点击下方「启动 / 修复」切换到当前版本。",
                        null
                    );
                    return;
                }

                var serializer = new JavaScriptSerializer();
                var data = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(statePath, Encoding.UTF8));
                int pid = data != null && data.ContainsKey("pid") ? Convert.ToInt32(data["pid"]) : 0;
                string state = data != null && data.ContainsKey("state") && data["state"] != null ? data["state"].ToString() : "";
                string name = data != null && data.ContainsKey("name") && data["name"] != null ? data["name"].ToString() : "";

                if (!IsNodeProcessAlive(pid))
                {
                    SetUiState(
                        "后台需要修复",
                        Color.FromArgb(254, 243, 199),
                        Color.FromArgb(180, 83, 9),
                        Color.FromArgb(245, 158, 11),
                        "自动放行服务未正常运行或存在旧版占用，请点击下方「启动 / 修复」。",
                        null
                    );
                    return;
                }

                switch (state)
                {
                    case "patched":
                        SetUiState(
                            "已放行：" + name,
                            Color.FromArgb(236, 253, 245),
                            Color.FromArgb(4, 120, 87),
                            Color.FromArgb(16, 185, 129),
                            "已成功放行，现在可正常浏览。若页面仍受限，请点小程序右上角「…」→「重新进入小程序」。",
                            name
                        );
                        break;
                    case "patch_failed":
                    case "unsupported_module_signature":
                        SetUiState(
                            "放行遇到问题",
                            Color.FromArgb(254, 242, 242),
                            Color.FromArgb(185, 28, 28),
                            Color.FromArgb(239, 68, 68),
                            "本次放行未能生效，可重试点击「启动 / 修复」；若仍无法解决，请打开日志目录查看。",
                            null
                        );
                        break;
                    default:
                        SetUiState(
                            "等待打开小程序",
                            Color.FromArgb(239, 246, 255),
                            Color.FromArgb(29, 78, 216),
                            Color.FromArgb(37, 99, 235),
                            "辅助已就绪，现在可以直接从电脑微信打开盒马鲜生、超盒算 NB 或山姆会员商店。",
                            null
                        );
                        break;
                }
            }
            catch (Exception ex)
            {
                SetUiState(
                    "读取状态失败",
                    Color.FromArgb(254, 242, 242),
                    Color.FromArgb(185, 28, 28),
                    Color.FromArgb(239, 68, 68),
                    "读取状态时发生异常：" + ex.Message,
                    null
                );
            }
        }

        private async Task<bool> RunHelperScriptAsync(string scriptName, string extraArgs, string progressText, string errorTitle, bool focusWindow = true)
        {
            if (_busy) return false;
            _busy = true;
            _startBtn.Enabled = false;
            _stopBtn.Enabled = false;
            if (_trayStartItem != null) _trayStartItem.Enabled = false;
            if (_trayStopItem != null) _trayStopItem.Enabled = false;
            if (_trayExitItem != null) _trayExitItem.Enabled = false;
            if (focusWindow && Visible)
            {
                Activate();
            }
            SetUiState(
                progressText,
                Color.FromArgb(239, 246, 255),
                Color.FromArgb(29, 78, 216),
                Color.FromArgb(37, 99, 235),
                "正在处理中，请稍候几秒，过程中可能会短暂关闭当前小程序窗口。",
                null
            );

            bool success = false;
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
                    if (!Visible) RestoreFromTray();
                    MessageBox.Show(this, detail, errorTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                else
                {
                    success = true;
                }
            }
            catch (Exception ex)
            {
                if (!Visible) RestoreFromTray();
                MessageBox.Show(this, ex.Message, errorTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                try { if (File.Exists(tempLog)) File.Delete(tempLog); } catch { }
                _busy = false;
                _startBtn.Enabled = true;
                _stopBtn.Enabled = true;
                if (_trayStartItem != null) _trayStartItem.Enabled = true;
                if (_trayStopItem != null) _trayStopItem.Enabled = true;
                if (_trayExitItem != null) _trayExitItem.Enabled = true;
                RefreshStatus();
            }
            return success;
        }

        private async Task ExitAndStopAsync()
        {
            if (_busy) return;
            if (IsLocalPortListening(62000))
            {
                bool ok = await RunHelperScriptAsync("stop-hema-debug.ps1", "", "正在停止辅助并退出…", "停止未完成", false);
                if (!ok) return;
            }
            _allowClose = true;
            Close();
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
                    NativeWin32.NotifyExistingInstance();
                    return 0;
                }

                Icon appIcon = null;
                try { appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

                try
                {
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
                }
                finally
                {
                    if (appIcon != null) appIcon.Dispose();
                    try { mutex.ReleaseMutex(); } catch { }
                }
                return 0;
            }
        }
    }
}
