using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using SalahTimer.Core;
using SalahTimer.UI;

namespace SalahTimer.Taskbar
{
    /// <summary>
    /// Hosts the WPF widget inside the Windows taskbar (Shell_TrayWnd), next to the system tray.
    /// Same technique as Awqat Salaat's WinUI TaskBarWidget: create a layered popup window, then
    /// SetParent it into the taskbar. Works on Windows 10 and Windows 11.
    /// </summary>
    internal sealed class TaskbarWidget : IDisposable
    {
        private const int DefaultWidth = 126;  // DIPs, as in the original
        private const int CompactWidth = 70;

        private readonly IntPtr hwndShell;
        private readonly IntPtr hwndTray;
        private HwndSource source;
        private double scale = 1;
        private int widthPx, heightPx, currentX = int.MinValue, currentY = int.MinValue;

        // Dragging ("Move widget")
        private bool dragging;
        private int dragStartCursorX, dragStartX;

        public WidgetView View { get; }
        public IntPtr Handle => source?.Handle ?? IntPtr.Zero;
        public IntPtr ShellHandle => hwndShell;

        public bool IsAlive =>
            source != null && !source.IsDisposed &&
            Native.IsWindow(hwndShell) && Native.GetParent(source.Handle) == hwndShell;

        private TaskbarWidget(IntPtr shell, IntPtr tray, WidgetView view)
        {
            hwndShell = shell;
            hwndTray = tray;
            View = view;
        }

        /// <summary>The taskbars on other monitors (shown when "Show taskbar on all displays" is on).</summary>
        public static System.Collections.Generic.List<IntPtr> SecondaryTaskbars()
        {
            var list = new System.Collections.Generic.List<IntPtr>();
            var h = IntPtr.Zero;
            while ((h = Native.FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
                if (IsWindowVisible(h)) list.Add(h);
            return list;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);

        /// <summary>Creates a widget on the main taskbar, or on the given secondary taskbar.</summary>
        public static TaskbarWidget TryCreate(PrayerModel model, IntPtr shell = default(IntPtr))
        {
            if (shell == IntPtr.Zero) shell = Native.FindWindow("Shell_TrayWnd", null);
            if (shell == IntPtr.Zero) return null;
            var tray = Native.FindWindowEx(shell, IntPtr.Zero, "TrayNotifyWnd", null);   // none on secondary taskbars

            var w = new TaskbarWidget(shell, tray, new WidgetView(model));
            try
            {
                w.Create();
                return w;
            }
            catch (Exception ex)
            {
                Log.Error("Injecting widget into the taskbar failed", ex);
                w.Dispose();
                return null;
            }
        }

        private void Create()
        {
            Native.GetWindowRect(hwndShell, out var tb);

            var p = new HwndSourceParameters("SalahTimerWidget")
            {
                WindowStyle = Native.WS_POPUP | Native.WS_CLIPSIBLINGS,
                ExtendedWindowStyle = Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE,
                UsesPerPixelTransparency = true,
                PositionX = 0,
                PositionY = 0,
                Width = 1,
                Height = 1,
            };
            source = new HwndSource(p) { RootVisual = View, SizeToContent = SizeToContent.Manual };
            scale = source.CompositionTarget.TransformToDevice.M11;

            // A window placed inside another process's window must be a child, not a popup,
            // or Windows mixes up screen and taskbar coordinates.
            int style = GetWindowLong(source.Handle, -16 /* GWL_STYLE */);
            SetWindowLong(source.Handle, -16, (style & ~unchecked((int)0x80000000) /* WS_POPUP */) | 0x40000000 /* WS_CHILD */);

            IntPtr result = IntPtr.Zero;
            for (int attempt = 0; attempt < 4 && result == IntPtr.Zero; attempt++)
            {
                result = Native.SetParent(source.Handle, hwndShell);
                if (result == IntPtr.Zero) System.Threading.Thread.Sleep(500);
            }
            if (result == IntPtr.Zero) throw new InvalidOperationException("SetParent into the taskbar failed. The taskbar may be busy.");

            View.MouseMove += View_MouseMove;
            View.MouseLeftButtonDown += View_MouseLeftButtonDown;
            View.MouseLeftButtonUp += View_MouseLeftButtonUp;
            View.KeyDown += (s, e) => { if (e.Key == Key.Escape) EndDrag(revert: true); };

            // On a monitor whose scaling differs from the main one, WPF only draws the widget at the right scale if it is
            // first sized in the thread's current (per-monitor) mode and then re-sized as system-DPI aware. The second step waits until WPF has drawn the first.
            Place();
            View.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, new Action(UpdatePosition));
            Log.Info($"Widget injected. Taskbar {tb.Width}x{tb.Height}, scale {scale:0.##}");
        }

        // WPF sometimes runs our code with the thread switched to per-monitor DPI. Then Windows reports a taskbar
        // on a monitor with different scaling in its own pixels, and the widget is sized wrong (too big and cropped).
        // Every measure and move below runs as system-DPI aware, which is what the app is.
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
        private static readonly IntPtr SystemAware = new IntPtr(-2);   // DPI_AWARENESS_CONTEXT_SYSTEM_AWARE

        private static void AsSystemDpi(Action a)
        {
            IntPtr old = IntPtr.Zero;
            try { old = SetThreadDpiAwarenessContext(SystemAware); } catch (EntryPointNotFoundException) { }
            try { a(); }
            finally { if (old != IntPtr.Zero) SetThreadDpiAwarenessContext(old); }
        }

        /// <summary>Places the widget left of the system tray (or at the user's saved position). Cheap.</summary>
        public void UpdatePosition() => AsSystemDpi(Place);

        private void Place()
        {
            if (source == null || dragging) return;

            Native.GetWindowRect(hwndShell, out var tb);
            bool vertical = tb.Height > tb.Width;
            heightPx = vertical ? (int)Math.Round(48 * scale) : tb.Height;
            widthPx = (int)Math.Ceiling((Settings.Current.CompactMode ? CompactWidth : DefaultWidth) * scale);
            if (vertical) widthPx = Math.Min(widthPx, tb.Width);

            int x, y = 0;
            int trayLeft = TrayLeft(tb);

            if (vertical)
            {
                x = 0;
                Native.GetWindowRect(hwndTray, out var tr);
                y = Math.Max(0, (hwndTray != IntPtr.Zero ? tr.Top - tb.Top : tb.Height) - heightPx);
            }
            else if (Settings.Current.CustomOffset >= 0)
            {
                x = Clamp(Settings.Current.CustomOffset, 0, trayLeft - widthPx);
            }
            else if (Native.IsWindows11 && TaskbarCentred())
            {
                x = (int)Math.Round(4 * scale); // centred taskbar: the far left is free
            }
            else
            {
                x = trayLeft - widthPx - (int)Math.Round(4 * scale);
            }

            // Compare with where the window really is, not where we last asked it to be.
            Native.GetWindowRect(source.Handle, out var now);
            if (now.Left != tb.Left + x || now.Top != tb.Top + y || now.Width != widthPx || now.Height != heightPx)
            {
                View.Width = widthPx / scale;
                View.Height = heightPx / scale;
                Native.SetWindowPos(source.Handle, Native.HWND_TOP, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                Native.SetWindowPos(source.Handle, IntPtr.Zero, x, y, widthPx, heightPx, 0x0004 /* NOZORDER */ | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
            }
            currentX = x; currentY = y;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr h, int index);
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr h, int index, int value);

        private static bool TaskbarCentred()
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced"))
            {
                return !(k?.GetValue("TaskbarAl") is int v) || v == 1;
            }
        }
        private int TrayLeft(Native.RECT tb)
        {
            if (hwndTray != IntPtr.Zero && Native.GetWindowRect(hwndTray, out var tr) && tr.Width > 0)
                return tr.Left - tb.Left;
            return tb.Width - (int)Math.Round(200 * scale);
        }

        /// <summary>Screen rectangle of the widget, for placing the panel above it.</summary>
        public Rect ScreenBounds()
        {
            var r = default(Native.RECT);
            AsSystemDpi(() => Native.GetWindowRect(source.Handle, out r));
            return new Rect(r.Left / scale, r.Top / scale, r.Width / scale, r.Height / scale);
        }

        public double Scale => scale;

        // --- Manual positioning -------------------------------------------------

        public void BeginDrag() => AsSystemDpi(StartDrag);

        private void StartDrag()
        {
            dragging = true;
            View.IsDragging = true;
            View.Cursor = Cursors.SizeWE;
            View.ToolTip = "Drag left or right, then click to drop. Esc cancels.";
            Native.GetCursorPos(out var c);
            dragStartCursorX = c.X;
            dragStartX = currentX;
            Native.SetForegroundWindow(source.Handle);
            View.Focusable = true;
            View.Focus();
            Mouse.Capture(View);
        }

        public void ResetPosition()
        {
            Settings.Current.CustomOffset = -1;
            Settings.Save();
            currentX = int.MinValue;
            UpdatePosition();
        }

        private void View_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!dragging) return;
            AsSystemDpi(() => DragFrom(e));
        }

