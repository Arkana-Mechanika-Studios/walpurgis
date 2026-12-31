using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Simulation.Overland;

namespace Darklands.Simulation.Mods;

/// <summary>Who gives a quest (mod.json's <c>giver</c>): a name the mod writes, or a name drawn from the game's lists.</summary>
/// <param name="Name">The mod's own words for the giver, or null when the name is drawn.</param>
/// <param name="List">The kind of name drawn (<see cref="Lists"/>), or null.</param>
public sealed record QuestGiver(string? Name, string? List)
{
    /// <summary>The longest name a mod may write.</summary>
    public const int MaxNameLength = 40;

    /// <summary>
    /// The kinds of names, each with the lists it takes a name from, in the order they are drawn: the game's own six combinations for
    /// the people of its cards.
    /// </summary>
    public static IReadOnlyDictionary<string, NameTable[]> Lists { get; } = new Dictionary<string, NameTable[]>(StringComparer.Ordinal)
    {
        ["man"] = [NameTable.MenFirstNames, NameTable.Surnames],
        ["woman"] = [NameTable.WomenFirstNames, NameTable.Surnames],
        ["merchant"] = [NameTable.MenFirstNames, NameTable.MerchantFamilies],
        ["merchantWoman"] = [NameTable.WomenFirstNames, NameTable.MerchantFamilies],
        ["manFirstName"] = [NameTable.MenFirstNames],
        ["womanFirstName"] = [NameTable.WomenFirstNames],
    };

    /// <summary>How many names of a list are drawn from: the lengths the game's cards use (CardContext.RandomName).</summary>
    public static int Count(NameTable list) => list switch
    {
        NameTable.MenFirstNames => 0x6C,
        NameTable.WomenFirstNames => 0x58,
        NameTable.Surnames => 0x92,
        _ => 0x10,
    };
}

/// <summary>
/// Where a quest leads (mod.json's <c>destination</c>): one place, or a random one of some kinds at some distance; or a spot on the travel
/// map, one square (<see cref="Square"/>) or a random one at some distance (<see cref="RandomSpot"/>).
/// </summary>
/// <param name="Place">The place's number, or null for a random one or a spot.</param>
/// <param name="Kinds">The kinds a random place is taken from, by their words (<see cref="KindIcons"/>, <see cref="OwnPlace"/>); empty for one place and for a spot.</param>
/// <param name="Distance">How far a random place or spot is, by its word (<see cref="Bands"/>).</param>
public sealed record QuestDestination(int? Place, IReadOnlyList<string> Kinds, string Distance)
{
    /// <summary>The city or place of a mod's map it leads to, or null (docs/MODS.md "Naming a land and a place").</summary>
    public Core.Lands.LandPlace? OnAMap { get; init; }

    /// <summary>The one square of the map it leads to, or null.</summary>
    public (int Column, int Row)? Square { get; init; }

    /// <summary>The mod's map the <see cref="Square"/> is on, by its full name; null: the game's own.</summary>
    public string? SquareMap { get; init; }

    /// <summary>It leads to a random empty spot on the map.</summary>
    public bool RandomSpot { get; init; }

    /// <summary>It leads to a spot on the map, not to a place.</summary>
    public bool IsSpot => RandomSpot || Square is not null;

    /// <summary>
    /// How near the party must come to a spot to be "at the destination", in squares as a map event counts them (<see cref="MapSquares.Within"/>).
    /// </summary>
    public const int SpotReach = 3;

    /// <summary>The kinds of places a random destination may be, with the game's map icon of each.</summary>
    public static IReadOnlyDictionary<string, int> KindIcons { get; } = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["city"] = 0, ["village"] = 8, ["castle"] = 1, ["monastery"] = 3, ["miningVillage"] = 6,
    };

    /// <summary>The kind that means any place the quest's own mod adds to the map (docs/MODS.md "New places").</summary>
    public const string OwnPlace = "ownPlace";

    /// <summary>Every word a random destination knows: the game's kinds, then <see cref="OwnPlace"/>.</summary>
    public static IReadOnlyList<string> KindWords { get; } = [.. KindIcons.Keys, OwnPlace];

    /// <summary>
    /// The distances by word, as the game measures them (<see cref="LocationRules.Distance"/>). On the game's map, walking without a
    /// stop, a near city is about 2 to 6 days away, a medium one 7 to 15, a far one 15 to 30 (QuestPlacesOnTheMapTests measures it).
    /// </summary>
    public static IReadOnlyDictionary<string, (int From, int To)> Bands { get; } = new Dictionary<string, (int, int)>(StringComparer.Ordinal)
    {
        ["near"] = (0, 60), ["medium"] = (61, 150), ["far"] = (151, int.MaxValue), ["any"] = (0, int.MaxValue),
    };
}

