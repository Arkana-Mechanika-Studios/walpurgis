using System.Collections.Frozen;
using Darklands.Core.Events;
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
        if (s.Data.Map is not { } map)
        {
            return true;
        }
        if (map.SwitchedOff.HasFlag(SwitchOf(quest)))
        {
            return false;
        }
        return quest switch
        {
            // (its fortress and its castle may be gone for good: the sabbats go on, as at home)
            Quests.Sabbat => map.HasMainStory && Has(s, Icons.WitchSabbat),
            // a robber knight's castle is looked for from the giver's place, or on the road from the party's square
            Quests.RobberKnights => s.Here is { } here ? IsFound(s, here.X, here.Y, Icons.RaubritterCastle)
                : IsFound(s, s.MapPosition.X, s.MapPosition.Y, Icons.RaubritterCastle),
            Quests.Dragon => PlaceForTheMonth(s, Icons.DragonLair),
            Quests.Mine => PlaceForTheMonth(s, Icons.Mines),
            _ => true,
        };
    }

    // the author's switch for the quest with that tag; a quest without one is never switched off
    private static GameQuests SwitchOf(int quest) => quest switch
    {
        Quests.Sabbat => GameQuests.Sabbat,
        Quests.RobberKnights => GameQuests.RobberKnights,
        Quests.Dragon => GameQuests.Dragons,
        Quests.WildHunt => GameQuests.WildHunt,
        Quests.Errand => GameQuests.Errands,
        Quests.Mine => GameQuests.Mines,
        _ => (GameQuests)(1 << 30),
    };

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
        return s.Here is { } here ? LocationRules.NearestOfType(s, here.X, here.Y, icon) : AnywhereOn(s, map, icon);
    }

    /// <summary>The place of the kind nearest to a random square of the whole map, wherever the party is; -1: the map has none.</summary>
    internal static int AnywhereOn(GameState s, MapInfo map, int icon)
    {
        var y = s.Random.Below(map.Rows);
        var x = s.Random.Below(map.Columns);
        var found = LocationRules.NearestOfType(s, x, y, icon);
        // the search passes over a place on the very square it starts from: when the only one of its kind stands there, it is the one
        return found != -1 ? found : s.Locations.FindIndex(p => IsOne(p, icon));
    }

    // ---- the places the mods' stories need ----

    /// <summary>
    /// The numbers of the places on a mod's map that the game must leave as they are, or a mod's story could not go on: those a
    /// played mod names (<see cref="MapInfo.NamedInStories"/>), and for each quest of a mod that runs now, the place it leads to, also one
    /// drawn by chance, and the place where it was given; that one also after the quest is done, until its reward is fetched. None at home:
    /// there every village can be lost, as in 1992. The game's dragon passes over them (<see cref="Quests.StartDragon"/>), and an alchemist's
    /// accident does not burn them down (<see cref="IsNeededByAStory"/>), and no witch cult holds them (<see cref="IsUnderTheEvil"/>).
    /// </summary>
    internal static IReadOnlySet<int> PlacesOfTheStories(GameState s)
    {
        if (s.Data.Map is not { } map)
        {
            return FrozenSet<int>.Empty;
        }
        var needed = map.NamedInStories.Select(map.NumberOf).OfType<int>().ToHashSet();
        var hour = ModStates.HourNumber(s.Date);
        foreach (var quest in ModStates.All(s).Values.SelectMany(mod => mod.Quests.Values))
        {
            if (quest.Details is not { } details)
            {
                continue;
            }
            var runs = quest.StatusAt(hour) == QuestStatus.Active;
            if (runs && details.Destination is ModQuestTarget.OnAMap goal && goal.Map == map.FullName && map.NumberOf(goal.Id) is { } there)
            {
                needed.Add(there);
            }
            // (given on the road, From is only the city nearest to it)
            if ((runs || quest.RewardWaits(hour)) && details.Map == map.FullName && !details.OnRoad)
            {
                needed.Add(details.From);
            }
        }
        return needed;
    }

    /// <summary>
    /// Whether a mod's story needs that place of the land the party is in, by the rule of <see cref="PlacesOfTheStories"/>: for the cards
    /// that would destroy it. Never at home, nor in the open country (-1). It draws nothing.
    /// </summary>
    public static bool IsNeededByAStory(GameState s, int place)
    {
        ArgumentNullException.ThrowIfNull(s);
        return PlacesOfTheStories(s).Contains(place);
    }

    /// <summary>
    /// Whether a brew that exploded at that village's inn must not burn the village down, because a mod's story needs it. The explosion then
    /// becomes the game's smaller accident for good (value 0, over 30 days after the brew failed), however long the story still needs the
    /// village: at a later stay the event would else burn down a village where nobody has brewed anything since. Never at home; it draws
    /// nothing.
    /// </summary>
    public static bool SparesFromTheFire(GameState s, int village)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (!IsNeededByAStory(s, village))
        {
            return false;
        }
        foreach (var (_, accident) in s.Events.All().Where(e => e.Event is { Kind: EventKinds.AlchemyMishap, Type: (int)CampPlace.OtherLodging }
            && e.Event.Value != 0 && e.Event.Location == village))
        {
            accident.Value = 0;
            accident.End = accident.Start.AddHours(EventExpiry.SmallAccidentHours);
        }
        return true;
    }

    /// <summary>
    /// Whether the evil lies over that village now (<see cref="EventKinds.VillageEvil"/>): its Schulz and priest are of the witch cult, and
    /// its people attack whoever sleeps there or accuses them. Every reader of the evil asks here. The village is lost for good after such an
    /// attack, so one that a mod's story needs counts as one without the evil, for as long as it is needed (<see cref="IsNeededByAStory"/>).
    /// One where the party came to the square meanwhile stays spared after that (<see cref="SpareFromTheEvil"/>). It draws nothing.
    /// </summary>
    // C: the original asks the event alone (event-at 0x3D, location-now); at home nothing else is asked here.
    public static bool IsUnderTheEvil(GameState s, int place)
    {
        ArgumentNullException.ThrowIfNull(s);
        return s.Events.At(EventKinds.VillageEvil, place) && !s.Events.TypeAt(EventKinds.VillageEvil, SparedOfTheEvil, place) && !IsNeededByAStory(s, place);
    }

    /// <summary>
    /// The party comes to the square of a village: when a mod's story needs it now, the evil noted over it is spared for the rest of its
    /// three years, also once the story needs the village no more. Its people have been honest folk to the party, and the saints have said
    /// so; they must not fall upon it the night its quest is paid. Nothing at home, and nothing is drawn.
    /// </summary>
    public static void SpareFromTheEvil(GameState s, int place)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (!IsNeededByAStory(s, place))
        {
            return;
        }
        foreach (var (_, evil) in s.Events.All().Where(e => e.Event.Kind == EventKinds.VillageEvil && e.Event.Location == place))
        {
            evil.Type = SparedOfTheEvil;
        }
    }

    /// <summary>The type of an evil that was spared (<see cref="EventKinds.VillageEvil"/>); the game's own has type 0.</summary>
    private const int SparedOfTheEvil = 1;

    // ---- the places of the main story ----

    /// <summary>
    /// Where the Templars' fortress or the last castle stands next, once the party has been through it: at home the game takes the record beside
    /// it, on a map one of its devil's stones by chance. Asked before the place left becomes such a stone itself. Null: the map's author has put
    /// none there, and the place does not come back; one that was the fortress or the castle does not count then
    /// (<see cref="MapInfo.HasStones"/>).
    /// </summary>
    public static Location? NextStorySite(GameState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (s.Data.Map?.HasStones != true)
        {
            return null;
        }
        var stones = s.Locations.Take(s.GamePlaceCount).Where(p => p.Index != s.CurrentLocation && IsOne(p, Icons.DevilsStone)).ToList();
        // (the game's draw below 1 is one below 2)
        return stones.Count < 2 ? stones.FirstOrDefault() : stones[s.Random.Below(stones.Count)];
    }

    /// <summary>
    /// Opens the places of the main story that nobody could come to yet, on a map as a saved game has it: its author has added the kinds that
    /// were missing since, or has switched the story off after it had begun (<paramref name="underWay"/>), and what has begun goes on.
    /// </summary>
    public static void OpenStoryPlaces(MapInfo map, IEnumerable<Location> places, bool underWay)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(places);
        if (!map.HasMainStory && !underWay)
        {
            return;
        }
        foreach (var place in places.Where(p => p.ArrivalCard == NewPlace.Closed))
        {
            place.ArrivalCard = place.Icon switch
            {
                Icons.WitchSabbat => 0x13D,
                Icons.TemplarFortress => 0x12A,
                Icons.LastCastle => 0x158,
                _ => NewPlace.Closed,
            };
        }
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
