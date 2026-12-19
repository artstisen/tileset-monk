namespace AsciiCanvas;

/// <summary>
/// Turns wheel movement into whole notches: touchpads and fine wheels send many small fractions of a notch, which are added up
/// instead of each counting as one.
/// </summary>
public sealed class WheelSteps
{
    private double _rest;

    /// <summary>Adds a movement, in notches (positive is up).</summary>
    /// <param name="delta">The movement; a fraction of a notch is kept for the next one.</param>
    /// <returns>The whole notches reached, or 0.</returns>
    public int Add(double delta)
    {
        // Turning back starts again, so the first notch the other way is not longer than the rest.
        _rest = Math.Sign(delta) == -Math.Sign(_rest) ? delta : _rest + delta;

        // Ten tenths are a little less than one.
        var notches = (int)Math.Truncate(_rest + (Math.Sign(_rest) * 1e-6));
        _rest -= notches;
        return notches;
    }
}
