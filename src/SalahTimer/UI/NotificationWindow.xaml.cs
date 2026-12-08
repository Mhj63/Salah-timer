using System;
using System.Windows;

namespace SalahTimer.UI
{
    /// <summary>
    /// Toast-style alert in the bottom-right corner with an OK button.
    /// OK stops the sound and dismisses the alert (like "Dismiss" in Awqat Salaat).
    /// Built in-app so it works from a plain exe without registering a Windows app identity.
    /// </summary>
    public partial class NotificationWindow : Window
    {
        public event Action Acknowledged;

        public NotificationWindow(string title, string body, string glyph)
        {
            InitializeComponent();
            appIcon.Source = App.IconImage;
            titleText.Text = title;
            bodyText.Text = body;
            this.glyph.Text = glyph;

            SourceInitialized += (s, e) => Theme.StyleWindow(this, transient: true);
            Loaded += (s, e) => Place();
            SizeChanged += (s, e) => Place();
        }

        private void Place()
        {
            var work = SystemParameters.WorkArea;
            Left = work.Right - ActualWidth - 12;
            Top = work.Bottom - ActualHeight - 12;
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            Acknowledged?.Invoke();
            Close();
        }
    }
}
