using AsciiCanvas;

namespace TilesetMonk.App;

/// <summary>
/// How the drawing is shown in the view, apart from the cells of the screen: <see cref="Zoom"/> screen pixels (device-independent)
/// for a tile pixel, and the tile pixel at the view's top-left corner (<see cref="ScrollX"/>, <see cref="ScrollY"/>, fractions
/// allowed). Tile pixels are square on the screen. Pure math, so drawing and the mouse agree and it can be tested.
/// </summary>
/// <param name="Zoom">Screen pixels for one tile pixel, <see cref="MinZoom"/> to <see cref="MaxZoom"/>.</param>
/// <param name="ScrollX">The tile pixel column at the view's left edge.</param>
/// <param name="ScrollY">The tile pixel row at the view's top edge.</param>
public readonly record struct DrawingView(double Zoom, double ScrollX = 0, double ScrollY = 0)
{
    /// <summary>The smallest zoom: four tile pixels a screen pixel.</summary>
    public const double MinZoom = 0.25;

    /// <summary>The largest zoom.</summary>
    public const double MaxZoom = 64;

    /// <summary>A click on zoom in or out multiplies or divides the zoom by this.</summary>
    public const double Step = 1.25;

    /// <summary>The zoom that shows tile pixels as high as at the start: a cell's height for a tile's height.</summary>
    public static double DefaultZoom(CellSize cell, int tileHeight) =>
        Math.Clamp(cell.Height / Math.Max(1, tileHeight), MinZoom, MaxZoom);

    /// <summary>
    /// The smallest zoom at which the cells in view fit in one <see cref="DocumentImage"/>, wherever the view is:
    /// <see cref="MinZoom"/> but for a very large drawing on a large screen.
    /// </summary>
    public static double SmallestZoom(CellRect view, CellSize cell, Tileset tiles, int columns, int rows)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        for (var zoom = MinZoom; zoom < MaxZoom; zoom *= 1.05)
        {
            // Two cells more than fit: a part of one at each edge.
            var shown = Math.Min(columns, (int)Math.Ceiling(view.Width * cell.Width / zoom / tiles.Width) + 2);
            var shownRows = Math.Min(rows, (int)Math.Ceiling(view.Height * cell.Height / zoom / tiles.Height) + 2);
            if (DocumentImage.PixelSizeFor(shown, shownRows, tiles, 1) == 1)
            {
                return zoom;
            }
        }

        return MaxZoom;
    }

    /// <summary>The tile pixel under a point of the grid (screen pixels from its corner), fractions included.</summary>
    public (double X, double Y) TilePixelAt(double x, double y, CellRect view, CellSize cell) =>
        (ScrollX + ((x - (view.X * cell.Width)) / Zoom), ScrollY + ((y - (view.Y * cell.Height)) / Zoom));

    /// <summary>The document cell under a point of the grid (it may lie outside the document).</summary>
    public (int Column, int Row) CellAt(double x, double y, CellRect view, CellSize cell, int tileWidth, int tileHeight)
    {
        var (pixelX, pixelY) = TilePixelAt(x, y, view, cell);
        return ((int)Math.Floor(pixelX / tileWidth), (int)Math.Floor(pixelY / tileHeight));
    }

    /// <summary>The document cells the view shows, at least partly, within a document of <paramref name="columns"/> x <paramref name="rows"/>.</summary>
    public (int Column, int Row, int Columns, int Rows) VisibleCells(
        CellRect view, CellSize cell, int tileWidth, int tileHeight, int columns, int rows)
    {
        var (left, top) = (ScrollX / tileWidth, ScrollY / tileHeight);
        var right = (ScrollX + (view.Width * cell.Width / Zoom)) / tileWidth;
        var bottom = (ScrollY + (view.Height * cell.Height / Zoom)) / tileHeight;
        var first = Math.Clamp((int)Math.Floor(left), 0, columns - 1);
        var firstRow = Math.Clamp((int)Math.Floor(top), 0, rows - 1);
        var last = Math.Clamp((int)Math.Ceiling(right), first + 1, columns);
        var lastRow = Math.Clamp((int)Math.Ceiling(bottom), firstRow + 1, rows);
        return (first, firstRow, last - first, lastRow - firstRow);
    }

    /// <summary>
    /// The view kept on the drawing: it cannot scroll past the right or bottom edge while there is more to show, nor before the
    /// top-left corner. A drawing smaller than the view stays at the top-left corner.
    /// </summary>
    public DrawingView Clamped(CellRect view, CellSize cell, double drawingWidth, double drawingHeight) =>
        Clamped(view, cell, (0, 0, drawingWidth, drawingHeight));

    /// <summary>As <see cref="Clamped(CellRect, CellSize, double, double)"/>, for an area that need not start at the drawing's corner.</summary>
    public DrawingView Clamped(CellRect view, CellSize cell, (double Left, double Top, double Right, double Bottom) area)
    {
        var zoom = Math.Clamp(Zoom, MinZoom, MaxZoom);
        var maxX = Math.Max(area.Left, area.Right - (view.Width * cell.Width / zoom));
        var maxY = Math.Max(area.Top, area.Bottom - (view.Height * cell.Height / zoom));
        return new DrawingView(zoom, Math.Clamp(ScrollX, area.Left, maxX), Math.Clamp(ScrollY, area.Top, maxY));
    }

    /// <summary>The view at another zoom, with the tile pixel under the point of the grid (x, y) kept under it.</summary>
    public DrawingView ZoomedAround(double zoom, double x, double y, CellRect view, CellSize cell)
    {
        var newZoom = Math.Clamp(zoom, MinZoom, MaxZoom);
        var (pixelX, pixelY) = TilePixelAt(x, y, view, cell);
        return new DrawingView(
            newZoom,
            pixelX - ((x - (view.X * cell.Width)) / newZoom),
            pixelY - ((y - (view.Y * cell.Height)) / newZoom));
    }

    /// <summary>The zoom that shows the whole drawing in the view, from the top-left corner.</summary>
    public static DrawingView Fit(CellRect view, CellSize cell, double drawingWidth, double drawingHeight) =>
        new(Math.Clamp(
            Math.Min(view.Width * cell.Width / Math.Max(1, drawingWidth), view.Height * cell.Height / Math.Max(1, drawingHeight)),
            MinZoom,
            MaxZoom));
}
