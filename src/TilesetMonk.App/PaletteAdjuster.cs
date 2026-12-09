using System.Globalization;

namespace TilesetMonk.App;

/// <summary>
/// The sidebar's palette buttons: the chosen kind (saturation, hue or lightness) and the total of a row of clicks. The first click
/// remembers the palette; every click then sets the palette to that one changed by the total, so a row of clicks is one undo step
/// and clicking back to 0 gives the colors back exactly. Anything else the user does ends the row.
/// </summary>
public sealed class PaletteAdjuster
{
    private Palette? _from;

    /// <summary>What the buttons change.</summary>
    public AdjustKind Kind { get; private set; } = AdjustKind.Saturation;

    /// <summary>The change of the current row of clicks (0 when no row is going).</summary>
    public double Total { get; private set; }

    /// <summary>One click: 5 percent of saturation, 4 degrees of hue or 2 points of lightness.</summary>
    public static double StepOf(AdjustKind kind) => kind switch
    {
        AdjustKind.Saturation => 5,
        AdjustKind.Hue => 4,
        _ => 2,
    };

    /// <summary>Chooses what the buttons change; choosing another kind ends the row.</summary>
    public void Choose(AdjustKind kind)
    {
        if (kind != Kind)
        {
            Kind = kind;
            End();
        }
    }

    /// <summary>Ends the row of clicks: the next click starts from the palette as it is then.</summary>
    public void End()
    {
        _from = null;
        Total = 0;
    }

    /// <summary>A click on - (<paramref name="direction"/> -1) or + (1).</summary>
    public void Step(Session session, int direction)
    {
        ArgumentNullException.ThrowIfNull(session);
        var first = _from is null;
        _from ??= session.Document.Palette;
        Total += direction * StepOf(Kind);
        switch (Kind)
        {
            case AdjustKind.Saturation:
                session.AdjustPaletteFrom(_from, 0, Total, 0, first);
                break;
            case AdjustKind.Hue:
                session.AdjustPaletteFrom(_from, 0, 0, Total, first);
                break;
            default:
                session.AdjustPaletteFrom(_from, Total, 0, 0, first);
                break;
        }
    }

    /// <summary>The total as shown between the buttons, such as "-15%", "+8 deg" or "+4 pt".</summary>
    public string Describe() => Kind switch
    {
        AdjustKind.Saturation => string.Create(CultureInfo.InvariantCulture, $"{Total:+0;-0;0}%"),
        AdjustKind.Hue => string.Create(CultureInfo.InvariantCulture, $"{Total:+0;-0;0} deg"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{Total:+0;-0;0} pt"),
    };
}
