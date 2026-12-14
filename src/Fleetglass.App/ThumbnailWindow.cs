using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Fleetglass.Core;
using Fleetglass.Platform.Windows;

namespace Fleetglass.App;

/// <summary>Borderless, topmost window showing a live DWM thumbnail of one EVE client.</summary>
public sealed class ThumbnailWindow : Window
{
    public EveClient Client { get; }
    DwmThumbnail? _thumb;

    public ThumbnailWindow(EveClient client, PixelPoint position)
    {
        Client = client;
        Title = $"Fleetglass - {client.CharacterName}";
        Width = 250;
        Height = 140;
        Position = position;
        Topmost = true;
        ShowInTaskbar = false;
        CanResize = false;
        WindowDecorations = Avalonia.Controls.WindowDecorations.None;
        Background = new SolidColorBrush(Color.Parse("#57504E"));

        Opened += (_, _) =>
        {
            if (TryGetPlatformHandle()?.Handle is { } hwnd)
            {
                _thumb = new DwmThumbnail(hwnd, client.Handle);
                _thumb.Update(opacity: 204); // 80%, EVE-X-Preview default
            }
        };
        Resized += (_, _) => _thumb?.Update(204);
        Closed += (_, _) => _thumb?.Dispose();

        // Left click activates the client, Ctrl + left drag moves the thumbnail.
        PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control)) BeginMoveDrag(e);
            else WindowActivator.Activate(client.Handle);
        };
    }
}
