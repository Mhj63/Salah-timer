# Salah timer

A small Windows taskbar widget that shows Bahrain's prayer times. It puts the next prayer and a countdown next to the clock, reminds you before the adhan, and counts down to the iqama.

It's a fork of [Awqat Salaat](https://github.com/Khiro95/Awqat-Salaat) by Khiro, cut down to Bahrain only and rebuilt as a single exe with nothing to install.

- **Plug and play:** one `SalahTimer.exe` of under 1 MB. It runs on .NET Framework 4.8, which Windows 10 (version 1903 and later) and Windows 11 already include.
- **Official timings:** the Bahrain and Al Zubarah timetable is built in, so prayer times never need the internet.
- **English only** in version 0.1.

## Features

| | |
|---|---|
| Taskbar widget | Next prayer, its time, and a countdown. Compact mode available. Drag it anywhere along the taskbar. |
| Panel | Click the widget: Hijri and Gregorian date, location, and all of today's times with iqama. The next prayer shows a live "Adhan in" countdown, which switches to "Iqama in" once the adhan enters. |
| Reminder | 10 minutes before each adhan (adjustable). The widget pulses and a notification appears. |
| Adhan alert | At the adhan the widget is highlighted for 30 minutes (adjustable) and a notification appears. OK stops the sound. |
| Iqama | Countdown to the iqama after each adhan. Default minutes: Fajr 25, Dhuhr 20, Asr 25, Maghrib 10, Isha 20. Each prayer can use a countdown (default) or a clock time you type. |
| Jumu'ah | Shown instead of Dhuhr on Fridays. |
| Timings | Sunni (default) or Shia (+10 minutes on every prayer except Shuruq). |
| Sound | Salah timer chime (default), the adhan by Ahmed Alnufais at prayer time (the reminder keeps the chime), your own MP3 or WAV file, or off. Auto mute during full-screen apps, presentations and Focus. |
| Look | Follows Windows light/dark mode and accent colour, or pick your own. |
| Other | Start with Windows (asked on first run), location name (optional), update check, logging. |

## Install

1. Download `SalahTimer.exe` from [Releases](../../releases).
2. Put it somewhere permanent, for example `C:\Users\<YOU>\AppData\Local\Programs\Salah timer\`.
3. Run it. It asks once whether to start with Windows.

Settings are stored in `%AppData%\Salah timer\settings.json`. To uninstall, quit from the tray icon, turn off "Start with Windows" first (or delete the `Salah timer` value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`), then delete the exe and that folder.

### "Windows protected your PC" or "An Application Control policy has blocked this file"

The exe isn't code-signed yet. SmartScreen shows a warning you can get past with **More info > Run anyway**. **Smart App Control** blocks unsigned apps completely, and there's no per-app exception. Until releases are signed, PCs with Smart App Control on can't run it.

## Build from source

Requires the [.NET SDK](https://dotnet.microsoft.com/download) (8 or later). The SDK is only needed to build. The finished exe targets .NET Framework 4.8.

```powershell
cd "<REPO_FOLDER>\src\SalahTimer"
dotnet build -c Release
# Output: bin\Release\net48\SalahTimer.exe
```

The update check reads this repository's releases (`RepoSlug` in `src/SalahTimer/Core/AppInfo.cs`; change it if you fork). Releases are tagged `vX.Y.Z`.

## Project layout

```
src/SalahTimer/
  App.xaml(.cs)          start-up, tray icon, alerts, single instance
  Core/                  timetable, prayer state machine, settings, sound, update check, location
  Taskbar/               taskbar injection (from Awqat Salaat's WinUI version) and Win32 calls
  UI/                    widget, panel, notification, settings, theme
  Assets/                timetable, icon, chime and adhan (all embedded in the exe)
data/                    the timetable as a plain CSV
docs/LEARN.md            how prayer times are set
```

## Timetable source

`data/bahrain_prayer_times.csv` has 365 rows (`date, fajr, shurooq, dhuhr, asr, maghrib, isha`) in Bahrain local time. It's the perpetual table used by [pray.bh](https://pray.bh). It matched the live site on the days checked. See [docs/LEARN.md](docs/LEARN.md) for details and the fitted calculation parameters.

## Privacy

Prayer times are computed offline. The app only goes online for two things:
- **Update check** (on by default): one request a day to the GitHub API.
- **Detect my location** (off by default): reads your position from Windows location services and sends rounded coordinates (3 decimals) to OpenStreetMap Nominatim to get a place name. That name is only shown in the panel.

There's no telemetry.

## Credits and licence

- Adhan recording: Ahmed Alnufais. It is not covered by this project's MIT licence; rights stay with their owner.
- [Awqat Salaat](https://github.com/Khiro95/Awqat-Salaat) by Khiro (MIT). Salah timer reuses its prayer state machine, taskbar injection technique and overall design.
- Timetable data: [pray.bh](https://pray.bh).
- Licensed under MIT. See [LICENSE](LICENSE).
