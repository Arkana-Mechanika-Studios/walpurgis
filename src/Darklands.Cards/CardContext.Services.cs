using System.Runtime.CompilerServices;
using Darklands.Core;
using Darklands.Core.Characters;

namespace Darklands.Cards;

/// <summary>
/// Engine services the cards call: music, shops, the camp, the item store, reputation and the roster.
/// </summary>
public sealed partial class CardContext
{
    // ---- music ----------------------------------------------------------------------

    /// <summary>Plays a music piece (R043 1462 09ae; the presentation decides about the music option).</summary>
    public Action<int>? Music { get; set; }

    /// <summary>Starts the card's music piece (the original plays piece 1 instead when music is off).</summary>
    public void PlayMusic(int piece) => Music?.Invoke(piece);

    // ---- shops ----------------------------------------------------------------------

    /// <summary>
    /// The name of a kind of trader or patron, for $NamedOneName (0 goods merchant, blacksmith, artificier, cathedral, foreign trader,
    /// pharmacist, Medici, Hanse, Fugger, village, City Lord, 11 castle).
    /// </summary>
    // orig: 290E:2107 entries 0..11 (OriginalWords.PatronNames)
    public string PatronName(int k) => Word(Darklands.Content.Formats.Text.Strings.OriginalWords.PatronNames, k);

    /// <summary>The words of an EXE key (<c>exe:DS:XXXX</c>): a card's own copy of a word it puts into a text variable or names a shop by.</summary>
    public string ExeText(string key) => Translation?.Invoke(key) ?? World.Words.Exe(key);

    /// <summary>A name of the data files (<see cref="Darklands.Content.DataNames"/>) in the pack's words when it has them, else <paramref name="original"/>.</summary>
    // Not in the original: the 1.2 translations (the untranslated-text audit): the names cards put into their texts.
    public string ShownName(string key, string original) => Translation?.Invoke(key) ?? original;

    /// <summary>
    /// A party member's name as the screens show it (Presentation's GameUi.MemberName, the one rule for a member's name: a pack's words
    /// for a Quickstart member's English name, a name the player typed as typed), or null: the record's name. Supplied by the
    /// presentation, which alone knows the packs and the fonts; only what the card texts show changes, never the record.
    /// </summary>
    // Not in the original: the 1.3 translations (GitHub issue 20).
    public Func<Darklands.Core.Characters.Character, bool, string>? ShownMemberName { get; set; }

    /// <summary>A party member's name (<paramref name="shortName"/>: the short one) as the card texts show it (<see cref="ShownMemberName"/>).</summary>
    public string MemberNameShown(Darklands.Core.Characters.Character member, bool shortName) =>
        ShownMemberName?.Invoke(member, shortName) ?? (shortName ? member.ShortName : member.Name);

    /// <summary>An item's name as the cards put it into their texts (the pack's words when it has them).</summary>
    public string ItemNameShown(int code) => ShownName(World.Names.Item(code), World.ItemName(code));

    /// <summary>A formula's full name as the cards put it into their texts, "" for none.</summary>
    public string FormulaNameShown(int formula) =>
        formula >= 0 && formula < World.Items.Formulae.Count ? ShownName(World.Names.Formula(formula), World.Items.Formulae[formula].FullName) : "";

    /// <summary>Entry <paramref name="k"/> of one of the original's word tables, as the card texts put it in (a translation's words when there is one).</summary>
    public string Word(Darklands.Content.Formats.Text.Strings.WordTable table, int k) =>
        Translation is { } translation && translation(World.Words.Key(table, k)) is { } words ? words : World.Words.Text(table, k);

    /// <summary>
    /// A translation pack's words for a key (<c>exe:290E:0000</c>), or null to keep the original's: supplied by the presentation, which
    /// alone knows the packs (null: no translation). The cards' own words only (the values of their text variables and shop names);
    /// none of them is kept in a saved game or decides anything.
    /// </summary>
    // Not in the original: the 1.1 translation packs (docs/LOCALISATION.md).
    public Func<string, string?>? Translation { get; set; }

