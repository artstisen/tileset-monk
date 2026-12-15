namespace AsciiCanvas;

/// <summary>The size of a cell on the screen, in device-independent pixels, as the host last drew the grid.</summary>
/// <param name="Width">The width of a cell.</param>
/// <param name="Height">The height of a cell.</param>
public readonly record struct CellSize(double Width, double Height);
