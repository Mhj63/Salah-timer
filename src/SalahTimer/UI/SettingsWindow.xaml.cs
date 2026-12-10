using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using SalahTimer.Core;

namespace SalahTimer.UI
{
    public partial class SettingsWindow : Window
    {
        private readonly SettingsProxy proxy = new SettingsProxy();

        public SettingsWindow()
        {
            InitializeComponent();
            DataContext = proxy;
            Icon = App.IconImage;
            aboutIcon.Source = App.IconImage;
            versionText.Text = $"Salah timer {AppInfo.VersionText}";
            updateStatus.Text = AppInfo.RepoConfigured ? "" : "Update source not configured in this build.";
            updateButton.IsEnabled = AppInfo.RepoConfigured;

            BuildSwatches();
            UpdateLocationText();
            UpdateSoundText();
            UpdateHotkeyText();
            UpdateAccentText();

            SourceInitialized += (s, e) => Theme.StyleWindow(this, transient: false);
            Theme.Changed += OnThemeChanged;
            Settings.Changed += UpdateLocationText;
            Settings.Changed += UpdateSoundText;
            Settings.Changed += UpdateHotkeyText;
            Settings.Changed += UpdateAccentText;
            lastSound = Settings.Current.Sound;
            UpdatePlayButton();
            UpdateIqamaText();
            Sound.Changed += UpdatePlayButton;
            Settings.Changed += OnSoundSettingChanged;
            Settings.Changed += UpdateIqamaText;
            Closed += (s, e) =>
            {
                Sound.Changed -= UpdatePlayButton;
                Settings.Changed -= OnSoundSettingChanged;
                Settings.Changed -= UpdateIqamaText;
                // Closing Settings stops the preview (not a real alert that may be playing).
                if (Sound.Generation == previewGen) Sound.Stop();
                Theme.Changed -= OnThemeChanged;
                Settings.Changed -= UpdateLocationText;
                Settings.Changed -= UpdateSoundText;
                Settings.Changed -= UpdateHotkeyText;
                Settings.Changed -= UpdateAccentText;
                if (recording) App.Instance.ResumeHotkey();
            };
        }

