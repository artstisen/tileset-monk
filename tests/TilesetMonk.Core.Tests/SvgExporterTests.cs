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

    [Fact]
    public void SvgWrite_PixelLayer_IsOnePathForEachColorOverEverything()
    {
        var document = TestData.SampleDocument();
        document.Outline = new TileOutline { Visible = true };
        document.Pixels = document.Pixels.With([(1, 2, 0xFF0000u), (2, 2, 0xFF0000u), (3, 2, 0x00FF00u), (0, 9, 0xFF0000u)]);

        var svg = ToSvg(document, new ExportOptions());

        Assert.NotNull(XDocument.Parse(svg).Root);
        Assert.Contains("""<path fill="#ff0000" d="M1 2h2v1h-2zM0 9h1v1h-1z"/>""", svg, StringComparison.Ordinal);
        Assert.Contains("""<path fill="#00ff00" d="M3 2h1v1h-1z"/>""", svg, StringComparison.Ordinal);
        Assert.True(svg.IndexOf("id=\"pixels\"", StringComparison.Ordinal) > svg.LastIndexOf("<use", StringComparison.Ordinal));
    }

    [Fact]
    public void SvgWrite_PixelLayerWithStones_DrawsGroutAndAStoneForEachPixel()
    {
        var document = TestData.SampleDocument();
        document.Pixels = document.Pixels.With([(1, 2, 0xFF0000u), (2, 2, 0xFF0000u)]);

        var svg = ToSvg(document, new ExportOptions { Style = PixelStyle.Rounded, GroutColor = 0x050505 });

        Assert.NotNull(XDocument.Parse(svg).Root);
        Assert.Contains("""<path fill="#050505" d="M1 2h2v1h-2z"/>""", svg, StringComparison.Ordinal);
        Assert.Contains("""<rect id="p" x="0.075" """, svg, StringComparison.Ordinal);
        Assert.Contains("""<use href="#p" x="2" y="2"/>""", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void SvgWrite_PixelLayerHiddenOrEmpty_IsLeftOut()
    {
        var document = TestData.SampleDocument();
        Assert.DoesNotContain("pixels", ToSvg(document, new ExportOptions()), StringComparison.Ordinal);

        document.Pixels = document.Pixels.With([(1, 2, 0xFF0000u)]);
        document.PixelsVisible = false;

        Assert.DoesNotContain("pixels", ToSvg(document, new ExportOptions()), StringComparison.Ordinal);
    }

    [Fact]
    public void SvgWrite_ExactSize_HasThatSizeAndAnEdge()
    {
        var svg = ToSvg(TestData.SampleDocument(), new ExportOptions { Size = (100, 60), EdgeColor = 0x123456 });

        // 4 pixels a tile pixel: edges of 2 and 10 pixels are 0.5 and 2.5 tile pixels.
        Assert.NotNull(XDocument.Parse(svg).Root);
        Assert.Contains("""width="100" height="60" viewBox="-0.5 -2.5 25 15" """, svg, StringComparison.Ordinal);
        Assert.Contains("""<rect x="-0.5" y="-2.5" width="25" height="15" fill="#123456"/>""", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void SvgWrite_Frame_LeavesOutCellsOutsideAndCutsThoseAtTheEdge()
    {
        // A frame of 6 x 5 tile pixels from 4,0: cells 1 to 3 of the first row.
        var svg = ToSvg(TestData.SampleDocument(), new ExportOptions { PixelSize = 10, Size = (60, 50), Corner = (4, 0) });

        var root = XDocument.Parse(svg).Root!;
        Assert.Equal(3, root.Descendants(root.Name.Namespace + "use").Count());
        Assert.Contains("""viewBox="1 0 6 5" """, svg, StringComparison.Ordinal);
        Assert.Contains("""<clipPath id="frame"><rect x="1" y="0" width="6" height="5"/></clipPath>""", svg, StringComparison.Ordinal);
        Assert.Contains("""<g clip-path="url(#frame)">""", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void SvgWrite_TileNameXmlCannotHold_IsStillValid()
    {
        var document = new TileDocument(
            new Tileset([new Tile("a" + (char)1 + (char)0xD83D, TileMask.Parse("#.."))]), new Palette([0x000000, 0xFFFFFF]), 2, 1);
        document[0, 0] = new TileCell(0, 1, 0);

        Assert.NotNull(XDocument.Parse(ToSvg(document, new ExportOptions())).Root);
    }

    [Fact]
    public void SvgWrite_Metadata_HasTitleAndDescription()
    {
        var svg = ToSvg(TestData.SampleDocument(), new ExportOptions { Metadata = new ExportMetadata { Software = "Tileset Monk 1.2.3", Title = "Monk & <tiles>" } });

        var root = XDocument.Parse(svg).Root!;
        Assert.Equal("Monk & <tiles>", root.Elements().First().Value);
        Assert.Contains("Tileset Monk 1.2.3", root.Element(root.Name.Namespace + "metadata")!.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("<metadata>", ToSvg(TestData.SampleDocument(), new ExportOptions()), StringComparison.Ordinal);
    }
}
