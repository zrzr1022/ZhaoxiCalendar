using System.Windows;
using System.Windows.Input;

namespace ZhaoxiCalendar.Windows;

public partial class ConfirmWindow : Window
{
    public ConfirmWindow(string title, string message, string confirmText, bool isDanger)
    {
        InitializeComponent();
        HeadingText.Text = title;
        MessageText.Text = message;
        ConfirmButton.Content = confirmText;

        if (isDanger)
        {
            ConfirmButton.Style = (Style)FindResource("DangerButtonStyle");
            IconGlyph.Foreground = (System.Windows.Media.Brush)FindResource("DangerBrush");
            IconCircle.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(248, 227, 221));
        }
        else
        {
            ConfirmButton.Style = (Style)FindResource("PrimaryButtonStyle");
            IconGlyph.Text = "\uE946";
            IconGlyph.Foreground = (System.Windows.Media.Brush)FindResource("AccentBrush");
            IconCircle.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(248, 232, 222));
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            DialogResult = false;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
