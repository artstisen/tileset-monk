namespace TilesetMonk.App;

/// <summary>
/// The picture the Out tab shows: the drawing with the frame over it. Inside the frame it is as exported, with the edge color where
/// there is no drawing; outside it the drawing is dark, and a line goes around the frame. Pure math, in picture pixels.
/// </summary>
public static class FramedPicture
{
    /// <summary>Makes the picture of <paramref name="area"/>.</summary>
    /// <param name="drawing">The pixels of the drawing, or of a part of it, as 0xRRGGBB.</param>
    /// <param name="drawingAt">Where those pixels are.</param>
    /// <param name="area">The part to make.</param>
    /// <param name="frame">The frame.</param>
    /// <param name="line">The width of the line around the frame.</param>
    /// <param name="colors">The colors inside the frame without a drawing, outside both, and of the line.</param>
    /// <returns>The pixels of <paramref name="area"/>, row by row.</returns>
    public static uint[] Make(
        ReadOnlySpan<uint> drawing,
        (int X, int Y, int Width, int Height) drawingAt,
        (int X, int Y, int Width, int Height) area,
        (int X, int Y, int Width, int Height) frame,
        int line,
        (uint Edge, uint Outside, uint Line) colors)
    {
        var pixels = new uint[area.Width * area.Height];
        for (var row = 0; row < area.Height; row++)
        {
            var y = area.Y + row;
            var drawingRow = y - drawingAt.Y;
            var hasDrawing = drawingRow >= 0 && drawingRow < drawingAt.Height;
            var inFrameRow = y >= frame.Y && y < frame.Y + frame.Height;
            var inLineRow = y >= frame.Y - line && y < frame.Y + frame.Height + line;
            for (var column = 0; column < area.Width; column++)
            {
                var x = area.X + column;
                var drawingColumn = x - drawingAt.X;
                uint? color = hasDrawing && drawingColumn >= 0 && drawingColumn < drawingAt.Width
                    ? drawing[(drawingRow * drawingAt.Width) + drawingColumn]
                    : null;
                pixels[(row * area.Width) + column] =
                    inFrameRow && x >= frame.X && x < frame.X + frame.Width ? color ?? colors.Edge
                    : inLineRow && x >= frame.X - line && x < frame.X + frame.Width + line ? colors.Line
                    : color is { } drawn ? Dimmed(drawn)
                    : colors.Outside;
            }
        }

        return pixels;
    }

    // Three eighths of each channel.
    private static uint Dimmed(uint color) => ((color >> 2) & 0x3F3F3F) + ((color >> 3) & 0x1F1F1F);
}
