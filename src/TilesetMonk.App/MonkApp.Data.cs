namespace TilesetMonk.App;

// What is kept between runs in the data folder: tilesets, palettes and commands.
public sealed partial class MonkApp
{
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
            Say($"The data folder could not be made ({ex.Message}); using the built-in tiles.", error: true);
            return;
        }

        try
        {
            // A data folder from before there were several tilesets has one tileset file; it becomes the first tileset.
            var tilesetsFolder = Path.Combine(folder, TilesetStore.FolderName);
            var oldTileset = Path.Combine(folder, DataFolder.TilesetFile);
            var library = TilesetStore.Load(tilesetsFolder);
            _savedLibrary = library;
            library ??= File.Exists(oldTileset) ? new TilesetLibrary([ProjectFile.LoadTileset(oldTileset)]) : null;
            if (library is not null)
            {
                _session.StartWith(library);
            }

            _tilesetsFolder = tilesetsFolder;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Say($"The saved tilesets could not be read ({ex.Message}); using the built-in tiles, which are not saved.", error: true);
        }

        try
        {
            var palettesFolder = Path.Combine(folder, PaletteStore.FolderName);
            var palettes = PaletteStore.Load(palettesFolder);
            _savedPalettes = palettes;
            if (palettes is not null)
            {
                _session.StartWith(palettes);
            }

            _palettesFolder = palettesFolder;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Say($"The saved palettes could not be read ({ex.Message}); using the built-in palette, which is not saved.", error: true);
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
            Say($"The saved commands could not be read ({ex.Message}).", error: true);
        }
    }

    // Saved after each command, so the commands typed are kept whenever the program stops. If saving fails, it stops trying.
    private void SaveHistory()
    {
        if (_historyFile is null)
        {
            return;
        }

        try
        {
            CommandHistory.Write(_historyFile, _commandLine.History);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Say($"The commands could not be saved to the data folder ({ex.Message}).", error: true);
            _historyFile = null;
        }
    }

    // Saved when the library object changes (it is immutable, so a new object is a change; only the tilesets that changed are
    // written), but not in the middle of a tile-editor stroke. The writes are safe (SafeFile), so a crash never leaves a half
    // file. If saving fails, it stops trying.
    private void SaveTilesetsIfChanged()
    {
        var library = _session.Library;
        if (_tilesetsFolder is null || _stroke != Stroke.None || ReferenceEquals(library, _savedLibrary))
        {
            return;
        }

        try
        {
            TilesetStore.Save(_tilesetsFolder, library, _savedLibrary);
            _savedLibrary = library;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Say($"The tilesets could not be saved to the data folder ({ex.Message}).", error: true);
            _tilesetsFolder = null;
        }
    }

    // Saved as the tilesets are: when the library object changes, only the palettes that changed, never the picture palette.
    private void SavePalettesIfChanged()
    {
        var palettes = _session.Palettes;
        if (_palettesFolder is null || _stroke != Stroke.None || ReferenceEquals(palettes, _savedPalettes))
        {
            return;
        }

        try
        {
            PaletteStore.Save(_palettesFolder, palettes, _savedPalettes);
            _savedPalettes = palettes;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Say($"The palettes could not be saved to the data folder ({ex.Message}).", error: true);
            _palettesFolder = null;
        }
    }
}
