using Darklands.Core.Events;

namespace Darklands.Core.World;

/// <summary>
/// The conditions of a city the game's own rules and cards know. A city state puts them on for as long as it lasts: the game then
/// finds them when it asks, and nothing is written to the place or the event log (<see cref="CityStates"/>).
/// </summary>
[Flags]
public enum CityConditions
{
    None = 0,

    /// <summary>Preparing for war: location flag 1 (patrolled wharf, notices, gossip, dearer rare goods, watchful streets).</summary>
    Precautions = 1,

    /// <summary>Besieged: location flag 2 (few ways out by boat, notices, gossip, dear lodging and goods, very watchful streets).</summary>
    Siege = 2,

    /// <summary>The guards are on the alert: event 0x13 (<see cref="EventKinds.Unrest"/>).</summary>
    Alert = 4,

    /// <summary>The guards want the party: event 0x11 (<see cref="EventKinds.Hostile"/>).</summary>
    Ban = 8,

    /// <summary>The city's fair is on, whatever the day (<c>place-query</c> 35).</summary>
    Fair = 16,

    /// <summary>
    /// Held by its other lord, as after an uprising: location flag 0x80 (<see cref="Location.UprisingFlag"/>: the lord's title, the kind of rule,
    /// gossip, and the news of the city elsewhere).
    /// </summary>
    OtherLord = 32,
}

/// <summary>
/// A state a city or a village can be in, "besieged" say: what is different there while it lasts. Everything it leaves out stays the
/// game's own.
/// </summary>
/// <param name="Owner">Who declares it: a mod's id.</param>
/// <param name="Id">Its name among its owner's states.</param>
public sealed record CityState(string Owner, string Id)
{
    /// <summary>The conditions of the game it puts on.</summary>
    public CityConditions Conditions { get; init; }

    /// <summary>The card shown on arriving from the travel map, or null: the place's own.</summary>
    public int? ArrivalCard { get; init; }

    /// <summary>What its shops ask and pay, in % of the game's prices, or null: the game's prices, untouched.</summary>
    public CityPrices? Prices { get; init; }

    /// <summary>The kinds of shop that are closed (<see cref="Rules.ShopKinds.Closable"/>).</summary>
    public IReadOnlySet<string> ClosedShops { get; init; } = new HashSet<string>();

    /// <summary>What it changes on the game's menus.</summary>
    public IReadOnlyList<CityMenu> Menus { get; init; } = [];

    /// <summary>With <see cref="CityConditions.OtherLord"/>: what the texts call that lord ("Duke of Brabant": they say "the" before it), or null: the city's own words for him.</summary>
    public string? Lord { get; init; }

    /// <summary>The text key a translation names <see cref="Lord"/> by.</summary>
    public string LordKey { get; init; } = "";
}

/// <summary>What the shops ask (<paramref name="Buy"/>) and pay (<paramref name="Sell"/>), in % of the game's prices.</summary>
public readonly record struct CityPrices(int Buy, int Sell);

/// <summary>What a city state changes on one of the game's menu cards.</summary>
/// <param name="Card">The game card whose menu it is.</param>
/// <param name="ByDay">Only by day (true) or by night (false); null: whatever the hour.</param>
public sealed record CityMenu(int Card, bool? ByDay)
{
    /// <summary>The option lines left out, by their number on the card.</summary>
    public IReadOnlySet<int> Hidden { get; init; } = new HashSet<int>();

    /// <summary>The picture the menu stands on (a name as the card screen takes it), or null: the card's.</summary>
    public string? Picture { get; init; }

    /// <summary>The words before the option lines, as a card text's bytes, or null: the game's.</summary>
    public byte[]? Opening { get; init; }

    /// <summary>The text key a translation names <see cref="Opening"/> by.</summary>
    public string OpeningKey { get; init; } = "";
}

/// <summary>
/// The one layer of city states: which state each place (the game's, or a mod's own) is in now, and what follows from it. The rules, the menus and the travel map
/// ask it; it is null in a game where nobody declares a state (<see cref="GameState.CityStates"/>), and every rule is then the original's.
/// </summary>
/// <remarks>
/// <para>
/// Not in the original: the 1.3 mods' city states (docs/MODS.md "City states"). Whoever declares a state remembers where it was
/// started and when it ends, and says so through <c>lasts</c>: for a mod, a flag per place in the companion file. A state brought about
/// by the game itself can be declared here in the same way; there is no second mechanism.
/// </para>
/// <para>
/// It only reads: it draws no random number and writes nothing to the places or the event log. The .SAV never knows of a state, and a
/// city is itself again the hour its state ends.
/// </para>
/// </remarks>
/// <param name="game">The game the places belong to.</param>
/// <param name="states">The states declared, the one that wins (arrival card, prices, a menu's picture and words) last.</param>
/// <param name="lasts">Whether a state is on at a place (its index) now.</param>
/// <param name="asTheGameBegan">Whether a place's arrival card is the one it began the game with (see <see cref="GameHolds"/>).</param>
public sealed class CityStates(GameState game, IReadOnlyList<CityState> states, Func<CityState, int, bool> lasts, Func<Location, bool> asTheGameBegan)
{
    /// <summary>The place flags the game's own story leaves: destroyed, the bridge's, burnt by the dragon.</summary>
    private const int StoryFlags = Location.DestroyedFlag | 0x10 | 0x20;

