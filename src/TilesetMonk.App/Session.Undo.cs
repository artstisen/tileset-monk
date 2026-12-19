namespace TilesetMonk.App;

// Undo and redo: snapshots of the document and of everything that goes with it.
public sealed partial class Session
{
    private const int MaxUndo = 100;

    /// <summary>
    /// Remembers the document, the tilesets, the palettes, the owners of the document's tiles and colors, and the file and
    /// conversion settings (<see cref="FileState"/>) before a change, for <see cref="Undo"/>. Call it once per user action (a whole
    /// paint stroke). <paramref name="markDirty"/> false for a change of the tilesets only, which leaves the document as saved.
    /// <paramref name="files"/> are the settings before the change, when they are changed already.
    /// </summary>
    private void Checkpoint(bool markDirty = true, FileState? files = null)
    {
        _undo.Add(new Snapshot(Document.Clone(), Library, _origins, Palettes, _colorOrigins, files ?? Files(), markDirty, _freshConversion, _keptChanges, _changedSettings));
        if (_undo.Count > MaxUndo)
        {
            _undo.RemoveAt(0);
        }

        _redo.Clear();
        if (markDirty)
        {
            IsDirty = true;
        }
    }

    public bool Undo() => Swap(_undo, _redo);

    public bool Redo() => Swap(_redo, _undo);

    private bool Swap(List<Snapshot> from, List<Snapshot> to)
    {
        if (from.Count == 0)
        {
            return false;
        }

        var snapshot = from[^1];
        to.Add(new Snapshot(
            Document, Library, _origins, Palettes, _colorOrigins, Files(), snapshot.MarkDirty, _freshConversion, _keptChanges, _changedSettings));
        _changedSettings = snapshot.Files.DrawingId == _drawingId ? _changedSettings : snapshot.ChangedSettings;
        SetFiles(InThisDrawing(snapshot));
        Document = snapshot.Document;

        // The set shown stays shown when both libraries hold it; when the step added or deleted a set, the selection of the
        // snapshot comes back (so undoing a delete shows the set deleted).
        Library = snapshot.Library.Ids.Contains(Library.CurrentId) && Library.Ids.Contains(snapshot.Library.CurrentId)
            ? snapshot.Library.Select(IndexOf(snapshot.Library.Ids, Library.CurrentId))
            : snapshot.Library;
        Palettes = snapshot.Palettes.Ids.Contains(Palettes.CurrentId) && Palettes.Ids.Contains(snapshot.Palettes.CurrentId)
            ? snapshot.Palettes.Select(IndexOf(snapshot.Palettes.Ids, Palettes.CurrentId))
            : snapshot.Palettes;
        _origins = snapshot.Origins;
        _colorOrigins = snapshot.ColorOrigins;
        from.RemoveAt(from.Count - 1);
        if (snapshot.MarkDirty)
        {
            IsDirty = true;
        }

        // Back at a picture just converted there is again nothing to lose.
        _freshConversion = snapshot.IsFresh;
        _keptChanges = snapshot.KeptChanges;
        ClampBrush();
        AppearanceChanged?.Invoke();
        return true;
    }

    private FileState Files() => new(
        _drawingId, ProjectPath, SourceImage, Columns, Rows, PaletteSize, KeepPalette, SampledPalette, TileCount, ShadeOffset, Preprocessing, _frame, Title, _sourceSize);

    private void SetFiles(FileState files) =>
        (_drawingId, ProjectPath, SourceImage, Columns, Rows, PaletteSize, KeepPalette, SampledPalette, TileCount, ShadeOffset, Preprocessing, _frame, Title, _sourceSize) = files;

    // The settings that undo or redo gives back. Within the same drawing, those that are no undo steps stay as they are, the file
    // name first of all: after saving under another name, undo must not make the next save write the earlier file.
    private FileState InThisDrawing(Snapshot snapshot)
    {
        var files = snapshot.Files;
        if (files.DrawingId != _drawingId)
        {
            return files;
        }

        return files with
        {
            ProjectPath = ProjectPath,

            // Without a picture, the palette size is only a setting for the next one opened, and setting it is no undo step.
            PaletteSize = SourceImage is null ? PaletteSize : files.PaletteSize,
            TileCount = TileCount,
            ShadeOffset = HasShades(snapshot.ColorOrigins) || HasShades(_colorOrigins) ? files.ShadeOffset : ShadeOffset,
            Preprocessing = Preprocessing,
            Frame = _frame,
            Title = Title,
        };
    }

    // The document, the tilesets, the palettes and the owners of the document's tiles and colors as they were before a change.
    private sealed record Snapshot(
        TileDocument Document,
        TilesetLibrary Library,
        Guid?[] Origins,
        PaletteLibrary Palettes,
        ColorOrigin?[] ColorOrigins,
        FileState Files,
        bool MarkDirty,
        bool IsFresh,
        bool KeptChanges,
        bool ChangedSettings);

    // The file and the settings that go with a document, so undo after opening another file gives the earlier file back (a save
    // then writes the file shown).
    private readonly record struct FileState(
        Guid DrawingId,
        string? ProjectPath,
        string? SourceImage,
        int Columns,
        int? Rows,
        int PaletteSize,
        bool KeepPalette,
        bool SampledPalette,
        int? TileCount,
        double ShadeOffset,
        Preprocessing Preprocessing,
        ExportFrame? Frame,
        string? Title,
        (int Width, int Height)? SourceSize);
}