        // Enter saves a typed time (otherwise it saves when the box loses focus).
        private void TimeBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter) ((TextBox)sender).GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            (System.Windows.Input.Keyboard.FocusedElement as TextBox)?.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            base.OnClosing(e);
        }

        // WPF scrolls a full step for every wheel message, however small. Touchpads send many small
        // ones, so scale by the actual delta. A mouse notch (120) still moves 48 px as before.
        private void Scroller_PreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
        {
            e.Handled = true;
            scroller.ScrollToVerticalOffset(scroller.VerticalOffset - e.Delta * 0.4);
            scroller.UpdateLayout();
        }

        private void OnThemeChanged() => Theme.StyleWindow(this, transient: false);

        private void UpdateLocationText()
        {
            var s = Settings.Current;
            string status = !s.DetectLocation ? "Off: the panel shows Bahrain."
                : string.IsNullOrEmpty(s.DetectedLocation) ? "On: looking up your location..."
                : "Detected: " + s.DetectedLocation;
            detectRow.Description = "Uses Windows location and OpenStreetMap to name your area. Prayer times always use the Bahrain timetable.\n" + status;
        }

        private void BuildSwatches()
        {
            var conv = (MatchConverter)Resources["Match"];
            foreach (var (name, hex) in Theme.Accents)
            {
                var rb = new RadioButton
                {
                    Style = (Style)FindResource("Swatch"),
                    GroupName = "accent",
                    ToolTip = name,
                };
                if (hex == null)
                {
                    // "Windows accent": a split swatch hint
                    rb.Background = new SolidColorBrush(Color.FromRgb(0x59, 0xA7, 0xE3)); // shown as solid blue; it still follows the Windows accent
                }
                else rb.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

                rb.SetBinding(RadioButton.IsCheckedProperty, new Binding("[Accent]")
                {
                    Converter = conv,
                    ConverterParameter = hex ?? "",
                    Mode = BindingMode.TwoWay,
                });
                swatches.Children.Add(rb);
            }

            // Fourth swatch: the custom colour, set with the hex box below.
            customSwatch = new RadioButton { Style = (Style)FindResource("Swatch"), GroupName = "accent" };
            customSwatch.Checked += (s, e) =>
            {
                if (syncingAccent) return;
                var c = Settings.Current.CustomAccent;
                if (c == null) { hexBox.Focus(); accentError = "Type a colour below, like #0F7B6C, then press Enter."; UpdateAccentText(); return; }
                Settings.Current.Accent = c;
                Settings.Save();
                proxy.Refresh();
            };
            swatches.Children.Add(customSwatch);
        }

        // --- Custom accent colour ----------------------------------------------------

        private string accentError;
        private RadioButton customSwatch;
        private bool syncingAccent;

        private void UpdateAccentText()
        {
            var s = Settings.Current;
            var custom = s.CustomAccent;
            if (!hexBox.IsKeyboardFocused) hexBox.Text = custom ?? "";

            syncingAccent = true;
            customSwatch.Background = custom != null
                ? (Brush)new SolidColorBrush((Color)ColorConverter.ConvertFromString(custom))
                : new SolidColorBrush(Color.FromRgb(0x80, 0x80, 0x80)); // greyed out until a custom colour is set
            customSwatch.ToolTip = custom != null ? "Custom: " + custom : "Custom: type a colour below";
            customSwatch.IsChecked = s.Accent != null && !Settings.IsFixedAccent(s.Accent);
            syncingAccent = false;

            accentRow.Description = accentError
                ?? (s.Accent == null ? "Following your Windows accent colour."
                : Settings.IsFixedAccent(s.Accent) ? "Using a preset colour."
                : "Using your custom colour " + s.Accent + ".");
        }

        private void ApplyHex()
        {
            var text = hexBox.Text.Trim();
            if (text.Length == 0) { accentError = null; UpdateAccentText(); return; }
            if (!text.StartsWith("#")) text = "#" + text;
            if (!System.Text.RegularExpressions.Regex.IsMatch(text, "^#[0-9A-Fa-f]{6}$"))
            {
                accentError = "\"" + hexBox.Text.Trim() + "\" isn't a colour. Use six hex digits, like #0F7B6C.";
                UpdateAccentText();
                return;
            }
            accentError = null;
            Settings.Current.CustomAccent = text.ToUpperInvariant();
            Settings.Current.Accent = Settings.Current.CustomAccent;
            Settings.Save();
            proxy.Refresh();
        }

        private void HexBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) { ApplyHex(); e.Handled = true; }
        }

        private void HexBox_LostFocus(object sender, KeyboardFocusChangedEventArgs e) => ApplyHex();

        // --- Keyboard shortcut recorder --------------------------------------------

        private bool recording;
        private string hotkeyMessage;

        private void UpdateHotkeyText()
        {
            if (recording) return;
            var s = Settings.Current;
            var text = Hotkey.Describe(s.HotkeyModifiers, s.HotkeyKey);
            hotkeyButton.Content = text;
            hotkeyRow.Description = hotkeyMessage
                ?? (!s.HotkeyEnabled ? "Off. Turn it on to open the panel from anywhere."
                : App.Instance.HotkeyActive ? "Press " + text + " anywhere to open or close the panel. Click the shortcut to record a new one."
                : text + " is already used by another app. Click it to record a different one.");
        }

        private void Hotkey_Click(object sender, RoutedEventArgs e)
        {
            if (recording) return;
            recording = true;
            hotkeyMessage = null;
            App.Instance.SuspendHotkey();
            hotkeyButton.Content = "Press keys...";
            hotkeyRow.Description = "Press the shortcut you want. Esc cancels.";
            hotkeyButton.Focus();
        }

        private void Hotkey_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!recording) return;
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            int mods = CurrentModifiers();

            if (key == Key.Escape && mods == 0) { StopRecording(null); return; }
            if (Hotkey.IsModifierKey(key)) { hotkeyButton.Content = Hotkey.Describe(mods, 0) + " + ..."; return; }

            int vk = KeyInterop.VirtualKeyFromKey(key);
            var problem = Hotkey.Problem(mods, vk);
            if (problem != null) { hotkeyRow.Description = problem + " Try again, or press Esc."; return; }

            if (App.Instance.TrySetHotkey(mods, vk))
            {
                StopRecording(null);
            }
            else
            {
                App.Instance.SuspendHotkey();
                hotkeyRow.Description = Hotkey.Describe(mods, vk) + " is already used by another app. Try another, or press Esc.";
            }
        }

        private void Hotkey_PreviewKeyUp(object sender, KeyEventArgs e)
        {
            if (recording) e.Handled = true; // stops Space or Enter from clicking the button again
        }

        private void Hotkey_LostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (recording) StopRecording(null);
        }

        private void StopRecording(string message)
        {
            if (!recording) return;
            recording = false;
            hotkeyMessage = message;
            App.Instance.ResumeHotkey();
            UpdateHotkeyText();
            UpdateAccentText();
        }

        private void HotkeyReset_Click(object sender, RoutedEventArgs e)
        {
            if (recording) StopRecording(null);
            hotkeyMessage = null;
            if (!App.Instance.TrySetHotkey(Hotkey.DefaultModifiers, Hotkey.DefaultKey))
                hotkeyMessage = "Alt + S is already used by another app. Click the shortcut to record a different one.";
            UpdateHotkeyText();
            UpdateAccentText();
        }

        private static int CurrentModifiers()
        {
            int m = 0;
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) m |= Hotkey.ModCtrl;
            if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0) m |= Hotkey.ModAlt;
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) m |= Hotkey.ModShift;
            if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) m |= Hotkey.ModWin;
            return m;
        }

        private int previewGen;            // the sound this window's Play button started
        private AlertSound lastSound;

        // Play, pause while a sound file is playing, and resume a preview where it was paused.
        private void TestSound_Click(object sender, RoutedEventArgs e)
        {
            if (Sound.IsPaused && Sound.Generation == previewGen) Sound.Resume();
            else if (Sound.IsPlayingFile && !Sound.IsPaused) Sound.Pause();
            else if (Settings.Current.Sound != AlertSound.Off) previewGen = Sound.PlayAlert(adhanTime: true, force: true);
            UpdatePlayButton();
        }

        // Picking another sound stops the preview and forgets a pause, so Play starts the new sound from the beginning.
        private void OnSoundSettingChanged()
        {
            var now = Settings.Current.Sound;
            if (now != lastSound)
            {
                lastSound = now;
                if (Sound.Generation == previewGen) Sound.Stop();
            }
            UpdatePlayButton();
        }

        // Shows the real state: Pause while a sound file plays, Resume for a paused preview, Play otherwise.
        private void UpdatePlayButton()
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(new Action(UpdatePlayButton)); return; }
            bool playing = Sound.IsPlayingFile && !Sound.IsPaused;
            bool resumable = Sound.IsPaused && Sound.Generation == previewGen;
            playIcon.Text = playing ? "\uE769" : "\uE768";
            playButton.ToolTip = playing ? "Pause" : resumable ? "Resume" : "Play";
            playButton.IsEnabled = playing || resumable || Settings.Current.Sound != AlertSound.Off;
        }

        // --- Iqama time check ------------------------------------------------------

        private readonly System.Collections.Generic.Dictionary<string, string> typedIqama = new System.Collections.Generic.Dictionary<string, string>();

        // Remember what was typed: an unreadable time is cleared on save, and the row should say why.
        private void TimeBox_PreviewLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            var box = (TextBox)sender;
            typedIqama[(string)box.Tag] = box.Text.Trim();
        }

        /// <summary>Under each prayer set to "Time", says whether the typed time is used and, if not, why.</summary>
        private void UpdateIqamaText()
        {
            var s = Settings.Current;
            var today = PrayerTable.For(Clock.Now.Date);
            for (int i = 0; i < PrayerTable.Keys.Length; i++)
            {
                var key = PrayerTable.Keys[i];
                if (!(FindName("iqRow" + key) is SettingRow row)) continue;
                string baseText = key == "Dhuhr" ? "Jumu'ah" : null;
                string note = null;
                if (s.IqamaByTime(key))
                {
                    var adhan = today[i];
                    int min = s.IqamaFor(key);
                    string fallback = min > 0 ? $"the countdown ({min} min) is used" : "no iqama is shown";
                    var at = s.IqamaAt(key);
                    var fixedTime = s.FixedIqama(key, adhan);
                    typedIqama.TryGetValue(key, out var typed);
                    if (string.IsNullOrEmpty(at) && !string.IsNullOrEmpty(typed) && !Settings.IsClockText(typed))
                        note = $"\"{typed}\" isn't a time. Type one like 5:15 or 5:15 PM. Until then {fallback}.";
                    else if (string.IsNullOrEmpty(at))
                        note = $"Type the iqama time, like 5:15. Until then {fallback}.";
                    else if (!fixedTime.HasValue)
                        note = $"{at} isn't within 3 hours after today's adhan ({Formats.Time(adhan)}), so {fallback}.";
                    else
                        note = $"Iqama at {Formats.Time(fixedTime.Value)} today.";
                }
                row.Description = baseText == null ? note : note == null ? baseText : baseText + ". " + note;
                row.Stacked = note != null;   // a message gets the full width, with the controls below it
            }
        }

        private void TestReminder_Click(object sender, RoutedEventArgs e) => App.Instance.TestAlert(adhanTime: false);
        private void TestAdhan_Click(object sender, RoutedEventArgs e) => App.Instance.TestAlert(adhanTime: true);

        private void UpdateSoundText()
        {
            var p = Settings.Current.CustomSoundPath;
            // The file row only matters when Custom is chosen.
            customSoundRow.Visibility = Settings.Current.Sound == AlertSound.Custom ? Visibility.Visible : Visibility.Collapsed;
            customSoundRow.Description = string.IsNullOrEmpty(p) ? "No file chosen. Pick an MP3 or WAV."
                : System.IO.File.Exists(p) ? System.IO.Path.GetFileName(p)
                : System.IO.Path.GetFileName(p) + " (file not found, the app chime plays instead)";
        }

        private void BrowseSound_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Choose an alert sound",
                Filter = "Audio files (*.mp3;*.wav;*.wma;*.m4a)|*.mp3;*.wav;*.wma;*.m4a|All files (*.*)|*.*",
            };
            var cur = Settings.Current.CustomSoundPath;
            if (!string.IsNullOrEmpty(cur) && System.IO.File.Exists(cur)) dlg.InitialDirectory = System.IO.Path.GetDirectoryName(cur);
            if (dlg.ShowDialog(this) != true) return;

            Sound.Stop();
            Settings.Current.CustomSoundPath = dlg.FileName;
            Settings.Current.Sound = AlertSound.Custom;
            Settings.Save();
            proxy.Refresh();
            previewGen = Sound.PlayAlert(adhanTime: true, force: true);
            UpdatePlayButton();
        }

        private Online.UpdateInfo pendingUpdate;

        // First press checks. If a newer version exists the button becomes "Update now", and pressing it installs.
        private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
        {
            if (pendingUpdate != null)
            {
                updateButton.IsEnabled = false;
                updateStatus.Text = $"Downloading version {pendingUpdate.Version}. Salah timer will restart when it's done.";
                App.Instance.InstallUpdate(pendingUpdate);
                return;
            }

            updateButton.IsEnabled = false;
            updateStatus.Text = "Checking...";
            try
            {
                var u = await Online.CheckForUpdateAsync();
                Settings.Current.LastUpdateCheck = DateTime.Now;
                Settings.Save();
                if (u == null)
                {
                    updateStatus.Text = "You have the latest version.";
                }
                else if (u.Setup == null && u.Portable == null)
                {
                    updateStatus.Text = $"Version {u.Version} is available on the download page.";
                    Open(u.Url);
                }
                else
                {
                    pendingUpdate = u;
                    updateStatus.Text = $"Version {u.Version} is available. You have {AppInfo.VersionText}.";
                    updateButton.Content = "Update now";
                }
            }
            catch (Exception ex)
            {
                updateStatus.Text = "Couldn't check for updates. Check your internet connection.";
                Log.Error("Manual update check failed", ex);
            }
            finally
            {
                updateButton.IsEnabled = true;
            }
        }
        private void Learn_Click(object sender, RoutedEventArgs e)
        {
            if (AppInfo.RepoConfigured) Open(AppInfo.LearnUrl);
            else MessageBox.Show(this, "The GitHub repository isn't set in this build yet, so the Learn page can't open.", "Salah timer");
        }

        private void Report_Click(object sender, RoutedEventArgs e) => Open(AppInfo.ReportUrl);

        private void OpenLogs_Click(object sender, RoutedEventArgs e) => Open(AppInfo.LogDir);

        private static void Open(string target)
        {
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
            catch (Exception ex) { Log.Error("Opening " + target + " failed", ex); }
        }
    }
}
