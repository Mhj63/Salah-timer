using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SalahTimer.Core;
using SalahTimer.Taskbar;
using SalahTimer.UI;
using WinForms = System.Windows.Forms;

namespace SalahTimer
{
    public partial class App : Application
    {
        private const string MutexName = "Local\\SalahTimer.SingleInstance";
        private const string ShowEventName = "Local\\SalahTimer.ShowPanel";

        public static App Instance => (App)Current;
        public static ImageSource IconImage { get; private set; }

        private Mutex mutex;
        private EventWaitHandle showEvent;
        private PrayerModel model;
        private TaskbarWidget widget;                                     // main taskbar
        private readonly List<TaskbarWidget> extraWidgets = new List<TaskbarWidget>(); // other monitors
        private TaskbarWidget activeWidget;                               // the one last clicked
        private bool widgetHidden;
        private WinForms.NotifyIcon tray;
        private WinForms.ToolStripMenuItem trayShowHide;
        private DispatcherTimer timer;
        private int tickCount;
        private HwndSource messageWindow;
        private uint taskbarCreatedMsg;

        private PanelWindow panel;
        private DateTime panelClosedAt;
        private SettingsWindow settingsWindow;
        private NotificationWindow notification;
        private bool lastDetectLocation;
        private string appliedHotkey;
        private bool hotkeySuspended;

        protected override void OnStartup(StartupEventArgs e)
        {
            // --- Single instance: a second launch just opens the panel of the running one.
            mutex = new Mutex(true, MutexName, out bool isFirst);
            bool justUpdated = Array.IndexOf(e.Args, Updater.UpdatedArg) >= 0;
            if (!isFirst && justUpdated)
            {
                // The old copy is still closing after an update: wait for it instead of quitting.
                try { isFirst = mutex.WaitOne(TimeSpan.FromSeconds(15)); }
                catch (AbandonedMutexException) { isFirst = true; }
            }
            if (!isFirst)
            {
                try { EventWaitHandle.OpenExisting(ShowEventName).Set(); } catch { }
                Shutdown();
                return;
            }
            showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            new Thread(() =>
            {
                while (showEvent.WaitOne()) Dispatcher.BeginInvoke(new Action(() => OpenPanel()));
            }) { IsBackground = true }.Start();

            base.OnStartup(e);

            DispatcherUnhandledException += (s, ex) =>
            {
                Log.Error("Unhandled UI exception", ex.Exception);
                ex.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += (s, ex) => Log.Error("Unhandled exception", ex.ExceptionObject as Exception);

            WinForms.Application.EnableVisualStyles(); // modern tray menu rendering
            Settings.Load();
            Log.Prune();
            Updater.CleanUp();
            Log.Info($"Salah timer {AppInfo.VersionText} starting on Windows build {Native.WindowsBuild}");
            Theme.Initialize();
            IconImage = LoadIconImage();

            model = new PrayerModel();
            model.Reminder += OnReminder;
            model.AdhanEntered += OnAdhan;
            model.AlertCleared += () => { if (!notificationIsTest) CloseNotification(); };   // a test pop-up stays until OK
            model.Tick();

            CreateTray();
            CreateMessageWindow();
            ApplyHotkey();
            EnsureWidgets();

            timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(1) };
            timer.Tick += Timer_Tick;
            timer.Start();

            lastDetectLocation = Settings.Current.DetectLocation;
            Settings.Changed += OnSettingsChanged;
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplaysChanged;

            Dispatcher.BeginInvoke(new Action(FirstRunPrompt), DispatcherPriority.ApplicationIdle);
            if (justUpdated)
                tray.ShowBalloonTip(4000, "Salah timer", $"Updated to version {AppInfo.VersionText}.", WinForms.ToolTipIcon.None);
            _ = Task.Delay(TimeSpan.FromSeconds(20)).ContinueWith(t => Dispatcher.BeginInvoke(new Action(BackgroundChecks)));
        }

        // --- Clock -------------------------------------------------------------

        private void Timer_Tick(object sender, EventArgs e)
        {
            try { model.Tick(); }
            catch (Exception ex) { Log.Error("Tick failed", ex); }

            // A light safety check every 15 s (tray icons added or removed shift the widget).
            // Monitors and Explorer restarts are handled by events, not by polling.
            if (++tickCount % 15 == 0) EnsureWidgets();
        }

