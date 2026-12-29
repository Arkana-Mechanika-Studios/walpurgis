using Darklands.Core.World;

namespace Darklands.Core.Lands;

/// <summary>
/// How a place of another land is named to the player: "Harbour (Northland)" at home, "Lübeck (Germany)" on a map. A place of the land the
/// party is in has its name alone, as everywhere in the game.
/// </summary>
// Not in the original: the 1.3 mods' second map.
public static class LandNames
{
    /// <summary>What the game's own lands are called.</summary>
    public const string Home = "id:rw.lands.home";

    /// <summary>A place of another land: <c>place</c> and <c>land</c>.</summary>
    public const string PlaceThere = "id:rw.lands.place";

    /// <summary>The name of a land: a map's in the language played when its mod is translated, else as its author wrote it.</summary>
    /// <param name="words">The program's own texts.</param>
    /// <param name="modText">A mod's own text in its translation, by its key, or null.</param>
    public static string Of(MapInfo? map, Func<GameText, string> words, Func<string, string?>? modText)
    {
        ArgumentNullException.ThrowIfNull(words);
        return map is null ? words(GameText.Of(Home)) : modText?.Invoke(map.NameKey) ?? map.Name;
    }

    /// <summary>
    /// The name of place <paramref name="index"/> of the land <paramref name="land"/> (a map's full name, null: home), with the land's name when
    /// the party is not there; "" for a place or a land that is not known.
    /// </summary>
    /// <param name="shown">A place's name as the screens show it, translated or not.</param>
    /// <param name="words">The program's own texts.</param>
    /// <param name="modText">A mod's own text in its translation, by its key, or null.</param>
    public static string PlaceIn(GameState s, string? land, int index, Func<Location, string> shown, Func<GameText, string> words, Func<string, string?>? modText)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(shown);
        var here = land == s.Data.Map?.FullName;
        var away = here ? null : s.Lands.Of(land);
        var places = here ? s.Locations : away?.Places;
        if (places is null || index < 0 || index >= places.Count)
        {
            return "";
        }
        // the translations of names go by the numbers of the game's own places: a map's place is named as its author wrote it
        var name = land is null ? shown(places[index]) : places[index].Name;
        return here ? name : There(name, away!.Data.Map, words, modText);
    }

    /// <summary>A place of another land by its name and that land's: "Harbour (Northland)".</summary>
    /// <param name="words">The program's own texts.</param>
    /// <param name="modText">A mod's own text in its translation, by its key, or null.</param>
    public static string There(string place, MapInfo? map, Func<GameText, string> words, Func<string, string?>? modText)
    {
        ArgumentNullException.ThrowIfNull(words);
        return words(GameText.Of(PlaceThere, ("place", place), ("land", Of(map, words, modText))));
    }
}
