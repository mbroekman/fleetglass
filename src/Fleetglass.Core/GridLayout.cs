namespace Fleetglass.Core;

/// <summary>Thumbnail ordering and grid arrangement, ported from EVE-X-Preview.</summary>
public static class GridLayout
{
    /// <summary>
    /// Reading order on screen: group into rows (a thumbnail starts a new row when its top is more than half
    /// a thumbnail height below the current row's top), then left to right within a row.
    /// </summary>
    public static List<T> ScreenOrder<T>(IEnumerable<T> items, Func<T, Rect> bounds)
    {
        var sorted = items.OrderBy(i => bounds(i).Y).ToList();
        var result = new List<T>();
        var row = new List<T>();
        int rowY = 0, rowH = 0;
        foreach (var it in sorted)
        {
            var b = bounds(it);
            if (row.Count > 0 && b.Y - rowY > Math.Max(rowH, b.Height) / 2.0)
            {
                result.AddRange(row.OrderBy(r => bounds(r).X));
                row.Clear();
            }
            if (row.Count == 0) { rowY = b.Y; rowH = b.Height; }
            row.Add(it);
        }
        result.AddRange(row.OrderBy(r => bounds(r).X));
        return result;
    }

    /// <summary>
    /// Group members in on-screen order of their thumbnails; members without a thumbnail keep list order and come last.
    /// </summary>
    public static List<string> ScreenOrderedNames(IReadOnlyList<string> group, IReadOnlyDictionary<string, Rect> thumbnails)
    {
        var onScreen = ScreenOrder(thumbnails.Where(t => group.Contains(t.Key, StringComparer.OrdinalIgnoreCase)), t => t.Value)
            .Select(t => group.First(g => string.Equals(g, t.Key, StringComparison.OrdinalIgnoreCase)));
        return onScreen.Concat(group).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// Same-size grid of <paramref name="perRow"/> columns starting at the top-left of the current thumbnails.
    /// Width/height 0 means: use the size of the first (top-left) thumbnail. Input must be in screen order.
    /// </summary>
    public static List<Rect> Arrange(IReadOnlyList<Rect> screenOrdered, int perRow, int width, int height, int gap)
    {
        if (screenOrdered.Count == 0) return [];
        perRow = Math.Max(1, perRow);
        gap = Math.Max(0, gap);
        if (width <= 0 || height <= 0) (width, height) = (screenOrdered[0].Width, screenOrdered[0].Height);
        var x0 = screenOrdered.Min(r => r.X);
        var y0 = screenOrdered.Min(r => r.Y);
        return screenOrdered.Select((_, i) => new Rect(
            x0 + i % perRow * (width + gap), y0 + i / perRow * (height + gap), width, height)).ToList();
    }

    /// <summary>Next (or previous) character to activate when cycling a hotkey group, skipping ones not running.</summary>
    public static string? Cycle(IReadOnlyList<string> order, string? active, bool forwards, Func<string, bool> isRunning)
    {
        if (order.Count == 0) return null;
        var idx = active is null ? -1 : order.ToList().FindIndex(n => string.Equals(n, active, StringComparison.OrdinalIgnoreCase));
        var step = forwards ? 1 : -1;
        var i = idx < 0 ? (forwards ? 0 : order.Count - 1) : Mod(idx + step, order.Count);
        for (var tries = 0; tries < order.Count; tries++, i = Mod(i + step, order.Count))
            if (isRunning(order[i])) return order[i];
        return null;
    }

    /// <summary>
    /// Snap <paramref name="moving"/> so one of its corners lands on a corner of another thumbnail within
    /// <paramref name="range"/> pixels. Null when nothing is in range. Like EVE-X-Preview, the last match wins.
    /// </summary>
    public static Rect? Snap(Rect moving, IEnumerable<Rect> others, int range)
    {
        Rect? result = null;
        foreach (var o in others)
            foreach (var (cx, cy, right, bottom) in Corners(moving))
                foreach (var (nx, ny, _, _) in Corners(o))
                    if (Math.Sqrt(Math.Pow(cx - nx, 2) + Math.Pow(cy - ny, 2)) <= range)
                        result = moving with { X = nx - (right ? moving.Width : 0), Y = ny - (bottom ? moving.Height : 0) };
        return result;

        static IEnumerable<(int X, int Y, bool Right, bool Bottom)> Corners(Rect r) =>
        [
            (r.X, r.Y, false, false), (r.X + r.Width, r.Y, true, false),
            (r.X, r.Y + r.Height, false, true), (r.X + r.Width, r.Y + r.Height, true, true),
        ];
    }

    static int Mod(int a, int n) => (a % n + n) % n;
}
