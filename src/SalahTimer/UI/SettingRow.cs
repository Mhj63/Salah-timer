using System.Windows;
using System.Windows.Controls;

namespace SalahTimer.UI
{
    /// <summary>A Windows-Settings-style row: icon, title, description on the left; a control on the right.</summary>
    public sealed class SettingRow : HeaderedContentControl
    {
        public static readonly DependencyProperty DescriptionProperty =
            DependencyProperty.Register(nameof(Description), typeof(string), typeof(SettingRow), new PropertyMetadata(null));

        public static readonly DependencyProperty GlyphProperty =
            DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(SettingRow), new PropertyMetadata(null));

        public static readonly DependencyProperty StackedProperty =
            DependencyProperty.Register(nameof(Stacked), typeof(bool), typeof(SettingRow), new PropertyMetadata(false));

        public bool Stacked { get => (bool)GetValue(StackedProperty); set => SetValue(StackedProperty, value); }
        public string Description { get => (string)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
        public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    }
}
