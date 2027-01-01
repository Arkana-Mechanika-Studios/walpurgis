using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Darklands.Content.Maps;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.Maps;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The places of the mod's own maps as its stories name them (docs/MODS.md "Naming a land and a place"): the lists of the card editor and the
/// quests' form, the map to pick one on, and the code a place without one is given as it is picked.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed partial class RecordsProject
{
    // the ground of a map as it was last read: another reading is another map
    private readonly ConditionalWeakTable<OwnMap, MapGround> _grounds = [];

    /// <summary>The mod's maps with their places, in mod.json's order; none in a mod without a map.</summary>
    public IReadOnlyList<PlaceLand> Lands() => [.. Maps.Select(LandOf)];

    private PlaceLand LandOf(OwnMap map)
    {
        // two places of one name are told apart by their codes
        var twice = map.Spots.GroupBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        HelpOption Named(OwnSpot spot) => spot.Id is { Length: > 0 } id
            ? new($"{map.Id}:{id}", $"{spot.Name} ({MapWords.Kind(spot.Kind)}{(twice.Contains(spot.Name) ? ", " + id : "")})")
            : new(PlaceLand.WithoutCode(map.Id, spot.Number), $"{spot.Name} ({MapWords.Kind(spot.Kind)}){PlaceLand.CodeToCome}");
        var towns = map.Spots.Where(s => s.IsTown).OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        return new PlaceLand(map.Id, map.Name,
            [.. towns.Concat(map.Spots.Where(s => !s.IsTown).OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)).Select(Named)],
            [.. towns.Select(t => t.Id is { Length: > 0 } code ? new HelpOption(code, t.Name)
                : new HelpOption(PlaceLand.WithoutCode(map.Id, t.Number), t.Name + PlaceLand.CodeToCome))],
            map.Json?["crossings"] is JsonArray { Count: > 0 } || MapEntry(map.Id)?["newGame"] is JsonValue start && start.TryGetValue<string>(out _))
        {
            Mod = Id, TownCount = towns.Count,
        };
    }

    /// <summary>
    /// The land to pick a square or a place on: a map by its code, or the game's own; null while a map's land cannot be read.
    /// </summary>
    public MapGround? GroundOf(string land)
    {
        if (land == PlaceLand.Home)
        {
            return MapGround.Of(MapFor(null), name => OwnMapPicture.FileOf(Folder, Id, name));
        }
        if (Maps.FirstOrDefault(m => m.Id == land) is not { } map)
        {
            return null;
        }
        if (!_grounds.TryGetValue(map, out var ground) && (ground = MapGround.Of(map, Game.Files)) is not null)
        {
            _grounds.Add(map, ground);
        }
        return ground;
    }

    /// <summary>The town or place of the mod's maps that a card's word names (<c>northland:isle</c>), with its map; or null.</summary>
    public (OwnMap Map, OwnSpot Spot)? SpotNamed(string word) =>
        word.Split(':') is { Length: 2 or 3 } parts && (parts.Length == 2 || parts[0] == Id) && Maps.FirstOrDefault(m => m.Id == parts[^2]) is { } map
            && map.Spots.FirstOrDefault(s => s.Id == parts[^1]) is { } spot ? (map, spot) : null;

    /// <summary>
    /// The name of a town or place of the mod's maps with its map's, "Isleham (The Northland)", by the word a card has for it; or null: there
    /// is none.
    /// </summary>
    public string? PlaceOnMaps(string word) => SpotNamed(word) is var (map, spot) ? $"{spot.Name} ({map.Name})" : null;

    /// <summary>
    /// The name of one of the mod's maps by its full name (<c>north-mod:northland</c>), or of a town or place on one
    /// (<c>north-mod:northland:isle</c>), as the game would write it in the game's own lands; or null: there is none.
    /// </summary>
    public string? NameOnMaps(string fullName) => fullName.Count(c => c == ':') == 2 ? PlaceOnMaps(fullName)
        : fullName.StartsWith(Id + ":", StringComparison.Ordinal) ? Maps.FirstOrDefault(m => m.Id == fullName[(Id.Length + 1)..])?.Name : null;

    /// <summary>
    /// The number of the place a word or a list's value names on <paramref name="ground"/>, its land's; or null: it is no place there.
    /// </summary>
    public int? NumberOf(string value, MapGround ground)
    {
        if (PlaceLand.CodelessOf(value) is var (_, number))
        {
            return number;
        }
        if (SpotNamed(value) is var (_, spot))
        {
            return spot.At is null ? null : spot.Number;
        }
        return value.Split(':') is ["city" or "place", var n] && int.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out var ofGame) ? ofGame
            : Core.World.NewPlaces.Find(ground.Places, value);
    }

    /// <summary>
    /// Does what is to be done with the place a list or the map gave: <paramref name="use"/> gets the word a file has for it. A place without
    /// a code is given one first, made of its name, and both are one step of the undo. A list made before the place got its code (on another
    /// page, or by hand in the map's file) still has it without one: the code it has is used. Returns why it was refused, or null.
    /// </summary>
    public string? WithCode(string picked, Func<string, string?> use)
    {
        if (PlaceLand.CodelessOf(picked) is not var (id, number))
        {
            return use(picked);
        }
        if (Maps.FirstOrDefault(m => m.Id == id) is not { } map || map.Spot(number) is not { } spot)
        {
            return "It is not on the map any more.";
        }
        if (spot.Id is { Length: > 0 } given)
        {
            return use($"{id}:{given}");
        }
        var code = MapEdits.IdFrom(map, spot.Name, UsedOnMap(id));
        return Together($"Picked {spot.Name}, which got the code “{code}”",
            () => EditMap(id, m => MapEdits.ChangeId(m, number, code, [], _story)).Refused,
            () => use($"{id}:{code}"));
    }
}