    /// <summary>
    /// A translation pack's own card-text variable (its name, whether the chosen one is female): its words, or null (none, or no pack).
    /// Asked only for a name the game does not know (TextVariables).
    /// </summary>
    // Not in the original: the 1.1 translations (docs/LOCALISATION.md: a language's inflected pronouns).
    public Func<string, bool, string?>? PackVariable { get; set; }

    /// <summary>
    /// The $-words of the mod whose text is being drawn (its quests' giver, destination ...): a word's name without its $, and its
    /// words, or null: not one of them. Set by a mod's card while it runs and by the card screen around a mod's line on a menu; null
    /// for the game's own cards. Asked only for a name the game does not know (TextVariables).
    /// </summary>
    // Not in the original: the 1.3 mods' quest details (docs/MODS.md).
    public Func<string, string?>? ModWord { get; set; }

    /// <summary>One of the program's own texts in the language played. Supplied by the presentation, which alone words them (null: none; its key).</summary>
    // Not in the original: the 1.3 mods' quest details.
    public Func<Darklands.Core.GameText, string>? OwnWords { get; set; }

    /// <summary>A mod's own text in the language played, by its key (its translation's words), or null: as the mod wrote it.</summary>
    // Not in the original: the 1.3 mods' own texts.
    public Func<string, string?>? ModText { get; set; }

    /// <summary>A place's name as the card texts show it (<c>$LocName</c>'s words), "" for a number outside the list.</summary>
    public string PlaceNameShown(int index) => index >= 0 && index < State.Locations.Count ? TextVariables.PlaceShown(this, index) : "";

    /// <summary>
    /// The name of a place of another land (<paramref name="map"/>: a mod's map by its full name, null the game's own), with that land's name:
    /// "Harbour (Northland)".
    /// </summary>
    // Not in the original: the 1.3 mods' second map.
    public string PlaceNameElsewhere(string? map, int index) => Core.Lands.LandNames.PlaceIn(State, map, index, place => HomePlaceShown?.Invoke(place) ?? place.Name,
        text => OwnWords?.Invoke(text) ?? text.Id, ModText);

    /// <summary>The same for a place as a mod's cards write it, where the party need never have been; null: there is no such place.</summary>
    // Not in the original: the 1.3 mods' second map.
    public string? PlaceNamed(Core.Lands.LandPlace place) => Core.Lands.LandNames.PlaceNamed(State, place, p => HomePlaceShown?.Invoke(p) ?? p.Name,
        text => OwnWords?.Invoke(text) ?? text.Id, ModText, Charts);

    /// <summary>The name of a land: a map by its full name, null home; null when no played mod has the map.</summary>
    // Not in the original: the 1.3 mods' second map.
    public string? LandNamed(string? map) => map is null ? Core.Lands.LandNames.Of(null, text => OwnWords?.Invoke(text) ?? text.Id, ModText)
        : (State.Data?.Map is { } here && here.FullName == map ? here : State.Lands.Of(map)?.Data.Map ?? Charts?.Invoke(map)) is { } known
            ? Core.Lands.LandNames.Of(known, text => OwnWords?.Invoke(text) ?? text.Id, ModText) : null;

    /// <summary>
    /// The maps of the played mods by their full names, for what is said of a land the party has never been to; null: no mod has one.
    /// </summary>
    // Not in the original: the 1.3 mods' second map.
    public Func<string, Core.World.MapInfo?>? Charts { get; set; }

    /// <summary>The passages to another land from the docks of the city the party is in; null: no mod with a map is played.</summary>
    // Not in the original: the 1.3 mods' second map.
    public Func<IReadOnlyList<Core.Lands.Crossing>>? Crossings { get; set; }

    /// <summary>The port of such a passage as the docks name it: "Harbour (Northland)", or on a map "Lübeck (Germany)".</summary>
    // Not in the original: the 1.3 mods' second map.
    public string PortName(Core.Lands.Crossing passage)
    {
        ArgumentNullException.ThrowIfNull(passage);
        // (home's places are named in the language played, a map's in the mod's own translation or as its author wrote them)
        return passage.To.Data.Map is { } map
            ? Core.Lands.LandNames.There(Core.Lands.LandNames.OnMap(map, passage.City, passage.CityName, ModText), map,
                text => OwnWords?.Invoke(text) ?? text.Id, ModText)
            : PlaceNameElsewhere(null, passage.City);
    }

