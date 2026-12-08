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
        if (Caret > 0)
        {
            Text = Text.Remove(--Caret, 1);
        }
    }

    public void Delete()
    {
        if (Caret < Text.Length)
        {
            Text = Text.Remove(Caret, 1);
        }
    }

    public void MoveCaret(int delta) => Caret = Math.Clamp(Caret + delta, 0, Text.Length);

    public void Home() => Caret = 0;

    public void End() => Caret = Text.Length;

    public void Clear() => Set(string.Empty);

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

    /// <summary>Splits a command line into words; double quotes keep spaces inside a word (for paths).</summary>
    public static IReadOnlyList<string> Split(string line)
    {
        var words = new List<string>();
        var word = new System.Text.StringBuilder();
        var quoted = false;
        var inWord = false;
        foreach (var c in line)
        {
            if (c == '"')
            {
                quoted = !quoted;
                inWord = true;
            }
            else if (char.IsWhiteSpace(c) && !quoted)
            {
                if (inWord)
                {
                    words.Add(word.ToString());
                    word.Clear();
                    inWord = false;
                }
            }
            else
            {
                word.Append(c);
                inWord = true;
            }
        }

        if (inWord)
        {
            words.Add(word.ToString());
        }

        return words;
    }

    private void Set(string text)
    {
        Text = text;
        Caret = text.Length;
    }
}
