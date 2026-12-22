using Darklands.Core.Rules;

namespace Darklands.Cards;

/// <summary>One option line of a game menu a city state may change (<see cref="CityMenuLines"/>).</summary>
/// <param name="Name">What mod.json calls the line (<c>"hide": ["market"]</c>). Two lines of one name are hidden together.</param>
/// <param name="Lines">Its option numbers on the card (the same in every text the card shows with that menu).</param>
/// <param name="Words">What the line is, in plain words, for the Workshop and its check.</param>
/// <param name="Kept">Why it can never be hidden, or null: it can.</param>
/// <param name="Shop">The kind of shop behind it (<see cref="ShopKinds.Closable"/>): greyed while a state closes that shop. Null: none.</param>
public sealed record CityMenuLine(string Name, int[] Lines, string Words, string? Kept = null, string? Shop = null);

/// <summary>
/// The option lines of the game's menus a city state may hide, card by card, and those it never may (docs/MODS.md "City states").
/// </summary>
/// <remarks>
/// <para>
/// Each card's script and each text block it shows with its menu were read for this table (2026-12-22). A line is kept when hiding it could
/// leave the party with nowhere to go, or keep something of the party's from it:
/// </para>
/// <list type="bullet">
/// <item>every menu keeps one line that is always offered, costs nothing and leads away; in the quarters it is the way to the main street;</item>
/// <item>the main street keeps the gate and the side street, the side street keeps the main street and the wall: from any place of a city
/// the party can walk out of it;</item>
/// <item>the lines to a member held in prison, and the one that gives back what the party left at an inn, are kept: a state must not cost the
/// player a character or his goods.</item>
/// </list>
/// <para>
/// The lines a card lists but never offers (a barracks, jewellers' avenue, the empty numbers) are not named. All the texts a card shows
/// with its menu number their lines alike, so a name means the same line in each of them; a test reads the player's files to check it.
/// </para>
/// </remarks>
// Not in the original: the 1.3 mods' city states.
public static class CityMenuLines
{
    private const string WayOut = "it is the way out of this menu";
    private const string OutOfTheCity = "it is the way out of the city";
    private const string BetweenStreets = "it joins the main street and the side streets, and so the rest of the city to the gate";
    private const string Prisoner = "a member of the party may be held there";
    private const string Goods = "it gives back what the party left here";

