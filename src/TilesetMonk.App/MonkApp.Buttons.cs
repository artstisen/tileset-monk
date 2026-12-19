namespace TilesetMonk.App;

// The button row above the message line: each button writes a command on the command line, to run with Enter or change first
// (ButtonSuggestions); a click again writes the one before. Tab completes file names (PathCompletion).
public sealed partial class MonkApp
{
    private const string ActionsFileName = "actions.txt";

    // The file commands done (opened, saved, exported, colors taken), oldest first, also those not typed (Ctrl+S, a picture opened
    // at start, a command a button wrote); kept in the data folder, as the history is.
    private readonly List<string> _actions = [];
    private string? _actionsFile;

    // What the last button click wrote, so the next click on it writes the suggestion after it.
    private (ActionButton Button, IReadOnlyList<string> Suggestions, int Index)? _buttonCycle;

    // The matches of the last Tab, so the next Tab goes to the next one.
    private (IReadOnlyList<string> Candidates, int Index)? _completionCycle;

    private void PressButtonRow(ActionButton button)
    {
        if (button == ActionButton.Help)
        {
            _showHelp = true;
            _helpTop = 0;
            return;
        }

        if (button == ActionButton.Clear)
        {
            AskClear();
            return;
        }

        (ActionButton Button, IReadOnlyList<string> Suggestions, int Index) cycle = _buttonCycle is { } last && last.Button == button && _commandLine.Text == last.Suggestions[last.Index]
            ? last with { Index = (last.Index + 1) % last.Suggestions.Count }
            : (button, ButtonSuggestions.For(button, Earlier(), _session.ProjectPath, _session.SourceImage, DoneForThisDrawing()), 0);
        if (cycle.Suggestions.Count == 0)
        {
            return;
        }

        // A color code being typed gives way to the command.
        _hexInput = false;
        _buttonCycle = cycle;
        _commandLine.SetText(cycle.Suggestions[cycle.Index]);
        Say(cycle.Suggestions.Count > 1
            ? "Enter runs it, or change it first (Tab completes file names). Click again for an earlier one; Esc clears it."
            : "Enter runs it, or change it first (Tab completes file names); Esc clears it.");
    }

    // The commands done and typed before, newest first: the actions, then the history of the command line.
    private IEnumerable<string> Earlier() => Enumerable.Reverse(_actions).Concat(Enumerable.Reverse(_commandLine.History));

    private IEnumerable<string> DoneForThisDrawing()
    {
        ForgetOtherDrawings();
        return Enumerable.Reverse(_drawingActions);
    }

    // Tab: completes the file name at the end of the command line as far as the matches agree; when it cannot go further, each
    // Tab writes the next match. The matches are listed on the message line.
    private void CompletePath()
    {
        if (_completionCycle is { } cycle && cycle.Candidates.Count > 1 && _commandLine.Text == cycle.Candidates[cycle.Index])
        {
            var next = (cycle.Index + 1) % cycle.Candidates.Count;
            _completionCycle = cycle with { Index = next };
            _commandLine.SetText(cycle.Candidates[next]);
            return;
        }

        _completionCycle = null;
        if (PathCompletion.Complete(_commandLine.Text) is not { } completion)
        {
            Say("Tab completes file and folder names after open, save, export, out, stamp, colors from, tiles and savetiles.");
            return;
        }

        switch (completion.Candidates.Count)
        {
            case 0:
                Say("No file or folder starts with that name.");
                return;
            case 1:
                _commandLine.SetText(completion.Candidates[0]);
                Say(string.Empty);
                return;
        }

        if (completion.Line == _commandLine.Text)
        {
            // Nothing more in common: Tab goes through the matches.
            _completionCycle = (completion.Candidates, 0);
            _commandLine.SetText(completion.Candidates[0]);
        }
        else
        {
            _commandLine.SetText(completion.Line);
        }

        Say(string.Join("  ", completion.Names));
    }

    // A file command that worked is kept for the buttons, with the file it used (Ctrl+S and a picture opened at start too).
    private void RememberAction(ParsedCommand command, string line)
    {
        var action = command.Name switch
        {
            "open" => (_session.ProjectPath ?? _session.SourceImage) is { } opened ? $"open {opened}" : null,
            "save" => _session.ProjectPath is { } project ? $"save {project}" : null,
            "export" or "colors" when ButtonSuggestions.Matches(ActionButton.ExportPng, line)
                || ButtonSuggestions.Matches(ActionButton.ExportSvg, line)
                || ButtonSuggestions.Matches(ActionButton.ColorsFrom, line) => line.Trim(),
            "stamp" => line.Trim(),
            "out" when ButtonSuggestions.Matches(ActionButton.OutPng, line) || ButtonSuggestions.Matches(ActionButton.OutSvg, line) => line.Trim(),
            _ => null,
        };
        if (action is null)
        {
            return;
        }

        ForgetOtherDrawings();
        _drawingActions.Remove(action);
        _drawingActions.Add(action);
        _actions.Remove(action);
        _actions.Add(action);
        if (_actions.Count > CommandHistory.MaxCommands)
        {
            _actions.RemoveAt(0);
        }

        if (_actionsFile is null)
        {
            return;
        }

        try
        {
            CommandHistory.Write(_actionsFile, _actions);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Say($"The last actions could not be saved to the data folder ({ex.Message}).", error: true);
            _actionsFile = null;
        }
    }

    private void LoadActions(string folder)
    {
        _actionsFile = Path.Combine(folder, ActionsFileName);
        _actions.AddRange(CommandHistory.Read(_actionsFile));
    }
}
