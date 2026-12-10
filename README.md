<p align="center">
  <img src="docs/images/icon.png" width="96" alt="Salah timer icon">
</p>
<h1 align="center">Salah timer</h1>
<p align="center">Bahrain prayer times on your Windows taskbar.</p>
<p align="center"><a href="../../releases/latest"><b>Download for Windows 10 and 11</b></a></p>
<p align="center"><img src="docs/images/panel.png" width="300" alt="Salah timer panel with today's prayer and iqama times"></p>

## Features

- **Taskbar widget** with the next prayer, its time and a countdown, on every monitor's taskbar.
- **Keyboard shortcut:** Ctrl + Alt + S opens the panel from anywhere. Record your own, or turn it off.
- **Official timings:** the Bahrain and Al Zubarah timetable is built in, so prayer times work offline.
- **Iqama** for each prayer, as minutes after the adhan or a time you type.
- **Alerts:** a reminder before the adhan, then a chime, the adhan or your own sound.
- **Hijri and Gregorian dates**, Jumu'ah on Fridays, 12 or 24 hour clock.
- **Looks like Windows:** follows light or dark mode and your accent colour, or pick green, gold, or your own colour by typing a hex value.
- **Updates on request:** press Update now and it downloads, checks and installs the new version.
- **Small and private:** a 2.5 MB installer, or a single exe under 1 MB. No ads, no telemetry.

## How to use

### Install and first run

1. From the [latest release](../../releases/latest), download **SalahTimer-Setup** (the file name ends in the version, such as `SalahTimer-Setup-0.1.4.exe`).
2. Run it. When Windows asks **"Do you want to allow this app to make changes?"**, choose **Yes**.
3. Choose **I accept the agreement**, then **Next** and **Install**. It installs to `C:\Program Files\Salah timer` and adds Salah timer to the Start menu.
4. Leave **Open Salah timer now** ticked and choose **Finish**.
5. On first start it asks once whether to start with Windows.

<img src="docs/images/installer.png" width="480" alt="Salah timer setup showing the licence agreement">

Prefer not to install? Download `SalahTimer.exe` from the same release. It runs from wherever you put it.

The app isn't code-signed yet. If Windows says **"Windows protected your PC"**, choose **More info > Run anyway**. If **Smart App Control** is on, it blocks the app and offers no exception. A Microsoft Store version is planned.

### The widget and the panel

<img src="docs/images/widget.png" width="134" alt="Taskbar widget showing Fajr and the time left">

| Do this | To get |
|---|---|
| Look at the widget | Next prayer, its time, and "After" with the time left |
| Click the widget | The panel: both dates, today's times and iqama |
| Press **Ctrl + Alt + S** | Open or close the panel from anywhere |
| Click the tray icon | Settings |
| Right-click the widget or tray icon | Open, Settings, move, hide, exit |

With more than one monitor, the widget appears on each screen's taskbar, and clicking one opens the panel on that screen. This needs **Show my taskbar on all displays** turned on in Windows (Settings > Personalization > Taskbar > Taskbar behaviours). To keep it on the main screen only, turn off **Settings > General > Show on every monitor**.

On a centred Windows 11 taskbar the widget sits at the far left, otherwise next to the system tray. To move it, right-click, choose **Move widget**, drag, then click to drop it.

### Keyboard shortcut

<img src="docs/images/settings-general.png" width="420" alt="General settings with the keyboard shortcut">

**Ctrl + Alt + S** opens and closes the panel from any app. To change it, go to **Settings > General > Keyboard shortcut**, click the shortcut and press the keys you want. Esc cancels, and **Reset** brings back Ctrl + Alt + S. The switch next to it turns the shortcut off.

The shortcut must include Ctrl, Alt or Win. Salah timer won't accept one that Windows or most apps already use, such as Ctrl + C or Win + L. If another app owns the keys you pressed, it tells you and keeps your old shortcut.

### Iqama

<img src="docs/images/settings-iqama.png" width="420" alt="Iqama settings with a Countdown or Time switch for each prayer">

In **Settings > Iqama**, each prayer has its own switch:

- **Countdown** (default): set the minutes after the adhan. Defaults are Fajr 25, Dhuhr 20, Asr 25, Maghrib 10, Isha 20.
- **Time:** type the iqama time, such as `3:30`. If the box is empty, or the time doesn't fall within 3 hours after that day's adhan, the minutes are used.

