using System.Runtime.InteropServices;
using Fleetglass.Core;

namespace Fleetglass.Platform.Windows;

/// <summary>Look of one thumbnail. Colors are "#RRGGBB"; a null border color or 0 thickness means no border.</summary>
public sealed record ThumbnailStyle(
    string Background, string? BorderColor, int BorderThickness, int OpacityPercent, bool AlwaysOnTop,
    bool ShowLabel, string LabelText, string LabelColor, string LabelFont, int LabelSize, int LabelMarginX, int LabelMarginY);

/// <summary>
/// A borderless, non-activating Win32 window that shows a live DWM thumbnail of an EVE client, plus a click-through
/// name label window above it. Mouse: left click = <see cref="Clicked"/>, Ctrl+left = <see cref="CtrlClicked"/>,
/// right-drag = move (Ctrl = all), right+left drag = resize (Ctrl = only this one).
/// Created and used on the UI thread; coordinates are physical screen pixels.
/// </summary>
public sealed class ThumbnailView : IDisposable
{
    const string ThumbClass = "FleetglassThumbnail", LabelClass = "FleetglassLabel";
    const string LabelBackground = "#16181D";
    const byte LabelAlpha = 225;

    static readonly Dictionary<nint, ThumbnailView> ByHandle = new();
    static readonly Native.WndProc ThumbProcDelegate = ThumbProc, LabelProcDelegate = LabelProc;
    static bool _registered;

    public nint Handle { get; }
    public nint Source { get; }
    readonly nint _label;
    nint _thumb;
    ThumbnailStyle _style;
    nint _bgBrush, _labelBrush, _font;
    bool _visible;

    // drag state
    enum Drag { None, Move, Resize }
    Drag _drag;
    Native.POINT _dragStart;
    Rect _boundsAtStart;
    bool _dragCtrl;

    public event Action<ThumbnailView>? Clicked;
    public event Action<ThumbnailView>? CtrlClicked;
    /// <summary>Total offset since the drag started; bool = move all thumbnails.</summary>
    public event Action<ThumbnailView, int, int, bool>? Moving;
    /// <summary>New size; bool = resize all thumbnails.</summary>
    public event Action<ThumbnailView, int, int, bool>? Resizing;
    public event Action<ThumbnailView>? DragEnded;

    public Size MinimumSize { get; set; } = new(50, 50);

    public ThumbnailView(nint source, Rect bounds, ThumbnailStyle style)
    {
        RegisterClasses();
        Source = source;
        _style = style;
        var inst = Native.GetModuleHandle(null);
        var ex = Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_LAYERED | (style.AlwaysOnTop ? Native.WS_EX_TOPMOST : 0);
        Handle = Native.CreateWindowEx(ex, ThumbClass, "Fleetglass thumbnail", Native.WS_POPUP, bounds.X, bounds.Y, bounds.Width, bounds.Height, 0, 0, inst, 0);
        if (Handle == 0) throw new InvalidOperationException($"CreateWindowEx failed: {Marshal.GetLastWin32Error()}");
        ByHandle[Handle] = this;

        var labelEx = Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | (style.AlwaysOnTop ? Native.WS_EX_TOPMOST : 0);
        // Owned by the thumbnail window, so it always stays above it.
        _label = Native.CreateWindowEx(labelEx, LabelClass, "", Native.WS_POPUP, 0, 0, 1, 1, Handle, 0, inst, 0);
        ByHandle[_label] = this;
        Native.SetLayeredWindowAttributes(_label, 0, LabelAlpha, Native.LWA_ALPHA);

        var round = Native.DWMWCP_ROUND;
        Native.DwmSetWindowAttribute(Handle, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));

