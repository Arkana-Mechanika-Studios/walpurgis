using Darklands.Content.Maps;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Maps;

/// <summary>
/// What a map still lacks before it can be played: some land, two towns, a way for the party to come there. A map may be unfinished for as
/// long as its author likes, and is saved as it is; the page, Try, Check and Pack all say the same one thing that comes next, in these words.
/// It is no mistake, but the game does not play a mod whose map is unfinished (<see cref="MapTopic.Unfinished"/>).
/// </summary>
// Not in the original: the Workshop's page of maps.
internal static class MapSteps
{
    /// <summary>There is nothing but water yet.</summary>
    public const string Land = "Paint some land. Two towns go on it, and then you can try your map.";

    /// <summary>There is land, and no town.</summary>
    public const string TwoTowns = "Put down two towns, and you can try your map.";

    /// <summary>There is one town.</summary>
    public const string OneTown = "Put down one more town, and you can try your map.";

    /// <summary>There are towns, and neither a ship nor a border nor a new game leads to them.</summary>
    public const string Way = "Say how the party comes here, and you can try your map.";

    /// <summary>The next thing to do on a map of <paramref name="project"/> as it stands now, or null: it has all it needs.</summary>
    public static string? Next(RecordsProject project, OwnMap map) => NextTown(map) ?? (Comes(project, map) ? null : Way);

    /// <summary>
    /// The same of what its two files lack alone: land and towns. Null too while they cannot be read, which is a mistake and told as one.
    /// </summary>
    public static string? NextTown(OwnMap map)
    {
        if (map.Json is null || map.Land is null)
        {
            return null;
        }
        var towns = map.Spots.Count(s => s.IsTown);
        return towns >= ModMapReader.LeastCities ? null : towns == 1 ? OneTown : HasLand(map) ? TwoTowns : Land;
    }

    /// <summary>Whether there is a square on the map that is no water: without one nothing can be put on it.</summary>
    public static bool HasLand(OwnMap map)
    {
        if (map.Draft.Land is not { } land || map.Land is not { } size)
        {
            return false;
        }
        for (var row = 0; row < size.Rows; row++)
        {
            if (land.Row(row).AsSpan(0, size.Columns).ContainsAnyExcept(LandBrush.Sea, LandBrush.GreatRiver))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Whether anything leads to the map: ships from the game's own lands, a card that sails there, a new game, or a border with a land the
    /// party comes to.
    /// </summary>
    public static bool Comes(RecordsProject project, OwnMap map) => Comes(project, map, [map.Id]);

    // (seen: the maps asked already; two that are joined only to each other are out of reach)
    private static bool Comes(RecordsProject project, OwnMap map, HashSet<string> seen)
    {
        var full = $"{project.Id}:{map.Id}";
        return OwnBorder.On(project.Maps, map.Id, project.Id).Any(b => b.Beyond == CardEditor.PlaceLand.Home || b.LeadsToAnotherMod
                || seen.Add(b.Beyond) && project.Maps.FirstOrDefault(m => m.Id == b.Beyond) is { } beyond && Comes(project, beyond, seen))
            || MapEdits.CrossingsOf(map).Any() || project.MapEntry(map.Id)?["newGame"] is { } start && start.ToString() != "false"
            || project.MapStory.Voyages.Any(v => v.Map == full);
    }

    /// <summary>Whether a finding of the game's check says only that the map is not finished.</summary>
    public static bool IsUnfinished(MapFinding? finding) => finding is { IsProblem: true, Topic: MapTopic.Unfinished };
}
