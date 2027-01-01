namespace Darklands.Content.Maps;

/// <summary>
/// One thing the reading or the check of a map has to say (docs/MODS.md "A map of your own"), and what it is about, so that the Workshop can
/// show it where it belongs: a city or a place of the map, a square of its land, or neither, when it is about the map as a whole.
/// </summary>
/// <param name="Words">The sentence, which follows <c>my-mod: map "northland": </c>.</param>
/// <param name="IsProblem">A problem keeps the mod from being played; anything else its author may have meant so.</param>
/// <param name="Place">The number of the city (from 0) or place (from 92) it is about, in the order of the map's file; it may be one that
/// could not be read.</param>
/// <param name="Square">The column and row it is about, when that is no city's or place's own.</param>
// Not in the original: the Workshop's page of maps.
public sealed record MapFinding(string Words, bool IsProblem, int? Place = null, (int Column, int Row)? Square = null)
{
    /// <summary>What it is about when it is about the map as a whole, for a page that has a part of its own for that.</summary>
    public MapTopic Topic { get; init; }
}

/// <summary>What a finding about a map as a whole can be about.</summary>
public enum MapTopic
{
    /// <summary>Anything else.</summary>
    None,

    /// <summary>The game's own quests and its main story there, and the kinds of places they need.</summary>
    Quests,

    /// <summary>The author's own picture for the small map (F6).</summary>
    SmallMap,

    /// <summary>The author's own tiles for the land.</summary>
    Tiles,

    /// <summary>What it still lacks before it can be played: two towns, or a way to come there. It is a problem, and no mistake.</summary>
    Unfinished,
}

/// <summary>The pictures a map brings of its own; null for what it has none of, or none that can be shown.</summary>
/// <param name="SmallMap">The path of its picture for the small map (F6).</param>
/// <param name="Tiles">Its tiles for the land.</param>
public sealed record MapOwnPictures(string? SmallMap, MapTileFiles? Tiles);

/// <summary>What was found so far while a map is read (<see cref="ModMapReader"/>) or checked, in the order it was found.</summary>
public sealed class MapFindings
{
    private readonly List<MapFinding> _all = [];

    /// <summary>Everything found.</summary>
    public IReadOnlyList<MapFinding> All => _all;

    /// <summary>The number of the city or place that is being read: what is found meanwhile is about it. Null between them.</summary>
    public int? About { get; set; }

    /// <summary>What is being asked of the map as a whole: what is found meanwhile is about it.</summary>
    public MapTopic Topic { get; set; }

    /// <summary>
    /// The map's own picture for the small map, the path of a file that can be shown, and its own tiles. They are read also when the map
    /// itself cannot be used, a map not finished yet above all: its author sees them, and what is wrong with them, from the start.
    /// </summary>
    public MapOwnPictures Pictures { get; set; } = new(null, null);

    /// <summary>How many problems there are.</summary>
    public int Problems => _all.Count(f => f.IsProblem);

    /// <summary>Adds a problem about <paramref name="place"/>, about a square, or about what <see cref="About"/> says.</summary>
    public void Problem(string words, int? place = null, (int Column, int Row)? square = null) => _all.Add(new(words, true, place ?? About, square) { Topic = Topic });

    /// <summary>Adds a warning, as <see cref="Problem"/> does.</summary>
    public void Warning(string words, int? place = null, (int Column, int Row)? square = null) => _all.Add(new(words, false, place ?? About, square) { Topic = Topic });

    /// <summary>The sentences alone, the problems and the warnings each in their order.</summary>
    public (IReadOnlyList<string> Problems, IReadOnlyList<string> Warnings) Words() =>
        ([.. _all.Where(f => f.IsProblem).Select(f => f.Words)], [.. _all.Where(f => !f.IsProblem).Select(f => f.Words)]);
}