        if (Native.DwmRegisterThumbnail(Handle, source, out _thumb) != 0) _thumb = 0;
        Apply(style, force: true);
    }

    public ThumbnailStyle Style => _style;

    public void Apply(ThumbnailStyle style, bool force = false)
    {
        var old = _style;
        _style = style;
        if (force || old.Background != style.Background || old.BorderColor != style.BorderColor || old.BorderThickness != style.BorderThickness)
        {
            if (_bgBrush != 0) Native.DeleteObject(_bgBrush);
            _bgBrush = Native.CreateSolidBrush(Native.ColorRef(style.BorderColor is not null && style.BorderThickness > 0 ? style.BorderColor : style.Background));
            Native.InvalidateRect(Handle, 0, true);
        }
        if (force || old.OpacityPercent != style.OpacityPercent)
            Native.SetLayeredWindowAttributes(Handle, 0, (byte)Math.Clamp(style.OpacityPercent * 255 / 100, 1, 255), Native.LWA_ALPHA);
        if (force || old.AlwaysOnTop != style.AlwaysOnTop)
            foreach (var h in new[] { Handle, _label })
                Native.SetWindowPos(h, style.AlwaysOnTop ? Native.HWND_TOPMOST : Native.HWND_NOTOPMOST, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        if (force || old.LabelFont != style.LabelFont || old.LabelSize != style.LabelSize || old.LabelColor != style.LabelColor
            || old.LabelText != style.LabelText || old.ShowLabel != style.ShowLabel || old.LabelMarginX != style.LabelMarginX || old.LabelMarginY != style.LabelMarginY)
        {
            if (_font != 0) Native.DeleteObject(_font);
            var dpi = (int)Math.Max(96, Native.GetDpiForWindow(Handle));
            _font = Native.CreateFont(-style.LabelSize * dpi / 72, 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, 4 /* ANTIALIASED */, 0, style.LabelFont);
            if (_labelBrush == 0) _labelBrush = Native.CreateSolidBrush(Native.ColorRef(LabelBackground));
            PlaceLabel();
        }
        UpdateThumbnail();
    }

    public Rect Bounds
    {
        get { Native.GetWindowRect(Handle, out var r); return new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top); }
    }

    public void SetBounds(Rect r)
    {
        var w = Math.Max(r.Width, MinimumSize.Width);
        var h = Math.Max(r.Height, MinimumSize.Height);
        Native.SetWindowPos(Handle, 0, r.X, r.Y, w, h, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        PlaceLabel();
        UpdateThumbnail();
    }

    public bool IsVisible => _visible;

    public void SetVisible(bool visible)
    {
        if (visible == _visible) return;
        _visible = visible;
        Native.ShowWindow(Handle, visible ? Native.SW_SHOWNOACTIVATE : Native.SW_HIDE);
        Native.ShowWindow(_label, visible && LabelShown ? Native.SW_SHOWNOACTIVATE : Native.SW_HIDE);
    }

    /// <summary>Raise above the other topmost thumbnails (the active client's thumbnail).</summary>
    public void BringToTop()
    {
        if (!_style.AlwaysOnTop) return;
        foreach (var h in new[] { Handle, _label })
            Native.SetWindowPos(h, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    bool LabelShown => _style.ShowLabel && _style.LabelText.Length > 0;

    /// <summary>Sizes the label pill to the text and clips it to a rounded rect, like EVE-X-Preview.</summary>
    void PlaceLabel()
    {
        if (!LabelShown) { Native.ShowWindow(_label, Native.SW_HIDE); return; }
        var hdc = Native.GetDC(_label);
        var old = Native.SelectObject(hdc, _font);
        Native.GetTextExtentPoint32(hdc, _style.LabelText, _style.LabelText.Length, out var size);
        Native.SelectObject(hdc, old);
        Native.ReleaseDC(_label, hdc);
        int padX = (int)Math.Round(size.cy * 0.55), padY = (int)Math.Round(size.cy * 0.2);
        int w = size.cx + 2 * padX, h = size.cy + 2 * padY;
        var b = Bounds;
        Native.SetWindowPos(_label, 0, b.X + _style.LabelMarginX, b.Y + _style.LabelMarginY, w, h, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        var r = (int)Math.Round(h * 0.7);
        Native.SetWindowRgn(_label, Native.CreateRoundRectRgn(0, 0, w + 1, h + 1, r, r), true); // system owns the region
        Native.InvalidateRect(_label, 0, true);
        if (_visible) Native.ShowWindow(_label, Native.SW_SHOWNOACTIVATE);
    }

    /// <summary>Point the DWM thumbnail at the client area minus the border on every side.</summary>
    public void UpdateThumbnail()
    {
        if (_thumb == 0) return;
        Native.GetClientRect(Handle, out var rc);
        var t = _style.BorderColor is null ? 0 : _style.BorderThickness;
        var props = new Native.DWM_THUMBNAIL_PROPERTIES
        {
            dwFlags = Native.DWM_TNP_RECTDESTINATION | Native.DWM_TNP_OPACITY | Native.DWM_TNP_VISIBLE | Native.DWM_TNP_SOURCECLIENTAREAONLY,
            rcDestination = new Native.RECT { Left = t, Top = t, Right = Math.Max(rc.Right - t, t + 1), Bottom = Math.Max(rc.Bottom - t, t + 1) },
            opacity = 255,
            fVisible = 1,
            fSourceClientAreaOnly = 1,
        };
        Native.DwmUpdateThumbnailProperties(_thumb, ref props);
    }

    static nint ThumbProc(nint hWnd, uint msg, nint wParam, nint lParam)
    {
        if (!ByHandle.TryGetValue(hWnd, out var v)) return Native.DefWindowProc(hWnd, msg, wParam, lParam);
        switch (msg)
        {
            case Native.WM_MOUSEACTIVATE:
                return Native.MA_NOACTIVATE;
            case Native.WM_ERASEBKGND:
                Native.GetClientRect(hWnd, out var rc);
                Native.FillRect(wParam, ref rc, v._bgBrush);
                return 1;
            case Native.WM_PAINT:
                Native.BeginPaint(hWnd, out var ps);
                Native.EndPaint(hWnd, ref ps);
                return 0;
            case Native.WM_LBUTTONDOWN:
                if (v._drag != Drag.None) v.StartDrag(Drag.Resize, ((uint)wParam & Native.MK_CONTROL) != 0);
                else if (((uint)wParam & Native.MK_CONTROL) != 0) v.CtrlClicked?.Invoke(v);
                else v.Clicked?.Invoke(v);
                return 0;
            case Native.WM_RBUTTONDOWN:
                Native.SetCapture(hWnd);
                v.StartDrag(Drag.Move, ((uint)wParam & Native.MK_CONTROL) != 0);
                return 0;
            case Native.WM_MOUSEMOVE:
                if (v._drag != Drag.None) v.DragStep();
                return 0;
            case Native.WM_LBUTTONUP:
                // Releasing left while right is still held goes back to moving, from the current position.
                if (v._drag == Drag.Resize) v.StartDrag(Drag.Move, v._dragCtrl);
                return 0;
            case Native.WM_RBUTTONUP:
                Native.ReleaseCapture();
                return 0;
            case Native.WM_CAPTURECHANGED:
                v.EndDrag();
                return 0;
        }
        return Native.DefWindowProc(hWnd, msg, wParam, lParam);
    }

    void StartDrag(Drag kind, bool ctrl)
    {
        _drag = kind;
        _dragCtrl = ctrl;
        Native.GetCursorPos(out _dragStart);
        _boundsAtStart = Bounds;
    }

    void DragStep()
    {
        Native.GetCursorPos(out var p);
        int dx = p.X - _dragStart.X, dy = p.Y - _dragStart.Y;
        if (_drag == Drag.Move)
        {
            SetBounds(_boundsAtStart with { X = _boundsAtStart.X + dx, Y = _boundsAtStart.Y + dy });
            Moving?.Invoke(this, dx, dy, _dragCtrl);
        }
        else
        {
            var w = Math.Max(_boundsAtStart.Width + dx, MinimumSize.Width);
            var h = Math.Max(_boundsAtStart.Height + dy, MinimumSize.Height);
            SetBounds(_boundsAtStart with { Width = w, Height = h });
            Resizing?.Invoke(this, w, h, !_dragCtrl);
        }
    }

    void EndDrag()
    {
        if (_drag == Drag.None) return;
        _drag = Drag.None;
        DragEnded?.Invoke(this);
    }

    static nint LabelProc(nint hWnd, uint msg, nint wParam, nint lParam)
    {
        if (msg == Native.WM_NCHITTEST) return Native.HTTRANSPARENT;
        if (msg == Native.WM_MOUSEACTIVATE) return Native.MA_NOACTIVATE;
        if (msg == Native.WM_PAINT && ByHandle.TryGetValue(hWnd, out var v))
        {
            var hdc = Native.BeginPaint(hWnd, out var ps);
            Native.GetClientRect(hWnd, out var rc);
            Native.FillRect(hdc, ref rc, v._labelBrush);
            var old = Native.SelectObject(hdc, v._font);
            Native.SetBkMode(hdc, Native.TRANSPARENT);
            Native.SetTextColor(hdc, Native.ColorRef(v._style.LabelColor));
            Native.DrawText(hdc, v._style.LabelText, -1, ref rc, Native.DT_SINGLELINE | Native.DT_CENTER | Native.DT_VCENTER | Native.DT_NOPREFIX);
            Native.SelectObject(hdc, old);
            Native.EndPaint(hWnd, ref ps);
            return 0;
        }
        return Native.DefWindowProc(hWnd, msg, wParam, lParam);
    }

    static void RegisterClasses()
    {
        if (_registered) return;
        var inst = Native.GetModuleHandle(null);
        foreach (var (name, proc) in new[] { (ThumbClass, ThumbProcDelegate), (LabelClass, LabelProcDelegate) })
        {
            var wc = new Native.WNDCLASSEX
            {
                cbSize = Marshal.SizeOf<Native.WNDCLASSEX>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(proc),
                hInstance = inst,
                hCursor = Native.LoadCursor(0, 32512 /* IDC_ARROW */),
                lpszClassName = name,
            };
            Native.RegisterClassEx(ref wc);
        }
        _registered = true;
    }

    public void Dispose()
    {
        if (_thumb != 0) Native.DwmUnregisterThumbnail(_thumb);
        _thumb = 0;
        ByHandle.Remove(_label);
        ByHandle.Remove(Handle);
        Native.DestroyWindow(_label);
        Native.DestroyWindow(Handle);
        foreach (var o in new[] { _bgBrush, _labelBrush, _font }) if (o != 0) Native.DeleteObject(o);
    }
}
