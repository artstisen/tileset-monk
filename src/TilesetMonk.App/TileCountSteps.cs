namespace TilesetMonk.App;

/// <summary>The counts the use button under the tiles goes round: 8, 16 and 24 tiles (those smaller than the tileset) and all.</summary>
public static class TileCountSteps
{
    private static readonly int[] _steps = [8, 16, 24];

    /// <summary>The count after <paramref name="used"/> tiles of a tileset of <paramref name="count"/>; null for all.</summary>
    /// <param name="used">The tiles used now (all of them when it is the tileset's count).</param>
    /// <param name="count">The tiles of the tileset.</param>
    public static int? Next(int used, int count)
    {
        var steps = _steps.Where(step => step < count).ToArray();
        if (steps.Length == 0)
        {
            return null;
        }

        if (used >= count)
        {
            return steps[0];
        }

        return steps.FirstOrDefault(step => step > used) is var next and > 0 ? next : null;
    }
}
