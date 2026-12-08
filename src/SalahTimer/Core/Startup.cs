using System;
using Microsoft.Win32;

namespace SalahTimer.Core
{
    /// <summary>Start with Windows via HKCU\...\Run (per user, no admin rights needed).</summary>
    internal static class StartupRegistry
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "Salah timer";

        public static bool IsEnabled
        {
            get
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                    {
                        var v = k?.GetValue(ValueName) as string;
                        return v != null && v.IndexOf(AppInfo.ExePath, StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                }
                catch { return false; }
            }
        }

        public static void Set(bool enabled)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (enabled) k.SetValue(ValueName, "\"" + AppInfo.ExePath + "\"");
                    else if (k.GetValue(ValueName) != null) k.DeleteValue(ValueName);
                }
                Log.Info("Start with Windows: " + enabled);
            }
            catch (Exception ex)
            {
                Log.Error("Changing startup setting failed", ex);
            }
        }
    }
}
