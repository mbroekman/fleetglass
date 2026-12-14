namespace Fleetglass.Platform.Windows;

/// <summary>Live DWM thumbnail of <c>source</c> drawn into the client area of <c>destination</c>.</summary>
public sealed class DwmThumbnail : IDisposable
{
    nint _thumb;
    readonly nint _destination;

    public DwmThumbnail(nint destination, nint source)
    {
        _destination = destination;
        var hr = Native.DwmRegisterThumbnail(destination, source, out _thumb);
        if (hr != 0) throw new InvalidOperationException($"DwmRegisterThumbnail failed: 0x{hr:X8}");
    }

    /// <summary>Fit the thumbnail to the destination's current client area.</summary>
    public void Update(byte opacity = 255)
    {
        if (_thumb == 0) return;
        Native.GetClientRect(_destination, out var rc);
        var props = new Native.DWM_THUMBNAIL_PROPERTIES
        {
            dwFlags = Native.DWM_TNP_RECTDESTINATION | Native.DWM_TNP_OPACITY | Native.DWM_TNP_VISIBLE | Native.DWM_TNP_SOURCECLIENTAREAONLY,
            rcDestination = rc,
            opacity = opacity,
            fVisible = 1,
            fSourceClientAreaOnly = 1,
        };
        Native.DwmUpdateThumbnailProperties(_thumb, ref props);
    }

    public void Dispose()
    {
        if (_thumb != 0) Native.DwmUnregisterThumbnail(_thumb);
        _thumb = 0;
    }
}
