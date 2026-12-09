using System.Globalization;

namespace TilesetMonk.App;

/// <summary>
/// The palette's saturation, hue and lightness changes, as three totals against the palette from before the first change (the
/// original). The totals are always applied together and computed from the original, so no rounding builds up and
/// <see cref="Reset"/> gives the original back exactly. They stay while the user does other things; only a palette change of
/// another kind (a conversion, a color edited) makes that palette the new original, with the totals at 0. Every palette made here
/// remembers its totals, so undo goes back through them too.
/// </summary>
public sealed class PaletteAdjuster
{
    private readonly Dictionary<Palette, (double Saturation, double Hue, double Lightness)> _made = new(ReferenceEqualityComparer.Instance);
    private Palette? _original;
    private bool _row;

    /// <summary>What the panel's - and + buttons change.</summary>
    public AdjustKind Kind { get; private set; } = AdjustKind.Saturation;

    /// <summary>The change of saturation against the original, in percent.</summary>
    public double Saturation { get; private set; }

    /// <summary>The turn of hue against the original, in degrees.</summary>
    public double Hue { get; private set; }

    /// <summary>The change of lightness against the original, in points.</summary>
    public double Lightness { get; private set; }

    /// <summary>True when any total is not 0.</summary>
    public bool IsAdjusted => Saturation != 0 || Hue != 0 || Lightness != 0;

    /// <summary>One click: 5 percent of saturation, 4 degrees of hue or 2 points of lightness.</summary>
    public static double StepOf(AdjustKind kind) => kind switch
    {
        AdjustKind.Saturation => 5,
        AdjustKind.Hue => 4,
        _ => 2,
    };

    /// <summary>The total of one kind.</summary>
    public double TotalOf(AdjustKind kind) => kind switch
    {
        AdjustKind.Saturation => Saturation,
        AdjustKind.Hue => Hue,
        _ => Lightness,
    };

    /// <summary>Chooses what the buttons change; the next click is a new undo step.</summary>
    public void Choose(AdjustKind kind)
    {
        Kind = kind;
        _row = false;
    }

    /// <summary>Ends a row of clicks (the user did something else): the next click is a new undo step. The totals stay.</summary>
    public void EndRow() => _row = false;

    /// <summary>
    /// Brings the totals in line with the document's palette: a palette made here gives back its totals (after undo or redo);
    /// any other palette becomes the new original, with the totals at 0. Called before the totals are shown or changed.
    /// </summary>
    public void Refresh(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var palette = session.Document.Palette;
        if (_made.TryGetValue(palette, out var totals))
        {
            (Saturation, Hue, Lightness) = totals;
            return;
        }

        _made.Clear();
        _original = palette;
        _made[palette] = (0, 0, 0);
        (Saturation, Hue, Lightness) = (0, 0, 0);
        _row = false;
    }

    /// <summary>A click on - (<paramref name="direction"/> -1) or + (1) for the chosen kind. Clicks in a row are one undo step.</summary>
    public void Step(Session session, int direction)
    {
        Add(session, Kind, direction * StepOf(Kind));
        _row = true;
    }

    /// <summary>Adds to one total and applies all three, as a new undo step (a typed command).</summary>
    public void Add(Session session, AdjustKind kind, double amount)
    {
        Refresh(session);
        switch (kind)
        {
            case AdjustKind.Saturation:
                Saturation += amount;
                break;
            case AdjustKind.Hue:
                Hue += amount;
                break;
            default:
                Lightness += amount;
                break;
        }

        Apply(session, checkpoint: !_row);
        _row = false;
    }

    /// <summary>Goes back to the original palette, as one undo step. Returns false when there was nothing to undo.</summary>
    public bool Reset(Session session)
    {
        Refresh(session);
        if (!IsAdjusted)
        {
            return false;
        }

        (Saturation, Hue, Lightness) = (0, 0, 0);
        Apply(session, checkpoint: true);
        _row = false;
        return true;
    }

    /// <summary>The total of one kind as shown, such as "-15%", "+8 deg" or "+4 pt".</summary>
    public string Describe(AdjustKind kind) => kind switch
    {
        AdjustKind.Saturation => string.Create(CultureInfo.InvariantCulture, $"{Saturation:+0;-0;0}%"),
        AdjustKind.Hue => string.Create(CultureInfo.InvariantCulture, $"{Hue:+0;-0;0} deg"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{Lightness:+0;-0;0} pt"),
    };

    /// <summary>All three totals in short, such as "S-15 H+8 L+0".</summary>
    public string Summary() => string.Create(CultureInfo.InvariantCulture, $"S{Saturation:+0;-0;0} H{Hue:+0;-0;0} L{Lightness:+0;-0;0}");

    private void Apply(Session session, bool checkpoint)
    {
        if (Saturation == 0 && Hue == 0 && Lightness == 0)
        {
            // Back at the original: use the original object itself, so it is recognized again and the colors are exact.
            session.UsePalette(_original!, checkpoint);
        }
        else
        {
            session.AdjustPaletteFrom(_original!, Lightness, Saturation, Hue, checkpoint);
        }

        _made[session.Document.Palette] = (Saturation, Hue, Lightness);
    }
}
