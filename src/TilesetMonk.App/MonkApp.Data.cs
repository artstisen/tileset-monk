namespace TilesetMonk.App;

// What is kept between runs in the data folder: tilesets, palettes and commands.
public sealed partial class MonkApp
{
    // The libraries that could not be saved (another program can have a file open for a moment), and whether to try again now: at
    // every key and click, not at every move of the mouse.
    private TilesetLibrary? _failedLibrary;
    private PaletteLibrary? _failedPalettes;
    private bool _saveAgain;

    // The files of the libraries that this app read or wrote (NumberedFiles).
    private List<int> _tilesetNumbers = [];
    private List<int> _paletteNumbers = [];

    // What went wrong when the data folder was read: shown after a picture is opened at start too.
    private string? _loadWarning;

    // What could not be saved, told once until it works again.
    private readonly HashSet<string> _notSaved = [];

    // The tilesets and the last commands come back at the next start: they are read from the data folder here, and saved when
    // they change.
    private void LoadDataFolder()
    {
        string folder;
        try
        {
            folder = dataFolder ?? DataFolder.Resolve();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Warn($"The data folder could not be made ({ex.Message}); using the built-in tiles, and nothing is kept for the next start.");
            return;
        }

        foreach (var part in (string[])[folder, Path.Combine(folder, TilesetStore.FolderName), Path.Combine(folder, PaletteStore.FolderName)])
        {
            SafeFile.DeleteLeftovers(part);
        }

        try
        {
            // A data folder from before there were several tilesets has one tileset file; it becomes the first tileset.
            var tilesetsFolder = Path.Combine(folder, TilesetStore.FolderName);
            var oldTileset = Path.Combine(folder, DataFolder.TilesetFile);
            var library = TilesetStore.Load(tilesetsFolder);
            _savedLibrary = library;
            _tilesetNumbers = NumberedFiles.NumbersOf(library?.Count ?? 0);
            library ??= File.Exists(oldTileset) ? new TilesetLibrary([ProjectFile.LoadTileset(oldTileset)]) : null;
            if (library is not null)
            {
                _session.StartWith(library);
            }

            _tilesetsFolder = tilesetsFolder;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Warn($"The saved tilesets could not be read ({ex.Message}); using the built-in tiles, and new tilesets are not saved.");
        }

        try
        {
            var palettesFolder = Path.Combine(folder, PaletteStore.FolderName);
            var palettes = PaletteStore.Load(palettesFolder);
            _savedPalettes = palettes;
            _paletteNumbers = NumberedFiles.NumbersOf(palettes?.Count ?? 0);
            if (palettes is not null)
            {
                _session.StartWith(palettes);
            }

            _palettesFolder = palettesFolder;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Warn($"The saved palettes could not be read ({ex.Message}); using the built-in palette, and new palettes are not saved.");
        }

        try
        {
            _historyFile = Path.Combine(folder, CommandHistory.FileName);
            _commandLine.Restore(CommandHistory.Read(_historyFile));
            LoadActions(folder);
            _makerFile = Path.Combine(folder, MakerFile.FileName);
            (_author, _copyright) = MakerFile.Read(_makerFile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Warn($"The saved commands could not be read ({ex.Message}).");
        }
    }

    // Saved after each command, so the commands typed are kept whenever the program stops.
    private void SaveHistory()
    {
        if (_historyFile is null)
        {
            return;
        }

        try
        {
            CommandHistory.Write(_historyFile, _commandLine.History);
            _notSaved.Remove("commands");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SayNotSaved("commands", ex);
        }
    }

    // Saved when the library object changes (it is immutable, so a new object is a change; only the tilesets that changed are
    // written), but not in the middle of a tile-editor stroke. The writes are safe (SafeFile), so a crash never leaves a half
    // file.
    private void SaveTilesetsIfChanged()
    {
        var library = _session.Library;
        if (_tilesetsFolder is null || _stroke != Stroke.None || ReferenceEquals(library, _savedLibrary)
            || (ReferenceEquals(library, _failedLibrary) && !_saveAgain))
        {
            return;
        }

        try
        {
            TilesetStore.Save(_tilesetsFolder, library, _savedLibrary, _tilesetNumbers);
            _savedLibrary = library;
            _failedLibrary = null;
            _notSaved.Remove("tilesets");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Some files can be written already: what they hold is not known, so the next save writes all.
            _failedLibrary = library;
            _savedLibrary = null;
            SayNotSaved("tilesets", ex);
        }
    }

    // Saved as the tilesets are: when the library object changes, only the palettes that changed, never the picture palette.
    private void SavePalettesIfChanged()
    {
        var palettes = _session.Palettes;
        if (_palettesFolder is null || _stroke != Stroke.None || ReferenceEquals(palettes, _savedPalettes)
            || (ReferenceEquals(palettes, _failedPalettes) && !_saveAgain))
        {
            return;
        }

        try
        {
            PaletteStore.Save(_palettesFolder, palettes, _savedPalettes, _paletteNumbers);
            _savedPalettes = palettes;
            _failedPalettes = null;
            _notSaved.Remove("palettes");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _failedPalettes = palettes;
            _savedPalettes = null;
            SayNotSaved("palettes", ex);
        }
    }

    private void Warn(string warning)
    {
        _loadWarning ??= warning;
        Say(_loadWarning, error: true);
    }

    private void SayNotSaved(string what, Exception error)
    {
        if (_notSaved.Add(what))
        {
            Say($"The {what} could not be saved to the data folder ({error.Message}); trying again as you go on.", error: true);
        }
    }
}