/// <summary>What a quest promises (mod.json's <c>reward</c>), paid by a card with <c>payReward</c>.</summary>
/// <param name="Florins">The money, from and to (0 and 0: none).</param>
/// <param name="Item">An item's code, or null.</param>
/// <param name="ItemCount">How many of it.</param>
/// <param name="Fame">A gain of fame by the game's sizes 1 to 5 (0: none), as the effect <c>fame</c>.</param>
/// <param name="Reputation">How much the standing rises where the quest was given, from and to (0 and 0: none).</param>
/// <param name="Hidden">The quest screen does not tell what is promised.</param>
public sealed record QuestReward((int From, int To) Florins, int? Item, int ItemCount, int Fame, (int From, int To) Reputation, bool Hidden)
{
    /// <summary>The most money a quest promises, in florins (as much as an effect may give).</summary>
    public const int MaxFlorins = 1000;

    /// <summary>The most the standing rises.</summary>
    public const int MaxReputation = 50;
}

/// <summary>
/// The details of a mod's quest in play (docs/MODS.md "Quest details"): what is drawn and noted when it starts, whether the party is at
/// its destination or where it was given, and the paying of its reward.
/// </summary>
/// <remarks>
/// New code (no original). The draws use the game's running generator, in a fixed order: the giver, the destination, the reward; a
/// value the mod fixed draws nothing, a random place one number, a random spot two (the map has more squares than the generator has
/// numbers), and a quest without details neither draws nor keeps anything. The game's own routine for made-up
/// names is not used: it starts the generator again from a seed, and every later roll of the game with it.
/// </remarks>
public static class QuestDetails
{
    /// <summary>What is drawn and noted for a quest that starts now, or null when it declares no details.</summary>
    /// <param name="random">The game's draw below a number (a card's: <see cref="CardContext.Random"/>).</param>
    /// <param name="chosen">A destination chosen beforehand (the Workshop's Try), or null: as the quest says.</param>
    public static ModQuestDetails? Draw(GameState state, Func<int, int> random, QuestDeclaration quest, ModQuestTarget? chosen = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(quest);
        if (!quest.HasDetails)
        {
            return null;
        }
        var details = new ModQuestDetails { OnRoad = !InAPlace(state), Map = state.Data.Map?.FullName };
        details.From = details.OnRoad ? LocationRules.NearestCity(state, state.MapPosition.X, state.MapPosition.Y) : state.CurrentLocation;
        if (quest.Giver is { List: { } list })
        {
            details.Giver = new ModQuestGiver(list, [.. QuestGiver.Lists[list].Select(t => random(QuestGiver.Count(t)))]);
        }
        if (quest.Destination is { } destination)
        {
            details.Destination = chosen ?? Destination(state, random, destination, quest.Mod);
        }
        if (quest.Reward is { } reward)
        {
            details.Reward = new ModQuestReward(Between(reward.Florins, random), Between(reward.Reputation, random));
        }
        return details;
    }

    // where the quest leads: as the mod says, or drawn; null when there is nothing to draw from
    private static ModQuestTarget? Destination(GameState state, Func<int, int> random, QuestDestination destination, string mod)
    {
        if (destination.Place is { } place)
        {
            return new ModQuestTarget.Place(place);
        }
        if (destination.OnAMap is { } there)
        {
            return new ModQuestTarget.OnAMap(there.Map!, there.Id);
        }
        if (destination.Square is var (column, row))
        {
            return new ModQuestTarget.Square(column, row) { Map = destination.SquareMap };
        }
        // what is drawn is in the land the party is in
        var map = state.Data?.Map;
        if (destination.RandomSpot)
        {
            var spots = Spots(state, destination.Distance);
            if (spots.Count == 0)
            {
                return null;
            }
            // two draws make one number below 2^30: one draw gives 0 to 32767 only, and there are more fit squares than that
            var number = (long)random(DrawRange) * DrawRange + random(DrawRange);
            var (c, r) = spots[(int)(number % spots.Count)];
            return new ModQuestTarget.Square(c, r) { Map = map?.FullName };
        }
        var places = Candidates(state, destination, mod);
        if (places.Count == 0)
        {
            return null;
        }
        var drawn = places[places.Count == 1 ? 0 : random(places.Count)];
        return map?.IdOf(drawn) is { } id ? new ModQuestTarget.OnAMap(map.FullName, id) : new ModQuestTarget.Place(drawn);
    }

