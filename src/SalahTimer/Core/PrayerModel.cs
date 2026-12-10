using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;

namespace SalahTimer.Core
{
    public abstract class Observable : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected bool Set<T>(ref T field, T value, [CallerMemberName] string name = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
            return true;
        }
    }

    public enum RowState { Upcoming, Next, Current, Past }
    public enum AlertState { None, Near, Entered }
    public enum WidgetPhase { After, Iqama, Since }

    public sealed class PrayerRow : Observable
    {
        private string name, timeText, iqamaText, iqamaMinutesText, liveText;
        private RowState state;
        private bool isVisible = true;

        public PrayerRow(string key) { Key = key; }

        public string Key { get; }
        public bool IsShuruq => Key == "Shuruq";
        public DateTime Time { get; internal set; }
        public DateTime? Iqama { get; internal set; }

        public string Name { get => name; internal set => Set(ref name, value); }
        public string TimeText { get => timeText; internal set => Set(ref timeText, value); }
        /// <summary>"Iqama 2:52 PM"</summary>
        public string IqamaText { get => iqamaText; internal set => Set(ref iqamaText, value); }
        /// <summary>"Countdown 25 min" (the configured gap between adhan and iqama)</summary>
        public string IqamaMinutesText { get => iqamaMinutesText; internal set => Set(ref iqamaMinutesText, value); }
        /// <summary>Live countdown on the active row: "Adhan in 01:23", then "Iqama in 00:14". Empty otherwise.</summary>
        public string LiveText { get => liveText; internal set => Set(ref liveText, value); }
        public RowState State { get => state; internal set => Set(ref state, value); }
        public bool IsVisible { get => isVisible; internal set => Set(ref isVisible, value); }
    }

    /// <summary>
    /// The prayer state machine. Ported from Awqat Salaat's WidgetViewModel/PrayerTimeViewModel,
    /// simplified for a single embedded timetable and extended with iqama and Jumu'ah.
    /// Call Tick() once a second on the UI thread.
    /// </summary>
    public sealed class PrayerModel : Observable
    {
        private readonly HashSet<string> fired = new HashSet<string>();
        private string dismissedAlertId;
        private DateTime date;
        private string weekday, hijri, gregorian, location;
        private string wName, wTime, wLabel, wValue;
        private WidgetPhase phase;
        private AlertState alert;
        private PrayerRow displayed;

        public PrayerRow[] Rows { get; } = PrayerTable.Keys.Select(k => new PrayerRow(k)).ToArray();

        public DateTime Date { get => date; private set => Set(ref date, value); }
        public string WeekdayText { get => weekday; private set => Set(ref weekday, value); }
        public string HijriText { get => hijri; private set => Set(ref hijri, value); }
        public string GregorianText { get => gregorian; private set => Set(ref gregorian, value); }
        public string LocationText { get => location; private set => Set(ref location, value); }

        // Taskbar widget content
        public PrayerRow Displayed { get => displayed; private set => Set(ref displayed, value); }
        public string WidgetName { get => wName; private set => Set(ref wName, value); }
        public string WidgetTime { get => wTime; private set => Set(ref wTime, value); }
        public string WidgetLabel { get => wLabel; private set => Set(ref wLabel, value); }
        public string WidgetValue { get => wValue; private set => Set(ref wValue, value); }
        public WidgetPhase Phase { get => phase; private set => Set(ref phase, value); }
        public AlertState Alert { get => alert; private set => Set(ref alert, value); }
        /// <summary>The iqama is 5 minutes away or less: the widget flashes red.</summary>
        public bool IqamaSoon { get => iqamaSoon; private set => Set(ref iqamaSoon, value); }
        private bool iqamaSoon;

        /// <summary>Raised once, "reminder minutes" before a prayer.</summary>
        public event Action<PrayerRow> Reminder;
        /// <summary>Raised once, when a prayer time enters.</summary>
        public event Action<PrayerRow> AdhanEntered;
        /// <summary>Raised when the active alert ends (time passed or dismissed).</summary>
        public event Action AlertCleared;

        private string currentAlertId;

        public void Dismiss()
        {
            if (currentAlertId != null) dismissedAlertId = currentAlertId;
            Tick();
        }

        public void Tick()
        {
            var s = Settings.Current;
            var now = Clock.Now;
            var today = now.Date;

            // After Isha's after-adhan window, the widget moves on to tomorrow (as in the original).
            var todayTimes = PrayerTable.For(today);
            var ishaEnd = todayTimes[5].AddMinutes(Window(s, "Isha", todayTimes[5]));
            var day = now >= ishaEnd ? today.AddDays(1) : today;
            var times = day == today ? todayTimes : PrayerTable.For(day);

            // The date shown is always the real date, even after Isha when the times move on to tomorrow.
            Date = day;
            WeekdayText = Formats.Weekday(today);
            HijriText = Formats.Hijri(today);
            GregorianText = Formats.Gregorian(today);
            LocationText = s.DetectLocation && !string.IsNullOrWhiteSpace(s.DetectedLocation) ? s.DetectedLocation : "Bahrain";

            for (int i = 0; i < Rows.Length; i++)
            {
                var r = Rows[i];
                r.Time = times[i];
                r.Name = Formats.PrayerName(r.Key, day);
                r.TimeText = Formats.Time(times[i]);
                r.Iqama = s.IqamaTime(r.Key, times[i]);
                r.IsVisible = !r.IsShuruq || s.ShowShuruq;
            }

            var prayers = Rows.Where(r => !r.IsShuruq).ToArray();

            // A prayer that entered recently: still inside max(after-adhan, iqama) window.
            var recent = prayers.LastOrDefault(r => r.Time <= now && now < r.Time.AddMinutes(Window(s, r.Key, r.Time)));
            var next = prayers.FirstOrDefault(r => r.Time > now);

            PrayerRow shown;
            bool soon = false;
            if (recent != null)
            {
                shown = recent;
                if (recent.Iqama.HasValue && now < recent.Iqama.Value)
                {
                    Phase = WidgetPhase.Iqama;
                    soon = (recent.Iqama.Value - now).TotalMinutes <= 5;
                    WidgetLabel = "Iqama";
                    WidgetValue = Formats.Countdown(recent.Iqama.Value - now, seconds: s.WidgetSeconds);
                }
                else
                {
                    Phase = WidgetPhase.Since;
                    WidgetLabel = "Since";
                    WidgetValue = "+" + Formats.Countdown(now - recent.Time, seconds: s.WidgetSeconds);
                }
            }
            else
            {
                shown = next;
                var shuruq = Rows[1];
                if (next != null && next.Key == "Dhuhr" && s.ShowShuruq && shuruq.Time > now) shown = shuruq;
                Phase = WidgetPhase.After;
                WidgetLabel = "After";
                WidgetValue = shown != null ? Formats.Countdown(shown.Time - now, seconds: s.WidgetSeconds) : "";
            }

            IqamaSoon = soon;
            Displayed = shown;
            WidgetName = shown?.Name ?? "";
            WidgetTime = shown != null ? Formats.Time(shown.Time) : "";

            // Row states for the panel
            foreach (var r in Rows)
            {
                if (r == recent) r.State = RowState.Current;
                else if (r == shown && recent == null) r.State = RowState.Next;
                else r.State = r.Time <= now ? RowState.Past : RowState.Upcoming;

                if (r.Iqama.HasValue)
                {
                    r.IqamaText = "Iqama " + Formats.Time(r.Iqama.Value);
                    r.IqamaMinutesText = s.FixedIqama(r.Key, r.Time).HasValue
                        ? $"Fixed time · {(int)(r.Iqama.Value - r.Time).TotalMinutes} min after"
                        : $"Countdown {(int)(r.Iqama.Value - r.Time).TotalMinutes} min";
                }
                else r.IqamaText = r.IqamaMinutesText = "";

                // Adhan countdown first; once the adhan enters it switches to the iqama countdown.
                if (r.Time > now && (r == next || r == shown) && (r.Time - now).TotalMinutes <= s.AdhanCountdownMinutes)
                    r.LiveText = (r.IsShuruq ? "Sunrise in " : "Adhan in ") + Formats.Countdown(r.Time - now);
                else if (r == recent && r.Iqama.HasValue && now < r.Iqama.Value)
                    r.LiveText = "Iqama in " + Formats.Countdown(r.Iqama.Value - now);
                else
                    r.LiveText = "";
            }

            // Alerts
            string alertId = null;
            var newAlert = AlertState.None;
            if (recent != null && s.AfterAdhanMinutes > 0 && now < recent.Time.AddMinutes(s.AfterAdhanMinutes))
            {
                alertId = Id(recent, "A");
                newAlert = AlertState.Entered;
            }
            else if (recent == null && next != null && shown == next && s.ReminderMinutes > 0 && (next.Time - now).TotalMinutes <= s.ReminderMinutes)
            {
                alertId = Id(next, "R");
                newAlert = AlertState.Near;
            }

            if (alertId != null && alertId == dismissedAlertId) newAlert = AlertState.None;

            var previous = Alert;
            currentAlertId = newAlert == AlertState.None ? null : alertId;
            Alert = newAlert;

            if (previous != AlertState.None && newAlert == AlertState.None) AlertCleared?.Invoke();

            // Events fire once per prayer per day. Adhan fires only within 2 minutes of the time,
            // so waking the PC from sleep doesn't play a stale alert.
            if (recent != null && (now - recent.Time).TotalMinutes < 2 && fired.Add(Id(recent, "A")))
            {
                Log.Info($"Adhan entered: {recent.Key} {recent.Time:HH:mm}");
                AdhanEntered?.Invoke(recent);
            }
            else if (newAlert == AlertState.Near && fired.Add(alertId))
            {
                Log.Info($"Reminder: {next.Key} at {next.Time:HH:mm}");
                Reminder?.Invoke(next);
            }

            if (fired.Count > 32)
            {
                string t = today.ToString("yyyyMMdd"), d = day.ToString("yyyyMMdd");
                fired.RemoveWhere(x => !x.StartsWith(t) && !x.StartsWith(d));
            }
        }

        private static double Window(Settings s, string key, DateTime adhan) =>
            Math.Max(s.AfterAdhanMinutes, ((s.IqamaTime(key, adhan) ?? adhan) - adhan).TotalMinutes);
        private static string Id(PrayerRow r, string kind) => $"{r.Time:yyyyMMdd}-{r.Key}-{kind}";
    }
}
