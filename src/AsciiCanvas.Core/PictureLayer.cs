namespace AsciiCanvas;

/// <summary>
/// A picture shown under the cells of an area of the grid (<see cref="CellCanvas.PictureLayer"/>): scaled by <see cref="Scale"/>
/// with sharp pixel edges, and moved so picture pixel (<see cref="OffsetX"/>, <see cref="OffsetY"/>) is at the area's top-left
/// corner. Inside the area, cells with the default background are not painted (nor the texture), so the picture shows through;
/// cells with another background and all text are drawn over it.
/// </summary>
/// <param name="Picture">The picture.</param>
/// <param name="Area">The cells it is shown in; it is clipped to them.</param>
/// <param name="Scale">Screen pixels (device-independent) for one picture pixel, more than 0; fractions are allowed.</param>
/// <param name="OffsetX">The picture column at the area's left edge; fractions scroll smoothly, and negative values leave room.</param>
/// <param name="OffsetY">The picture row at the area's top edge.</param>
public sealed record PictureLayer(CanvasPicture Picture, CellRect Area, double Scale, double OffsetX = 0, double OffsetY = 0)
{
    /// <summary>The picture pixel under a point of the grid, in picture pixels (fractions included; outside the picture too).</summary>
    /// <param name="x">The point's distance from the grid's left edge, in screen pixels (<see cref="MouseEvent.PixelX"/>).</param>
    /// <param name="y">The point's distance from the grid's top edge, in screen pixels.</param>
    /// <param name="cellSize">The size of a cell in screen pixels (<see cref="CellCanvas.CellSize"/>).</param>
    public (double X, double Y) PictureAt(double x, double y, CellSize cellSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Scale);
        return (OffsetX + ((x - (Area.X * cellSize.Width)) / Scale), OffsetY + ((y - (Area.Y * cellSize.Height)) / Scale));
    }
}