        private void DragFrom(MouseButtonEventArgs e)
        {
            Native.GetCursorPos(out var c);
            dragStartCursorX = c.X;
            dragStartX = currentX;
            e.Handled = true;
        }

        private void View_MouseMove(object sender, MouseEventArgs e)
        {
            if (dragging) AsSystemDpi(DragMove);
        }

        private void DragMove()
        {
            Native.GetWindowRect(hwndShell, out var tb);
            Native.GetCursorPos(out var c);
            int x = Clamp(dragStartX + (c.X - dragStartCursorX), 0, TrayLeft(tb) - widthPx);
            Native.SetWindowPos(source.Handle, IntPtr.Zero, x, currentY, 0, 0, 0x0004 /* NOZORDER */ | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            currentX = x;
        }

        private void View_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!dragging) return;
            e.Handled = true;
            EndDrag(revert: false);
        }

        private void EndDrag(bool revert)
        {
            if (!dragging) return;
            dragging = false;
            Mouse.Capture(null);
            View.Cursor = null;
            View.ToolTip = null;
            View.Dispatcher.BeginInvoke(new Action(() => View.IsDragging = false));

            if (revert)
            {
                currentX = int.MinValue;
                UpdatePosition();
                return;
            }
            Settings.Current.CustomOffset = currentX;
            Settings.Save();
            Log.Info("Widget moved to x=" + currentX);
        }

        private static int Clamp(int v, int min, int max) => max < min ? min : Math.Max(min, Math.Min(max, v));

        public void Dispose()
        {
            try { View.Detach(); } catch { }
            try { source?.Dispose(); } catch { }
            source = null;
        }
    }
}
