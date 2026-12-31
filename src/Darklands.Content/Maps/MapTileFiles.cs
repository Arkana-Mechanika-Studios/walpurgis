namespace Darklands.Content.Maps;

/// <summary>One picture of an author's for the land of a map: a kind of land, how its neighbours continue it, and when it is seen.</summary>
/// <param name="Code">The kind of land, 0 (the plain) to 31; the place icons are the pictures of 28.</param>
/// <param name="Mask">Which neighbours continue it, 0 to 15 (docs/PACKS.md "The travel map").</param>
/// <param name="Step">When it is seen: a season or one of its steps ("winter", "autumn2"); empty for the picture of the summer and of all the
/// year besides.</param>
/// <param name="Path">Its file.</param>
/// <param name="OfSheet">Whether the file is a whole sheet, 16 by 16 pictures, of which this is one.</param>
// Not in the original: the 1.3 maps' own tiles.
public sealed record MapTilePicture(int Code, int Mask, string Step, string Path, bool OfSheet)
{
    /// <summary>Its column on its sheet, as in the game's own.</summary>
    public int Column => Mask;

    /// <summary>Its row on its sheet: the first sheet has the kinds 0 to 15, the second those from 16 on.</summary>
    public int Row => Code % MapTileFiles.Sheet;

    /// <summary>Its place on its sheet, counted along the rows.</summary>
    public int Place => Row * MapTileFiles.Sheet + Column;
}

/// <summary>
/// The pictures a map brings for its own land and place icons (<c>tiles</c> in world.json, docs/MODS.md "Tiles of your own"): which file is
/// which, by their names alone. The names are a picture pack's. What the author left out is not here: the game's own tile is drawn, from the
/// player's copy.
/// </summary>
/// <param name="Folder">The folder they are in.</param>
/// <param name="FollowsPalette">Whether the pictures turn with the colours of the game's seasons (<c>"seasons": "palette"</c> in the folder's
/// pack.json), rather than by files of their own.</param>
// Not in the original: the 1.3 maps' own tiles.
public sealed record MapTileFiles(string Folder, bool FollowsPalette)
{
    /// <summary>How many pictures a sheet has across and down, and how many kinds of land a sheet has.</summary>
    public const int Sheet = 16;

    /// <summary>The kinds of land with pictures, the plain (0) among them.</summary>
    public const int Codes = 2 * Sheet;

    /// <summary>
    /// The seasons and steps of the year a picture may have a file for, as in a picture pack (the platform's <c>MapSeasons</c>).
    /// </summary>
    public static IReadOnlyList<string> Steps { get; } = ["winter", "spring", "autumn", "autumn1", "autumn2", "autumn3", "autumn4", "autumn5", "autumn6"];

    /// <summary>The files of single pictures.</summary>
    public IReadOnlyDictionary<(int Code, int Mask, string Step), string> Singles { get; init; } = new Dictionary<(int, int, string), string>();

    /// <summary>The files of whole sheets: 0 the first, 1 the second.</summary>
    public IReadOnlyDictionary<(int Sheet, string Step), string> Sheets { get; init; } = new Dictionary<(int, string), string>();

    /// <summary>
    /// What the files are called in the folder that are read elsewhere: the Workshop's changes not saved yet. Empty in the game.
    /// </summary>
    public IReadOnlyDictionary<string, string> Names { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// Whether the folder's pack.json says no more than how the pictures follow the seasons: it is of no use then without pictures.
    /// </summary>
    public bool ManifestOnlyTurns { get; init; }

    /// <summary>A file's name in the folder, with <c>/</c>.</summary>
    public string NameOf(string file) => Names.GetValueOrDefault(file) ?? Path.GetRelativePath(Folder, file).Replace('\\', '/');

    /// <summary>Whether there is a picture for the plain, which the game itself draws none for: only its colour.</summary>
    public bool HasPlain => Sheets.Keys.Any(k => k.Sheet == 0) || Singles.Keys.Any(k => k.Code == 0);

    /// <summary>
    /// The pictures that may stand on a square, the best first: the step of the year's before the season's before the one for all the year,
    /// and of each a single picture before the one on a sheet. A sheet's may turn out to be empty, or a file unreadable: then the next is
    /// taken, and after the last the game's own.
    /// </summary>
    /// <param name="code">The kind of land.</param>
    /// <param name="mask">Which neighbours continue it.</param>
    /// <param name="step">The step of the year ("autumn2"), or null in summer.</param>
    public IEnumerable<MapTilePicture> For(int code, int mask, string? step)
    {
        foreach (var at in StepsOf(FollowsPalette ? null : step))
        {
            if (Singles.TryGetValue((code, mask, at), out var single))
            {
                yield return new MapTilePicture(code, mask, at, single, OfSheet: false);
            }
            if (Sheets.TryGetValue((code / Sheet, at), out var sheet))
            {
                yield return new MapTilePicture(code, mask, at, sheet, OfSheet: true);
            }
        }
        // one picture is enough for the plain: it stands wherever another is not given
        if (code == 0 && mask != Sheet - 1)
        {
            foreach (var whole in For(0, Sheet - 1, step))
            {
                yield return whole;
            }
        }
    }

    /// <summary>
    /// Every picture there is, each once: where a single one and a sheet's have the same place in the year, the single one.
    /// </summary>
    public IEnumerable<MapTilePicture> All =>
        from step in Steps.Prepend("")
        where step.Length == 0 || !FollowsPalette
        from code in Enumerable.Range(0, Codes)
        from mask in Enumerable.Range(0, Sheet)
        let single = Singles.GetValueOrDefault((code, mask, step))
        let sheet = Sheets.GetValueOrDefault((code / Sheet, step))
        where single is not null || sheet is not null
        select new MapTilePicture(code, mask, step, single ?? sheet!, single is null);

    // a step, its season, and the picture for all the year
    private static IEnumerable<string> StepsOf(string? step)
    {
        if (step is not null)
        {
            yield return step;
            if (step.StartsWith("autumn", StringComparison.Ordinal) && step != "autumn")
            {
                yield return "autumn";
            }
        }
        yield return "";
    }
}
