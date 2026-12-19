namespace TilesetMonk.App;

// Writing the files of the user: never over the open picture, and over another file only after a yes.
public sealed partial class MonkApp
{
    private static readonly StringComparer _pathComparer = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    // The files exported and the commands done for the drawing open (oldest first), and which drawing that is.
    private readonly HashSet<string> _written = new(_pathComparer);
    private readonly List<string> _drawingActions = [];
    private Guid _writtenFor;

    // Writes a file through write, asking y/n first when it would replace one that was not written for this drawing.
    private void WriteFile(string path, Action write)
    {
        if (_pathComparer.Equals(path, _session.SourceImage))
        {
            throw new InvalidOperationException($"{Path.GetFileName(path)} is the picture of this drawing, which is never replaced; choose another name.");
        }

        ForgetOtherDrawings();
        void Write()
        {
            write();
            _written.Add(path);
        }

        if (!File.Exists(path) || _written.Contains(path) || _pathComparer.Equals(path, _session.ProjectPath))
        {
            Write();
            return;
        }

        // Enter does not say yes: it would replace the file when pressed twice.
        Ask($"{Path.GetFileName(path)} exists already. Replace it? y/n", Write, "Nothing is written.", enterIsYes: false);
    }

    private void ForgetOtherDrawings()
    {
        if (_writtenFor == _session.DrawingId)
        {
            return;
        }

        _writtenFor = _session.DrawingId;
        _written.Clear();
        _drawingActions.Clear();
    }

    private static string WithExtension(string path, string extension) =>
        Path.GetExtension(path).Equals(extension, StringComparison.OrdinalIgnoreCase) ? path : path + extension;
}
