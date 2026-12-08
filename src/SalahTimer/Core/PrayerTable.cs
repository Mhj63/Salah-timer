using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace SalahTimer.Core
{
    /// <summary>
    /// The official Bahrain ("Bahrain and Al Zubarah") timetable, embedded in the exe.
    /// Source: pray.bh perpetual table, 365 rows keyed MM-DD, Bahrain local time (UTC+3, no DST).
    /// 29 February reuses 28 February (difference is under one minute).
    /// </summary>
    internal static class PrayerTable
    {
        public static readonly string[] Keys = { "Fajr", "Shuruq", "Dhuhr", "Asr", "Maghrib", "Isha" };

        /// <summary>Minutes added to every prayer except Shuruq when Shia timings are selected.</summary>
        public const int ShiaOffsetMinutes = 10;

        private static readonly Dictionary<string, TimeSpan[]> Rows = LoadRows();

        private static Dictionary<string, TimeSpan[]> LoadRows()
        {
            var rows = new Dictionary<string, TimeSpan[]>(366);
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("SalahTimer.bahrain_prayer_times.csv"))
            using (var r = new StreamReader(s))
            {
                r.ReadLine(); // header: date,fajr,shurooq,dhuhr,asr,maghrib,isha
                string line;
                while ((line = r.ReadLine()) != null)
                {
                    if (line.Trim().Length == 0) continue;
                    var parts = line.Split(',');
                    var times = new TimeSpan[6];
                    for (int i = 0; i < 6; i++)
                    {
                        times[i] = TimeSpan.ParseExact(parts[i + 1].Trim(), @"hh\:mm", CultureInfo.InvariantCulture);
                    }
                    rows[parts[0].Trim()] = times;
                }
            }
            if (rows.Count != 365) throw new InvalidDataException($"Timetable has {rows.Count} rows, expected 365.");
            return rows;
        }

        /// <summary>Returns the six times for a Bahrain calendar date, with the Shia offset applied if selected.</summary>
        public static DateTime[] For(DateTime date, TimingSchool school)
        {
            var key = (date.Month == 2 && date.Day == 29) ? "02-28" : date.ToString("MM-dd", CultureInfo.InvariantCulture);
            var row = Rows[key];
            var result = new DateTime[6];
            for (int i = 0; i < 6; i++)
            {
                var t = date.Date + row[i];
                if (school == TimingSchool.Shia && Keys[i] != "Shuruq") t = t.AddMinutes(ShiaOffsetMinutes);
                result[i] = t;
            }
            return result;
        }
    }

    /// <summary>All timing logic runs on Bahrain wall-clock time, whatever the PC's time zone is.</summary>
    internal static class Clock
    {
        private static readonly TimeSpan BahrainOffset = TimeSpan.FromHours(3);
        public static DateTime Now => DateTimeOffset.UtcNow.ToOffset(BahrainOffset).DateTime;
    }
}
