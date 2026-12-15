namespace TilesetMonk.App;

/// <summary>The tileset and palette a new session starts with, so the app works before any tiles are loaded.</summary>
internal static class BuiltInTiles
{
    public static Tileset Create() => new(
    [
        Tile("empty", "...", "...", "...", "...", "..."),
        Tile("full", "###", "###", "###", "###", "###"),
        Tile("upper", "###", "###", "...", "...", "..."),
        Tile("lower", "...", "...", "...", "###", "###"),
        Tile("left", "#..", "#..", "#..", "#..", "#.."),
        Tile("right", "..#", "..#", "..#", "..#", "..#"),
        Tile("dot", "...", "...", ".#.", "...", "..."),
        Tile("checker", "#.#", ".#.", "#.#", ".#.", "#.#"),
        Tile("pillar", ".#.", ".#.", ".#.", ".#.", ".#."),
        Tile("bar", "...", "...", "###", "...", "..."),
        Tile("fall", "#..", "#..", ".#.", "..#", "..#"),
        Tile("rise", "..#", "..#", ".#.", "#..", "#.."),
        Tile("frame", "###", "#.#", "#.#", "#.#", "###"),
        Tile("dots", "#.#", "...", "#.#", "...", "#.#"),
        Tile("stone", ".#.", "###", "###", "###", ".#."),
        Tile("stripes", "###", "...", "###", "...", "###"),
        Tile("corner tl", "###", "#..", "#..", "...", "..."),
        Tile("corner br", "...", "...", "..#", "..#", "###"),
        Tile("ring", ".#.", "#.#", "#.#", "#.#", ".#."),
        Tile("cross", ".#.", ".#.", "###", ".#.", ".#."),
        Tile("dots small", "...", "#..", "...", "..#", "..."),
        Tile("wedge", "#..", "##.", "###", "##.", "#.."),
        Tile("arch", "###", "#.#", "#.#", "...", "..."),
        Tile("base", "...", "...", ".#.", "###", "###"),
    ]);

    public static Palette DefaultPalette() => new(
    [
        0x101010, 0xF0F0E8, 0x7A7A7A, 0x3C3C3C, 0x6B4A2B, 0xC08040, 0xE0C080, 0x2E5E3A,
        0x50A060, 0xA0D090, 0x2B3F6B, 0x5080C0, 0x8B2E2E, 0xD05050, 0xE0B040, 0x8050A0,
    ]);

    private static Tile Tile(string name, params ReadOnlySpan<string> rows) => new(name, TileMask.Parse(rows));
}
