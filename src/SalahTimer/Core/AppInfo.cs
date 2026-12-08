using System;
using System.IO;
using System.Reflection;

namespace SalahTimer.Core
{
    internal static class AppInfo
    {
        public const string Name = "Salah timer";

        // Set this to "<github-user>/<repo>" before publishing a release.
        // The update checker and the Learn link are disabled while it contains '<'.
        public const string RepoSlug = "Mhj63/Salah-timer";

        public static bool RepoConfigured => !RepoSlug.Contains("<");
        public static string ReportUrl => "https://mhj63.github.io/Salah-timer/?v=" + VersionText;
        public static string RepoUrl => "https://github.com/" + RepoSlug;
        public static string LearnUrl => RepoUrl + "/blob/main/docs/LEARN.md";

        public static Version Version => Assembly.GetExecutingAssembly().GetName().Version;
        public static string VersionText => $"{Version.Major}.{Version.Minor}.{Version.Build}";

        public static string DataDir
        {
            get
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Name);
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string LogDir
        {
            get
            {
                var dir = Path.Combine(DataDir, "logs");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string ExePath => Assembly.GetExecutingAssembly().Location;
    }
}
