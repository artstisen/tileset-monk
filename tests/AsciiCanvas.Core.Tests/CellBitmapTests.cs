namespace AsciiCanvas.Tests;

public class CellBitmapTests
{
    [Fact]
    public void Parse_Rows_SetsPixelsRowByRow()
    {
        var bitmap = CellBitmap.Parse("##.", "#.#", ". #");

        Assert.Equal(3, bitmap.Width);
        Assert.Equal(3, bitmap.Height);
        Assert.True(bitmap[0, 0]);
        Assert.True(bitmap[1, 0]);
        Assert.False(bitmap[2, 0]);
        Assert.False(bitmap[1, 1]);
        Assert.True(bitmap[2, 1]);
        Assert.False(bitmap[1, 2]);
        Assert.True(bitmap[2, 2]);
    }

    [Fact]
    public void Parse_RowsOfDifferentLength_Throws() =>
        Assert.Throws<ArgumentException>(() => CellBitmap.Parse("###", "##"));

    [Fact]
    public void Parse_UnknownCharacter_Throws() =>
        Assert.Throws<ArgumentException>(() => CellBitmap.Parse("#x#"));

    [Fact]
    public void Parse_NoRows_Throws() =>
        Assert.Throws<ArgumentException>(() => CellBitmap.Parse());

    [Fact]
    public void Constructor_WrongPixelCount_Throws() =>
        Assert.Throws<ArgumentException>(() => new CellBitmap(3, 5, new bool[14]));

    [Theory]
    [InlineData(0, 5)]
    [InlineData(3, 0)]
    [InlineData(CellBitmap.MaxSize + 1, 1)]
    public void Constructor_SizeOutOfRange_Throws(int width, int height) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new CellBitmap(width, height, new bool[Math.Max(0, width * height)]));

    [Fact]
    public void Constructor_CopiesPixels()
    {
        var pixels = new[] { true, false };
        var bitmap = new CellBitmap(2, 1, pixels);

        pixels[0] = false;

        Assert.True(bitmap[0, 0]);
    }

    [Fact]
    public void Indexer_OutsideBitmap_Throws()
    {
        var bitmap = CellBitmap.Parse("#.");

        Assert.Throws<ArgumentOutOfRangeException>(() => bitmap[2, 0]);
        Assert.Throws<ArgumentOutOfRangeException>(() => bitmap[0, 1]);
    }
}
