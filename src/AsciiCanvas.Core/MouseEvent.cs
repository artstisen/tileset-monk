namespace AsciiCanvas;

/// <summary>Mouse input in cell coordinates.</summary>
/// <param name="Column">The column under the pointer.</param>
/// <param name="Row">The row under the pointer.</param>
/// <param name="Button">The button involved, or the button held during a move.</param>
/// <param name="Action">What happened.</param>
/// <param name="WheelDelta">Wheel movement in notches (positive = up); 0 unless <paramref name="Action"/> is <see cref="MouseAction.Wheel"/>.</param>
/// <param name="Modifiers">The modifier keys held.</param>
/// <param name="PixelX">
/// The pointer's distance from the grid's left edge in device-independent pixels, for finer steps than cells (0 when the host
/// does not tell).
/// </param>
/// <param name="PixelY">The pointer's distance from the grid's top edge in device-independent pixels.</param>
public sealed record MouseEvent(
    int Column,
    int Row,
    MouseButton Button,
    MouseAction Action,
    int WheelDelta = 0,
    KeyModifiers Modifiers = KeyModifiers.None,
    double PixelX = 0,
    double PixelY = 0) : InputEvent;
