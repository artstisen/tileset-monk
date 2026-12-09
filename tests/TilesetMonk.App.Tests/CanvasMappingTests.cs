namespace TilesetMonk.App.Tests;

public sealed class CanvasMappingTests
{
    [Fact]
    public void PaletteFor_DocumentPalette_PutsDocumentColorsFirstAndInterfaceColorsOnTop()
    {
        var palette = CanvasMapping.PaletteFor(new Palette([0x112233, 0x445566]), 0x0A0B0C);

        Assert.Equal(0x112233u, palette[0]);
        Assert.Equal(0x445566u, palette[1]);
        Assert.Equal(0u, palette[2]);
        Assert.Equal(0x1A1A1Eu, palette[Session.MaxColors]);
        Assert.Equal(0x0A0B0Cu, palette[CanvasMapping.OutlineColor.Index]);
    }

    [Fact]
    public void PaletteFor_ExtraColors_ComeAfterDocumentColors()
    {
        var palette = CanvasMapping.PaletteFor(new Palette([0x112233]), 0, [0xAAAAAA, 0xBBBBBB]);

        Assert.Equal(0xAAAAAAu, palette[1]);
        Assert.Equal(0xBBBBBBu, palette[2]);
    }

    [Fact]
    public void PaletteFor_TooManyExtraColors_Throws() =>
        Assert.Throws<ArgumentException>(() => CanvasMapping.PaletteFor(new Palette(new uint[200]), 0, new uint[50]));
}
