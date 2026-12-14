using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Fleetglass.App;

/// <summary>Small non-activating notification in the bottom-right corner of the primary screen.</summary>
static class Toast
{
    public enum Kind { Info, Ok, Warn }
    static Window? _current;

    public static void Show(string message, Kind kind = Kind.Info, int milliseconds = 3000)
    {
        _current?.Close();
        var accent = kind switch { Kind.Ok => "#3FB950", Kind.Warn => "#E3A008", _ => "#58A6FF" };
        var w = new Window
        {
            WindowDecorations = WindowDecorations.None,
            ShowInTaskbar = false,
            ShowActivated = false,
            Topmost = true,
            CanResize = false,
            SizeToContent = SizeToContent.WidthAndHeight,
            Background = Brush.Parse("#1F2328"),
            Content = new Border
            {
                BorderBrush = Brush.Parse(accent),
                BorderThickness = new Thickness(4, 0, 0, 0),
                Padding = new Thickness(14, 10),
                MaxWidth = 420,
                Child = new TextBlock { Text = message, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center },
            },
        };
        w.Opened += (_, _) =>
        {
            if (w.Screens.Primary is { } s)
            {
                var a = s.WorkingArea;
                var size = PixelSize.FromSize(w.ClientSize, s.Scaling);
                w.Position = new PixelPoint(a.Right - size.Width - 16, a.Bottom - size.Height - 16);
            }
        };
        _current = w;
        w.Show();
        DispatcherTimer.RunOnce(() => { w.Close(); if (_current == w) _current = null; }, TimeSpan.FromMilliseconds(milliseconds));
    }
}
