using Darklands.Core.World;

namespace Darklands.Core.Rules;

/// <summary>
/// Which of the game's own quests can start on a mod's map. The quests look for a place of their kind (a robber knight's castle, a dragon's
/// lair, a mine) and always find one in the game's own lands. On a map the search may find none, and a quest without a place ends the
/// program. So whoever starts a quest asks here first, and the question is the search itself, from where the party is: it passes over a
/// place on the very square it starts from (one that stands on the party's own town, by its author's mistake).
/// <para>
/// In the game's own lands every question here is answered at once, without a look at the places and without a random draw: a game without
/// a mod's map runs exactly as it did.
/// </para>
/// </summary>
// Not in the original: the 1.3 mods' second map.
public static class MapQuests
{
    /// <summary>Whether the quest with tag <paramref name="quest"/> can start: always at home, on a mod's map when it has the place it needs.</summary>
    public static bool CanStart(GameState s, int quest)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (s.Data.Map is null)
        {
            return true;
        }
        return quest switch
        {
            // The main story also needs the Templars' fortress and the last castle, which no map can have yet. When maps get those kinds,
            // this line asks for all three.
            Quests.Sabbat => false,
            // a robber knight's castle is looked for from the giver's place, or on the road from the party's square
            Quests.RobberKnights => s.Here is { } here ? IsFound(s, here.X, here.Y, Icons.RaubritterCastle)
                : IsFound(s, s.MapPosition.X, s.MapPosition.Y, Icons.RaubritterCastle),
            Quests.Dragon => PlaceForTheMonth(s, Icons.DragonLair),
            Quests.Mine => PlaceForTheMonth(s, Icons.Mines),
            _ => true,
        };
    }

    // whether PlaceFor will find a place: on the road it looks from any square of the map, and takes the only one wherever it stands
    private static bool PlaceForTheMonth(GameState s, int icon) => s.Here is { } here ? IsFound(s, here.X, here.Y, icon) : Has(s, icon);

    // whether the game's own search from this square finds a place of the kind on a mod's map
    private static bool IsFound(GameState s, int x, int y, int icon) => LocationRules.NearestOfType(s, x, y, icon) != GameState.Wilderness;

    /// <summary>
    /// What the search for the nearest place of a kind gives on a mod's map when it finds none: the place the party is in when that is one of
    /// the kind itself (the mine it stands in), as at home, else none (-1). At home it is the place the party is in whatever that is, but there
    /// it never comes to it.
    /// </summary>
    internal static int ThisPlaceIfOne(GameState s, int icon) => s.Here is { } here && IsOne(here, icon) ? s.CurrentLocation : GameState.Wilderness;

    /// <summary>
    /// Whether the map has a place with this icon that is not destroyed, the test the search itself makes
    /// (<see cref="LocationRules.NearestOfType"/>). Its card is not asked: a dragon's lair is closed until a dragon comes.
    /// </summary>
    internal static bool Has(GameState s, int icon)
    {
        for (var i = 0; i < s.GamePlaceCount; i++)
        {
            if (IsOne(s.Locations[i], icon))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsOne(Location place, int icon) => place.Icon == icon && (place.Flags & Location.DestroyedFlag) == 0;

    /// <summary>
    /// Where a monthly quest takes place on a mod's map: the place of the kind nearest to the town the party is in, or on the road nearest
    /// to a random square of the whole map (the row drawn before the column, as the game draws them). Only for a kind the map
    /// <see cref="Has"/>.
    /// </summary>
    internal static int PlaceFor(GameState s, MapInfo map, int icon)
    {
        if (s.Here is { } here)
        {
            return LocationRules.NearestOfType(s, here.X, here.Y, icon);
        }
        var y = s.Random.Below(map.Rows);
        var x = s.Random.Below(map.Columns);
        var found = LocationRules.NearestOfType(s, x, y, icon);
        // the search passes over a place on the very square it starts from: when the only one of its kind stands there, it is the one
        return found != -1 ? found : s.Locations.FindIndex(p => IsOne(p, icon));
    }

    /// <summary>
    /// The errands of <paramref name="table"/> that can be done on this map: those with at least one kind of place to be found from here.
    /// Every giver's table has one that goes to another city, and a map has at least two.
    /// </summary>
    internal static (int Sort, int Item)[] ErrandsHere(GameState s, (int Sort, int Item)[] table) =>
        s.Data.Map is null ? table : [.. table.Where(errand => Quests.ErrandIcons(errand.Sort).Any(icon => HasSite(s, icon)))];

    // whether an errand given here finds a site of the kind (Quests.StartQuest10 looks from the giver's place, on the road from square 0, 0)
    private static bool HasSite(GameState s, int icon)
    {
        var here = s.Here ?? new Location();
        return IsFound(s, here.X, here.Y, icon);
    }

    /// <summary>The kinds of place of an errand that are to be found from here; another city when there is none of them.</summary>
    internal static int[] ErrandIconsHere(GameState s, int[] icons)
    {
        if (s.Data.Map is null)
        {
            return icons;
        }
        int[] here = [.. icons.Where(icon => HasSite(s, icon))];
        return here.Length > 0 ? here : [Icons.City];
    }
}
