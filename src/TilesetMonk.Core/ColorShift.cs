namespace TilesetMonk;

/// <summary>
/// A color change made in preprocessing: samples near <see cref="From"/> move toward <see cref="To"/>, by the difference of the
/// two (in OKLab), the most at <see cref="From"/> and less the farther they are, none beyond the range. So shading and texture in
/// an area of that color stay.
/// </summary>
/// <param name="From">The picture color to change, as 0xRRGGBB, before any other preprocessing.</param>
/// <param name="To">The color it becomes, as 0xRRGGBB.</param>
/// <param name="Range">How far around <see cref="From"/> colors change too, <see cref="MinRange"/> to <see cref="MaxRange"/>.</param>
public readonly record struct ColorShift(uint From, uint To, int Range = ColorShift.DefaultRange)
{
    /// <summary>The smallest range.</summary>
    public const int MinRange = 1;

    /// <summary>The largest range.</summary>
    public const int MaxRange = 100;

    /// <summary>The range of a new color change.</summary>
    public const int DefaultRange = 20;

    /// <summary>True when the colors are 0xRRGGBB and the range is within its limits.</summary>
    public bool IsValid => From <= 0xFFFFFF && To <= 0xFFFFFF && Range is >= MinRange and <= MaxRange;

    /// <summary>The distance in OKLab (black to white is 1) beyond which colors do not change.</summary>
    public double Radius => 0.01 + (Range * 0.003);
}
