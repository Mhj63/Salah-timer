using System;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Windows.Data;
using SalahTimer.Core;

namespace SalahTimer.UI
{
    /// <summary>
    /// Binding source for the Settings window: {Binding [PropertyName]}.
    /// Every change is saved immediately (Windows Settings style, no Save button).
    /// </summary>
    public sealed class SettingsProxy : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public object this[string name]
        {
            get
            {
                if (name == "StartWithWindows") return StartupRegistry.IsEnabled;
                return Prop(name).GetValue(Settings.Current);
            }
            set
            {
                if (name == "StartWithWindows")
                {
                    StartupRegistry.Set(ToBool(value));
                }
                else
                {
                    var p = Prop(name);
                    object v;
                    if (p.PropertyType.IsEnum) v = Enum.Parse(p.PropertyType, value.ToString());
                    else if (p.PropertyType == typeof(string)) v = string.IsNullOrEmpty(value as string) ? null : value;
                    else v = Convert.ChangeType(value, p.PropertyType, CultureInfo.InvariantCulture);
                    p.SetValue(Settings.Current, v);
                    Settings.Save();
                }
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));
            }
        }

        public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));

        private static PropertyInfo Prop(string name) =>
            typeof(Settings).GetProperty(name) ?? throw new ArgumentException("Unknown setting: " + name);

        private static bool ToBool(object v) => v is bool b ? b : bool.Parse(v.ToString());
    }

    /// <summary>RadioButton.IsChecked &lt;-&gt; value: checked when value.ToString() equals the parameter.</summary>
    public sealed class MatchConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            string.Equals((value ?? "").ToString(), (parameter ?? "").ToString(), StringComparison.OrdinalIgnoreCase);

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            value is bool b && b ? (parameter ?? "") : Binding.DoNothing;
    }
}