    /// <summary>The lines of each menu card, by its number.</summary>
    public static IReadOnlyDictionary<int, IReadOnlyList<CityMenuLine>> OfCard { get; } = new Dictionary<int, IReadOnlyList<CityMenuLine>>
    {
        // the city gate by day: whatever else is hidden, the party can turn back to the city's outskirts
        [0x02] =
        [
            new("toll", [0], "pay the toll"),
            new("talk", [1], "talk to the guards"),
            new("sneak", [2], "sneak in with the crowd"),
            new("potion", [3], "use a potion"),
            new("saint", [4], "call upon a saint"),
            new("fight", [5], "attack the guards"),
            new("leave", [6], "turn back", WayOut),
        ],
        // ... and at night
        [0x03] =
        [
            new("hail", [0], "hail the night watch"),
            new("talk", [1], "talk your way in"),
            new("bribe", [2], "bribe the watchman"),
            new("potion", [3], "use a potion"),
            new("saint", [4], "call upon a saint"),
            new("leave", [5], "turn back", WayOut),
        ],
        [0x06] = MainStreet,
        [0x08] = MainStreet,
        // the side street: its lines 1 and 2 change places at night
        [0x09] = SideStreet(square: 1, fortress: 2),
        [0x0A] = SideStreet(square: 2, fortress: 1),
        [0x12] =
        [
            new("notices", [0], "the posted notices and gossip"),
            new("townHall", [1], "the town hall"),
            new("prison", [2], "the prison", Prisoner),
            new("university", [4], "the university"),
            new("church", [5], "the churches"),
            new("market", [6], "the market"),
            new("mainStreet", [7], "the main street", WayOut),
            new("sideStreet", [8], "a side street"),
        ],
        [0x19] =
        [
            new("notices", [0], "the posted notices"),
            new("townHall", [1], "the town hall"),
            new("prison", [2], "the prison", Prisoner),
            new("university", [4], "the university"),
            new("mainStreet", [5], "the main street", WayOut),
            new("sideStreet", [6], "a side street"),
        ],
        [0x13] =
        [
            new("cathedral", [0], "the cathedral"),
            new("church", [1], "the city's church"),
            new("monastery", [3], "the monastery"),
            new("university", [4], "the university"),
            new("square", [5], "the city square"),
            new("fortress", [6], "the fortress"),
            new("mainStreet", [7], "the main street", WayOut),
            new("sideStreet", [8], "a side street"),
        ],
        [0x14] =
        [
            new("armsMakers", [0], "the arms makers' quarter"),
            new("crafts", [1], "the crafts quarter"),
            new("inn", [2], "the inn"),
            // offered under the Restored rules only
            new("physician", [3], "the physician", Shop: ShopKinds.Physician),
            new("grove", [4], "the grove"),
            new("slums", [5], "the slums"),
            new("mainStreet", [6], "the main street", WayOut),
            new("sideStreet", [7], "a side street"),
            new("wall", [8], "the city wall"),
            new("gate", [9], "a city gate"),
        ],
        // the marketplace: the merchants also give and pay the game's errands, which wait while their line is hidden or closed
        [0x15] =
        [
            new("merchants", [0], "the merchants", Shop: ShopKinds.Merchant),
            new("foreignTraders", [1], "the foreign traders", Shop: ShopKinds.ForeignTrader),
            new("herbalist", [2], "the pharmacists", Shop: ShopKinds.Herbalist),
            new("fugger", [3], "the Fugger bank"),
            new("medici", [4], "the Medici's office"),
            new("hanse", [5], "the Hanse's hall"),
            new("pawnshop", [6], "the pawnshop", Shop: ShopKinds.Pawnshop),
            new("mainStreet", [8], "the main street", WayOut),
            new("sideStreet", [9], "a side street"),
        ],
        // ... shut at night: ways to sneak upstairs. Leaving may be noticed by the watch, but always leads away
        [0x16] =
        [
            new("sneak", [0], "sneak upstairs"),
            new("bribe", [1], "bribe the guards"),
            new("potion", [2], "use a potion"),
            new("saint", [3], "call upon a saint"),
            new("fight", [4], "attack the guards"),
            new("mainStreet", [5], "the main street", WayOut),
            new("sideStreet", [6], "a side street"),
        ],
        [0x17] =
        [
            // the game never offers the arms outfitter's street
            new("armsOutfitter", [0], "Soldiers' street", Shop: ShopKinds.ArmsOutfitter),
            new("blacksmith", [1], "the blacksmiths", Shop: ShopKinds.Blacksmith),
            new("swordsmith", [2], "the swordsmiths", Shop: ShopKinds.Swordsmith),
            new("armourer", [3], "the armourers", Shop: ShopKinds.Armourer),
            new("bowyer", [4], "the bowyers", Shop: ShopKinds.Bowyer),
            new("crafts", [7], "the crafts quarter"),
            new("sideStreet", [8], "a side street"),
            new("mainStreet", [9], "the main street", WayOut),
        ],
        [0x1A] =
        [
            new("physician", [0], "the physician", Shop: ShopKinds.Physician),
            new("alchemist", [1], "the alchemist", Shop: ShopKinds.Alchemist),
            new("artificer", [3], "the artificers", Shop: ShopKinds.Artificer),
            new("clothmaker", [4], "the clothmakers", Shop: ShopKinds.Clothmaker),
            new("armsMakers", [7], "the arms makers' quarter"),
            new("sideStreet", [8], "a side street"),
            new("mainStreet", [9], "the main street", WayOut),
        ],
        [0x1B] =
        [
            new("audience", [0], "ask for an audience"),
            new("service", [1], "ask for work"),
            new("saint", [2], "call upon a saint"),
            new("mainStreet", [8], "the main street", WayOut),
            new("sideStreet", [9], "a side street"),
        ],
        [0x1C] =
        [
            new("mainStreet", [8], "the main street", WayOut),
            new("sideStreet", [9], "a side street"),
        ],
        [0x1D] = Inn,
        [0x1E] = Inn,
        [0x1F] =
        [
            new("ships", [0, 1, 2, 3], "the ships' passages"),
            new("mainStreet", [6], "the main street", WayOut),
            new("sideStreet", [7], "a side street"),
        ],
        [0x20] =
        [
            new("ships", [0], "look at the ships"),
            new("swim", [1, 2], "swim out of the city"),
            new("mainStreet", [3], "the main street", WayOut),
            new("sideStreet", [4], "a side street"),
        ],
        [0x21] = Grove,
        [0x22] = Grove,
        [0x23] =
        [
            new("rest", [0], "rest for an hour"),
            new("rumours", [1], "listen to the rumours"),
            new("shanty", [8], "live in a shanty"),
            new("sideStreet", [9], "a side street", WayOut),
        ],
        [0x2B] =
        [
            new("audience", [0], "ask for an audience"),
            new("service", [1], "ask for work"),
            new("saint", [2], "call upon a saint"),
            new("prisoners", [3, 4], "ask about prisoners, visit them", Prisoner),
            // offered under the Restored rules only
            new("training", [5], "train with the guard"),
            new("square", [8], "the city square", WayOut),
            new("sideStreet", [9], "a side street"),
        ],
        [0x31] =
        [
            new("saints", [0], "learn of saints"),
            new("formulas", [1], "learn of formulas"),
            new("stone", [2], "better the philosopher's stone"),
            new("materials", [3], "buy rare materials"),
            new("teacher", [4], "hire a teacher"),
            new("mainStreet", [8], "the main street", WayOut),
            new("sideStreet", [9], "a side street"),
        ],
        [0x34] =
        [
            new("mass", [0], "attend Mass"),
            new("confession", [1], "go to confession"),
            new("priest", [2], "talk to a priest"),
            new("alms", [3], "give a tenth of the purse"),
            new("sanctuary", [4], "seek sanctuary"),
            new("mainStreet", [5], "the main street", WayOut),
            new("sideStreet", [6], "a side street"),
        ],
        [0x35] =
        [
            new("mass", [0], "attend Mass"),
            new("altarBoy", [1], "talk to the altar boy"),
            new("sanctuary", [2], "seek sanctuary"),
            new("leave", [3], "leave the church", WayOut),
        ],
        [0x36] =
        [
            new("prayers", [0], "pay for prayers"),
            new("tutors", [1], "ask about tutors"),
            new("library", [2], "study in the library"),
            new("healing", [3], "ask for healing"),
            new("sanctuary", [4], "seek sanctuary"),
            new("leave", [8], "leave", WayOut),
        ],
        [0x38] =
        [
            new("prayers", [0], "pay for prayers"),
            new("help", [3], "cry out for help"),
            new("sanctuary", [4], "seek sanctuary"),
            new("leave", [8], "go elsewhere", WayOut),
        ],
        [0x85] =
        [
            new("headman", [0], "talk to the headman"),
            new("church", [1], "the church"),
            new("smithy", [2], "the smithy", Shop: ShopKinds.Blacksmith),
            new("shelter", [3], "shelter for the night"),
            new("saint", [4], "call upon a saint"),
            new("leave", [5], "go on", WayOut),
        ],
        [0xF2] =
        [
            new("gate", [0], "ask to see the lord"),
            new("farmers", [1], "talk to the farmers"),
            new("saint", [2], "call upon a saint"),
            new("wait", [3], "wait until midnight"),
            new("leave", [9], "leave", WayOut),
        ],
        [0xF5] =
        [
            new("gate", [0], "ask to be let in"),
            new("fields", [1], "talk to the people in the fields"),
            new("saint", [2], "call upon a saint"),
            new("leave", [7], "leave", WayOut),
        ],
    };