    /// <summary>
    /// The party comes ashore in another land. This context still belongs to the land it left: a card that calls this ends then, and the
    /// game goes on with one made for the new land. False: something was wrong with that land, and the party is where it was
    /// (<see cref="NotSailed"/> hears why).
    /// </summary>
    // Not in the original: the 1.3 mods' second map.
    public bool SailTo(Core.Lands.Crossing passage)
    {
        ArgumentNullException.ThrowIfNull(passage);
        return ComeTo(() => Core.Lands.LandChange.Sail(State, passage.To, passage.City, passage.HomeHarbour), () => passage.City);
    }

    /// <summary>
    /// The party walks over a border into another land and stands on <paramref name="square"/> of its travel map. As with
    /// <see cref="SailTo"/>, this context still belongs to the land it left.
    /// </summary>
    // Not in the original: the 1.3 mods' borders between lands.
    public bool WalkTo(Core.Lands.LandFiles to, Core.World.MapPosition square) =>
        ComeTo(() => Core.Lands.LandChange.Walk(State, to, square), () => Core.Rules.LocationRules.NearestCity(State, square.X, square.Y));

    // the one way into another land, by ship or on foot; the game keeps the record of a city also on the road: that of the nearest one
    private bool ComeTo(Func<IReadOnlyList<Core.GameMessage>> go, Func<int> city)
    {
        IReadOnlyList<Core.GameMessage> unseen;
        try
        {
            unseen = go();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            NotSailed?.Invoke(e);
            return false;
        }
        LoadCity(city());
        // (before anything asks which card the party sees there)
        if (CityStatesHere is { } states)
        {
            State.CityStates = states();
        }
        // the main story of a mod's map, if it has one, begins as the party first comes ashore: from then on its people speak of a sabbat to come
        if (State.Data?.Map is not null)
        {
            Core.Rules.Quests.StartSabbat(State);
        }
        Sailed?.Invoke(unseen);
        return true;
    }

    /// <summary>
    /// Makes the layer of the played mods' city states for the land the party is in (<see cref="Core.GameState.CityStates"/>). A land it has just
    /// come to has none yet: on a first visit, or when the game was loaded in another land. Null: it is left as it is.
    /// </summary>
    // Not in the original: the 1.3 mods' city states and second map.
    public Func<Core.World.CityStates?>? CityStatesHere { get; set; }

    /// <summary>
    /// Whether a ship can sail there: a land the party has not been to is made from its files once, for a trial, before the party pays.
    /// Nothing of the game is changed and nothing drawn. False: <see cref="NotSailed"/> has heard why not.
    /// </summary>
    // Not in the original: the 1.3 mods' second map.
    public bool ReadyToSail(Core.Lands.Crossing passage)
    {
        ArgumentNullException.ThrowIfNull(passage);
        try
        {
            if (State.Lands.Of(passage.To.Data.Map?.FullName) is null)
            {
                Core.Lands.LandAway.Fresh(passage.To, State.Date);
            }
            passage.To.Data.LoadCity(passage.City);
            return true;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            NotSailed?.Invoke(e);
            return false;
        }
    }

    /// <summary>
    /// Finds the voyage a mod's card orders to a land (a map's full name, or null: home) and maybe to a town of it. The answer is null when
    /// there is none to make: the game's rules know one world, or the party is in that land. Null: no mod with a map is played.
    /// </summary>
    // Not in the original: the 1.3 mods' second map.
    public Func<string?, Core.Lands.LandPlace?, Core.Lands.StoryVoyage?>? Voyage { get; set; }

