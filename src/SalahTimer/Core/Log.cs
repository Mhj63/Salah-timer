using System;
using System.IO;

namespace SalahTimer.Core
{
    /// <summary>Tiny file logger. Writes only when logging is enabled in Settings.</summary>
    internal static class Log
    {
        private static readonly object Gate = new object();

        public static bool Enabled { get; set; }

        public static void Info(string message) => Write("INFO", message);
        public static void Warn(string message) => Write("WARN", message);
        public static void Error(string message, Exception ex = null) =>
            Write("ERROR", ex == null ? message : message + " | " + ex.GetType().Name + ": " + ex.Message);

        private static void Write(string level, string message)
        {
            if (!Enabled) return;
            try
            {
                var file = Path.Combine(AppInfo.LogDir, $"log-{DateTime.Now:yyyyMMdd}.txt");
                lock (Gate)
                {
                    File.AppendAllText(file, $"{DateTime.Now:HH:mm:ss} [{level}] {message}{Environment.NewLine}");
                }
            }
            catch
            {
                // Logging must never crash the app.
            }
        }

        /// <summary>Deletes log files older than 14 days.</summary>
        public static void Prune()
        {
            try
            {
                foreach (var f in Directory.GetFiles(AppInfo.LogDir, "log-*.txt"))
                {
                    if (File.GetLastWriteTime(f) < DateTime.Now.AddDays(-14)) File.Delete(f);
                }
            }
            catch { }
        }
    }
}
