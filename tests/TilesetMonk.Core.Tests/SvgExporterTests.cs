using System.Xml.Linq;

namespace TilesetMonk.Tests;

public sealed class SvgExporterTests
{
    [Fact]
    public void SvgWrite_SquareStyle_DefinesUsedTilesAndPlacesThem()
    {
        var document = TestData.SampleDocument();

        var svg = ToSvg(document, new ExportOptions { PixelSize = 4 });
        var root = XDocument.Parse(svg).Root!;
        XNamespace ns = "http://www.w3.org/2000/svg";

        Assert.Equal("96", root.Attribute("width")!.Value);
        Assert.Equal("0 0 24 10", root.Attribute("viewBox")!.Value);
        Assert.Equal(8, root.Descendants(ns + "defs").Single().Elements(ns + "g").Count());
        Assert.Equal(16, root.Descendants(ns + "use").Count());
        Assert.Contains("""<use href="#t3" x="9" y="5" fill="#f0f0e0"/>""", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void SvgWrite_TileInItsBackgroundColor_IsLeftOut()
    {
        var document = TestData.SampleDocument();
        document[0, 0] = new TileCell(0, 1, 1);

        var svg = ToSvg(document, new ExportOptions());

        Assert.DoesNotContain("""<use href="#t0" x="0" y="0" """, svg, StringComparison.Ordinal);
    }

    [Fact]
    public void SvgWrite_RoundedStyle_DrawsGroutAndBothSidesOfTiles()
    {
        var svg = ToSvg(TestData.SampleDocument(), new ExportOptions { Style = PixelStyle.Rounded, GroutColor = 0x050505 });

        Assert.NotNull(XDocument.Parse(svg).Root);
        Assert.Contains("""fill="#050505"/>""", svg, StringComparison.Ordinal);
        Assert.Contains("""<use href="#t0c" x="0" y="0" fill="#101010"/>""", svg, StringComparison.Ordinal);
        Assert.Contains(""" rx="0.255"/>""", svg, StringComparison.Ordinal);
    }

    private static string ToSvg(TileDocument document, ExportOptions options)
    {
        using var writer = new StringWriter();
        SvgExporter.Write(document, writer, options);
        return writer.ToString();
    }

    [Fact]
    public void SvgWrite_OutlineOn_DefinesOutlinesAndPlacesThemInOneColoredGroup()
    {
        var document = TestData.SampleDocument();
        document.Outline = new TileOutline { Visible = true, Color = 0x123456, Width = 0.2 };

        var svg = ToSvg(document, new ExportOptions());

        Assert.NotNull(XDocument.Parse(svg).Root);
        Assert.Contains("""<g id="t0o">""", svg, StringComparison.Ordinal);
        Assert.Contains("""<g fill="#123456">""", svg, StringComparison.Ordinal);
        Assert.Contains("""<use href="#t0o" x="0" y="0"/>""", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void SvgWrite_OutlineOnCellInOneColor_StillOutlinesIt()
    {
        var document = TestData.SampleDocument();
        document[0, 0] = new TileCell(0, 2, 2);
        document.Outline = TileOutline.Hidden with { Visible = true };

        var svg = ToSvg(document, new ExportOptions());

        Assert.Contains("""<use href="#t0o" x="0" y="0"/>""", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void SvgWrite_OutlineWithStones_StrokesEachSetStone()
    {
        var document = TestData.SampleDocument();
        document.Outline = TileOutline.Hidden with { Visible = true };

        var svg = ToSvg(document, new ExportOptions { Style = PixelStyle.Gap });

        Assert.Contains("""<g stroke="#101010">""", svg, StringComparison.Ordinal);
        Assert.Contains("""fill="none" stroke-width="0.15"/>""", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void Save_AnySystem_UsesLineFeedsOnly()
    {
        var folder = Directory.CreateTempSubdirectory("tmonk-svg-").FullName;
        try
        {
            var path = Path.Combine(folder, "lines.svg");

            SvgExporter.Save(TestData.SampleDocument(), path);

            Assert.DoesNotContain('\r', File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
