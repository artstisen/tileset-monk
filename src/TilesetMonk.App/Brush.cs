namespace TilesetMonk.App;

/// <summary>What a left click paints.</summary>
public readonly record struct Brush(int Tile, byte Foreground, byte Background, BrushMode Mode)
{
    public TileCell Apply(TileCell cell) => Mode switch
    {
        BrushMode.Tile => cell with { Tile = Tile },
        BrushMode.Colors => cell with { Foreground = Foreground, Background = Background },
        _ => new TileCell(Tile, Foreground, Background),
    };
}
