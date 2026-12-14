using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Fleetglass.App;

/// <summary>Small non-modal confirm dialog in the app's own style.</summary>
public sealed class ConfirmWindow : Window
{
    public event Action? Confirmed;

    public ConfirmWindow(string message, string confirmText)
    {
        Title = "Fleetglass";
        SizeToContent = SizeToContent.WidthAndHeight;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var ok = new Button { Content = confirmText, Classes = { "accent" } };
        var cancel = new Button { Content = "Cancel" };
        ok.Click += (_, _) => { Confirmed?.Invoke(); Close(); };
        cancel.Click += (_, _) => Close();
        Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 16,
            MaxWidth = 420,
            Children =
            {
                new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, ok } },
            },
        };
    }
}
