namespace TilesetMonk.App;

// The frame that crops exports (ExportFrame): the Out tab.
public sealed partial class Session
{
    // Null until it is changed: the frame then follows the drawing (DefaultFrame).
    private ExportFrame? _frame;

    /// <summary>
    /// The frame that exports of the Out tab are cropped to. Until it is changed, it is in the middle of the drawing, 1280 x 640 at
    /// the smallest scale that the drawing fills. At least a part of the drawing is always in it. Not part of undo, as the
    /// preprocessing, but saved with the project.
    /// </summary>
    public ExportFrame Frame => Touching(_frame ?? DefaultFrame());

    /// <summary>The title written into exported files, or null. Saved with the project; not part of undo.</summary>
    public string? Title { get; private set; }

    /// <summary>Changes <see cref="Title"/>; null for none.</summary>
    /// <exception cref="ArgumentException">The text cannot be written into a file (<see cref="ExportMetadata.IsValid"/>).</exception>
    public void SetTitle(string? title)
    {
        if (title is not null && !ExportMetadata.IsValid(title))
        {
            throw new ArgumentException($"A title is one line of at most {ExportMetadata.MaxLength} characters.", nameof(title));
        }

        if (title == Title)
        {
            return;
        }

        var fresh = _freshConversion;
        Title = title;
        IsDirty = true;
        _freshConversion = fresh;
    }

    /// <summary>Changes <see cref="Frame"/>.</summary>
    public void SetFrame(ExportFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (!frame.IsValid)
        {
            throw new ArgumentException("The frame is out of range.", nameof(frame));
        }

        frame = Touching(frame);
        if (frame == Frame)
        {
            return;
        }

        // Converting the picture again keeps the frame, so a picture just converted has nothing to lose.
        var fresh = _freshConversion;
        _frame = frame;
        IsDirty = true;
        _freshConversion = fresh;
    }

    /// <summary>Puts the frame in the middle of the drawing.</summary>
    public void CenterFrame() => SetFrame(Centered(Frame));

    private ExportFrame DefaultFrame()
    {
        const int width = 1280;
        const int height = 640;
        var pixels = Document.Pixels;
        var scale = Math.Max(Math.Ceiling((double)width / pixels.Width), Math.Ceiling((double)height / pixels.Height));
        return Centered(new ExportFrame(width, height, (int)Math.Min(scale, ExportOptions.MaxPixelSize), 0, 0));
    }

    private ExportFrame Centered(ExportFrame frame) => frame with
    {
        X = (int)Math.Floor((Document.Pixels.Width - frame.TilePixelsWide) / 2),
        Y = (int)Math.Floor((Document.Pixels.Height - frame.TilePixelsHigh) / 2),
    };

    // At least one row and one column of tile pixels are in the frame, or a part of them.
    private ExportFrame Touching(ExportFrame frame) => frame with
    {
        X = Math.Clamp(frame.X, 1 - (int)Math.Ceiling(frame.TilePixelsWide), Document.Pixels.Width - 1),
        Y = Math.Clamp(frame.Y, 1 - (int)Math.Ceiling(frame.TilePixelsHigh), Document.Pixels.Height - 1),
    };
}