    /// <summary>
    /// A mod's card sends the party over the sea (docs/MODS.md "sail"): free and at once, but with a passage's two to four days at sea. The
    /// card must end then (<see cref="SailTo"/>). False: no ship sails, and the party is where it was; if the land cannot be made the player
    /// is told.
    /// </summary>
    // Not in the original: the 1.3 mods' second map.
    public bool SailByStory(string? map, Core.Lands.LandPlace? town)
    {
        if (Voyage?.Invoke(map, town) is not { } voyage)
        {
            return false;
        }
        if (voyage.Passage is not { } passage)
        {
            NotSailed?.Invoke(voyage.Fault!);
            Screen.Tell(Core.GameText.Of("id:rw.docks.no-ship", ("place", voyage.City)));
            return false;
        }
        if (ReadyToSail(passage))
        {
            PassHours(Random(0x30) + 0x30);
            if (SailTo(passage))
            {
                // a menu an event on a date came before, and an encounter on the road, belong to the land the party has left
                Core.ModStates.SetInterrupted(State, null);
                Core.ModStates.SetEncounterUnderWay(State, false);
                return true;
            }
        }
        Screen.Tell(Core.GameText.Of("id:rw.docks.no-ship", ("place", PortName(passage))));
        return false;
    }

    /// <summary>The card a mod shows on coming to a place, by its number, in place of the place's own; null: no played mod has any.</summary>
    // Not in the original: the 1.3 mods' arrivals.
    public Func<int, int?>? ArrivalInstead { get; set; }

    /// <summary>The game's card for a party that comes to a town by ship (<see cref="Scripts.ArrivalByBoat"/>).</summary>
    public const int Wharf = 0x5A;

    /// <summary>
    /// The game's card of the night before the ship comes in, when the river pirates find it (<see cref="Scripts.RiverPiratesAtNight"/>).
    /// </summary>
    public const int RiverPirates = 0x11A;

    /// <summary>
    /// The card the party sees as its ship comes in where it is now: a mod's arrival, or the wharf, which the game shows and to which the
    /// arrival's cards lead on. A voyage a mod's card orders (<paramref name="byStory"/>) may end in a town without docks: it shows its gate.
    /// </summary>
    /// <remarks>
    /// The wharf's own card begins with the game's roll of one in five for the river pirates, who come while the boat is still on its way.
    /// Before a mod's arrival that roll is made here, so that the night with the pirates comes first and the arrival after it
    /// (<see cref="ArrivalAfterThePirates"/>); the wharf then makes none. Without an arrival nothing is rolled here.
    /// </remarks>
    // Not in the original: the 1.3 mods' arrivals.
    public int ComesByShip(bool byStory = false)
    {
        const int HasDocks = 18;
        var instead = ArrivalInstead?.Invoke(State.CurrentLocation);
        var wharf = !byStory || HereQuery(HasDocks) != 0;
        Core.ModStates.SetArrivalToCome(State, false);
        Core.ModStates.SetCameByShip(State, instead is not null && wharf);
        if (instead is not null && wharf && Random(PiratesOneIn) == 0)
        {
            Core.ModStates.SetCameByShip(State, false);
            Core.ModStates.SetArrivalToCome(State, true);
            return RiverPirates;
        }
        return instead ?? (wharf ? Wharf : PlacesOwnCard());
    }

    // how often the pirates come: one time in five, as the wharf's card rolls (ArrivalByBoat)
    private const int PiratesOneIn = 5;

    /// <summary>
    /// The party has sailed on from the wharf to the next town, <paramref name="city"/>: a mod's arrival there is the next card, and leads
    /// back to the wharf, where the ship lies by then. As on every way sailed on, no river pirates come. Without an arrival the next card
    /// stays.
    /// </summary>
    // Not in the original: the 1.3 mods' arrivals.
    internal void SailedOnTo(int city)
    {
        var arrival = ArrivalInstead?.Invoke(city);
        Core.ModStates.SetCameByShip(State, arrival is not null);
        Next = arrival ?? Next;
    }

    /// <summary>
    /// Once, when the river pirates came between the ship's voyage and a mod's arrival (<see cref="ComesByShip"/>): the arrival's card, which
    /// the wharf shows now in its own place. Null at any other time, and where no arrival holds any more.
    /// </summary>
    // Not in the original: the 1.3 mods' arrivals.
    internal int? ArrivalAfterThePirates()
    {
        if (!Core.ModStates.ArrivalToCome(State))
        {
            return null;
        }
        Core.ModStates.SetArrivalToCome(State, false);
        var arrival = ArrivalInstead?.Invoke(State.CurrentLocation);
        Core.ModStates.SetCameByShip(State, arrival is not null);
        return arrival;
    }

