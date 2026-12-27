using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PixWright.Core.Models;

namespace PixWright.Windows;

public partial class ColorPickerWindow : Window
{
    private static readonly string[] Presets =
    [
        "#FFFFFF", "#F3F4F6", "#D1D5DB", "#9CA3AF", "#111827", "#1E3A8A",
        "#2563EB", "#0EA5E9", "#0F766E", "#16A34A", "#FDE047", "#F59E0B",
        "#F97316", "#EF4444", "#EC4899", "#8B5CF6", "#6D28D9", "#92400E",
        "#F5E6D3", "#BAE6FD", "#DCFCE7", "#FCE7F3", "#1F2937", "#000000"
    ];

    public string SelectedHex { get; private set; }

    public ColorPickerWindow(string currentHex)
    {
        InitializeComponent();
        SelectedHex = AppSettings.IsValidHexColor(currentHex) ? currentHex.ToUpperInvariant() : "#FFFFFF";
        BuildSwatches();
        HexBox.Text = SelectedHex;
    }

    private void BuildSwatches()
    {
        foreach (string hex in Presets)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var button = new Button
            {
                Background = new SolidColorBrush(color),
                Tag = hex,
                ToolTip = hex
            };
            button.SetResourceReference(StyleProperty, "SwatchButton");
            button.Click += (_, _) =>
            {
                HexBox.Text = (string)button.Tag;
            };
            SwatchPanel.Children.Add(button);
        }
    }

    private void HexBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsLoaded && ErrorText == null)
        {
            return;
        }

        string text = HexBox.Text.Trim();
        if (text.Length > 0 && !text.StartsWith('#'))
        {
            text = "#" + text;
        }

        bool valid = AppSettings.IsValidHexColor(text);
        if (valid)
        {
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(text.ToUpperInvariant());
                PreviewSwatch.Background = new SolidColorBrush(color);
                SelectedHex = text.ToUpperInvariant();
            }
            catch
            {
                valid = false;
            }
        }

        if (ErrorText != null && ApplyButton != null)
        {
            ErrorText.Visibility = valid ? Visibility.Collapsed : Visibility.Visible;
            ApplyButton.IsEnabled = valid;
        }
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        string text = HexBox.Text.Trim();
        if (!text.StartsWith('#'))
        {
            text = "#" + text;
        }

        if (!AppSettings.IsValidHexColor(text))
        {
            return;
        }

        SelectedHex = text.ToUpperInvariant();
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
