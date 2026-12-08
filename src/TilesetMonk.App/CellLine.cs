namespace TilesetMonk.App;

/// <summary>Cells along a straight line, for paint strokes.</summary>
public static class CellLine
{
    /// <summary>The cells on a straight line from <paramref name="from"/> (excluded) to <paramref name="to"/> (included), Bresenham-style.</summary>
    public static IEnumerable<(int X, int Y)> Between((int X, int Y) from, (int X, int Y) to)
    {
        var (x, y) = from;
        var dx = Math.Abs(to.X - x);
        var dy = -Math.Abs(to.Y - y);
        var sx = Math.Sign(to.X - x);
        var sy = Math.Sign(to.Y - y);
        var error = dx + dy;
        while ((x, y) != to)
        {
            var doubled = 2 * error;
            if (doubled >= dy)
            {
                error += dy;
                x += sx;
            }

            if (doubled <= dx)
            {
                error += dx;
                y += sy;
            }

            yield return (x, y);
        }
    }
}