    /// <summary>How many numbers one draw of the game's generator can give.</summary>
    private const int DrawRange = 0x8000;

    private static int Between((int From, int To) range, Func<int, int> random) =>
        range.To > range.From ? range.From + random(range.To - range.From + 1) : range.From;

    /// <summary>
    /// The party is inside a place now. Not on the road: there the game may still name the place it is passing, so a mod's encounter
    /// under way counts as the road too.
    /// </summary>
    public static bool InAPlace(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.CurrentLocation >= 0 && !ModStates.EncounterUnderWay(state);
    }

    // ---- a random destination -----------------------------------------------------------------------------------------------

    /// <summary>
    /// The places a random destination is drawn from now, by their numbers in order: of the kinds asked for, not destroyed, not
    /// closed, not lost to the game's own story (<see cref="LostForGood"/>), not the place the party is in, and within a walk of it
    /// (<see cref="OnFoot"/>). Of these the ones at the distance
    /// asked for; when there are none, the ones closest to it. Of the places mods add only those of <paramref name="mod"/>, the quest's
    /// own mod, are among them, by the kind it gives them: another mod's place never comes into a quest unasked.
    /// </summary>
    public static IReadOnlyList<int> Candidates(GameState state, QuestDestination destination, string? mod = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(destination);
        var icons = destination.Kinds.Where(QuestDestination.KindIcons.ContainsKey).Select(k => QuestDestination.KindIcons[k]).ToHashSet();
        bool Wanted(Location p) => p.ModPlace is not { } added ? icons.Contains(p.Icon)
            : added.Mod == mod && (destination.Kinds.Contains(added.Kind) || destination.Kinds.Contains(QuestDestination.OwnPlace));
        var here = InAPlace(state) ? state.CurrentLocation : -1;
        var walked = WithinAWalk(state);
        var (x, y) = here >= 0 ? (state.Locations[here].X, state.Locations[here].Y) : (state.MapPosition.X, state.MapPosition.Y);
        var places = state.Locations
            .Where(p => Wanted(p) && p.Index != here && (p.Flags & Location.DestroyedFlag) == 0
                && p.ArrivalCard != CardDispatcher.EndOfCards && !LostForGood(p) && (walked is null || walked.Contains(p.Index)))
            .Select(p => (p.Index, LocationRules.Distance(x, y, p.X, p.Y)))
            .ToList();
        return AtTheDistance(places, destination.Distance);
    }

    /// <summary>
    /// Whether the game's own story keeps the party out of a place that still looks whole: the village whose maidens go to the dragon, and
    /// one a witch cult has taken. Their cards stand there for good and never lead on to the village's square, where a mod's card could wait.
    /// (A burnt or emptied village, a cleared mine and a ruined castle are known by their flags, their icon or their closed card. A mod's own
    /// place gets its card back each time the party is on the road.)
    /// </summary>
    private static bool LostForGood(Location place) => place.ModPlace is null && place.ArrivalCard is DragonsVillage or CultsVillage;

    /// <summary>The game's cards of the village that gives its maidens to the dragon, and of the village of a witch cult.</summary>
    private const int DragonsVillage = 0x9D, CultsVillage = 0x8A;