    /// <summary>
    /// The card the place the party is in shows on arriving, without the mods' arrivals (the wharf, where it came by ship; a city state's, or
    /// its own); the travel map where the party is in none, or where the place is closed.
    /// </summary>
    // Not in the original: a mod card's "arrival" (docs/MODS.md "Where a page leads").
    public int PlacesOwnCard()
    {
        const int TravelMap = 0x0C;
        if (Core.ModStates.EncounterUnderWay(State) || State.Here is not { } here)
        {
            return TravelMap;
        }
        if (Core.ModStates.CameByShip(State))
        {
            return Wharf;
        }
        var card = State.CityStates?.ArrivalCard(State.CurrentLocation) ?? here.ArrivalCard;
        return card == Core.World.NewPlace.Closed ? TravelMap : card;
    }

    /// <summary>
    /// Hears, for the log, which of the game's cards did not run because it needs a place and the party is in none
    /// (<see cref="CardsThatNeedAPlace"/>).
    /// </summary>
    // Not in the original: only a mod's card leads to one so.
    public Action<int>? CardRefused { get; set; }

    /// <summary>Hears why a passage to another land failed, for the log.</summary>
    // Not in the original: the 1.3 mods' second map.
    public Action<Exception>? NotSailed { get; set; }

    /// <summary>Hears of a passage to another land, with the messages of what ended there while the party was away; the player is not shown them.</summary>
    // Not in the original: the 1.3 mods' second map.
    public Action<IReadOnlyList<Core.GameMessage>>? Sailed { get; set; }

    /// <summary>The name of one of the game's own places in the language played, for a party on a mod's map (null: as the game has it).</summary>
    // Not in the original: the 1.3 mods' second map.
    public Func<Core.World.Location, string>? HomePlaceShown { get; set; }

    /// <summary>
    /// An amount in a translation pack's money words (<c>$Money1</c>..<c>$Money5</c>: GameTextIds.MoneyWords), or null (no pack, or
    /// one that does not translate them: Money.ToString, the original's words).
    /// </summary>
    // Not in the original: the 1.1 translations.
    public Func<Darklands.Core.Economy.Money, string?>? PackMoney { get; set; }

    /// <summary>The message shown when a missile weapon is needed: "You need a missile weapon" (the far string the slot 290E:1E5F points at).</summary>
    public const string NeedMissileWeapon = "exe:290E:049A";

    /// <summary>
    /// Opens a shop (R029 21aa): <paramref name="shop"/> is the city's shop slot (−1 a shop of
    /// its own, −2 the pawnshop), <paramref name="categories"/> the item category mask; without
    /// a name the shop slot's own name is shown. The card is shown again afterwards.
    /// </summary>
    // orig: R029+0x21AA (0E76:21AA) draft: the barter screen, then card-run (thunk 09C0:1EA5), whose MEM.LOG query (PartyQueries.CardRunQuery)
    //   is kept for its results; the redraw itself is the card screen's (see OpenItemStore)
    public void Barter(int shop, long categories, string? name = null)
    {
        if (IsShopClosed(shop, categories, name))
        {
            return;
        }
        Screens.Barter(shop, ShopName(shop, name), categories);
        Core.Rules.PartyQueries.CardRunQuery(State);
    }

    /// <summary>
    /// Whether a city state has closed the shop a card opens: the player is told, and the card goes on as after a shop left at once. The
    /// menus grey the way to such a shop (<see cref="CityMenuLines"/>); this is for the cards that reach it another way.
    /// </summary>
    // Not in the original: the 1.3 mods' city states; without one no shop is asked about.
    internal bool IsShopClosed(int shop, long categories, string? name)
    {
        if (State.CityStates is not { } cities
            || !cities.ShopClosed(Darklands.Core.Rules.ShopKinds.ClosableOf(shop, categories, State.CurrentCard), State.CurrentLocation))
        {
            return false;
        }
        Screen.Tell(GameText.Of("id:rw.city.shop-closed", ("name", ShopName(shop, name))));
        return true;
    }

