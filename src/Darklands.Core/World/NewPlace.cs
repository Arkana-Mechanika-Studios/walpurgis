namespace Darklands.Core.World;

/// <summary>
/// A place a mod adds to the travel map (docs/MODS.md "New places"): a village, a castle, a cave, a town made of cards. The game's 414
/// places keep their numbers; a new one stands after them in <see cref="GameState.Locations"/>, in the played mods' load order. That
/// number is good for this run only: a mod, and a saved game's companion file, name the place by <see cref="Id"/>.
/// </summary>
/// <param name="Id">The place's name for good, "old-mill:mill": the mod's id and the name the mod gives it.</param>
/// <param name="Kind">What it is, in the mod's word ("village", "cave"): what a quest's random destination asks for.</param>
/// <param name="Name">Its name in the mod's own language (English), as the cards and the map write it.</param>
/// <param name="Icon">The game's map icon it is drawn with (never the city's).</param>
/// <param name="X">The map column it stands on.</param>
/// <param name="Y">The map row it stands on.</param>
/// <param name="NoticeRange">How near, in squares, a travelling party must be to read its name on the map (0: it is not named).</param>
/// <param name="ArrivalCard">The card shown when the party arrives.</param>
// Not in the original: the 1.3 mods' new places. docs/PLACES.md lists every reader of the places and whether it sees them.
public record NewPlace(string Id, string Kind, string Name, int Icon, int X, int Y, int NoticeRange, int ArrivalCard)
{
    /// <summary>
    /// The mod's own picture of it on the map (<c>mod:&lt;id&gt;/&lt;file&gt;.png</c>), or null: the game's icon. The map's cell, which the steps
    /// read, holds <see cref="Icon"/> in any case, and the map shows it when the picture cannot be used.
    /// </summary>
    public string? Picture { get; init; }

    /// <summary>The id of the mod that adds it: what stands before the colon.</summary>
    public string Mod => Id[..Id.IndexOf(':', StringComparison.Ordinal)];

    /// <summary>The name the mod gives it: what stands after the colon.</summary>
    public string Key => Id[(Id.IndexOf(':', StringComparison.Ordinal) + 1)..];

    /// <summary>The key of its name in a mod's translation (docs/MODS.md "Translations").</summary>
    public string NameKey => $"mod:{Mod}/place-{Key}-name";

    /// <summary>The arrival card of a place that is closed: neither drawn nor entered, as the game closes its own (0x62).</summary>
    public const int Closed = 0x62;

    /// <summary>The place as the game's state holds it, standing open, with number <paramref name="index"/>.</summary>
    internal Location ToLocation(int index) => new()
    {
        Index = index,
        Name = Name,
        Icon = Icon,
        X = X,
        Y = Y,
        NoticeRange = NoticeRange,
        ArrivalCard = ArrivalCard,
        EncounterCard = Closed,
        Size = 1,
        ModPlace = this,
    };
}

/// <summary>Lays the played mods' new places after the game's own, and finds them by their names.</summary>
// Not in the original: the 1.3 mods' new places.
public static class NewPlaces
{
    /// <summary>
    /// Puts <paramref name="added"/> after the game's 414 in <paramref name="places"/>. A list that is not the game's 414 (a test's few
    /// places, or one that already holds the new ones) is left as it is: a new place's number must never be one of the game's.
    /// </summary>
    public static void LayOn(List<Location> places, IReadOnlyList<NewPlace> added)
    {
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(added);
        if (places.Count != Location.GameCount)
        {
            return;
        }
        foreach (var place in added)
        {
            places.Add(place.ToLocation(places.Count));
        }
    }

    /// <summary>The number of the new place called <paramref name="id"/> ("old-mill:mill"), or null when no played mod adds it.</summary>
    public static int? Find(IReadOnlyList<Location> places, string id)
    {
        ArgumentNullException.ThrowIfNull(places);
        for (var i = Location.GameCount; i < places.Count; i++)
        {
            if (places[i].ModPlace?.Id == id)
            {
                return i;
            }
        }
        return null;
    }
}