    /// <summary>
    /// The squares a random spot is drawn from now, row by row: the empty land the party can walk to from where it stands
    /// (<see cref="MapSquares.FitSquares"/>: no water nor river, no ford or bridge, no place nor its surroundings), at the distance asked
    /// for; when there is none at that distance, the ones closest to it. Empty only without the map's file: the quest then leads
    /// nowhere, as one whose places are all gone.
    /// </summary>
    public static IReadOnlyList<(int Column, int Row)> Spots(GameState state, string distance)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (OnFoot.SquaresOf(state) is not { } squares)
        {
            return [];
        }
        var fit = squares.FitSquares(OnFoot.StandingAt(state));
        if (fit.Count == 0)
        {
            // the party stands where no walk begins (the map's rim): the main land's
            fit = squares.FitSquares(squares.MainLand);
        }
        // measured as the places' distances are
        var (x, y) = InAPlace(state) && state.Here is { } here ? (here.X, here.Y) : (state.MapPosition.X, state.MapPosition.Y);
        return AtTheDistance([.. fit.Select(s => (s, LocationRules.Distance(x, y, s.Column, s.Row)))], distance);
    }

    // of these, the ones inside the distance asked for, or else the ones the least off it
    private static List<T> AtTheDistance<T>(List<(T What, int Distance)> all, string word)
    {
        var (from, to) = QuestDestination.Bands[word];
        int Off(int distance) => distance < from ? from - distance : distance > to ? distance - to : 0;
        var closest = all.Select(p => Off(p.Distance)).DefaultIfEmpty().Min();
        return [.. all.Where(p => Off(p.Distance) == closest).Select(p => p.What)];
    }

    // the places within a walk of the party; null without the map's file (nothing can be said then). From an island nothing is (the
    //   party came by ship and leaves by ship): then the places that can be walked to on the mainland
    private static IReadOnlySet<int>? WithinAWalk(GameState state)
    {
        if (OnFoot.SquaresOf(state) is not { } squares)
        {
            return null;
        }
        var from = squares.PlacesFrom(OnFoot.StandingAt(state));
        return from.Any(p => p != state.CurrentLocation) ? from : squares.PlacesFrom(squares.MainLand);
    }

    // ---- where the party is -------------------------------------------------------------------------------------------------

    /// <summary>
    /// The party is at the quest's destination: in that very place, not on the road near it; or, for a spot on the map, on the road within
    /// <see cref="QuestDestination.SpotReach"/> squares of it. False for a quest with no destination, or not started.
    /// </summary>
    public static bool AtDestination(GameState state, ModQuest? quest) => quest?.Details?.Destination switch
    {
        ModQuestTarget.Place place => state.Data?.Map is null && InAPlace(state) && state.CurrentLocation == place.Index,
        ModQuestTarget.OnAMap place => place.At.IsHere(state) && InAPlace(state) && state.CurrentLocation == place.At.NumberIn(state.Data),
        ModQuestTarget.Square spot => spot.Map == state.Data?.Map?.FullName && !InAPlace(state)
            && MapSquares.Within(spot.Column, spot.Row, state.MapPosition.X, state.MapPosition.Y, QuestDestination.SpotReach),
        _ => false,
    };

    /// <summary>The party is in the place where the quest was given (the nearest city, for one given on the road).</summary>
    public static bool AtGiver(GameState state, ModQuest? quest) =>
        quest?.Details is { From: >= 0 } details && InItsLand(state, details) && InAPlace(state) && state.CurrentLocation == details.From;

    // the party is in the land the quest's places are of: in another one their numbers are other places
    private static bool InItsLand(GameState state, ModQuestDetails details) => details.Map == state.Data?.Map?.FullName;

    /// <summary>The reward of the quest still waits at <paramref name="hour"/> (<see cref="ModQuest.RewardWaits"/>).</summary>
    public static bool CanBePaid(ModQuest? quest, int hour) => quest?.RewardWaits(hour) == true;
}

public abstract partial record CardAction
{
    /// <summary>
    /// <c>payReward</c>: the promised reward of a quest, all of it at once and once only, while the quest is active or done; otherwise
    /// nothing happens. When nobody has room for the item nothing is paid (<c>ifNoRoom</c> leads on), so the party can come back.
    /// </summary>
    /// <remarks>
    /// New code (no original). The money, the item and the fame are given by the effects of those names. The standing rises by the
    /// amount drawn at the start, without the game's chance that it does not move: what was promised is paid.
    /// </remarks>
    public sealed record PayReward(QuestDeclaration Quest) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            if (Quest.Reward is not { } reward || Quest.Progress(c) is not { Details: { Reward: { } amounts } details } quest
                || !QuestDetails.CanBePaid(quest, QuestDeclaration.Now(c)))
            {
                return true;
            }
            if (reward.Item is { } item && !new GiveItem(item, reward.ItemCount, null, CardWho.Leader).Apply(c))
            {
                return false;
            }
            details.Paid = true;
            new Money(amounts.Florins * PfennigsPerFlorin).Apply(c);
            if (reward.Fame > 0)
            {
                new Fame(reward.Fame).Apply(c);
            }
            if (amounts.Reputation > 0 && details.From >= 0)
            {
                // the people of the place where the quest was given, whichever land the party is in now
                var places = details.Map == c.State.Data.Map?.FullName ? c.State.Locations : c.State.Lands.Of(details.Map)?.Places;
                if (places?[details.From] is { } giver)
                {
                    giver.Reputation = Math.Clamp(giver.Reputation + amounts.Reputation, -99, 99);
                }
            }
            return true;
        }

        private const int PfennigsPerFlorin = Core.Economy.Money.GroschenPerFlorin * Core.Economy.Money.PfennigsPerGroschen;
    }
}
