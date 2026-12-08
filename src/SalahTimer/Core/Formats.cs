using System;
using System.Globalization;

namespace SalahTimer.Core
{
    internal static class Formats
    {
        private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

        private static readonly string[] HijriMonths =
        {
            "Muharram", "Safar", "Rabi' I", "Rabi' II", "Jumada I", "Jumada II",
            "Rajab", "Sha'ban", "Ramadan", "Shawwal", "Dhu al-Qi'dah", "Dhu al-Hijjah"
        };

        private static readonly UmAlQuraCalendar UmAlQura = new UmAlQuraCalendar();

        public static string Time(DateTime t) =>
            Settings.Current.Use24Hour ? t.ToString("HH:mm", En) : t.ToString("h:mm tt", En);

        /// <summary>
        /// hh:mm, or hh:mm:ss. Seconds are cut off, never rounded, so a display without them always
        /// matches one with them. The last minute always shows seconds, so it never reads 00:00.
        /// </summary>
        public static string Countdown(TimeSpan span, bool seconds = false)
        {
            if (span < TimeSpan.Zero) span = span.Negate();
            var text = $"{(int)span.TotalHours:00}:{span.Minutes:00}";
            return seconds || span.TotalMinutes < 1 ? $"{text}:{span.Seconds:00}" : text;
        }
        public static string Gregorian(DateTime d) => d.ToString("d MMMM yyyy", En);
        public static string Weekday(DateTime d) => d.ToString("dddd", En);

        /// <summary>Hijri date (Umm al-Qura), shifted by the user's adjustment in days.</summary>
        public static string Hijri(DateTime d)
        {
            try
            {
                var shifted = d.AddDays(Settings.Current.HijriAdjustment);
                int y = UmAlQura.GetYear(shifted), m = UmAlQura.GetMonth(shifted), day = UmAlQura.GetDayOfMonth(shifted);
                return $"{day} {HijriMonths[m - 1]} {y} AH";
            }
            catch (ArgumentOutOfRangeException)
            {
                return ""; // outside Umm al-Qura range (after 2077)
            }
        }

        public static string HijriShort(DateTime d)
        {
            try
            {
                var shifted = d.AddDays(Settings.Current.HijriAdjustment);
                return $"{UmAlQura.GetDayOfMonth(shifted)} {HijriMonths[UmAlQura.GetMonth(shifted) - 1]}";
            }
            catch (ArgumentOutOfRangeException) { return ""; }
        }

        public static string PrayerName(string key, DateTime date) =>
            key == "Dhuhr" && date.DayOfWeek == DayOfWeek.Friday ? "Jumu'ah" : key;
    }
}
