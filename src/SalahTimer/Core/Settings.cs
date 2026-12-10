using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace SalahTimer.Core
{
    public enum AlertSound { Beep = 0, WindowsSound = 1, Off = 2, Custom = 3, Adhan = 4 }   // WindowsSound is retired; kept so old files load
    public enum ThemeChoice { System = 0, Light = 1, Dark = 2 }

    /// <summary>
    /// User settings, stored as JSON in %AppData%\Salah timer\settings.json.
    /// Every property has a default, so a missing or older file still loads.
    /// </summary>
    [DataContract]
    public sealed class Settings
    {
        // --- First run
        [DataMember] public bool StartupAsked { get; set; }

        // --- General
        [DataMember] public bool Use24Hour { get; set; }              // default 12h
        [DataMember] public bool CompactMode { get; set; }
        [DataMember] public bool WidgetSeconds { get; set; }
        [DataMember] public bool AllTaskbars { get; set; } = true;               // a widget on every monitor's taskbar
        [DataMember] public bool HotkeyEnabled { get; set; } = true;              // shortcut that opens the panel
        [DataMember] public int HotkeyModifiers { get; set; } = Hotkey.DefaultModifiers;
        [DataMember] public int HotkeyKey { get; set; } = Hotkey.DefaultKey;         // taskbar widget: minutes only by default
        [DataMember] public bool ShowLocation { get; set; } = true;
        [DataMember] public bool DetectLocation { get; set; }        // off: panel shows "Bahrain"
        [DataMember] public string DetectedLocation { get; set; }
        [DataMember] public int CustomOffset { get; set; } = -1;     // -1 = automatic position

        // --- Prayer times
        [DataMember] public int HijriAdjustment { get; set; }
        [DataMember] public bool ShowShuruq { get; set; } = true;

        // --- Alerts
        [DataMember] public int ReminderMinutes { get; set; } = 10;
        [DataMember] public int AfterAdhanMinutes { get; set; } = 30;
        [DataMember] public int AdhanCountdownMinutes { get; set; } = 25;  // panel shows "Adhan in" only this close to the adhan
        [DataMember] public AlertSound Sound { get; set; } = AlertSound.Beep;
        [DataMember] public string CustomSoundPath { get; set; }     // MP3 or WAV chosen with Browse
        [DataMember] public bool ShowPopups { get; set; } = true;
        [DataMember] public bool MuteWhenBusy { get; set; } = true;

        // --- Iqama (minutes after adhan)
        [DataMember] public int IqamaFajr { get; set; } = 25;
        [DataMember] public int IqamaDhuhr { get; set; } = 20;
        [DataMember] public int IqamaAsr { get; set; } = 25;
        [DataMember] public int IqamaMaghrib { get; set; } = 10;
        [DataMember] public int IqamaIsha { get; set; } = 20;

        // --- Appearance
        [DataMember] public ThemeChoice Theme { get; set; } = ThemeChoice.System;
        [DataMember] public string Accent { get; set; }               // null = Windows accent
        [DataMember] public string CustomAccent { get; set; }         // the one colour the user can change

        // --- About
        [DataMember] public bool CheckUpdates { get; set; } = true;
        // Never DateTime.MinValue: DataContractJsonSerializer throws on it in time zones ahead of UTC (Bahrain is UTC+3).
        [DataMember] public DateTime LastUpdateCheck { get; set; } = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        [DataMember] public bool EnableLogs { get; set; }

        // Per prayer: false = countdown (minutes after the adhan), true = the typed clock time.
        [DataMember] public bool IqamaFajrByTime { get; set; }
        [DataMember] public bool IqamaDhuhrByTime { get; set; }
        [DataMember] public bool IqamaAsrByTime { get; set; }
        [DataMember] public bool IqamaMaghribByTime { get; set; }
        [DataMember] public bool IqamaIshaByTime { get; set; }

        // Optional fixed iqama clock time ("3:30", "3:30 PM", "15:30"). Empty = minutes after the adhan.
        [DataMember] public string IqamaFajrAt { get; set; }
        [DataMember] public string IqamaDhuhrAt { get; set; }
        [DataMember] public string IqamaAsrAt { get; set; }
        [DataMember] public string IqamaMaghribAt { get; set; }
        [DataMember] public string IqamaIshaAt { get; set; }

        /// <summary>
        /// The iqama for a prayer: the fixed time if it falls within 3 hours after the adhan
        /// (without AM/PM, whichever reading does), otherwise adhan + minutes. Null for none.
        /// </summary>
        public DateTime? IqamaTime(string key, DateTime adhan)
        {
            var fixedTime = FixedIqama(key, adhan);
            if (fixedTime.HasValue) return fixedTime;
            int minutes = IqamaFor(key);
            return minutes <= 0 ? (DateTime?)null : adhan.AddMinutes(minutes);
        }

        public string IqamaAt(string key) => key == "Fajr" ? IqamaFajrAt : key == "Dhuhr" ? IqamaDhuhrAt : key == "Asr" ? IqamaAsrAt
                      : key == "Maghrib" ? IqamaMaghribAt : key == "Isha" ? IqamaIshaAt : null;

        public bool IqamaByTime(string key) => key == "Fajr" ? IqamaFajrByTime : key == "Dhuhr" ? IqamaDhuhrByTime : key == "Asr" ? IqamaAsrByTime
                        : key == "Maghrib" ? IqamaMaghribByTime : key == "Isha" && IqamaIshaByTime;

        /// <summary>The typed iqama time, if "Time" is chosen and it falls within 3 hours after the adhan. Otherwise null.</summary>
        public DateTime? FixedIqama(string key, DateTime adhan)
        {
            if (IqamaByTime(key) && TryParseClock(IqamaAt(key), out var time, out bool exact))
            {
                for (int add = 0; add <= (exact ? 0 : 12); add += 12)
                {
                    var c = adhan.Date + time + TimeSpan.FromHours(add);
                    if (c >= adhan && c <= adhan.AddHours(3)) return c;
                }
            }
            return null;
        }

        public static bool IsClockText(string text) => TryParseClock(text, out _, out _);

        private static bool TryParseClock(string text, out TimeSpan time, out bool exact)
        {
            time = default(TimeSpan);
            exact = false;
            var m = System.Text.RegularExpressions.Regex.Match(text ?? "", @"^\s*(\d{1,2})[:.](\d{2})\s*([AaPp][Mm])?\s*$");
            if (!m.Success) return false;
            int h = int.Parse(m.Groups[1].Value), min = int.Parse(m.Groups[2].Value);
            bool suffix = m.Groups[3].Success;
            if (h > 23 || min > 59 || (suffix && (h < 1 || h > 12))) return false;
            if (suffix) h = h % 12 + (m.Groups[3].Value.StartsWith("p", StringComparison.OrdinalIgnoreCase) ? 12 : 0);
            exact = suffix || h == 0 || h > 12;
            if (!exact) h %= 12;
            time = new TimeSpan(h, min, 0);
            return true;
        }

        public static readonly string[] FixedAccents = { "#107C10", "#B07D10" };

        public static bool IsFixedAccent(string hex) =>
            Array.Exists(FixedAccents, f => string.Equals(f, hex, StringComparison.OrdinalIgnoreCase));

        public int IqamaFor(string key)
        {
            switch (key)
            {
                case "Fajr": return IqamaFajr;
                case "Dhuhr": return IqamaDhuhr;
                case "Asr": return IqamaAsr;
                case "Maghrib": return IqamaMaghrib;
                case "Isha": return IqamaIsha;
                default: return 0;
            }
        }

        // DataContract skips constructors, so defaults are re-applied here.
        [OnDeserializing]
        private void OnDeserializing(StreamingContext _)
        {
            var d = new Settings();
            foreach (var p in typeof(Settings).GetProperties())
            {
                if (p.CanWrite) p.SetValue(this, p.GetValue(d));
            }
        }

        // ---------------------------------------------------------------

        public static Settings Current { get; private set; } = new Settings();
        public static event Action Changed;

        private static string FilePath => Path.Combine(AppInfo.DataDir, "settings.json");

        public static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    using (var fs = File.OpenRead(FilePath))
                    {
                        Current = (Settings)new DataContractJsonSerializer(typeof(Settings)).ReadObject(fs) ?? new Settings();
                    }
                }
            }
            catch (Exception ex)
            {
                Current = new Settings();
                Log.Error("Settings file unreadable, using defaults", ex);
            }

            Current.Clamp();
            Log.Enabled = Current.EnableLogs;
        }

        public static void Save()
        {
            Current.Clamp();
            Log.Enabled = Current.EnableLogs;
            try
            {
                var tmp = FilePath + ".tmp";
                using (var fs = File.Create(tmp))
                using (var w = JsonReaderWriterFactory.CreateJsonWriter(fs, Encoding.UTF8, true, true))
                {
                    new DataContractJsonSerializer(typeof(Settings)).WriteObject(w, Current);
                }
                // Replace swaps the files in one step, so a crash never leaves you without a settings file.
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                else File.Move(tmp, FilePath);
            }
            catch (Exception ex)
            {
                Log.Error("Saving settings failed", ex);
            }
            Changed?.Invoke();
        }

        private void Clamp()
        {
            if (Sound == AlertSound.WindowsSound || !Enum.IsDefined(typeof(AlertSound), Sound)) Sound = AlertSound.Beep;
            if (LastUpdateCheck.Year < 2000) LastUpdateCheck = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            if (!Hotkey.IsValid(HotkeyModifiers, HotkeyKey)) { HotkeyModifiers = Hotkey.DefaultModifiers; HotkeyKey = Hotkey.DefaultKey; }
            // Older versions had more preset colours. A colour that is no longer a preset becomes the custom one.
            if (Accent != null && !IsFixedAccent(Accent))
            {
                if (CustomAccent == null) CustomAccent = Accent.ToUpperInvariant();
                Accent = CustomAccent;
            }
            ReminderMinutes = Math.Max(0, Math.Min(60, ReminderMinutes));
            AfterAdhanMinutes = Math.Max(0, Math.Min(60, AfterAdhanMinutes));
            AdhanCountdownMinutes = Math.Max(5, Math.Min(180, AdhanCountdownMinutes));
            HijriAdjustment = Math.Max(-2, Math.Min(2, HijriAdjustment));
            IqamaFajr = Math.Max(0, Math.Min(60, IqamaFajr));
            IqamaDhuhr = Math.Max(0, Math.Min(60, IqamaDhuhr));
            IqamaAsr = Math.Max(0, Math.Min(60, IqamaAsr));
            IqamaMaghrib = Math.Max(0, Math.Min(60, IqamaMaghrib));
            IqamaIsha = Math.Max(0, Math.Min(60, IqamaIsha));
            if (!TryParseClock(IqamaFajrAt, out _, out _)) IqamaFajrAt = null;
            if (!TryParseClock(IqamaDhuhrAt, out _, out _)) IqamaDhuhrAt = null;
            if (!TryParseClock(IqamaAsrAt, out _, out _)) IqamaAsrAt = null;
            if (!TryParseClock(IqamaMaghribAt, out _, out _)) IqamaMaghribAt = null;
            if (!TryParseClock(IqamaIshaAt, out _, out _)) IqamaIshaAt = null;
        }
    }
}
