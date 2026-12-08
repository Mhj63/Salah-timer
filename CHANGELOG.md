# Changelog

## 0.1.0 (unreleased)

First version. Forked from Awqat Salaat 4.2.3 and cut down to a Bahrain-only, English-only app.

### Added
- Apache 2.0 licence with a NOTICE file; Awqat Salaat's MIT notice kept in THIRD-PARTY-NOTICES.md.
- Official Bahrain and Al Zubarah timetable built into the exe. No internet needed for prayer times.
- Shia timings option (+10 minutes on every prayer except Shuruq).
- Iqama after each adhan, shown as a countdown or a clock time. Defaults: Fajr 25, Dhuhr 20, Asr 25, Maghrib 10, Isha 20 minutes.
- Jumu'ah replaces Dhuhr on Fridays.
- Live "Adhan in" countdown on the next prayer in the panel, switching to "Iqama in" after the adhan. Each row shows its iqama time and minutes.
- Alert sounds: built-in chime, adhan by Ahmed Alnufais, or your own MP3 or WAV file.
- Notification pop-up with an OK button. OK stops the sound.
- Auto mute while a full-screen app, a presentation, or Focus / Do not disturb is on.
- First-run question about starting with Windows.

### Kept from Awqat Salaat
- Taskbar widget (next prayer and countdown) and tray icon, on Windows 10 and 11.
- Reminder before the adhan (default 10 min) and highlight after it (default 30 min).
- Hijri (Umm al-Qura, adjustable) and Gregorian dates.
- Compact mode, manual widget position.
- Theme (System, Light, Dark) and accent colour.
- Location detection (display only), GitHub update check, logging.

### Removed
- WinUI 3 / Windows App SDK, .NET 6, and the Deskband build. The app now runs on .NET Framework 4.8, which Windows already includes.
- Online prayer-time services, calculation methods, CSV import, and location search.
- The original's adhan recordings (about 13 MB) and Quran fonts.
- Arabic, Turkish and Kurdish translations (English only for now).
- Ayah panel, monthly calendar, multi-monitor options, lock-screen status.
- The in-app Learn page. It now lives in `docs/LEARN.md`.
