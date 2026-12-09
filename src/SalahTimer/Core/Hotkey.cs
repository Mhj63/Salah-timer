using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Input;

namespace SalahTimer.Core
{
    /// <summary>
    /// The global keyboard shortcut that opens the panel (default Ctrl + Alt + S).
    /// Windows refuses a shortcut that another app already owns, which is how conflicts are found.
    /// </summary>
    internal static class Hotkey
    {
        public const int Id = 0x5354;
        public const int WM_HOTKEY = 0x0312;
        public const int ModAlt = 0x1, ModCtrl = 0x2, ModShift = 0x4, ModWin = 0x8;
        public const int DefaultModifiers = ModCtrl | ModAlt;
        public const int DefaultKey = 0x53; // S
        private const uint ModNoRepeat = 0x4000;

        [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public static bool Register(IntPtr hwnd, int mods, int vk) =>
            hwnd != IntPtr.Zero && RegisterHotKey(hwnd, Id, (uint)mods | ModNoRepeat, (uint)vk);

        public static void Unregister(IntPtr hwnd)
        {
            if (hwnd != IntPtr.Zero) UnregisterHotKey(hwnd, Id);
        }

        public static string Describe(int mods, int vk)
        {
            var parts = new List<string>();
            if ((mods & ModCtrl) != 0) parts.Add("Ctrl");
            if ((mods & ModAlt) != 0) parts.Add("Alt");
            if ((mods & ModShift) != 0) parts.Add("Shift");
            if ((mods & ModWin) != 0) parts.Add("Win");
            if (vk != 0) parts.Add(KeyName(vk));
            return string.Join(" + ", parts);
        }

        public static string KeyName(int vk)
        {
            var key = KeyInterop.KeyFromVirtualKey(vk);
            if (key >= Key.D0 && key <= Key.D9) return ((char)('0' + (key - Key.D0))).ToString();
            if (key >= Key.NumPad0 && key <= Key.NumPad9) return "Num " + (key - Key.NumPad0);
            switch (key)
            {
                case Key.OemComma: return ",";
                case Key.OemPeriod: return ".";
                case Key.OemMinus: return "-";
                case Key.OemPlus: return "=";
                case Key.Oem1: return ";";
                case Key.Oem2: return "/";
                case Key.Oem3: return "`";
                case Key.Oem4: return "[";
                case Key.Oem5: return "\\";
                case Key.Oem6: return "]";
                case Key.Oem7: return "'";
                case Key.Return: return "Enter";
                case Key.Back: return "Backspace";
                case Key.Prior: return "Page Up";
                case Key.Next: return "Page Down";
                default: return key.ToString();
            }
        }

        public static bool IsModifierKey(Key k) =>
            k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftAlt || k == Key.RightAlt ||
            k == Key.LeftShift || k == Key.RightShift || k == Key.LWin || k == Key.RWin;

        // Shortcuts Windows keeps for itself, and everyday app shortcuts a global hotkey would hijack.
        private static readonly HashSet<string> Reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Ctrl + Alt + Delete", "Ctrl + Shift + Escape", "Ctrl + Escape", "Alt + Tab", "Alt + F4", "Alt + Escape", "Alt + Space",
            "Win + L", "Win + D", "Win + E", "Win + R", "Win + I", "Win + A", "Win + S", "Win + V", "Win + X", "Win + Tab",
            "Win + M", "Win + P", "Win + K", "Win + G", "Win + H", "Win + N", "Win + W", "Win + Up", "Win + Down", "Win + Left", "Win + Right",
            "Win + Shift + S", "Ctrl + Win + D", "Ctrl + Win + Left", "Ctrl + Win + Right", "Ctrl + Win + F4",
        };

        private static readonly HashSet<char> CommonCtrlLetters = new HashSet<char>("ACVXZYSPFWTNOR");

        /// <summary>Returns a reason the shortcut can't be used, or null if it's fine to try.</summary>
        public static string Problem(int mods, int vk)
        {
            if (vk == 0) return "Add a key, for example S.";
            if ((mods & (ModCtrl | ModAlt | ModWin)) == 0)
                return "Use Ctrl, Alt or Win with the key, so it doesn't fire while you type.";
            var text = Describe(mods, vk);
            if (Reserved.Contains(text)) return text + " is a Windows shortcut. Pick another.";
            var name = KeyName(vk);
            if ((mods == ModCtrl || mods == (ModCtrl | ModShift)) && name.Length == 1 && CommonCtrlLetters.Contains(name[0]))
                return text + " is used by most apps. Add Alt, or pick another key.";
            return null;
        }

        public static bool IsValid(int mods, int vk) => Problem(mods, vk) == null;
    }
}