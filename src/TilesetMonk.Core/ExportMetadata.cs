using System.Globalization;
using System.Text;

namespace TilesetMonk;

/// <summary>
/// Texts written into an exported file, for programs that show the properties of a picture. Only what is given here is written: no
/// file names, no computer or user names and no date, so the same drawing gives the same file.
/// </summary>
public sealed record ExportMetadata
{
    /// <summary>The most characters in a text.</summary>
    public const int MaxLength = 500;

    /// <summary>The program that made the picture, with its version, or null.</summary>
    public string? Software { get; init; }

    /// <summary>The title of the picture, or null.</summary>
    public string? Title { get; init; }

    /// <summary>Who made the picture, or null.</summary>
    public string? Author { get; init; }

    /// <summary>The copyright line, or null.</summary>
    public string? Copyright { get; init; }

    /// <summary>True when there is nothing to write.</summary>
    public bool IsEmpty => (Software ?? Title ?? Author ?? Copyright) is null;

    /// <summary>True for a text that can be written: not blank, at most <see cref="MaxLength"/> characters, on one line and possible in XML.</summary>
    public static bool IsValid(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return !string.IsNullOrWhiteSpace(text) && text.Length <= MaxLength && !text.Any(char.IsControl) && XmlText.IsValid(text);
    }

    internal void Validate()
    {
        foreach (var text in (ReadOnlySpan<string?>)[Software, Title, Author, Copyright])
        {
            if (text is not null && !IsValid(text))
            {
                throw new ArgumentException($"A metadata text is one line of 1 to {MaxLength} characters.");
            }
        }
    }

    /// <summary>The texts as an RDF description (Dublin Core, and the program as XMP has it), which PNG's XMP and SVG both use.</summary>
    internal string ToRdf()
    {
        var text = new StringBuilder();
        text.Append("<rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">");
        text.Append("<rdf:Description rdf:about=\"\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\">");
        Add(Title, "dc:title", "Alt", " xml:lang=\"x-default\"");
        Add(Author, "dc:creator", "Seq", string.Empty);
        Add(Copyright, "dc:rights", "Alt", " xml:lang=\"x-default\"");
        if (Software is not null)
        {
            text.Append("<xmp:CreatorTool>").Append(XmlText.Escape(Software)).Append("</xmp:CreatorTool>");
        }

        return text.Append("</rdf:Description></rdf:RDF>").ToString();

        void Add(string? value, string name, string list, string attribute)
        {
            if (value is not null)
            {
                text.Append(CultureInfo.InvariantCulture, $"<{name}><rdf:{list}><rdf:li{attribute}>{XmlText.Escape(value)}</rdf:li></rdf:{list}></{name}>");
            }
        }
    }
}
