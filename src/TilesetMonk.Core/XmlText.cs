using System.Security;
using System.Text;
using System.Xml;

namespace TilesetMonk;

/// <summary>Texts in XML, which cannot hold every character: not control characters, U+FFFE, U+FFFF or half a surrogate pair.</summary>
internal static class XmlText
{
    /// <summary>True when XML can hold every character of <paramref name="text"/>.</summary>
    public static bool IsValid(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (XmlConvert.IsXmlChar(text[i]))
            {
                continue;
            }

            if (i + 1 >= text.Length || !XmlConvert.IsXmlSurrogatePair(text[i + 1], text[i]))
            {
                return false;
            }

            i++;
        }

        return true;
    }

    /// <summary>The text with the characters XML gives a meaning escaped, and those it cannot hold replaced by U+FFFD.</summary>
    public static string Escape(string text)
    {
        if (!IsValid(text))
        {
            var clean = new StringBuilder(text.Length);
            foreach (var rune in text.EnumerateRunes())
            {
                // Half a pair is read as U+FFFD already.
                clean.Append(IsValid(rune.ToString()) ? rune : Rune.ReplacementChar);
            }

            text = clean.ToString();
        }

        return SecurityElement.Escape(text);
    }
}
