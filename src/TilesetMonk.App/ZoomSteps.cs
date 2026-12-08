namespace TilesetMonk.App;

/// <summary>The font sizes zooming steps through: small steps for small sizes, bigger ones for big sizes, so each step looks alike.</summary>
public static class ZoomSteps
{
    /// <summary>The smallest font size the app zooms to.</summary>
    public const double Smallest = 6;

    /// <summary>The largest font size the app zooms to.</summary>
    public const double Largest = 72;

    private static readonly double[] _sizes = [6, 7, 8, 9, 10, 11, 12, 13, 14, 16, 18, 20, 22, 24, 28, 32, 36, 42, 48, 56, 64, 72];

    /// <summary>The next step from <paramref name="current"/>: the next larger size to zoom in, the next smaller to zoom out.</summary>
    /// <param name="current">The font size now (which need not be a step).</param>
    /// <param name="zoomIn">True to zoom in, false to zoom out.</param>
    /// <returns>The new size; <paramref name="current"/> when there is no further step that way.</returns>
    public static double Next(double current, bool zoomIn)
    {
        if (zoomIn)
        {
            foreach (var size in _sizes)
            {
                if (size > current)
                {
                    return size;
                }
            }
        }
        else
        {
            for (var i = _sizes.Length - 1; i >= 0; i--)
            {
                if (_sizes[i] < current)
                {
                    return _sizes[i];
                }
            }
        }

        return current;
    }
}
