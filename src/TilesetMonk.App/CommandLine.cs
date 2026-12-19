namespace TilesetMonk.App;

/// <summary>The line the user types commands into: text, a caret and a history of submitted lines (Up/Down).</summary>
public sealed class CommandLine
{
    private const int MaxHistory = 100;

    private readonly List<string> _history = [];
    private int _historyIndex;

    public string Text { get; private set; } = string.Empty;

    /// <summary>The caret as an index into <see cref="Text"/> (0 = before the first character).</summary>
    public int Caret { get; private set; }

    public void Insert(string text)
    {
        // Line breaks from a paste would split a command; they become spaces.
        var clean = string.Concat(text.Select(c => char.IsControl(c) ? ' ' : c));
        Text = Text.Insert(Caret, clean);
        Caret += clean.Length;
    }

    public void Backspace()
    {
        var end = Caret;
        MoveCaret(-1);
        Text = Text.Remove(Caret, end - Caret);
    }

    public void Delete()
    {
        var start = Caret;
        MoveCaret(1);
        Text = Text.Remove(start, Caret - start);
        Caret = start;
    }

    /// <summary>Moves the caret one character left (-1) or right (1). An emoji is two chars in the text, and never split.</summary>
    public void MoveCaret(int step)
    {
        Caret = Math.Clamp(Caret + step, 0, Text.Length);
        if (Caret > 0 && Caret < Text.Length && char.IsSurrogatePair(Text[Caret - 1], Text[Caret]))
        {
            Caret += step;
        }
    }

    public void Home() => Caret = 0;

    public void End() => Caret = Text.Length;

    /// <summary>The submitted lines, oldest first.</summary>
    public IReadOnlyList<string> History => _history;

    public void Clear() => Set(string.Empty);

    /// <summary>Puts <paramref name="text"/> on the line, with the caret at the end (a button's command, a completed file name).</summary>
    public void SetText(string text) => Set(text);

    /// <summary>Puts lines saved earlier (oldest first) in the history, before any line submitted since.</summary>
    public void Restore(IEnumerable<string> lines)
    {
        _history.InsertRange(0, lines.Where(line => line.Length > 0));
        if (_history.Count > MaxHistory)
        {
            _history.RemoveRange(0, _history.Count - MaxHistory);
        }

        _historyIndex = _history.Count;
    }

    /// <summary>Shows the previous line from the history.</summary>
    public void Previous()
    {
        if (_historyIndex > 0)
        {
            Set(_history[--_historyIndex]);
        }
    }

    /// <summary>Shows the next line from the history, or an empty line after the last.</summary>
    public void Next()
    {
        if (_historyIndex < _history.Count - 1)
        {
            Set(_history[++_historyIndex]);
        }
        else
        {
            _historyIndex = _history.Count;
            Clear();
        }
    }

    /// <summary>Returns the line, remembers it in the history and clears it.</summary>
    public string Submit()
    {
        var line = Text.Trim();
        if (line.Length > 0 && (_history.Count == 0 || _history[^1] != line))
        {
            _history.Add(line);
            if (_history.Count > MaxHistory)
            {
                _history.RemoveAt(0);
            }
        }

        _historyIndex = _history.Count;
        Clear();
        return line;
    }

    private void Set(string text)
    {
        Text = text;
        Caret = text.Length;
    }
}