After the adhan, the widget counts down to the iqama. In the last 5 minutes it flashes soft red.

<img src="docs/images/widget-iqama.png" width="140" alt="Taskbar widget flashing red with 4 minutes to the iqama">

### Alerts and sounds

<img src="docs/images/notification.png" width="364" alt="Reminder notification with an OK button">

<img src="docs/images/settings-alerts.png" width="420" alt="Alert settings">

In **Settings > Alerts**:

- **Reminder:** 10 minutes before the adhan by default. The widget pulses and a notification appears.
- **Sound:** Chime (default), Adhan, Custom or Off. With Adhan, the recording plays at prayer time and the reminder uses the chime. Custom accepts MP3, WAV, WMA or M4A.
- **OK** on the notification stops the sound.
- **Auto mute** keeps alerts silent during full-screen apps, presentations and Do not disturb. If you hear nothing, check this first.

### Colours

<img src="docs/images/settings-colours.png" width="420" alt="Appearance settings with four accent colours and a custom box">

In **Settings > Appearance**, choose the theme (System, Light or Dark) and an accent colour: your Windows accent, green, gold, or your own. For your own, type a hex value such as `#0F7B6C` in **Custom** and press Enter.

## Report a bug or suggest a feature

Use the [report page](https://mhj63.github.io/Salah-timer/), or **Settings > About > Report** in the app.

<img src="docs/images/settings-about.png" width="420" alt="About section of Settings with the Report button">

<img src="docs/images/report-page.png" width="420" alt="The report page">

After you press **Continue on GitHub**, the page says thank you and shows a status bar. It turns into a check mark once your report reaches GitHub.

<img src="docs/images/report-thanks.png" width="420" alt="Thank-you page with a check mark showing the report was sent">

## Updates

Updates install only when you ask. Salah timer checks GitHub once a day and shows a notice when a new version is out.

To update:
1. Open **Settings > About** and press **Check for updates**.
2. If a new version exists, the button changes to **Update now**. Press it.

   <img src="docs/images/update-now.png" width="420" alt="About section showing Update now">

3. Salah timer downloads the new version, checks it against GitHub's checksum, installs it and reopens. Installed copies show the Windows permission prompt; the plain exe replaces itself.

If anything goes wrong, it offers the download page instead.

## Settings and uninstall

Settings are saved in `%AppData%\Salah timer`.

To uninstall, open **Settings > Apps > Installed apps > Salah timer > Uninstall**. It asks which kind you want:

- **Full wipe:** removes the app and everything it created, including settings, logs, the Start with Windows entry and the downloaded setup file.
- **Normal uninstall:** removes the app and keeps your settings for a later reinstall.

<img src="docs/images/uninstall.png" width="420" alt="Uninstall asking for a full wipe or a normal uninstall">

Using the plain `SalahTimer.exe`? Turn off **Start with Windows**, exit from the tray menu, then delete the exe and the folder above.

## Privacy

Prayer times never need the internet. The app goes online only for a daily update check with GitHub (can be turned off), to download an update when you say yes, and, if you turn on **Detect my location**, to send rounded coordinates to OpenStreetMap for a place name.

## Build from source

With the [.NET SDK](https://dotnet.microsoft.com/download) 8 or later:

```powershell
cd src\SalahTimer
dotnet build -c Release
```

The exe is written to `bin\Release\net48`. The installer is built from `installer\SalahTimer.iss` with [Inno Setup](https://jrsoftware.org/isinfo.php). How the timetable was checked is in [docs/LEARN.md](docs/LEARN.md).

## Licence and credits

**Salah timer by Mhj63**, under the [Apache License 2.0](LICENSE). Free to use, change and share. Anyone who redistributes it or a derivative, free or paid, must keep the [NOTICE](NOTICE) crediting Salah timer by Mhj63 and Awqat Salaat.

- Based on [Awqat Salaat](https://github.com/Khiro95/Awqat-Salaat) by Khiro ([MIT](THIRD-PARTY-NOTICES.md)).
- Adhan recording by Ahmed Alnufais, not covered by the Apache licence.
- Timetable data from [pray.bh](https://pray.bh).
