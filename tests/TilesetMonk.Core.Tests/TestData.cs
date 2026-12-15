namespace TilesetMonk.Tests;

/// <summary>Files from the repository's test-data folder (copied next to the test assembly) and small built-in fixtures.</summary>
internal static class TestData
{
    private static string Folder => Path.Combine(AppContext.BaseDirectory, "test-data");

    public static string File(string name) => Path.Combine(Folder, name);

    public static Tileset ExampleTiles() => TileImages.ReadFolder(Folder, "tile-example*.png");

    public static Palette FourColors() => new([0x101010, 0xC08040, 0x40A060, 0xF0F0E0]);

    /// <summary>A small document using every example tile in two different color pairs.</summary>
    public static TileDocument SampleDocument()
    {
        var tiles = ExampleTiles();
        var document = new TileDocument(tiles, FourColors(), tiles.Count, 2);
        for (var t = 0; t < tiles.Count; t++)
        {
            document[t, 0] = new TileCell(t, 1, 0);
            document[t, 1] = new TileCell(t, 3, 2);
        }

        return document;
    }
}
