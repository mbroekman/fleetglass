using Fleetglass.Core;

namespace Fleetglass.Core.Tests;

public class GridLayoutTests
{
    [Fact]
    public void ScreenOrderGroupsRowsThenLeftToRight()
    {
        var thumbs = new Dictionary<string, Rect>
        {
            ["c"] = new(500, 30, 200, 100),  // same row as a/b (within half a height)
            ["a"] = new(10, 0, 200, 100),
            ["d"] = new(10, 200, 200, 100),  // second row
            ["b"] = new(260, 10, 200, 100),
        };
        var order = GridLayout.ScreenOrder(thumbs, t => t.Value).Select(t => t.Key);
        Assert.Equal(["a", "b", "c", "d"], order);
    }

    [Fact]
    public void ScreenOrderedNamesPutsMissingLast()
    {
        var thumbs = new Dictionary<string, Rect> { ["B"] = new(0, 0, 10, 10), ["A"] = new(50, 0, 10, 10) };
        Assert.Equal(["b", "a", "x"], GridLayout.ScreenOrderedNames(["a", "x", "b"], thumbs));
    }

    [Fact]
    public void ArrangeUsesFirstSizeWhenZero()
    {
        var rects = GridLayout.Arrange([new(100, 50, 200, 120), new(400, 60, 50, 50), new(90, 300, 10, 10)], perRow: 2, 0, 0, gap: 5);
        Assert.Equal([new Rect(90, 50, 200, 120), new Rect(295, 50, 200, 120), new Rect(90, 175, 200, 120)], rects);
    }

    [Fact]
    public void CycleWrapsAndSkipsNotRunning()
    {
        string[] order = ["a", "b", "c"];
        Func<string, bool> running = n => n != "b";
        Assert.Equal("c", GridLayout.Cycle(order, "a", true, running));
        Assert.Equal("a", GridLayout.Cycle(order, "c", true, running));
        Assert.Equal("a", GridLayout.Cycle(order, "c", false, running));
        Assert.Equal("a", GridLayout.Cycle(order, null, true, running));
        Assert.Equal("c", GridLayout.Cycle(order, "other", false, running));
        Assert.Null(GridLayout.Cycle(order, "a", true, _ => false));
    }

    [Fact]
    public void SnapsCornerToNearbyCorner()
    {
        var other = new Rect(100, 100, 200, 100);
        // moving's top-left is 5 px away from other's top-right corner (300,100)
        Assert.Equal(new Rect(300, 100, 50, 50), GridLayout.Snap(new Rect(304, 103, 50, 50), [other], 10));
        // bottom-right corner of moving near other's top-left
        Assert.Equal(new Rect(50, 50, 50, 50), GridLayout.Snap(new Rect(48, 52, 50, 50), [other], 10));
        Assert.Null(GridLayout.Snap(new Rect(500, 500, 50, 50), [other], 10));
    }
}