    private static IReadOnlyList<CityMenuLine> MainStreet =>
    [
        new("square", [0], "the city square"),
        new("fortress", [1], "the fortress"),
        new("market", [2], "the market"),
        new("church", [3], "the churches"),
        new("crafts", [4], "the guilds and alleys"),
        new("inn", [5], "the inn"),
        new("docks", [6], "the docks"),
        new("sideStreet", [7], "a side street", BetweenStreets),
        new("grove", [8], "the grove"),
        new("gate", [9], "a city gate", OutOfTheCity),
    ];

    private static IReadOnlyList<CityMenuLine> SideStreet(int square, int fortress) =>
    [
        new("mainStreet", [0], "the main street", BetweenStreets),
        new("square", [square], "the city square"),
        new("fortress", [fortress], "the fortress"),
        new("market", [3], "the market"),
        new("church", [4], "the churches"),
        new("crafts", [5], "the guilds and alleys"),
        new("docks", [6], "the docks"),
        new("grove", [7], "the grove"),
        new("otherPlaces", [8], "other places you remember"),
        new("wall", [9], "the city wall", OutOfTheCity),
    ];

    private static IReadOnlyList<CityMenuLine> Inn =>
    [
        new("news", [0], "news in the common room"),
        new("meal", [1], "a meal and eight hours' sleep"),
        new("stay", [2], "take rooms and stay"),
        // by day the stablemaster trades; at night his stable is only a text
        new("stables", [3], "the stables", Shop: ShopKinds.Stable),
        new("store", [4], "leave things with the innkeeper"),
        new("recover", [5], "take back things left here", Goods),
        new("party", [6], "change the party"),
        new("mainStreet", [7], "the main street", WayOut),
        new("sideStreet", [8], "a side street"),
    ];

    private static IReadOnlyList<CityMenuLine> Grove =>
    [
        new("hour", [0], "wait an hour"),
        new("bell", [1], "wait three hours"),
        new("night", [2], "wait for the night, or for the morning"),
        new("mainStreet", [8], "the main street", WayOut),
        new("sideStreet", [9], "a side street"),
    ];

    /// <summary>
    /// What the city state on where the party stands does to a card's menu: hides its lines and greys those of the closed shops, in
    /// <paramref name="states"/>, the states the screen is about to show. Only the lines this table names are touched, and none it keeps.
    /// </summary>
    /// <returns>What else the state changes on the menu (its picture, its words), or null.</returns>
    internal static Core.World.CityMenu? Apply(Core.GameState game, int card, OptionState[] states)
    {
        if (game.CityStates is not { } cities || game.CurrentLocation < 0 || !OfCard.TryGetValue(card, out var named))
        {
            return null;
        }
        var menu = cities.MenuAt(card);
        foreach (var line in named.Where(l => l.Kept is null))
        {
            foreach (var k in line.Lines)
            {
                if (menu?.Hidden.Contains(k) == true)
                {
                    states[k] = OptionState.Hidden;
                }
                else if (states[k] == OptionState.Enabled && cities.ShopClosed(line.Shop, game.CurrentLocation))
                {
                    // as the game greys its own closed inn
                    states[k] = OptionState.Shown;
                }
            }
        }
        return menu;
    }
}
