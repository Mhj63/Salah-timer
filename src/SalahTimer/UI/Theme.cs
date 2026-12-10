using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using SalahTimer.Core;
using SalahTimer.Taskbar;

namespace SalahTimer.UI
{
    /// <summary>
    /// Light/dark + accent, following Windows by default.
    /// App windows follow the "app mode" (or the user's override); the taskbar widget follows
    /// the "system mode", because that is what colours the taskbar itself.
    /// </summary>
    internal static class Theme
    {
        public static readonly (string Name, string Hex)[] Accents =
        {
            ("Windows accent", null),
            ("Green", "#107C10"),
            ("Gold", "#B07D10"),
        };

        public static bool AppDark { get; private set; }
        public static bool TaskbarDark { get; private set; }
        public static Color Accent { get; private set; }

        public static event Action Changed;

        public static void Initialize()
        {
            Apply();
            SystemEvents.UserPreferenceChanged += (s, e) =>
            {
                if (e.Category == UserPreferenceCategory.General || e.Category == UserPreferenceCategory.Color || e.Category == UserPreferenceCategory.VisualStyle)
                    Application.Current?.Dispatcher.BeginInvoke(new Action(Apply));
            };
            Settings.Changed += Apply;
        }

        public static void Apply()
        {
            bool sysAppDark = ReadPersonalize("AppsUseLightTheme") == 0;
            TaskbarDark = ReadPersonalize("SystemUsesLightTheme") == 0;
            switch (Settings.Current.Theme)
            {
                case ThemeChoice.Light: AppDark = false; break;
                case ThemeChoice.Dark: AppDark = true; break;
                default: AppDark = sysAppDark; break;
            }

            Accent = ParseHex(Settings.Current.Accent) ?? SystemAccent();

            var r = Application.Current.Resources;
            bool d = AppDark;

            Set(r, "WindowBg", d ? Rgb(0x20, 0x20, 0x20) : Rgb(0xF3, 0xF3, 0xF3));
            Set(r, "FlyoutBg", d ? Argb(0xF2, 0x2C, 0x2C, 0x2C) : Argb(0xF5, 0xF9, 0xF9, 0xF9));
            Set(r, "CardBg", d ? Argb(0x0D, 0xFF, 0xFF, 0xFF) : Argb(0xB3, 0xFF, 0xFF, 0xFF));
            Set(r, "CardStroke", d ? Argb(0x19, 0x00, 0x00, 0x00) : Argb(0x0F, 0x00, 0x00, 0x00));
            Set(r, "Divider", d ? Argb(0x15, 0xFF, 0xFF, 0xFF) : Argb(0x14, 0x00, 0x00, 0x00));
            Set(r, "Text", d ? Colors.White : Argb(0xE4, 0x00, 0x00, 0x00));
            Set(r, "TextSecondary", d ? Argb(0xC5, 0xFF, 0xFF, 0xFF) : Argb(0x9E, 0x00, 0x00, 0x00));
            Set(r, "TextTertiary", d ? Argb(0x87, 0xFF, 0xFF, 0xFF) : Argb(0x72, 0x00, 0x00, 0x00));
            Set(r, "ControlFill", d ? Argb(0x0F, 0xFF, 0xFF, 0xFF) : Argb(0xB3, 0xFF, 0xFF, 0xFF));
            Set(r, "ControlFillHover", d ? Argb(0x15, 0xFF, 0xFF, 0xFF) : Argb(0x80, 0xF9, 0xF9, 0xF9));
            Set(r, "ControlFillPressed", d ? Argb(0x08, 0xFF, 0xFF, 0xFF) : Argb(0x4D, 0xF9, 0xF9, 0xF9));
            Set(r, "ControlStroke", d ? Argb(0x12, 0xFF, 0xFF, 0xFF) : Argb(0x29, 0x00, 0x00, 0x00));
            Set(r, "SubtleHover", d ? Argb(0x0F, 0xFF, 0xFF, 0xFF) : Argb(0x09, 0x00, 0x00, 0x00));
            Set(r, "SubtlePressed", d ? Argb(0x0A, 0xFF, 0xFF, 0xFF) : Argb(0x06, 0x00, 0x00, 0x00));
            Set(r, "ToggleOffStroke", d ? Argb(0x8B, 0xFF, 0xFF, 0xFF) : Argb(0x72, 0x00, 0x00, 0x00));

            var accentForUi = Readable(d ? Mix(Accent, Colors.White, 0.35) : Accent, d);
            Set(r, "Accent", accentForUi);
            Set(r, "AccentHover", d ? Mix(accentForUi, Colors.White, 0.1) : Mix(Accent, Colors.Black, 0.1));
            Set(r, "AccentSoft", Color.FromArgb(d ? (byte)0x33 : (byte)0x22, accentForUi.R, accentForUi.G, accentForUi.B));
            Set(r, "OnAccent", d ? Colors.Black : Colors.White);

            // Taskbar widget palette
            bool t = TaskbarDark;
            var taskbarAccent = t ? Mix(Accent, Colors.White, 0.35) : Accent;
            Set(r, "TbText", t ? Colors.White : Colors.Black);
            Set(r, "TbHover", t ? Argb(0x15, 0xFF, 0xFF, 0xFF) : Argb(0x12, 0x00, 0x00, 0x00));
            Set(r, "TbHitTest", Argb(0x01, 0x80, 0x80, 0x80));
            Set(r, "TbAccent", taskbarAccent);
            Set(r, "TbOnAccent", t ? Colors.Black : Colors.White);
            Set(r, "TbDanger", t ? Color.FromRgb(0xFF, 0x5A, 0x4E) : Color.FromRgb(0xC4, 0x2B, 0x1C));

            Changed?.Invoke();
        }