    /// <summary>The states declared.</summary>
    public IReadOnlyList<CityState> Declared => states;

    /// <summary>
    /// Whether the game's own story has changed the place (a village burnt, destroyed, or made a quest's site with an arrival card of
    /// its own): the game wins there, and no state shows until it is over. A mod's own place has no such card: its arrival card changes
    /// only as the place itself comes and goes with the mod's story.
    /// </summary>
    public bool GameHolds(int place) => StoryHolds(game.Locations[place], asTheGameBegan);

    /// <summary>
    /// The same for a place without the states: <paramref name="asTheGameBegan"/> says whether its arrival card is still the one it began the
    /// game with.
    /// </summary>
    public static bool StoryHolds(Location place, Func<Location, bool> asTheGameBegan)
    {
        ArgumentNullException.ThrowIfNull(place);
        ArgumentNullException.ThrowIfNull(asTheGameBegan);
        return (place.Flags & StoryFlags) != 0 || (place.ModPlace is null && !asTheGameBegan(place));
    }

    /// <summary>The states on at a place now, in the order declared; none in the open country.</summary>
    public IEnumerable<CityState> At(int place) =>
        place < 0 || place >= game.Locations.Count ? [] : states.Where(s => lasts(s, place) && !GameHolds(place));

    /// <summary>The game's own conditions the states put on at a place now. A siege takes the place of "preparing for war", as the game knows one of the two.</summary>
    public CityConditions ConditionsAt(int place)
    {
        var on = CityConditions.None;
        foreach (var state in At(place))
        {
            on |= state.Conditions;
        }
        return on.HasFlag(CityConditions.Siege) ? on & ~CityConditions.Precautions : on;
    }

    /// <summary>The place flags the game sees: the place's own <paramref name="flags"/> with those of the states on there.</summary>
    public int FlagsSeen(int place, int flags)
    {
        var on = ConditionsAt(place);
        return flags | (int)(on & (CityConditions.Precautions | CityConditions.Siege)) | (on.HasFlag(CityConditions.OtherLord) ? Location.UprisingFlag : 0);
    }

    /// <summary>The state that has a place held by its other lord now, the last that names him before one that does not; null: none.</summary>
    public CityState? OtherLordAt(int place)
    {
        var states = At(place).Where(s => s.Conditions.HasFlag(CityConditions.OtherLord)).ToList();
        return states.FindLast(s => s.Lord is not null) ?? states.LastOrDefault();
    }

    /// <summary>Whether the game sees an event of <paramref name="kind"/> at a place because of a state: the guards' alert, or the ban.</summary>
    public bool EventSeen(int kind, int place) => kind switch
    {
        EventKinds.Unrest => ConditionsAt(place).HasFlag(CityConditions.Alert),
        EventKinds.Hostile => ConditionsAt(place).HasFlag(CityConditions.Ban),
        _ => false,
    };

    /// <summary>Whether a state holds a fair at a place now.</summary>
    public bool FairAt(int place) => ConditionsAt(place).HasFlag(CityConditions.Fair);

    /// <summary>The card a state shows on arriving at a place from the travel map, or null: the place's own.</summary>
    public int? ArrivalCard(int place) => At(place).Select(s => s.ArrivalCard).LastOrDefault(c => c is not null);

    /// <summary>What a state makes the shops of a place ask and pay, or null: the game's prices.</summary>
    public CityPrices? PricesAt(int place) => At(place).Select(s => s.Prices).LastOrDefault(p => p is not null);

    /// <summary>Whether shops of a kind (<see cref="Rules.ShopKinds.Closable"/>) are closed at a place now.</summary>
    public bool ShopClosed(string? kind, int place) => kind is not null && At(place).Any(s => s.ClosedShops.Contains(kind));

    /// <summary>
    /// What the states change on a game card's menu where the party stands: every line one of them hides, and the picture and the words
    /// of the last that gives any. Null: nothing.
    /// </summary>
    public CityMenu? MenuAt(int card)
    {
        CityMenu? all = null;
        foreach (var menu in At(game.CurrentLocation).SelectMany(s => s.Menus))
        {
            if (menu.Card != card || (menu.ByDay is { } day && day != game.Date.IsDaylight))
            {
                continue;
            }
            all = all is null ? menu : all with
            {
                Hidden = all.Hidden.Union(menu.Hidden).ToHashSet(),
                Picture = menu.Picture ?? all.Picture,
                Opening = menu.Opening ?? all.Opening,
                OpeningKey = menu.Opening is null ? all.OpeningKey : menu.OpeningKey,
            };
        }
        return all;
    }
}
