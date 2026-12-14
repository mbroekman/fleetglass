using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Fleetglass.App;

/// <summary>"Version X is available" with Update now / Release notes / Skip this version / Later.</summary>
public sealed class UpdateWindow : Window
{
    public event Action? Install, ReleaseNotes, Skip;

    public UpdateWindow(string version)
    {
        Title = "Fleetglass update";
        SizeToContent = SizeToContent.WidthAndHeight;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Button B(string text, Action? then, bool close = true, bool accent = false)
        {
            var b = new Button { Content = text };
            if (accent) b.Classes.Add("accent");
            b.Click += (_, _) => { then?.Invoke(); if (close) Close(); };
            return b;
        }
        Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 16,
            Children =
            {
                new TextBlock { Text = $"Fleetglass {version} is available.", FontSize = 16, FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = $"You have {Updater.CurrentVersion}. Your settings are kept; Fleetglass restarts after the update.", TextWrapping = TextWrapping.Wrap, MaxWidth = 420 },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
                    Children =
                    {
                        B("Release notes", () => ReleaseNotes?.Invoke(), close: false),
                        B("Skip this version", () => Skip?.Invoke()),
                        B("Later", null),
                        B("Update now", () => Install?.Invoke(), accent: true),
                    },
                },
            },
        };
    }
}