        /// <summary>Gives a top-level window a standard Windows 11 look: Mica/Acrylic, dark title bar, rounded corners.</summary>
        public static void StyleWindow(Window w, bool transient)
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero) return;

            int dark = AppDark ? 1 : 0;
            Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

            if (Native.IsWindows11)
            {
                int round = Native.DWMWCP_ROUND;
                Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
            }

            if (Native.SupportsBackdrop && SystemParameters.HighContrast == false && TransparencyEnabled())
            {
                var src = HwndSource.FromHwnd(hwnd);
                if (src?.CompositionTarget != null) src.CompositionTarget.BackgroundColor = Colors.Transparent;
                var m = new Native.MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
                Native.DwmExtendFrameIntoClientArea(hwnd, ref m);
                int backdrop = transient ? Native.DWMSBT_TRANSIENTWINDOW : Native.DWMSBT_MAINWINDOW;
                Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
                w.Background = Brushes.Transparent;
            }
            else
            {
                w.SetResourceReference(Window.BackgroundProperty, transient ? "FlyoutBgSolid" : "WindowBg");
            }
        }

        private static bool TransparencyEnabled() => ReadPersonalize("EnableTransparency") != 0;

        private static int ReadPersonalize(string name)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    return k?.GetValue(name) is int v ? v : 1;
                }
            }
            catch { return 1; }
        }

        private static Color SystemAccent()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM"))
                {
                    if (k?.GetValue("AccentColor") is int abgr)
                    {
                        return Color.FromRgb((byte)(abgr & 0xFF), (byte)((abgr >> 8) & 0xFF), (byte)((abgr >> 16) & 0xFF));
                    }
                }
            }
            catch { }
            return Color.FromRgb(0x00, 0x67, 0xC0);
        }

        private static Color? ParseHex(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex)) return null;
            try { return (Color)ColorConverter.ConvertFromString(hex); } catch { return null; }
        }

        private static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);
        private static Color Argb(byte a, byte r, byte g, byte b) => Color.FromArgb(a, r, g, b);

        // Accent text must stand out on the accent-tinted highlight: lighten it in dark mode, darken it in light mode.
        private static Color Readable(Color c, bool dark)
        {
            for (int i = 0; i < 10; i++)
            {
                double l = Luminance(c);
                if (dark ? l >= 0.45 : l <= 0.2) break;
                c = Mix(c, dark ? Colors.White : Colors.Black, 0.12);
            }
            return c;
        }

        private static double Luminance(Color c)
        {
            double Lin(byte v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
            return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
        }

        private static Color Mix(Color a, Color b, double t) => Color.FromRgb(
            (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

        private static void Set(ResourceDictionary r, string key, Color c)
        {
            var brush = new SolidColorBrush(c);
            brush.Freeze();
            r[key] = brush;
            r[key + "Color"] = c;
            if (key == "FlyoutBg")
            {
                var solid = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
                solid.Freeze();
                r["FlyoutBgSolid"] = solid;
            }
        }
    }
}
