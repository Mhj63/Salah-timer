using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using SalahTimer.Core;

namespace SalahTimer.UI
{
    public partial class WidgetView : UserControl
    {
        private readonly PrayerModel model;
        private Storyboard pulse;
        private AlertState shownAlert = (AlertState)(-1);
        private bool shownSoon;

        public event Action Clicked;
        public event Action<Point> RightClicked;

        public WidgetView(PrayerModel model)
        {
            InitializeComponent();
            this.model = model;
            DataContext = model;

            model.PropertyChanged += Model_PropertyChanged;
            Settings.Changed += ApplyMode;
            ApplyMode();
            UpdateAlert();

            root.MouseEnter += (s, e) => hover.Opacity = 1;
            root.MouseLeave += (s, e) => hover.Opacity = 0;
            root.MouseLeftButtonUp += (s, e) => { if (!IsDragging) Clicked?.Invoke(); };
            root.MouseRightButtonUp += (s, e) => { e.Handled = true; RightClicked?.Invoke(e.GetPosition(this)); };
            ToolTipService.SetInitialShowDelay(this, 600);
        }

        public bool IsDragging { get; set; }

        /// <summary>Called when the widget is removed, so the old view stops listening and animating.</summary>
        public void Detach()
        {
            model.PropertyChanged -= Model_PropertyChanged;
            Settings.Changed -= ApplyMode;
            pulse?.Stop(this);
            pulse = null;
        }

        public bool IsCompact => Settings.Current.CompactMode;

        private void Model_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(PrayerModel.Alert) || e.PropertyName == nameof(PrayerModel.IqamaSoon)) UpdateAlert();
            if (e.PropertyName == nameof(PrayerModel.WidgetName) || e.PropertyName == nameof(PrayerModel.WidgetLabel))
            {
                ToolTip = $"{model.WidgetName} {model.WidgetTime}\n{model.HijriText}";
            }
        }

        private void ApplyMode()
        {
            bool compact = Settings.Current.CompactMode;
            timeTB.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            labelTB.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            gap.Width = new GridLength(compact ? 0 : 8);
            col2.MinWidth = compact ? 0 : 50;
            Grid.SetColumn(valueTB, compact ? 0 : 2);
            Grid.SetRow(valueTB, 1);
        }

        private void UpdateAlert()
        {
            var a = model.Alert;
            bool soon = model.IqamaSoon;
            if (a == shownAlert && soon == shownSoon) return;
            shownAlert = a;
            shownSoon = soon;

            pulse?.Stop(this);
            pulse = null;
            alert.BeginAnimation(OpacityProperty, null);
            danger.BeginAnimation(OpacityProperty, null);
            danger.Opacity = 0;

            if (soon)
            {
                // Iqama in 5 minutes or less: a slow, soft red flash instead of the accent highlight.
                alert.Opacity = 0;
                SetResourceReference(ForegroundProperty, "TbText");
                var flash = new DoubleAnimation(0.12, 0.42, TimeSpan.FromSeconds(1.2)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
                Storyboard.SetTarget(flash, danger);
                Storyboard.SetTargetProperty(flash, new PropertyPath(OpacityProperty));
                pulse = new Storyboard();
                Timeline.SetDesiredFrameRate(pulse, 12); // a slow fade needs few frames; keeps CPU near zero
                pulse.Children.Add(flash);
                pulse.Begin(this, true);
            }
            else if (a == AlertState.Near)
            {
                SetResourceReference(ForegroundProperty, "TbText");
                var anim = new DoubleAnimation(0.15, 0.55, TimeSpan.FromSeconds(1.4)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
                Storyboard.SetTarget(anim, alert);
                Storyboard.SetTargetProperty(anim, new PropertyPath(OpacityProperty));
                pulse = new Storyboard();
                Timeline.SetDesiredFrameRate(pulse, 12); // a slow fade needs few frames; keeps CPU near zero
                pulse.Children.Add(anim);
                pulse.Begin(this, true);
            }
            else if (a == AlertState.Entered)
            {
                alert.Opacity = 1;
                SetResourceReference(ForegroundProperty, "TbOnAccent");
            }
            else
            {
                alert.Opacity = 0;
                SetResourceReference(ForegroundProperty, "TbText");
            }
        }
    }
}
