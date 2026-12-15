using System.Globalization;

namespace TilesetMonk.App;

/// <summary>
/// The palette's saturation, hue, lightness, brightness and contrast changes, as totals against the palette from before the
/// first change (the original). The totals are always applied together and computed from the original, so no rounding builds up
/// and <see cref="Reset"/> gives the original back exactly. They stay while the user does other things; only a palette change of
/// another kind (a conversion, a color edited) makes that palette the new original, with the totals at 0. Every palette made here
/// remembers its totals, so undo goes back through them too.
/// </summary>
public sealed class PaletteAdjuster
{
    private readonly Dictionary<Palette, PaletteChange> _made = new(ReferenceEqualityComparer.Instance);
    private Palette? _original;
    private bool _row;

    /// <summary>What the panel's - and + buttons change.</summary>
    public AdjustKind Kind { get; private set; } = AdjustKind.Saturation;

    /// <summary>All totals against the original.</summary>
    public PaletteChange Totals { get; private set; }

    /// <summary>The change of saturation against the original, in percent.</summary>
    public double Saturation => Totals.Saturation;

    /// <summary>The turn of hue against the original, in degrees.</summary>
    public double Hue => Totals.Hue;

    /// <summary>The change of lightness against the original, in points.</summary>
    public double Lightness => Totals.Lightness;

    /// <summary>The change of brightness against the original, in percent.</summary>
    public double Brightness => Totals.Brightness;

    /// <summary>The change of contrast against the original, in percent.</summary>
    public double Contrast => Totals.Contrast;

    /// <summary>True when any total is not 0.</summary>
    public bool IsAdjusted => Totals.IsAny;

    /// <summary>One click: 5 percent of saturation, brightness or contrast, 4 degrees of hue or 2 points of lightness.</summary>
    public static double StepOf(AdjustKind kind) => kind switch
    {
        AdjustKind.Hue => 4,
        AdjustKind.Lightness => 2,
        _ => 5,
    };

    /// <summary>The total of one kind.</summary>
    public double TotalOf(AdjustKind kind) => kind switch
    {
        AdjustKind.Saturation => Saturation,
        AdjustKind.Hue => Hue,
        AdjustKind.Lightness => Lightness,
        AdjustKind.Brightness => Brightness,
        _ => Contrast,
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
        var palette = session.Colors;
        if (_made.TryGetValue(palette, out var totals))
        {
            Totals = totals;
            return;
        }

        _made.Clear();
        _original = palette;
        _made[palette] = default;
        Totals = default;
        _row = false;
    }

    /// <summary>A click on - (<paramref name="direction"/> -1) or + (1) for the chosen kind. Clicks in a row are one undo step.</summary>
    public void Step(Session session, int direction)
    {
        Add(session, Kind, direction * StepOf(Kind));
        _row = true;
    }

    /// <summary>Adds to one total and applies them all, as a new undo step (a typed command).</summary>
    public void Add(Session session, AdjustKind kind, double amount)
    {
        Refresh(session);
        var totals = Totals;
        Totals = kind switch
        {
            AdjustKind.Saturation => totals with { Saturation = totals.Saturation + amount },
            AdjustKind.Hue => totals with { Hue = totals.Hue + amount },
            AdjustKind.Lightness => totals with { Lightness = totals.Lightness + amount },
            AdjustKind.Brightness => totals with { Brightness = totals.Brightness + amount },
            _ => totals with { Contrast = totals.Contrast + amount },
        };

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

        Totals = default;
        Apply(session, checkpoint: true);
        _row = false;
        return true;
    }

    /// <summary>The total of one kind as shown, such as "-15%", "+8 deg" or "+4 pt".</summary>
    public string Describe(AdjustKind kind) => kind switch
    {
        AdjustKind.Hue => string.Create(CultureInfo.InvariantCulture, $"{Hue:+0;-0;0} deg"),
        AdjustKind.Lightness => string.Create(CultureInfo.InvariantCulture, $"{Lightness:+0;-0;0} pt"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{TotalOf(kind):+0;-0;0}%"),
    };

    /// <summary>The totals that are not 0, in short, such as "S-15 H+8 C+10", or "none".</summary>
    public string Summary()
    {
        List<string> parts = [];
        foreach (var (letter, total) in (ReadOnlySpan<(char, double)>)[('S', Saturation), ('H', Hue), ('L', Lightness), ('B', Brightness), ('C', Contrast)])
        {
            if (total != 0)
            {
                parts.Add(string.Create(CultureInfo.InvariantCulture, $"{letter}{total:+0;-0}"));
            }
        }

        return parts.Count == 0 ? "none" : string.Join(' ', parts);
    }

    private void Apply(Session session, bool checkpoint)
    {
        if (!Totals.IsAny)
        {
            // Back at the original: use the original object itself, so it is recognized again and the colors are exact.
            session.UsePalette(_original!, checkpoint);
        }
        else
        {
            session.AdjustPaletteFrom(_original!, Totals, checkpoint);
        }

        _made[session.Colors] = Totals;
    }
}
