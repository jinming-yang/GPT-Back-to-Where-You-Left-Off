using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

namespace ScrollBookmark
{
    internal static class Program
    {
        internal const string Title = "GPT-返回上一次的地方";

        [STAThread]
        private static int Main()
        {
            try
            {
                Native.EnableDpiAwareness();
                Application.EnableVisualStyles();

                using (var toolbar = new BookmarkToolbar())
                    Application.Run(toolbar);

                return 0;
            }
            catch (Exception error)
            {
                string logPath = WriteStartupLog(error);
                string message = "程序无法启动。" + Environment.NewLine + Environment.NewLine
                    + error.GetType().Name + ": " + error.Message;
                if (logPath != null)
                    message += Environment.NewLine + Environment.NewLine + "错误日志：" + logPath;

                MessageBox.Show(message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        private static string WriteStartupLog(Exception error)
        {
            try
            {
                string localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (string.IsNullOrEmpty(localData))
                    return null;

                string folder = Path.Combine(localData, "ScrollBookmark");
                Directory.CreateDirectory(folder);
                string logPath = Path.Combine(folder, "startup-error.log");
                File.WriteAllText(logPath, DateTimeOffset.Now.ToString("o") + Environment.NewLine + error);
                return logPath;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    internal sealed class BookmarkToolbar : Form
    {
        private readonly HotkeyWindow hotkeys;
        private readonly Label status;
        private Bookmark saved;
        private bool busy;

        internal BookmarkToolbar()
        {
            Text = Program.Title;
            TopMost = true;
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(305, 74);
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(area.Right - Width - 18, area.Top + 18);

            var mark = new Button { Text = "标记位置", Location = new Point(10, 8), Size = new Size(135, 27) };
            var back = new Button { Text = "返回位置", Location = new Point(155, 8), Size = new Size(135, 27) };
            status = new Label
            {
                Text = "点「标记位置」记录当前聊天的位置。",
                Location = new Point(10, 39), Size = new Size(285, 32)
            };
            Controls.AddRange(new Control[] { mark, back, status });

            mark.Click += (sender, args) => HandleAction(true);
            back.Click += (sender, args) => HandleAction(false);

            try
            {
                hotkeys = new HotkeyWindow(HandleAction);
            }
            catch (Win32Exception)
            {
                Report("全局快捷键不可用，可用上方按钮。");
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                return parameters;
            }
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0021) // WM_MOUSEACTIVATE
                message.Result = new IntPtr(3); // MA_NOACTIVATE
            else
                base.WndProc(ref message);
        }

        private async void HandleAction(bool capture)
        {
            if (busy)
                return;

            var window = Native.GetForegroundWindow();
            busy = true;
            try
            {
                // UI Automation uses an MTA worker, separate from the toolbar UI.
                if (capture)
                {
                    Native.PhysicalPoint point;
                    Native.PhysicalPoint? cursor = Native.GetPhysicalCursorPos(out point) ? point : (Native.PhysicalPoint?)null;
                    Report("正在寻找当前窗口的阅读区…");
                    saved = await Task.Run(() => Bookmark.Capture(window, cursor));
                    Report(hotkeys == null ? "已标记。可点「返回位置」。" : "已标记。按 Ctrl+Shift+F10 返回。");
                }
                else if (saved == null)
                {
                    Report("请先标记一个阅读位置。");
                }
                else
                {
                    var bookmark = saved;
                    BookmarkRestoreResult result = await Task.Run(() => bookmark.Restore(window));
                    switch (result)
                    {
                        case BookmarkRestoreResult.Restored:
                            Report("已回到标记位置。");
                            break;
                        case BookmarkRestoreResult.AlreadyAtReportedPosition:
                            Report("未检测到移动。如果正文已滚开，请重新标记。");
                            break;
                        case BookmarkRestoreResult.OutsideCurrentRange:
                            Report("标记位置超出当前滚动范围，请重新标记。");
                            break;
                        default:
                            Report("应用未确认跳转，请在正文中重新标记。");
                            break;
                    }
                }
            }
            catch (ElementNotAvailableException)
            {
                Report("原来的滚动区已关闭或刷新，请重新标记。");
            }
            catch (Exception error)
            {
                Report(error.Message);
            }
            finally
            {
                busy = false;
            }
        }

        private void Report(string text)
        {
            if (!IsDisposed)
                status.Text = text;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (hotkeys != null)
                    hotkeys.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal enum BookmarkRestoreResult
    {
        Restored,
        AlreadyAtReportedPosition,
        OutsideCurrentRange,
        PositionUnconfirmed
    }

    internal sealed class Bookmark
    {
        private const double PositionTolerance = 5;
        private readonly IntPtr window;
        private readonly AutomationElement pane;
        private readonly double offset;

        private Bookmark(IntPtr window, AutomationElement pane, double offset)
        {
            this.window = window;
            this.pane = pane;
            this.offset = offset;
        }

        internal static Bookmark Capture(IntPtr window, Native.PhysicalPoint? cursor)
        {
            if (window == IntPtr.Zero || window != Native.GetForegroundWindow())
                throw new InvalidOperationException("请先切到要标记的聊天窗口。");

            var owner = AutomationElement.FromHandle(window);
            var bounds = owner.Current.BoundingRectangle;
            var hit = cursor.HasValue ? HitTest(window, cursor.Value) : null;
            var pane = FindPane(hit, owner, ProbeReadingArea(window, bounds));
            if (window != Native.GetForegroundWindow())
                throw new InvalidOperationException("标记时窗口已切换，请回到同一条聊天重试。");
            return FromPane(window, pane);
        }

        private static AutomationElement HitTest(IntPtr window, Native.PhysicalPoint point)
        {
            if (Native.GetAncestor(Native.WindowFromPhysicalPoint(point), 2) != window)
                return null;
            try
            {
                return AutomationElement.FromPoint(new System.Windows.Point(point.X, point.Y));
            }
            catch (ElementNotAvailableException)
            {
                return null;
            }
        }

        private static IEnumerable<AutomationElement> ProbeReadingArea(IntPtr window, System.Windows.Rect bounds)
        {
            if (bounds.IsEmpty)
                yield break;

            var probes = new[]
            {
                new System.Windows.Point(0.47, 0.50), new System.Windows.Point(0.54, 0.35),
                new System.Windows.Point(0.39, 0.65), new System.Windows.Point(0.57, 0.70)
            };
            foreach (var probe in probes)
            {
                yield return HitTest(window, new Native.PhysicalPoint
                {
                    X = (int)(bounds.Left + probe.X * bounds.Width),
                    Y = (int)(bounds.Top + probe.Y * bounds.Height)
                });
            }
        }

        internal static AutomationElement FindPane(AutomationElement hit, AutomationElement owner,
            IEnumerable<AutomationElement> probes)
        {
            var bounds = owner.Current.BoundingRectangle;
            double best;
            var pane = FindAncestorPane(hit, owner, bounds, out best);

            // A pointer or an early probe can land on a smaller scrolling region.
            foreach (var probe in probes)
            {
                double score;
                var candidate = FindAncestorPane(probe, owner, bounds, out score);
                if (score > best)
                {
                    pane = candidate;
                    best = score;
                }
            }
            if (pane != null)
                return pane;

            // Fixed toolbars and white space can be siblings of the main scrolling pane.
            var candidates = owner.FindAll(TreeScope.Descendants,
                new PropertyCondition(ScrollPattern.VerticallyScrollableProperty, true));
            foreach (AutomationElement candidate in candidates)
            {
                double score = PaneScore(candidate, bounds);
                if (score > best)
                {
                    pane = candidate;
                    best = score;
                }
            }
            if (pane == null)
                throw new InvalidOperationException("当前窗口找不到可标记的阅读区。请切到一条可滚动的聊天后重试。");
            return pane;
        }

        private static AutomationElement FindAncestorPane(AutomationElement node, AutomationElement owner,
            System.Windows.Rect bounds, out double best)
        {
            var walker = TreeWalker.RawViewWalker;
            AutomationElement pane = null;
            best = 0;
            try
            {
                for (int i = 0; node != null && i < 64; i++, node = walker.GetParent(node))
                {
                    double score = PaneScore(node, bounds);
                    if (score > best)
                    {
                        pane = node;
                        best = score;
                    }
                    if (Automation.Compare(node, owner))
                        break;
                }
            }
            catch (ElementNotAvailableException)
            {
                // Streaming content may replace the hit element while the tree is read.
            }
            return pane;
        }

        private static double PaneScore(AutomationElement candidate, System.Windows.Rect window)
        {
            try
            {
                object pattern;
                if (!candidate.TryGetCurrentPattern(ScrollPattern.Pattern, out pattern) ||
                    !((ScrollPattern)pattern).Current.VerticallyScrollable || candidate.Current.IsOffscreen)
                    return 0;

                var region = System.Windows.Rect.Intersect(candidate.Current.BoundingRectangle, window);
                if (region.IsEmpty || region.Width < window.Width * 0.25 || region.Height < window.Height * 0.35)
                    return 0;

                double readingColumn = window.Left + window.Width * 0.47;
                return region.Width * region.Height * (region.Left <= readingColumn && region.Right >= readingColumn ? 1.4 : 1.0);
            }
            catch (ElementNotAvailableException)
            {
                return 0;
            }
        }

        internal static Bookmark FromPane(IntPtr window, AutomationElement pane)
        {
            return new Bookmark(window, pane, ScrollState.Read(pane).Offset);
        }

        internal BookmarkRestoreResult Restore(IntPtr foreground)
        {
            if (foreground != window || foreground != Native.GetForegroundWindow())
                throw new InvalidOperationException("请回到标记时的窗口，再按返回快捷键。");

            return RestorePane();
        }

        internal BookmarkRestoreResult RestorePane()
        {
            var state = ScrollState.Read(pane);
            if (offset > state.Maximum + PositionTolerance)
                return BookmarkRestoreResult.OutsideCurrentRange;
            if (Math.Abs(state.Offset - offset) <= PositionTolerance)
                return BookmarkRestoreResult.AlreadyAtReportedPosition;

            double percent = 100 * Math.Min(offset / state.Maximum, 1);
            state.Pattern.SetScrollPercent(ScrollPattern.NoScroll, percent);

            // Chromium and other providers can apply the change asynchronously.
            bool reachedOnLastRead = false;
            for (int i = 0; i < 6; i++)
            {
                Thread.Sleep(65);
                bool reached = Math.Abs(ScrollState.Read(pane).Offset - offset) <= PositionTolerance;
                if (reached && reachedOnLastRead)
                    return BookmarkRestoreResult.Restored;
                reachedOnLastRead = reached;
            }
            return BookmarkRestoreResult.PositionUnconfirmed;
        }
    }

    internal sealed class ScrollState
    {
        internal readonly ScrollPattern Pattern;
        internal readonly double Maximum;
        internal readonly double Offset;
        private ScrollState(ScrollPattern pattern, double maximum, double offset)
        {
            Pattern = pattern;
            Maximum = maximum;
            Offset = offset;
        }

        internal static ScrollState Read(AutomationElement pane)
        {
            object rawPattern;
            if (pane.Current.IsOffscreen || !pane.TryGetCurrentPattern(ScrollPattern.Pattern, out rawPattern))
                throw new InvalidOperationException("滚动区当前不可用，请重新标记。");

            var pattern = (ScrollPattern)rawPattern;
            var metrics = pattern.Current;
            double height = pane.Current.BoundingRectangle.Height;
            double visiblePercent = metrics.VerticalViewSize;
            double positionPercent = metrics.VerticalScrollPercent;
            if (!metrics.VerticallyScrollable || !(height > 0 && height < double.PositiveInfinity) ||
                !(visiblePercent > 0 && visiblePercent < 100) || !(positionPercent >= 0 && positionPercent <= 100))
                throw new InvalidOperationException("应用没有提供有效的滚动位置，请换一个正文位置试试。");

            // Store the distance from the top, not a percentage of content that can grow.
            double maximum = height * (100 / visiblePercent - 1);
            return new ScrollState(pattern, maximum, maximum * positionPercent / 100);
        }
    }

    internal sealed class HotkeyWindow : NativeWindow, IDisposable
    {
        private const int MarkId = 1;
        private const int ReturnId = 2;
        private const uint Modifiers = 0x4006; // MOD_NOREPEAT | MOD_SHIFT | MOD_CONTROL
        private readonly Action<bool> handleHotkey;

        internal HotkeyWindow(Action<bool> handleHotkey)
        {
            this.handleHotkey = handleHotkey;
            CreateHandle(new CreateParams());
            if (!Native.RegisterHotKey(Handle, MarkId, Modifiers, (uint)Keys.F9) ||
                !Native.RegisterHotKey(Handle, ReturnId, Modifiers, (uint)Keys.F10))
            {
                var error = new Win32Exception();
                Dispose();
                throw error;
            }
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0312) // WM_HOTKEY
                handleHotkey(message.WParam.ToInt32() == MarkId);
            else
                base.WndProc(ref message);
        }

        public void Dispose()
        {
            if (Handle == IntPtr.Zero)
                return;
            Native.UnregisterHotKey(Handle, MarkId);
            Native.UnregisterHotKey(Handle, ReturnId);
            DestroyHandle();
        }
    }

    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct PhysicalPoint { internal int X, Y; }

        internal static void EnableDpiAwareness()
        {
            try
            {
                if (SetProcessDpiAwarenessContext(new IntPtr(-4)))
                    return;
            }
            catch (EntryPointNotFoundException)
            {
                // Older Windows builds only support setting system DPI awareness.
            }

            SetProcessDPIAware();
        }

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        internal static extern bool GetPhysicalCursorPos(out PhysicalPoint point);

        [DllImport("user32.dll")]
        internal static extern IntPtr WindowFromPhysicalPoint(PhysicalPoint point);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);

        [DllImport("user32.dll")]
        internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    }
}
