# How Salah timer sets prayer times

Salah timer shows the official Bahrain prayer timetable, known as the Bahrain and Al Zubarah timings. This page covers where the times come from, how they're worked out, and what each prayer time means.

## Where the times come from

The Ministry of Justice, Islamic Affairs and Waqf owns Bahrain's official prayer calendar. It doesn't publish a downloadable yearly file or an API, so Salah timer uses the day-by-day table from [pray.bh](https://pray.bh), which follows the same timings.

- The table has one row per day (365 rows) and is built into the app. Prayer times work offline.
- Times are Bahrain local time (UTC+3). Bahrain has no daylight saving.
- On 29 February the app uses the 28 February row. The difference is under a minute.
- One timetable covers the whole country.

To check the times, compare the app with pray.bh on any day. The app's table matched the site exactly on the days tested (4 and 7 December 2026).

## The calculation behind the table

The table was compared against a standard astronomical calculation to find the parameters it follows:

| Setting | Value |
|---|---|
| Fajr | Sun 18.0° below the horizon |
| Isha | Sun 18.0° below the horizon |
| Asr | Standard (shadow length equals object length + noon shadow) |
| Reference point | 26.170° N, 50.545° E |

With these settings the calculation stays within 2 minutes of the table on every day of the year (average gap 0.3 minutes). These parameters were inferred by fitting; neither the Ministry nor pray.bh has published them.

The common "Gulf Region" preset (Fajr 19.5°, Isha 90 minutes after Maghrib) gives different times and does not match Bahrain's timetable.

## Shia timings

The Shia option adds 10 minutes to Fajr, Dhuhr, Asr, Maghrib and Isha. Shuruq doesn't change. This is a simple fixed offset, not a separate Ja'fari calculation, so check it against your local mosque.

## Iqama

Iqama times are set as minutes after each adhan. The defaults are:

| Prayer | Minutes after adhan |
|---|---|
| Fajr | 25 |
| Dhuhr and Jumu'ah | 20 |
| Asr | 25 |
| Maghrib | 10 |
| Isha | 20 |

Change them in Settings > Iqama to match your mosque.

## Hijri date

The Hijri date uses the Umm al-Qura calendar built into Windows. Bahrain announces months by moon sighting, so the date can be a day off from the official one. Fix it in Settings > Prayer times > Hijri date adjustment.

## What each time means

These summaries follow the classical descriptions in the hadith of Jibril leading the Prophet ﷺ in prayer (Sunan Abi Dawud 393, Jami' at-Tirmidhi 149) and the hadith of 'Abdullah ibn 'Amr (Sahih Muslim 612). Related verses include Al-Isra 17:78, Hud 11:114, Ta-Ha 20:130 and Ar-Rum 30:17-18.

**Fajr.** Starts with the true dawn (al-fajr al-sadiq): light spreading along the eastern horizon from north to south that keeps growing. An earlier false dawn rises as a vertical band and fades back to darkness. Fajr ends at sunrise.

**Shuruq (sunrise).** Shown for reference. It isn't a prayer time; it marks the end of Fajr.

**Dhuhr.** Starts just after the sun passes its highest point and lasts until an object's shadow equals its length (plus its shadow at noon). On Fridays, Salah timer shows Jumu'ah in Dhuhr's place.

**Asr.** Starts when Dhuhr ends. Bahrain's timetable uses the majority (standard) view, where the shadow equals the object's length. The Hanafi view, a shadow twice the object's length, gives a later time and isn't used.

**Maghrib.** Starts at sunset and lasts until the red twilight fades.

**Isha.** Starts when the red twilight has gone. Its preferred time runs until the middle of the night, halfway between sunset and Fajr.

## A note on accuracy

Treat the app as a reminder. For fasting or praying right at the start of a time, go by the adhan from your local mosque. The original Awqat Salaat project gives the same advice.