    /// <summary>The name a shop is opened under: the card's, else the shop slot's own name (0..11, the name table R136+0xA70F), else empty.</summary>
    // orig: R029+0x21AA (0E76:21C4..21DD): a null name is replaced by R136+0xA70F[shop] (OriginalWords.ShopNames)
    // C: the original indexes the table with any slot; here only 0..11 are looked up and other slots get "" (as 1.0; the cards that leave
    //   the name null ask for 0..3, 5, 8 and 9).
    private string ShopName(int shop, string? name) =>
        name ?? (shop >= 0 && shop < 12 ? Word(Darklands.Content.Formats.Text.Strings.OriginalWords.ShopNames, shop) : "");

    /// <summary>Camping or lodging (R029 222a): mode 0 at an inn, 1 in the wilderness, 2 other lodging, 3 sleeping rough.</summary>
    // orig: R029+0x222A (0E76:222A): the camp screen (thunk 09C0:1EEB), then card-run (thunk 09C0:1EA5): its MEM.LOG query kept (CardRunQuery)
    public void Camp(int mode)
    {
        Screens.Camp(mode);
        Core.Rules.PartyQueries.CardRunQuery(State);
    }

    /// <summary>The items stored at a location (R029 225c).</summary>
    // orig: R029+0x225C (0E76:225C) draft(fn matched): stash-screen-overlay-entry(location), then card-run(card-title, image-buffer)
    // C: stash-screen does not use its argument (it works on location-now), so the location is not passed on.
    // DIVERGENCE: the card's redraw afterwards (card-run) is the card screen's job here, as for the shop and the camp.
    // C: card-run's MEM.LOG query is kept for its results (PartyQueries.CardRunQuery).
    public void OpenItemStore(int location)
    {
        Screens.ItemStore();
        Core.Rules.PartyQueries.CardRunQuery(State);
    }

    // ---- locations ------------------------------------------------------------------

    /// <summary>Sets the party's standing at a location (R029 19b4), without clamping.</summary>
    public void SetReputation(int location, int value) => Core.Rules.LocationRules.SetReputation(State, location, value);

    // ---- battles started by returning −2..−6 --------------------------------------------

    /// <summary>The battle a card sets up before it returns −2..−6.</summary>
    public Core.Battles.BattleOrders BattleSetup => State.BattleOrders;

    /// <summary>
    /// The result of the last battle (<c>battle-outcome</c>, DS:A893): what the main loop's
    /// battle (a card returning −2..−6) ended with; the battle code sets it.
    /// </summary>
    // C: set by the battle screen when a fight ends; 0 (a victory) before any battle.
    public int LastBattleResult
    {
        get => State.BattleOrders.Result;
        set => State.BattleOrders.Result = value;
    }

    // ---- the party roster (charactr.tmp) ----------------------------------------------

    /// <summary>Told when a member leaves for good, so the roster can forget the character.</summary>
    public Action<int>? RosterLeave { get; set; }

    // ---- game-wide values not in the game state yet --------------------------------------

    /// <summary>
    /// How the party last left the world map (the original's word at DS:A891, saved with the
    /// game): 3 after travelling, 1 after resting; the main loop sets 0 when a card other than
    /// the map runs.
    /// </summary>
    // orig: DS:A891 (GameState.MapLeaveMode)
    public int MapLeaveMode
    {
        get => State.MapLeaveMode;
        set => State.MapLeaveMode = value;
    }

    /// <summary>
    /// The party's standing as a card last read it (<c>reputation-now</c>): city cards set it when the
    /// party arrives and later cards use that value, not the live one (<see cref="ReputationHere"/>).
    /// </summary>
    public int StandingSeen
    {
        get => Extras.StandingSeen;
        set => Extras.StandingSeen = value;
    }

    private sealed class CardExtras
    {

        public int StandingSeen { get; set; }

        public int LastBattleResult { get; set; }
    }

    private static readonly ConditionalWeakTable<GameState, CardExtras> ExtrasOf = [];

    private CardExtras Extras => ExtrasOf.GetValue(State, _ => new CardExtras());
}
