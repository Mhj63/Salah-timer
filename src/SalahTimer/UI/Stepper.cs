using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace SalahTimer.UI
{
    /// <summary>Compact "− value +" number picker (minutes, days).</summary>
    public sealed class Stepper : StackPanel
    {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
            nameof(Value), typeof(int), typeof(Stepper),
            new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => ((Stepper)d).Refresh()));

        public int Value { get => (int)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
        public int Minimum { get; set; }
        public int Maximum { get; set; } = 60;
        public int Step { get; set; } = 1;
        public string Unit { get; set; } = "min";
        public bool ShowSign { get; set; }

        private readonly TextBlock text;

        public Stepper()
        {
            Orientation = Orientation.Horizontal;
            VerticalAlignment = VerticalAlignment.Center;

            var minus = MakeButton("", -1);
            var plus = MakeButton("", +1);
            text = new TextBlock
            {
                MinWidth = 64,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 14,
            };
            text.SetResourceReference(TextBlock.ForegroundProperty, "Text");

            Children.Add(minus);
            Children.Add(text);
            Children.Add(plus);
            Loaded += (s, e) => Refresh();
        }

        private Button MakeButton(string glyph, int dir)
        {
            var b = new Button
            {
                Width = 32,
                Height = 32,
                Padding = new Thickness(0),
                Content = new TextBlock { Text = glyph, FontSize = 12 },
                ToolTip = dir < 0 ? "Decrease" : "Increase",
            };
            ((TextBlock)b.Content).SetResourceReference(TextBlock.FontFamilyProperty, "IconFont");
            // Press once for one step; hold to keep stepping, faster after a second.
            b.ClickMode = ClickMode.Press;
            var timer = new DispatcherTimer();
            int repeats = 0;
            void Move() => Value = Math.Max(Minimum, Math.Min(Maximum, Value + dir * Step));
            timer.Tick += (s, e) =>
            {
                if (!b.IsPressed) { timer.Stop(); return; }
                timer.Interval = TimeSpan.FromMilliseconds(++repeats > 8 ? 60 : 120);
                Move();
            };
            b.Click += (s, e) =>
            {
                Move();
                repeats = 0;
                timer.Interval = TimeSpan.FromMilliseconds(400);
                timer.Start();
            };
            b.Unloaded += (s, e) => timer.Stop();
            return b;
        }

        private void Refresh()
        {
            if (text == null) return;
            var sign = ShowSign && Value > 0 ? "+" : "";
            text.Text = string.IsNullOrEmpty(Unit) ? $"{sign}{Value}" : $"{sign}{Value} {Unit}";
        }
    }
}
