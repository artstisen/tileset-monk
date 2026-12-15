namespace TilesetMonk.App;

/// <summary>A completed command line.</summary>
/// <param name="Line">The line completed as far as all matches agree.</param>
/// <param name="Candidates">The whole line for each match, in order, for going through them.</param>
/// <param name="Names">The names that match (folders end with a separator), for a message.</param>
public sealed record Completion(string Line, IReadOnlyList<string> Candidates, IReadOnlyList<string> Names);
