using System;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;

namespace SalahTimer.Core
{
    /// <summary>
    /// Alert sounds. The default chime (Assets\salah_soft.wav) is embedded in the exe.
    /// "Auto mute": stays silent while Windows reports the user as busy
    /// (full-screen app, presentation mode, or Focus / Do Not Disturb).
    /// </summary>
    internal static class Sound
    {
        private static SoundPlayer player;
        private static byte[] chimeWav;

        /// <summary>Counts every sound started, so a caller can later stop only the sound it started.</summary>
        public static int Generation { get; private set; }

        /// <summary>Plays the alert. Returns the sound's generation, or 0 when nothing plays (off or muted).</summary>
        public static int PlayAlert(bool adhanTime, bool force = false)
        {
            var s = Settings.Current;
            if (!force && (s.Sound == AlertSound.Off || (s.MuteWhenBusy && UserIsBusy()))) return 0;

            Stop();
            int gen = ++Generation;
            try
            {
                // Custom and Adhan play only at prayer time; the earlier reminder always uses the chime.
                if (s.Sound == AlertSound.Custom && adhanTime)
                {
                    if (PlayFile(s.CustomSoundPath)) return gen;
                    Log.Warn("Custom sound missing or unplayable, using the app chime: " + s.CustomSoundPath);
                }
                else if (s.Sound == AlertSound.Adhan && adhanTime)
                {
                    // The recording is for the adhan itself; the earlier reminder uses the chime.
                    if (PlayFile(ExtractAdhan())) return gen;
                }

                PlayChime();
            }
            catch (Exception ex)
            {
                Log.Error("Playing alert sound failed", ex);
            }
            return gen;
        }

        /// <summary>Stops the sound only if it is still the one with this generation.</summary>
        public static void StopIf(int gen)
        {
            if (gen != 0 && gen == Generation) Stop();
        }

        private static void PlayChime()
        {
            chimeWav = chimeWav ?? LoadChime();
            player = new SoundPlayer(new MemoryStream(chimeWav));
            player.Play();
        }

        // MediaPlayer needs a real file, so the embedded recording is copied to AppData once.
        private static string ExtractAdhan()
        {
            var path = Path.Combine(AppInfo.DataDir, "adhan.m4a");
            using (var st = typeof(Sound).Assembly.GetManifestResourceStream("SalahTimer.adhan.m4a"))
            {
                if (!File.Exists(path) || new FileInfo(path).Length != st.Length)
                {
                    using (var fs = File.Create(path)) st.CopyTo(fs);
                }
            }
            return path;
        }

        public static void Stop()
        {
            bool had = media != null;
            try { player?.Stop(); } catch { }
            player = null;
            try { media?.Stop(); media?.Close(); } catch { }
            media = null;
            IsPaused = false;
            if (had) Changed?.Invoke();
        }

        /// <summary>Raised when a sound file starts, pauses, resumes, ends or is stopped.</summary>
        public static event Action Changed;

        /// <summary>True while a sound file is loaded but paused.</summary>
        public static bool IsPaused { get; private set; }

        public static void Pause()
        {
            if (media == null || IsPaused) return;
            try { media.Pause(); } catch { }
            IsPaused = true;
            Changed?.Invoke();
        }

        public static void Resume()
        {
            if (media == null || !IsPaused) return;
            try { media.Play(); } catch { }
            IsPaused = false;
            Changed?.Invoke();
        }

        // MP3/WMA/WAV via WPF MediaPlayer (Windows Media Foundation, part of Windows).
        // Kept in a static field so it isn't garbage-collected mid-playback.
        private static System.Windows.Media.MediaPlayer media;

        public static bool IsPlayingFile => media != null;

        private static bool PlayFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
            if (path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
            {
                player = new SoundPlayer(path);
                player.Play();
                return true;
            }
            var m = new System.Windows.Media.MediaPlayer();
            m.MediaFailed += (o, e) =>
            {
                Log.Error("Sound failed to play: " + path, e.ErrorException);
                if (media != m) return;
                Stop();
                PlayChime();   // never leave an alert silent
            };
            m.MediaEnded += (o, e) => { if (media == m) Stop(); };
            m.Open(new Uri(path, UriKind.Absolute));
            m.Volume = 1.0;
            m.Play();
            media = m;
            Changed?.Invoke();
            return true;
        }

        private static byte[] LoadChime()
        {
            using (var st = typeof(Sound).Assembly.GetManifestResourceStream("SalahTimer.salah_soft.wav"))
            using (var ms = new MemoryStream())
            {
                st.CopyTo(ms);
                return ms.ToArray();
            }
        }

        // --- Busy detection -------------------------------------------------

        private enum QUERY_USER_NOTIFICATION_STATE
        {
            QUNS_NOT_PRESENT = 1, QUNS_BUSY = 2, QUNS_RUNNING_D3D_FULL_SCREEN = 3,
            QUNS_PRESENTATION_MODE = 4, QUNS_ACCEPTS_NOTIFICATIONS = 5, QUNS_QUIET_TIME = 6, QUNS_APP = 7
        }

        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out QUERY_USER_NOTIFICATION_STATE state);

        public static bool UserIsBusy()
        {
            try
            {
                if (SHQueryUserNotificationState(out var st) != 0) return false;
                return st == QUERY_USER_NOTIFICATION_STATE.QUNS_BUSY
                    || st == QUERY_USER_NOTIFICATION_STATE.QUNS_RUNNING_D3D_FULL_SCREEN
                    || st == QUERY_USER_NOTIFICATION_STATE.QUNS_PRESENTATION_MODE
                    || st == QUERY_USER_NOTIFICATION_STATE.QUNS_QUIET_TIME;
            }
            catch { return false; }
        }
    }
}
