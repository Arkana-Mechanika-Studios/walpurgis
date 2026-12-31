using Darklands.Content.Maps;
using Darklands.Content.Records;
using Darklands.Core.World;

namespace Darklands.Simulation.Mods;

/// <summary>
/// The lands and the places on maps a mod's cards may name (docs/MODS.md "Naming a land and a place"): <c>home</c>, <c>northland</c>, a map of the
/// mod itself, <c>other-mod:northland</c>, another mod's; and a city or place there, <c>northland:isle</c> or <c>other-mod:northland:isle</c>.
/// The one piece of code that reads such a name.
/// </summary>
/// <param name="mod">The mod's id.</param>
/// <param name="maps">Its maps that were read.</param>
/// <param name="named">The ids of all the maps mod.json names, also those with a problem: a card that names one of these is not wrong too.</param>
/// <param name="newRecordsNamed">Receives the maps and places of other mods, which are looked for once the played mods are known.</param>
// Not in the original: the 1.3 mods' second map.
public sealed class LandWords(string mod, IReadOnlyList<ModMap> maps, IReadOnlySet<string> named, ISet<NewRecordId> newRecordsNamed)
{
    /// <summary>The word for the game's own lands.</summary>
    public const string Home = "home";

    /// <summary>The kinds under which another mod's map and a place on it are looked for (<see cref="ModFolder.NewRecordsNamed"/>).</summary>
    public const string MapKind = "map", PlaceKind = "mapPlace";

    /// <summary>A mod without maps, for a card read alone.</summary>
    public static LandWords None(string mod) => new(mod, [], new HashSet<string>(), new HashSet<NewRecordId>());

    /// <summary>The mod's maps.</summary>
    public IReadOnlyList<ModMap> Maps => maps;

    /// <summary>
    /// The cities and places on maps the mod has named so far, its own maps' and other mods', by their full names ("my-mod:northland:isle").
    /// </summary>
    public IReadOnlySet<string> PlacesNamed => _placesNamed;

    private readonly HashSet<string> _placesNamed = new(StringComparer.Ordinal);

    /// <summary>
    /// The full name of the map a word names, null for the game's own lands; <paramref name="problem"/> says why it names none.
    /// </summary>
    public string? MapNamed(string word, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(word);
        problem = null;
        if (word == Home)
        {
            return null;
        }
        if (named.Contains(word))
        {
            return $"{mod}:{word}";
        }
        if (word.Split(':') is [var other, var map] && ModMapReader.IsValidId(map) && other.Length > 0)
        {
            if (other != mod)
            {
                newRecordsNamed.Add(new(MapKind, word));
                return word;
            }
            if (named.Contains(map))
            {
                return word;
            }
            word = map;
        }
        problem = named.Count == 0 ? $"\"{word}\" is no land: \"home\" is the game's own, and the mod has no \"maps\"; another mod's map is \"its-mod:its-map\""
            : $"the mod has no map \"{word}\"{Nearest(word, [Home, .. named])}";
        return null;
    }

    /// <summary>
    /// The place a word names on a map. Null, without a <paramref name="problem"/>, when the word names none by its shape: a place of the game or a
    /// mod's new place at home. A first word that is one of the mod's own maps is always that.
    /// </summary>
    public CardPlace? PlaceNamed(string word, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(word);
        problem = null;
        var parts = word.Split(':');
        if (parts.Any(p => p.Length == 0) || parts.Length is < 2 or > 3)
        {
            return null;
        }
        if (parts.Length == 3 && parts[0] != mod)
        {
            newRecordsNamed.Add(new(PlaceKind, word));
            _placesNamed.Add(word);
            return CardPlace.On($"{parts[0]}:{parts[1]}", parts[2]);
        }
        var (map, id) = (parts[^2], parts[^1]);
        if (!named.Contains(map))
        {
            problem = parts.Length == 3 ? $"the mod has no map \"{map}\"{Nearest(map, named)}" : null;
            return null;
        }
        if (maps.FirstOrDefault(m => m.Id == map) is { } own && !Ids(own).Contains(id))
        {
            problem = $"the map \"{map}\" has no city or place with the id \"{id}\"{Nearest(id, Ids(own))}";
            return null;
        }
        _placesNamed.Add($"{mod}:{map}:{id}");
        return CardPlace.On($"{mod}:{map}", id);
    }

    /// <summary>
    /// What is wrong with <paramref name="word"/> where only a city or place of a map can stand, when it reads as one ("northland:isle")
    /// and the mod has no such map; null when it does not read as one, or names one of the game's own places.
    /// </summary>
    public string? NoSuchMap(string? word) => word?.Split(':') is [{ Length: > 0 } map, { Length: > 0 }] && map is not ("city" or "place") && map != mod && !named.Contains(map)
        ? $"\"{word}\" names a city or place on the map \"{map}\", and the mod has no such map{Nearest(map, named)}" : null;

    /// <summary>
    /// The new places at home whose names mean a place of a map too: a map called like the mod itself, with a place called like the new one.
    /// Nobody could tell which is meant, so the mod is refused.
    /// </summary>
    public IEnumerable<string> NamesOfTwoPlaces(IEnumerable<ModPlaceEntry> newPlaces) =>
        maps.FirstOrDefault(m => m.Id == mod) is not { } same ? []
            : newPlaces.Select(p => p.Id).Where(p => Ids(same).Contains(p[(p.IndexOf(':', StringComparison.Ordinal) + 1)..]))
                .Select(p => $"\"{p}\" is a new place of the mod and a place of its map \"{same.Id}\": rename one of the two, or the map");

    /// <summary>The ids the author gave the cities and places of a map.</summary>
    internal static IEnumerable<string> Ids(ModMap map) => map.Cities.Select(c => c.Id).Concat(map.Places.Select(p => p.Id).OfType<string>());

    // "; did you mean ...?" with the word most like it, when one is near enough
    private static string Nearest(string word, IEnumerable<string> words)
    {
        var near = words.Select(w => (Word: w, Far: Distance(word, w))).Where(w => w.Far <= Math.Max(2, word.Length / 3))
            .OrderBy(w => w.Far).ThenBy(w => w.Word, StringComparer.Ordinal).ToList();
        return near.Count > 0 ? $"; did you mean \"{near[0].Word}\"?" : "";
    }

    // how many letters must be put in, taken out or changed to make one word of the other
    private static int Distance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var corner = row[0]++;
            for (var j = 1; j <= b.Length; j++)
            {
                (corner, row[j]) = (row[j], Math.Min(Math.Min(row[j], row[j - 1]) + 1, corner + (a[i - 1] == b[j - 1] ? 0 : 1)));
            }
        }
        return row[^1];
    }
}
