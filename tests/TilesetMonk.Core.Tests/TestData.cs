using SkiaSharp;

namespace TilesetMonk.Tests;

/// <summary>Pictures and documents for the tests, all drawn here, so the repository needs no picture files.</summary>
internal static class TestData
{
    // tile-example1.png to tile-example8.png, black on white, and the fourth on a transparent background.
    private const int TransparentTile = 4;

    private static readonly string[][] _tiles =
    [
        ["#.#", ".#.", "#.#", ".#.", "#.#"],
        ["##.", "#.#", "#.#", "#.#", ".##"],
        [".#.", "...", ".#.", "#.#", ".#."],
        [".##", "###", "...", "###", "##."],
        ["...", "...", ".#.", "#.#", "###"],
        ["##.", "...", "###", "...", ".##"],
        ["#.#", "#.#", ".#.", "#.#", "#.#"],
        ["..#", "#..", "..#", ".##", "###"],
    ];

    // Drawn once for all tests, next to the test assembly.
    private static readonly Lazy<string> _folder = new(DrawTiles);

    public static string File(string name) => Path.Combine(_folder.Value, name);

    public static Tileset ExampleTiles() => TileImages.ReadFolder(_folder.Value, "tile-example*.png");

    /// <summary>
    /// A drawn picture with a mix of what photos have, so the tests need no picture file: a sky that darkens upward with a light
    /// disc, a brick wall with mortar lines, diagonal stripes and a fine checkerboard, in warm and cool colors.
    /// </summary>
    public static RgbImage Picture()
    {
        const int width = 360;
        const int height = 300;
        var picture = new RgbImage(width, height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                picture[x, y] = PictureColor(x, y);
            }
        }

        return picture;
    }

    public static Palette FourColors() => new([0x101010, 0xC08040, 0x40A060, 0xF0F0E0]);

    private static string DrawTiles()
    {
        var folder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "tiles")).FullName;
        for (var i = 0; i < _tiles.Length; i++)
        {
            using var bitmap = new SKBitmap(3, 5, SKColorType.Rgba8888, SKAlphaType.Unpremul);
            bitmap.Erase(i + 1 == TransparentTile ? SKColors.Transparent : SKColors.White);
            for (var y = 0; y < 5; y++)
            {
                for (var x = 0; x < 3; x++)
                {
                    if (_tiles[i][y][x] == '#')
                    {
                        bitmap.SetPixel(x, y, SKColors.Black);
                    }
                }
            }

            using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
            using var file = System.IO.File.Create(Path.Combine(folder, $"tile-example{i + 1}.png"));
            png.SaveTo(file);
        }

        return folder;
    }

    private static uint PictureColor(int x, int y)
    {
        // The light disc in the sky.
        var dx = x - 250;
        var dy = y - 60;
        if ((dx * dx) + (dy * dy) < 30 * 30)
        {
            return 0xF0E8C8;
        }

        if (y < 140)
        {
            // Sky: dark blue at the top, lighter toward the horizon.
            var light = y * 120 / 140;
            return Rgb(10 + (light / 3), 20 + (light / 2), 60 + light);
        }

        if (x < 180)
        {
            // Bricks 30 x 12 with 2-pixel mortar, every other row shifted by half a brick.
            var row = (y - 140) / 12;
            var column = (x + (row % 2 * 15)) % 30;
            var mortar = (y - 140) % 12 < 2 || column < 2;
            return mortar ? 0xC8C0B0u : Rgb(150 + (row * 7 % 40), 70 + (row * 5 % 30), 40);
        }

        if (y < 220)
        {
            // Diagonal stripes, 8 pixels wide.
            return (x + y) / 8 % 2 == 0 ? 0x305830u : 0x90C070u;
        }

        // A fine checkerboard of 2-pixel squares, fading from left to right.
        var shade = (x - 180) * 160 / 180;
        return (x / 2 + y / 2) % 2 == 0 ? Rgb(40 + shade, 40 + shade, 50 + shade) : Rgb(200 - (shade / 2), 190 - (shade / 2), 170 - (shade / 2));
    }

    private static uint Rgb(int r, int g, int b) => ((uint)r << 16) | ((uint)g << 8) | (uint)b;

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
