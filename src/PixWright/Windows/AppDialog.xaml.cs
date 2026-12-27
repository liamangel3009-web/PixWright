using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PixWright.Windows;

public partial class AppDialog : Window
{
    public AppDialog(string title, string message, string primaryText = "OK", string? secondaryText = null, bool danger = false, string? iconGlyph = null)
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        PrimaryButton.Content = primaryText;
        SecondaryButton.Content = secondaryText ?? "Cancel";
        SecondaryButton.Visibility = secondaryText == null ? Visibility.Collapsed : Visibility.Visible;

        if (iconGlyph != null)
        {
            IconText.Text = iconGlyph;
        }
        else
        {
            IconText.Text = danger ? "\uE7BA" : "\uE946";
        }

        if (danger)
        {
            IconBadge.SetResourceReference(Border.BackgroundProperty, "DangerSoftBrush");
            IconText.SetResourceReference(TextBlock.ForegroundProperty, "DangerBrush");
            PrimaryButton.SetResourceReference(FrameworkElement.StyleProperty, "DangerButton");
        }
    }

    public static bool Show(Window? owner, string title, string message, string primaryText = "OK", string? secondaryText = null, bool danger = false, string? iconGlyph = null)
    {
        var dialog = new AppDialog(title, message, primaryText, secondaryText, danger, iconGlyph);
        if (owner != null && owner.IsLoaded)
        {
            dialog.Owner = owner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        return dialog.ShowDialog() == true;
    }

    private void PrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void SecondaryButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
