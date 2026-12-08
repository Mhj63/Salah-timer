using System;
using System.Windows;
using SalahTimer.Core;

namespace SalahTimer.UI
{
    public partial class PanelWindow : Window
    {
        private readonly Func<Rect?> anchor;
        private bool closing;

        public PanelWindow(PrayerModel model, Func<Rect?> anchor)
        {
            InitializeComponent();
            this.anchor = anchor;
            DataContext = model;
            appIcon.Source = App.IconImage;

            Settings.Changed += Refresh;
            Refresh();

            SourceInitialized += (s, e) => Theme.StyleWindow(this, transient: true);
            Theme.Changed += OnThemeChanged;
            Loaded += (s, e) => Place();
            SizeChanged += (s, e) => Place();
            Deactivated += (s, e) => SafeClose();
            KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Escape) SafeClose(); };
            Closed += (s, e) =>
            {
                Settings.Changed -= Refresh;
                Theme.Changed -= OnThemeChanged;
            };
        }

        private void OnThemeChanged() => Theme.StyleWindow(this, transient: true);

        private void Refresh()
        {
            var s = Settings.Current;
            locationRow.Visibility = s.ShowLocation ? Visibility.Visible : Visibility.Collapsed;
            schoolNote.Text = s.School == TimingSchool.Shia
                ? "Bahrain and Al Zubarah timings · Shia (+10 min)"
                : "Bahrain and Al Zubarah timings · Sunni";
        }

        /// <summary>Above the widget, centred on it, kept inside the work area.</summary>
        private void Place()
        {
            var work = SystemParameters.WorkArea;
            var a = anchor();
            double w = ActualWidth, h = ActualHeight;
            double left, top;

            if (a.HasValue)
            {
                left = a.Value.Left + a.Value.Width / 2 - w / 2;
                top = a.Value.Top - h - 12;
                if (top < work.Top) top = a.Value.Bottom + 12; // taskbar at the top
            }
            else
            {
                left = work.Right - w - 12;
                top = work.Bottom - h - 12;
            }

            Left = Math.Max(work.Left + 12, Math.Min(left, work.Right - w - 12));
            Top = Math.Max(work.Top + 12, Math.Min(top, work.Bottom - h - 12));
        }

        private void SafeClose()
        {
            if (closing) return;
            closing = true;
            Dispatcher.BeginInvoke(new Action(Close));
        }

        private void Settings_Click(object sender, RoutedEventArgs e)
        {
            SafeClose();
            App.Instance.ShowSettings();
        }
    }
}