        private void EnsureWidget()
        {
            if (widgetHidden) return;
            if (widget != null && widget.IsAlive)
            {
                widget.UpdatePosition();
                return;
            }

            widget?.Dispose();
            widget = TaskbarWidget.TryCreate(model);
            Wire(widget);
        }

        private void EnsureWidgets()
        {
            if (widgetHidden) return;
            EnsureWidget();

            // One widget per extra monitor taskbar; added and removed as monitors come and go.
            var wanted = Settings.Current.AllTaskbars ? TaskbarWidget.SecondaryTaskbars() : new List<IntPtr>();
            for (int i = extraWidgets.Count - 1; i >= 0; i--)
            {
                var w = extraWidgets[i];
                if (w.IsAlive && wanted.Contains(w.ShellHandle)) { w.UpdatePosition(); continue; }
                w.Dispose();
                extraWidgets.RemoveAt(i);
            }
            foreach (var shell in wanted)
            {
                if (extraWidgets.Exists(w => w.ShellHandle == shell)) continue;
                var w = TaskbarWidget.TryCreate(model, shell);
                if (w == null) continue;
                Wire(w);
                extraWidgets.Add(w);
            }
        }

        // A monitor was plugged in or removed: Windows builds its taskbar a moment later.
        private void OnDisplaysChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(3));
                EnsureWidgets();
            }));
        }

        private void Wire(TaskbarWidget w)
        {
            if (w == null) return;
            w.View.Clicked += () => { activeWidget = w; TogglePanel(); };
            w.View.RightClicked += p => { activeWidget = w; ShowWidgetMenu(); };
        }

        private IEnumerable<TaskbarWidget> AllWidgets()
        {
            if (widget != null) yield return widget;
            foreach (var w in extraWidgets) yield return w;
        }

        private void DisposeWidgets()
        {
            widget?.Dispose();
            widget = null;
            foreach (var w in extraWidgets) w.Dispose();
            extraWidgets.Clear();
            activeWidget = null;
        }

        // --- Panel and windows -------------------------------------------------------

        // The panel opens above the widget that was clicked, on that monitor.
        private Rect? WidgetBounds()
        {
            var w = activeWidget != null && activeWidget.IsAlive ? activeWidget : widget;
            return w != null && w.IsAlive ? w.ScreenBounds() : (Rect?)null;
        }

        public void TogglePanel()
        {
            // Clicking the widget while the panel is open closes it. If the click itself just
            // deactivated (closed) the panel, don't reopen it straight away.
            if (panel != null) { panel.Close(); return; }
            if ((DateTime.Now - panelClosedAt).TotalMilliseconds < 300) return;
            OpenPanel();
        }

        public void OpenPanel()
        {
            if (panel != null) { panel.Activate(); return; }
            panel = new PanelWindow(model, WidgetBounds);
            panel.Closed += (s, e) => { panel = null; panelClosedAt = DateTime.Now; activeWidget = null; };
            panel.Show();
            panel.Activate();
        }

        public void ShowSettings()
        {
            if (settingsWindow == null)
            {
                settingsWindow = new SettingsWindow();
                settingsWindow.Closed += (s, e) => settingsWindow = null;
                settingsWindow.Show();
            }
            Bring(settingsWindow);
        }

        private static void Bring(Window w)
        {
            if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
            w.Activate();
        }

        // --- Alerts --------------------------------------------------------------

        private void OnReminder(PrayerRow p)
        {
            int mins = (int)Math.Ceiling((p.Time - Clock.Now).TotalMinutes);
            var body = $"Adhan at {Formats.Time(p.Time)}" + (p.Iqama.HasValue ? $" · Iqama {Formats.Time(p.Iqama.Value)}" : "");
            ShowAlert(false, $"{p.Name} in {mins} minute{(mins == 1 ? "" : "s")}", body, ReminderGlyph);
        }

        private void OnAdhan(PrayerRow p)
        {
            var body = $"Adhan {Formats.Time(p.Time)}" + (p.Iqama.HasValue ? $" · Iqama {Formats.Time(p.Iqama.Value)}" : "");
            ShowAlert(true, $"It's time for {p.Name}", body, AdhanGlyph);
        }

        /// <summary>A sample reminder or adhan alert for the next prayer, from Settings.</summary>
        public void TestAlert(bool adhanTime)
        {
            var now = Clock.Now;
            var p = model.Rows.FirstOrDefault(r => !r.IsShuruq && r.Time > now) ?? model.Rows[0];
            var body = $"Adhan {Formats.Time(p.Time)}" + (p.Iqama.HasValue ? $" · Iqama {Formats.Time(p.Iqama.Value)}" : "");
            int mins = Math.Max(1, Settings.Current.ReminderMinutes);
            var title = adhanTime ? $"It's time for {p.Name}" : $"{p.Name} in {mins} minute{(mins == 1 ? "" : "s")}";
            ShowAlert(adhanTime, title + " (test)", body, adhanTime ? AdhanGlyph : ReminderGlyph, test: true);
        }

        private const string ReminderGlyph = "\uEA8F", AdhanGlyph = "\uE7E7";   // same icons for real and test alerts
        private int alertSound;            // generation of the sound the current alert started
        private bool notificationIsTest;

        private void ShowAlert(bool adhanTime, string title, string body, string glyph, bool test = false)
        {
            CloseNotification();
            notificationIsTest = test;
            // A test ignores auto mute (not "Off") and always shows the pop-up.
            int gen = alertSound = Sound.PlayAlert(adhanTime, force: test && Settings.Current.Sound != AlertSound.Off);
            // The adhan recording is long, so it always gets a pop-up: OK is how you stop it.
            if (!test && !Settings.Current.ShowPopups && !(adhanTime && Sound.IsPlayingFile)) return;

            notification = new NotificationWindow(title, body, glyph);
            notification.Acknowledged += () =>
            {
                Sound.StopIf(gen);
                if (!test) model.Dismiss();
            };
            notification.Closed += (s, e) => { if (ReferenceEquals(notification, s)) notification = null; };
            notification.Show();
        }

        // Stops only the alert's own sound, so a preview playing in Settings isn't cut off.
        private void CloseNotification()
        {
            Sound.StopIf(alertSound);
            notificationIsTest = false;
            var n = notification;
            notification = null;
            n?.Close();
        }

        // --- First run, updates, location ----------------------------------------

        private void FirstRunPrompt()
        {
            if (Settings.Current.StartupAsked) return;
            var r = MessageBox.Show(
                "Start Salah timer automatically when you sign in to Windows?\n\nYou can change this later in Settings.",
                "Salah timer", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes);
            StartupRegistry.Set(r == MessageBoxResult.Yes);
            Settings.Current.StartupAsked = true;
            Settings.Save();
        }

        private async void BackgroundChecks()
        {
            var s = Settings.Current;
            if (s.DetectLocation) DetectLocation();

            if (s.CheckUpdates && AppInfo.RepoConfigured && (DateTime.Now - s.LastUpdateCheck).TotalHours >= 24)
            {
                try
                {
                    var u = await Online.CheckForUpdateAsync();
                    s.LastUpdateCheck = DateTime.Now;
                    Settings.Save();
                    if (u != null) AnnounceUpdate(u);
                }
                catch (Exception ex) { Log.Warn("Update check failed: " + ex.Message); }
            }

            // Release start-up memory; the app idles at a much smaller working set afterwards.
            try { Native.EmptyWorkingSet(Process.GetCurrentProcess().Handle); } catch { }
        }

        private bool updating;

        // The daily check only tells you; updating happens when you press the button in Settings.
        private void AnnounceUpdate(Online.UpdateInfo u)
        {
            tray.BalloonTipClicked -= OnUpdateBalloonClicked;
            tray.BalloonTipClicked += OnUpdateBalloonClicked;
            tray.ShowBalloonTip(8000, "Salah timer " + u.Version + " is available",
                "Open Settings > About and press Update now.", WinForms.ToolTipIcon.None);
        }

        private void OnUpdateBalloonClicked(object sender, EventArgs e)
        {
            tray.BalloonTipClicked -= OnUpdateBalloonClicked;
            ShowSettings();
        }

        internal async void InstallUpdate(Online.UpdateInfo u)
        {
            if (updating) return;
            updating = true;
            tray.ShowBalloonTip(4000, "Salah timer", $"Downloading version {u.Version}...", WinForms.ToolTipIcon.None);
            try
            {
                var dir = Path.Combine(Path.GetTempPath(), "SalahTimerUpdate");
                Directory.CreateDirectory(dir);
                bool installed = Updater.RunningInstalledCopy();

                if (installed && u.Setup != null)
                {
                    var setup = await Updater.DownloadAsync(u.Setup, Path.Combine(dir, $"SalahTimer-Setup-{u.Version}.exe"));
                    Log.Info("Update: running setup " + setup);
                    Updater.RunSetup(setup);   // Windows asks for permission; setup closes this app
                    Quit();
                    return;
                }

                if (!installed && u.Portable != null)
                {
                    var exe = AppInfo.ExePath;
                    var fresh = await Updater.DownloadAsync(u.Portable, Path.Combine(Path.GetDirectoryName(exe), "SalahTimer.new.exe"));
                    Updater.ReplaceExe(exe, fresh);
                    Log.Info("Update: replaced exe with " + u.Version);
                    Updater.StartNewCopy(exe);
                    Quit();
                    return;
                }

                throw new InvalidOperationException("This release has no file for this kind of copy.");
            }
            catch (Exception ex)
            {
                updating = false;
                Log.Error("Automatic update failed", ex);
                var r = MessageBox.Show($"Salah timer couldn't update automatically.\n{ex.Message}\n\nOpen the download page instead?",
                    "Salah timer update", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (r == MessageBoxResult.Yes) OpenUrl(u.Url);
            }
        }

        private static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }
        private void OnSettingsChanged()
        {
            var s = Settings.Current;
            if (s.DetectLocation && !lastDetectLocation) DetectLocation();
            lastDetectLocation = s.DetectLocation;
            if (!hotkeySuspended && HotkeyKeyText(s) != appliedHotkey) ApplyHotkey();
            model.Tick();
            EnsureWidgets();
        }

        private async void DetectLocation()
        {
            try
            {
                var place = await Online.DetectLocationAsync();
                if (place != null && place != Settings.Current.DetectedLocation)
                {
                    Settings.Current.DetectedLocation = place;
                    Settings.Save();
                }
                Log.Info("Location: " + (place ?? "unavailable"));
            }
            catch (Exception ex) { Log.Warn("Location detection failed: " + ex.Message); }
        }

        // --- Tray icon and menus ------------------------------------------------------

        private void CreateTray()
        {
            var menu = new WinForms.ContextMenuStrip();
            menu.Items.Add("Open", null, (s, e) => OpenPanel());
            menu.Items.Add("Settings", null, (s, e) => ShowSettings());
            menu.Items.Add(new WinForms.ToolStripSeparator());
            trayShowHide = new WinForms.ToolStripMenuItem("Hide widget", null, (s, e) => ToggleWidget());
            menu.Items.Add(trayShowHide);
            menu.Items.Add("Move widget", null, (s, e) => widget?.BeginDrag());
            menu.Items.Add("Reset widget position", null, (s, e) => ResetWidgets());
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add("Exit", null, (s, e) => Quit());

            System.Drawing.Icon icon;
            using (var st = typeof(App).Assembly.GetManifestResourceStream("SalahTimer.app.ico"))
                icon = new System.Drawing.Icon(st, WinForms.SystemInformation.SmallIconSize);

            tray = new WinForms.NotifyIcon
            {
                Icon = icon,
                Text = "Salah timer",
                ContextMenuStrip = menu,
                Visible = true,
            };
            tray.MouseClick += (s, e) => { if (e.Button == WinForms.MouseButtons.Left) ShowSettings(); };
            tray.MouseMove += (s, e) =>
            {
                var t = $"Salah timer\n{model.WidgetName} {model.WidgetTime} · {model.WidgetLabel} {model.WidgetValue}";
                tray.Text = t.Length > 63 ? t.Substring(0, 63) : t;
            };
        }

        private void ShowWidgetMenu()
        {
            var target = activeWidget ?? widget;
            var m = new ContextMenu();
            m.Items.Add(Item("Open", OpenPanel));
            m.Items.Add(Item("Settings", ShowSettings));
            m.Items.Add(new Separator());
            m.Items.Add(Item("Move widget", () => target?.BeginDrag()));
            m.Items.Add(Item("Reset widget position", ResetWidgets));
            m.Items.Add(Item("Hide widget", ToggleWidget));
            m.Items.Add(new Separator());
            m.Items.Add(Item("Exit", Quit));
            m.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            m.IsOpen = true;
        }

        private void ResetWidgets()
        {
            foreach (var w in AllWidgets()) w.ResetPosition();
        }

        private static MenuItem Item(string header, Action a)
        {
            var mi = new MenuItem { Header = header };
            mi.Click += (s, e) => a();
            return mi;
        }

        private void ToggleWidget()
        {
            widgetHidden = !widgetHidden;
            if (widgetHidden)
            {
                DisposeWidgets();
                tray.ShowBalloonTip(3000, "Salah timer", "The widget is hidden. Salah timer keeps running in the system tray.", WinForms.ToolTipIcon.None);
            }
            else EnsureWidgets();
            trayShowHide.Text = widgetHidden ? "Show widget" : "Hide widget";
            Log.Info("Widget hidden: " + widgetHidden);
        }

        /// <summary>Hidden window that hears "TaskbarCreated" (Explorer restarted) so the widget is re-injected at once.</summary>
        private void CreateMessageWindow()
        {
            taskbarCreatedMsg = Native.RegisterWindowMessage("TaskbarCreated");
            messageWindow = new HwndSource(new HwndSourceParameters("SalahTimerMessages") { Width = 0, Height = 0, WindowStyle = 0 });
            messageWindow.AddHook((IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (msg == Hotkey.WM_HOTKEY && w.ToInt32() == Hotkey.Id)
                {
                    handled = true;
                    TogglePanel();
                    return IntPtr.Zero;
                }
                if ((uint)msg == taskbarCreatedMsg)
                {
                    Log.Info("Taskbar re-created (Explorer restarted)");
                    DisposeWidgets();
                    Dispatcher.BeginInvoke(new Action(EnsureWidgets), DispatcherPriority.Background);
                }
                return IntPtr.Zero;
            });
        }

        private static ImageSource LoadIconImage()
        {
            using (var st = typeof(App).Assembly.GetManifestResourceStream("SalahTimer.app.ico"))
            {
                var dec = new IconBitmapDecoder(st, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                BitmapFrame best = dec.Frames[0];
                foreach (var f in dec.Frames) if (f.PixelWidth == 32) best = f;
                best.Freeze();
                return best;
            }
        }

        // --- Keyboard shortcut -----------------------------------------------------

        /// <summary>True while the saved shortcut is registered with Windows.</summary>
        public bool HotkeyActive { get; private set; }

        private static string HotkeyKeyText(Settings s) => s.HotkeyEnabled + ":" + s.HotkeyModifiers + ":" + s.HotkeyKey;

        public void ApplyHotkey()
        {
            var s = Settings.Current;
            var hwnd = messageWindow?.Handle ?? IntPtr.Zero;
            Hotkey.Unregister(hwnd);
            HotkeyActive = s.HotkeyEnabled && Hotkey.Register(hwnd, s.HotkeyModifiers, s.HotkeyKey);
            appliedHotkey = HotkeyKeyText(s);
            if (s.HotkeyEnabled && !HotkeyActive)
                Log.Warn("Shortcut " + Hotkey.Describe(s.HotkeyModifiers, s.HotkeyKey) + " is already used by another app");
        }

        /// <summary>Releases the shortcut while Settings records a new one, so the keys reach the recorder.</summary>
        public void SuspendHotkey()
        {
            hotkeySuspended = true;
            Hotkey.Unregister(messageWindow?.Handle ?? IntPtr.Zero);
            HotkeyActive = false;
        }

        /// <summary>Tries a new shortcut. On success it's saved; if another app owns it, the old one comes back.</summary>
        public bool TrySetHotkey(int mods, int vk)
        {
            var hwnd = messageWindow?.Handle ?? IntPtr.Zero;
            Hotkey.Unregister(hwnd);
            if (!Hotkey.Register(hwnd, mods, vk))
            {
                hotkeySuspended = false;
                ApplyHotkey();
                return false;
            }
            Hotkey.Unregister(hwnd);
            hotkeySuspended = false;
            var s = Settings.Current;
            s.HotkeyModifiers = mods;
            s.HotkeyKey = vk;
            s.HotkeyEnabled = true;
            Settings.Save();
            ApplyHotkey();
            return true;
        }

        public void ResumeHotkey()
        {
            hotkeySuspended = false;
            ApplyHotkey();
        }

        public void Quit()
        {
            Log.Info("Exiting");
            timer?.Stop();
            CloseNotification();
            Sound.Stop();
            Hotkey.Unregister(messageWindow?.Handle ?? IntPtr.Zero);
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplaysChanged;
            DisposeWidgets();
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            messageWindow?.Dispose();
            Shutdown();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (tray != null) tray.Visible = false;
            try { mutex?.ReleaseMutex(); } catch { }
            base.OnExit(e);
        }
    }
}
