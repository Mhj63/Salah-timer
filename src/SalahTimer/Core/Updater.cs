using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace SalahTimer.Core
{
    /// <summary>
    /// Downloads a release from GitHub, checks it against GitHub's SHA-256 checksum, and installs it.
    /// Installed copies run the new setup silently; copies run without installing swap their own exe.
    /// </summary>
    internal static class Updater
    {
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{6F3C2B7A-5D1E-4C8B-9A27-3E4B1D0F8A55}_is1";
        public const string UpdatedArg = "--updated";

        /// <summary>The folder the installer put Salah timer in, or null if it isn't installed.</summary>
        public static string InstallDir()
        {
            foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
            {
                try
                {
                    using (var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                    using (var k = root.OpenSubKey(UninstallKey))
                    {
                        if (k?.GetValue("InstallLocation") is string dir && dir.Length > 0) return dir;
                    }
                }
                catch { }
            }
            return null;
        }

        /// <summary>True when this exe is the installed copy (so updates use the installer).</summary>
        public static bool RunningInstalledCopy()
        {
            var dir = InstallDir();
            if (dir == null) return false;
            var a = Path.GetFullPath(dir).TrimEnd('\\');
            var b = Path.GetFullPath(Path.GetDirectoryName(AppInfo.ExePath)).TrimEnd('\\');
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Downloads a file and throws if its SHA-256 doesn't match the checksum GitHub published.</summary>
        public static async Task<string> DownloadAsync(Online.UpdateFile file, string path)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) })
            {
                http.DefaultRequestHeaders.Add("User-Agent", "SalahTimer/" + AppInfo.VersionText);
                using (var resp = await http.GetAsync(file.Url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                {
                    resp.EnsureSuccessStatusCode();
                    using (var src = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var dst = File.Create(path))
                        await src.CopyToAsync(dst).ConfigureAwait(false);
                }
            }

            string hash;
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(path))
                hash = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "");
            if (!string.Equals(hash, file.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(path);
                throw new InvalidDataException("The download didn't match GitHub's checksum, so it wasn't installed.");
            }
            return path;
        }

        /// <summary>Runs the new setup silently. It closes this app, installs, then reopens it.</summary>
        public static void RunSetup(string setupPath)
        {
            Process.Start(new ProcessStartInfo(setupPath, "/SILENT /SUPPRESSMSGBOXES /NORESTART /RELAUNCH") { UseShellExecute = true });
        }

        /// <summary>Puts the new exe in place of the running one (Windows allows renaming a running exe).</summary>
        public static void ReplaceExe(string exePath, string newExe)
        {
            var old = exePath + ".old";
            if (File.Exists(old)) File.Delete(old);
            File.Move(exePath, old);
            try { File.Move(newExe, exePath); }
            catch { File.Move(old, exePath); throw; }
        }

        public static void StartNewCopy(string exePath) =>
            Process.Start(new ProcessStartInfo(exePath, UpdatedArg) { UseShellExecute = false });

        /// <summary>Removes the previous exe left behind by a self-update.</summary>
        public static void CleanUp()
        {
            try
            {
                var old = AppInfo.ExePath + ".old";
                if (File.Exists(old)) File.Delete(old);
            }
            catch { }
        }
    }
}