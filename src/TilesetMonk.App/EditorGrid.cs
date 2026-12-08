using AsciiCanvas;

namespace TilesetMonk.App;

/// <summary>The tile editor's grid of pixel blocks.</summary>
public readonly record struct EditorGrid(int Left, int Top, int BlockWidth, int BlockHeight, int TileWidth, int TileHeight)
{
    public int Right => Left + (TileWidth * BlockWidth);

    public int Bottom => Top + (TileHeight * BlockHeight);

    public CellRect Block(int x, int y) => new(Left + (x * BlockWidth), Top + (y * BlockHeight), BlockWidth, BlockHeight);

    public (int X, int Y)? PixelAt(int column, int row)
    {
        if (column < Left || row < Top || column >= Right || row >= Bottom)
        {
            return null;
        }

        return ((column - Left) / BlockWidth, (row - Top) / BlockHeight);
    }
}
