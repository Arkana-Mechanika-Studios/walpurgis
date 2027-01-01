using System.Globalization;
using System.Text.Json.Nodes;
using Darklands.Core.Characters;
using Darklands.Simulation.Mods;
using Darklands.Workshop.RecordsPage;
using Attribute = Darklands.Core.Characters.Attribute;

namespace Darklands.Workshop.CardEditor;

/// <summary>A place whose menu takes a mod's line, picked from chips (<see cref="PlacePick"/>).</summary>
internal sealed record PhrasePlace(string Field, string Way) : HelpPiece;

/// <summary>A box of words in a phrase: an expression, a list of card numbers. <see cref="Tip"/> says what it holds.</summary>
/// <param name="Made">Told the box when it is made (for the buttons that put words in it), or null.</param>
internal sealed record PhraseText(string Field, string Value, string Tip, double Width = 220, Action<Avalonia.Controls.TextBox>? Made = null) : HelpPiece;

/// <summary>
/// The names the phrases show their choices with (CARDS-1): the game's items, saints, formulas, enemy types and cities as the
/// player's own files name them, with the mod's new ones; the mod's declared state values and quests; the mod's sounds. Each
/// option's <see cref="HelpOption.Value"/> is the id mod.json writes (<c>item:58</c>, <c>wayside-shrine:pilgrim-badge</c>).
/// </summary>
internal sealed record PhraseNames(
    IReadOnlyList<HelpOption> Items,
    IReadOnlyList<HelpOption> Saints,
    IReadOnlyList<HelpOption> Formulas,
    IReadOnlyList<HelpOption> Enemies,
    IReadOnlyList<HelpOption> Cities,
    IReadOnlyList<StateName> State,
    IReadOnlyList<QuestName> Quests,
    IReadOnlyList<HelpOption> Sounds)
{
    /// <summary>The villages of the game with a square (where a mod's line on the village square shows), after the cities in the list of places.</summary>
    public IReadOnlyList<HelpOption> Villages { get; init; } = [];

    /// <summary>The mod's events that wait for a card to ask for them (docs/MODS.md "Events on a date"), each said by the card it starts: “The debt falls due”.</summary>
    public IReadOnlyList<HelpOption> Later { get; init; } = [];

    /// <summary>The states the mod declares for cities and villages (docs/MODS.md "City states"), by their titles.</summary>
    public IReadOnlyList<HelpOption> CityStates { get; init; } = [];

    /// <summary>The people the mod declares who may join the party (docs/MODS.md "Companions"), by their names.</summary>
    public IReadOnlyList<HelpOption> Companions { get; init; } = [];

    /// <summary>The mod's own new places (docs/MODS.md "New places"), before the cities in the list of places.</summary>
    public IReadOnlyList<HelpOption> OwnPlaces { get; init; } = [];

    /// <summary>
    /// The mod's own maps with their places (docs/MODS.md "Naming a land and a place"): with one, a place is picked in every land.
    /// </summary>
    public IReadOnlyList<PlaceLand> Maps { get; init; } = [];

    /// <summary>The places a state may last at: the mod's own, the cities and the villages with a square.</summary>
    public IReadOnlyList<HelpOption> StatePlaces => [.. OwnPlaces, .. Cities, .. Villages];

    /// <summary>No names at all (a phrase still reads, its lists hold only what is written).</summary>
    public static readonly PhraseNames None = new([], [], [], [], [], [], [], []);
}

/// <summary>A value the mod declares in its <c>state</c>: its name, its kind (<c>flag</c>, <c>counter</c>, <c>date</c>) and whether it is kept per place.</summary>
internal sealed record StateName(string Name, string Kind, bool PerPlace);

/// <summary>
/// A quest the mod declares: its id, its title (the mod's own words, a $-word of the quest by its name: "A parcel for ‹destination›")
/// and its journal entries' names, in order.
/// </summary>
internal sealed record QuestName(string Id, string Title, IReadOnlyList<string> Entries)
{
    /// <summary>The quest's own $-words (docs/MODS.md "Quest details").</summary>
    public IReadOnlyList<QuestWord> Words { get; init; } = [];

    /// <summary>The $-words it does not have for want of a detail; each one's <see cref="QuestWord.Says"/> is what is missing.</summary>
    public IReadOnlyList<QuestWord> Missing { get; init; } = [];

    /// <summary>It leads somewhere: the party can be at its destination.</summary>
    public bool HasDestination { get; init; }

    /// <summary>It leads to a spot on the travel map, where a card can come up.</summary>
    public bool LeadsToSpot { get; init; }

    /// <summary>It promises a reward a card can pay.</summary>
    public bool HasReward { get; init; }

    /// <summary>Its reward holds an item, so a party with every pack full cannot take it (<c>ifNoRoom</c>).</summary>
    public bool RewardHasItem { get; init; }

    /// <summary>It has a giver, a destination or a reward, so the game remembers where it was given.</summary>
    public bool HasDetails { get; init; }

    /// <summary>Its own deadline in words ("30 days"), used when it is started with none; null: it has none.</summary>
    public string? Deadline { get; init; }
}

/// <summary>
/// One effect of a <c>do</c> as the form lists it: the object it is in (its place in the list; 0 for a <c>do</c> that is one
/// object) and the key that says what it does (a coin, <c>hours</c>, <c>sound</c>, or an action such as <c>giveItem</c>).
/// </summary>
internal sealed record EffectRow(int Object, string Key);

/// <summary>A changed <c>if</c>, <c>do</c> or <c>test</c>: its new JSON (null: the key is taken out), or why the change was refused.</summary>
internal sealed record PhraseChange(JsonNode? Value, string? Refused)
{
    public static PhraseChange No(string why) => new(null, why);
}

/// <summary>
/// The card editor's phrases (CARDS-1, the user's choice of 2026-12-19): a page's or an option's conditions (<c>if</c>), effects
/// (<c>do</c>), test, chance and battle said as sentences with their numbers and names in lists and boxes, as the saints' help is
/// (<see cref="SaintHelpForm"/>): "If [the party's money] [is at least] [50] [groschen]", "Give [1] × [Candle] to [the leader]".
/// Each phrase reads mod.json's own JSON and writes it back, so a hand edit and an edit in the form stay interchangeable, and the
/// game's own check (run as the card changes) judges the result. The raw JSON is shown only in developer mode.
/// </summary>
/// <remarks>
/// <para>A condition is a list of clauses that must all hold. mod.json writes it as an object (<c>{ "groschen": 1, "has": "item:58" }</c>)
/// when the clauses fit one (money, one item, one saint, one formula, one flag, one "not", one member asked), and as an expression
/// joined by <c>and</c> otherwise. An expression is read back clause by clause where each part is one the form knows
/// (<c>fame &gt;= 10</c>, <c>quest.pilgrimage.active</c>, <c>state.blessed</c>); any other part stays a box of its own words.</para>
/// <para>The form's own fields start with "~" (a coin's way, gets or pays; a test's chance as the member's own or a number …): the
/// file writes them as the game's keys.</para>
/// </remarks>
// Not in the original: the Workshop's card editor.
internal static class CardPhrases
{
    /// <summary>The largest step of a standing's change (the game's own cards go up to 50; the mod check's limit).</summary>
    public const int MaxReputationStep = 50;

    /// <summary>The coins, as mod.json names them: 1 florin is 20 groschen, 1 groschen 12 pfennigs.</summary>
    public static readonly IReadOnlyList<string> Coins = ["florins", "groschen", "pfennigs"];

    /// <summary>The keys that go with each action of a <c>do</c> object (ModFolder's own list).</summary>
    public static readonly IReadOnlyDictionary<string, string[]> ActionKeys = new Dictionary<string, string[]>
    {
        ["giveItem"] = ["count", "quality", "to"],
        ["takeItem"] = ["count", "from"],
        ["loseItems"] = [],
        ["keepItems"] = ["percent"],
        ["teachSaint"] = ["to"],
        ["teachFormula"] = ["grade", "to"],
        ["addSkill"] = ["by", "to"],
        ["addAttribute"] = ["by", "to"],
        ["practice"] = ["who", "success"],
        ["injure"] = ["strength", "endurance", "times"],
        ["heal"] = ["attribute", "percent"],
        ["days"] = [],
        ["until"] = [],
        ["reputation"] = ["at"],
        ["fame"] = [],
        ["set"] = ["to", "at", "for"],
        ["clear"] = ["at"],
        ["rejoin"] = [],
        ["dropAway"] = [],
        ["startQuest"] = ["expires", "entry"],
        ["journal"] = ["entry"],
        ["endQuest"] = ["outcome", "entry", "forget"],
        ["payReward"] = [],
        ["later"] = ["in"],
        ["cancelLater"] = [],
        ["cityState"] = ["at", "for"],
        ["endCityState"] = ["at"],
        ["joinParty"] = ["shortName", "for"],
        ["leaveParty"] = ["quietly"],
        ["saintHelps"] = ["to"],
        ["sail"] = ["to"],
    };

    /// <summary>The group of the effects that change a city for a time.</summary>
    public const string CityStateGroup = "A city or village changes";

    /// <summary>The group of the effects that bring a card at a later day.</summary>
    public const string LaterGroup = "Later";

    /// <summary>The kinds of effect "Add an effect ▾" offers, by group, in words.</summary>
    public static readonly IReadOnlyList<(string Group, string Key, string Words)> EffectKinds =
    [
        ("Money and time", "groschen", "The party gets or pays money"),
        ("Money and time", "hours", "Hours pass"),
        ("Money and time", "days", "Whole days pass"),
        ("Money and time", "until", "Time passes until an hour"),
        ("Items", "giveItem", "Give an item"),
        ("Items", "takeItem", "Take an item"),
        ("Items", "loseItems", "A member loses things (the game's \"things lost\")"),
        ("Items", "keepItems", "A member keeps each thing only by chance"),
        ("The members", "addSkill", "Change a skill"),
        ("The members", "addAttribute", "Change an attribute"),
        ("The members", "practice", "Practise a skill"),
        ("The members", "injure", "Wound a member"),
        ("The members", "heal", "Heal a member"),
        ("Saints and formulas", "teachSaint", "Teach a saint"),
        ("The members", "joinParty", "Somebody joins the party for a time"),
        ("The members", "leaveParty", "Somebody a card let join leaves the party"),
        ("Saints and formulas", "teachFormula", "Teach a formula"),
        ("Saints and formulas", "saintHelps", "A saint helps, without a prayer"),
        ("Standing and fame", "reputation", "Standing at a place rises or falls"),
        ("Standing and fame", "fame", "Fame: a prize or a cost"),
        ("Travel", "sail", "The party sails to another land"),
        ("The mod's state", "set", "Set a value of the mod's state"),
        ("The mod's state", "clear", "Clear a value of the mod's state"),
        ("Quests", "startQuest", "Start a quest"),
        ("Quests", "journal", "Move a quest's journal on"),
        ("Quests", "endQuest", "End a quest"),
        ("Quests", "payReward", "Pay the reward of a quest"),
        (LaterGroup, "later", "A card comes some days later"),
        (LaterGroup, "cancelLater", "A card that was to come later no longer comes"),
        (CityStateGroup, "cityState", "A state begins (a siege, a fair, one of your own)"),
        (CityStateGroup, "endCityState", "A state ends"),
        ("After a battle", "rejoin", "The members who left the field come back"),
        ("After a battle", "dropAway", "The members who left the field are lost"),
        ("Sound", "sound", "Play a sound of the mod"),
    ];

    /// <summary>The kinds of clause "Add a condition ▾" offers, in words.</summary>
    public static readonly IReadOnlyList<(string Kind, string Words)> ClauseKinds =
    [
        ("money", "The party has an amount of money (else the choice is greyed)"),
        ("compare", "A number compares: the party's money, fame, a skill, the hour, a value of the mod …"),
        ("place", "The party is at one city or village (on the road: the nearest city)"),
        ("has", "A member carries an item"),
        ("knows", "A member knows a saint"),
        ("knowsFormula", "A member knows a formula"),
        ("flag", "A yes-or-no value of the mod's state is set"),
        ("cityState", "A state of a city or village lasts, or does not"),
        ("quest", "A quest of the mod stands as …"),
        ("questPlace", "The party is at a quest's destination, or where it was given"),
        ("companion", "A companion is with the party (somebody a card let join)"),
        ("is", "It is night, the party is in a city, a festival is near"),
        ("expression", "A formula of your own (an expression)"),
    ];

    /// <summary>The kinds of clause offered in this mod: with a map of its own also the land the party is in.</summary>
    public static IReadOnlyList<(string Kind, string Words)> KindsFor(PhraseNames names) =>
        names.Maps.Count == 0 ? ClauseKinds : [.. ClauseKinds.Take(3), (LandClause, "The party is in one of the lands"), .. ClauseKinds.Skip(3)];

    /// <summary>The kind of the clause that asks in which land the party is: <c>world(northland)</c>.</summary>
    public const string LandClause = "land";

    // ======== effects (do) ========

    /// <summary>The objects of a <c>do</c>: the list's, or the one object (empty when there is none).</summary>
    public static IReadOnlyList<JsonObject> Objects(JsonNode? effects) => effects switch
    {
        JsonArray list => [.. list.Select(e => e as JsonObject ?? [])],
        JsonObject one => [one],
        _ => [],
    };

    /// <summary>The effects of a <c>do</c> in the order the game does them: in each object its coins, its hours, its sound, its action.</summary>
    public static IReadOnlyList<EffectRow> Rows(JsonNode? effects)
    {
        var rows = new List<EffectRow>();
        var objects = Objects(effects);
        for (var i = 0; i < objects.Count; i++)
        {
            var o = objects[i];
            rows.AddRange(Coins.Where(o.ContainsKey).Select(c => new EffectRow(i, c)));
            if (o.ContainsKey("hours"))
            {
                rows.Add(new EffectRow(i, "hours"));
            }
            if (o.ContainsKey("sound"))
            {
                rows.Add(new EffectRow(i, "sound"));
            }
            if (o.Select(p => p.Key).FirstOrDefault(ActionKeys.ContainsKey) is { } action)
            {
                rows.Add(new EffectRow(i, action));
            }
        }
        return rows;
    }

    /// <summary>The sentence of one effect: its words and boxes (<see cref="ChangeEffect"/> takes their fields back).</summary>
    public static IReadOnlyList<HelpPiece> EffectPieces(JsonNode? effects, EffectRow row, PhraseNames names)
    {
        var o = Objects(effects).ElementAtOrDefault(row.Object) ?? [];
        HelpWords W(string text) => new(text);
        HelpNumber Num(string field, int fallback, (int, int)? limit) => new(field, Int(o[field]) ?? fallback, limit);
        HelpChoice Pick(string field, IReadOnlyList<HelpOption> options, string? fallback = null) =>
            Choice(field, options, Str(o[field]) ?? fallback ?? (options.Count > 0 ? options[0].Value : ""));
        switch (row.Key)
        {
            case "florins" or "groschen" or "pfennigs":
                var amount = Int(o[row.Key]) ?? 0;
                return [W("The party"), Choice("~way:" + row.Key, [new("gets", "gets"), new("pays", "pays")], amount < 0 ? "pays" : "gets"),
                    new HelpNumber("~amount:" + row.Key, Math.Abs(amount), (0, 99999)), Choice("~coin:" + row.Key, [.. Coins.Select(c => new HelpOption(c, c))], row.Key)];
            case "hours":
                return [Num("hours", 1, (0, Darklands.Simulation.Mods.ModFolder.MaxHours)), W("hours pass")];
            case "sound":
                return [W("Play"), Pick("sound", names.Sounds)];
            case "days":
                return [Num("days", 1, (1, 30)), W("whole days pass")];
            case "until":
                return [W("Time passes until"), Choice("until", [.. Enumerable.Range(0, 24).Select(h => new HelpOption(N(h), HourWords(h)))], N(Int(o["until"]) ?? 6))];
            case "giveItem":
                return [W("Give"), Num("count", 1, (1, 99)), W("×"), Pick("giveItem", names.Items), W("to"), .. Who(o, "to", OneOrParty),
                    .. o.ContainsKey("quality") ? [W("of quality"), Num("quality", 1, (1, 99))] : Array.Empty<HelpPiece>()];
            case "takeItem":
                return [W("Take"), Num("count", 1, (1, 99)), W("×"), Pick("takeItem", names.Items), W("from"), .. Who(o, "from", AnyOne)];
            case "loseItems":
                return [.. Who(o, "loseItems", OneOrParty), W("loses things, as the game's \"things lost\" (the party: also the purse)")];
            case "keepItems":
                return [.. Who(o, "keepItems", OneOrParty), W("keeps each thing with a chance of"), Num("percent", 50, (0, 100)), W("in 100")];
            case "teachSaint":
                return [W("Teach the saint"), Pick("teachSaint", names.Saints), W("to"), .. Who(o, "to", OneOrParty)];
            case "teachFormula":
                return [W("Teach the formula"), Pick("teachFormula", names.Formulas), W("to"), .. Who(o, "to", OneOrParty),
                    .. o.ContainsKey("grade") || IsNewId(Str(o["teachFormula"])) ? [W("grade"), Num("grade", 1, (1, 3))] : Array.Empty<HelpPiece>()];
            case "addSkill":
                return [W("Change"), Pick("addSkill", Skills), W("of"), .. Who(o, "to", OneOrParty), W("by"), Num("by", 1, (-99, 99))];
            case "addAttribute":
                return [W("Change"), Pick("addAttribute", Attributes), W("of"), .. Who(o, "to", OneOrParty), W("by"), Num("by", 1, (-99, 99))];
            case "practice":
                return [.. Who(o, "who", OneOrParty), W("practises"), Pick("practice", Skills), W("as after a"),
                    Choice("success", [new("true", "success"), new("false", "failure")], o["success"] is JsonValue s && s.TryGetValue<bool>(out var ok) && !ok ? "false" : "true")];
            case "injure":
                return [W("Wound"), .. Who(o, "injure", OneOrParty), W(": at least"), Num("strength", 0, (0, 99)), W("Strength and"), Num("endurance", 0, (0, 99)),
                    W("Endurance lost, more by"), Num("times", 10, (1, 100))];
            case "heal":
                return [W("Heal"), .. Who(o, "heal", OneOrParty), W(":"), Num("percent", 50, (1, 100)), W("% of the"), Pick("attribute", Attributes, nameof(Attribute.Endurance)), W("lacking")];
            case "reputation":
                var (low, high) = Pair(o["reputation"]) ?? (1, 3);
                return [W("Standing"), Choice("~way:reputation", [new("rises", "rises"), new("falls", "falls")], low < 0 ? "falls" : "rises"), W("by"),
                    new HelpRange("~range:reputation", Math.Abs(low), Math.Abs(high), (1, MaxReputationStep)),
                    names.Maps.Count == 0 ? Pick("at", [new("here", "here (on the road: at the nearest city)"), .. names.OwnPlaces, .. names.Cities], "here")
                        // (the game changes the standing only in the land the party is in)
                        : new PhraseSpot("at", [new("here", "here (on the road: at the nearest city)"), .. names.OwnPlaces, .. names.Cities], [], Str(o["at"]) ?? "here")
                        {
                            Note = "The standing changes only in the land the party is in. On a map say “here”; a place of the game's lands counts only while the party is there.",
                        }];
            case "fame":
                return [W("Fame:"), Choice("fame", FameSizes, N(Int(o["fame"]) ?? 1))];
            case "set":
                return SetPieces(o, names);
            case "clear":
                return [W("Clear"), Pick("clear", [.. names.State.Select(s => new HelpOption(s.Name, $"“{s.Name}”"))]), W("(back to its default)"), .. PlacePieces(o, names)];
            case "startQuest":
                return QuestPieces(o, names, "startQuest");
            case "journal":
                return QuestPieces(o, names, "journal");
            case "endQuest":
                return QuestPieces(o, names, "endQuest");
            case "payReward":
                return [W("Pay the reward of the quest"), Pick("payReward", QuestsWith(names, q => q.HasReward)), W("(only once)")];
            case "later":
                var hours = Int((o["in"] as JsonObject)?["hours"]);
                return [W("The card"), Pick("later", names.Later), W("comes"), new HelpNumber("~in", hours ?? Int((o["in"] as JsonObject)?["days"]) ?? 7, hours is null ? (1, 365) : (1, 8760)),
                    Choice("~inUnit", [new("days", "days"), new("hours", "hours")], hours is null ? "days" : "hours"), W("later")];
            case "cancelLater":
                return [W("The card"), Pick("cancelLater", names.Later), W("no longer comes")];
            case "cityState":
                return [W("The state"), Pick("cityState", names.CityStates), W("begins at"), .. StatePlaces(o, names), .. ForPieces(o, "until a card ends it")];
            case "endCityState":
                return [W("The state"), Pick("endCityState", names.CityStates), W("ends"), .. StatePlaces(o, names)];
            case "joinParty":
                // one the mod declares, or somebody by a full name (and the short one the party's list shows)
                var joins = Str(o["joinParty"]) ?? "";
                return [.. names.Companions.Any(c => c.Value == joins) ? [Pick("joinParty", names.Companions)]
                        : new HelpPiece[] { new PhraseText("joinParty", joins, "The full name of who joins the party, at most 24 letters, as “Dietmar of Ulm”."), W("(for short"),
                            new PhraseText("shortName", Str(o["shortName"]) ?? "", "The name the party's list shows, at most 10 letters; empty: the first letters of the full one.", 110), W(")") },
                    W("joins the party"), .. ForPieces(o, "until a card sends him away")];
            case "leaveParty":
                var everybody = o["leaveParty"] is JsonValue all && all.TryGetValue<bool>(out _);
                return [Choice("leaveParty", [.. names.Companions, new(Everybody, "everybody the mod's cards let join")], everybody ? Everybody : Str(o["leaveParty"]) ?? ""),
                    W("leaves the party"), Choice("quietly", [new("false", "with the game's farewell"), new("true", "without a word of farewell")],
                        o["quietly"] is JsonValue q && q.TryGetValue<bool>(out var quiet) && quiet ? "true" : "false")];
            case "sail":
                return SailPieces(o, names);
            case "saintHelps":
                return [.. o["saintHelps"] is JsonArray ? [W("A saint's help written in mod.json")] : new HelpPiece[] { W("The help of"), Pick("saintHelps", names.Saints) },
                    W("comes to"), .. Who(o, "to", OneMember), W("(nothing is prayed)")];
            case "rejoin":
                return [W("The members who left the field come back")];
            case "dropAway":
                return [W("The members who left the field are lost for good")];
            default:
                return [W(row.Key)];
        }
    }

    // "Set [“visits”] [up by] [1]", "Set [“blessed”] to [yes] for [30] days"
    private static IReadOnlyList<HelpPiece> SetPieces(JsonObject o, PhraseNames names)
    {
        var name = Str(o["set"]) ?? "";
        var value = names.State.FirstOrDefault(s => s.Name == name);
        var pieces = new List<HelpPiece>
        {
            new HelpWords("Set"),
            Choice("set", [.. names.State.Select(s => new HelpOption(s.Name, $"“{s.Name}”"))], name),
        };
        var to = o["to"];
        if (value?.Kind == "flag" || to is JsonValue b && b.TryGetValue<bool>(out _))
        {
            pieces.Add(new HelpWords("to"));
            pieces.Add(Choice("to", [new("true", "yes"), new("false", "no")], to is JsonValue t && t.TryGetValue<bool>(out var yes) && !yes ? "false" : "true"));
        }
        else
        {
            var (way, number) = SetWay(name, to);
            pieces.Add(Choice("~setWay", [new("to", "to"), new("up", "up by"), new("down", "down by"), new("today", "to today"), new("formula", "to the formula")], way));
            if (way is "to" or "up" or "down")
            {
                pieces.Add(new HelpNumber("~setNumber", number, (-999999, 999999)));
            }
            else if (way == "formula")
            {
                pieces.Add(new PhraseText("to", Str(to) ?? "", "An expression that gives a whole number (docs/MODS.md, Expressions), as state.visits * 2. Press Enter."));
            }
        }
        pieces.AddRange(ForPieces(o, "for good"));
        pieces.AddRange(PlacePieces(o, names));
        return pieces;
    }

    // "for [30] [days]", or the words for no end
    private static IReadOnlyList<HelpPiece> ForPieces(JsonObject o, string noEnd)
    {
        if (o["for"] is not JsonObject time)
        {
            return [Choice("~forUnit", [new("", noEnd), new("days", "for a number of days"), new("hours", "for a number of hours")], "")];
        }
        var days = Int(time["days"]);
        return [new HelpWords("for"), new HelpNumber("~for", days ?? Int(time["hours"]) ?? 1, days is not null ? (1, 365) : (1, 8760)),
            Choice("~forUnit", [new("days", "days"), new("hours", "hours"), new("", noEnd)], days is not null ? "days" : "hours")];
    }

    // "The party sails to [The Northland] and lands in [the town the ships sail to]": two lists. A mod without a map may sail to another
    // mod's, whose code is typed
    private static IReadOnlyList<HelpPiece> SailPieces(JsonObject o, PhraseNames names)
    {
        var (sail, to) = (Str(o["sail"]) ?? "", Str(o["to"]) ?? "");
        HelpWords ends = new("(the card ends)");
        if (names.Maps.Count == 0)
        {
            return [new HelpWords("The party sails to"), new PhraseText("sail", sail, "The land: “home”, the game's own, or a map of the mod by its id, as “northland”.", 110),
                new HelpWords("to the town"), new PhraseText("to", to, "The town it comes to by its id, as “isle”; empty: where the ships sail to.", 110), ends];
        }
        var land = names.Maps.FirstOrDefault(m => sail == m.Id || sail == $"{m.Mod}:{m.Id}");
        var where = Choice("sail", [new(PlaceLand.Home, "the game's own lands"), .. names.Maps.Select(m => new HelpOption(m.Id, m.Name))], land?.Id ?? sail);
        // (where no ships of the map's own sail, the check refuses a voyage that names no town)
        HelpOption byShip = new("", land is { ShipsCome: false } ? "(choose the town)" : "the town the ships sail to");
        return land is null && sail != PlaceLand.Home
            // a map of another mod: its towns are not known here
            ? [new HelpWords("The party sails to"), where, new HelpWords("to the town"), new PhraseText("to", to, "The town it comes to by its id; empty: where the ships sail to.", 110), ends]
            : [new HelpWords("The party sails to"), where, new HelpWords("and lands in"),
                Choice("to", land is null ? [byShip, .. names.Cities] : land.ShipsCome || to.Length == 0 ? [byShip, .. land.Towns] : land.Towns, to), ends];
    }

    /// <summary>Whether a <c>do</c> sails to another land: the last thing its card does.</summary>
    public static bool Sails(JsonNode? effects) => Objects(effects).Any(o => o.ContainsKey("sail"));

    // the choice "everybody" of a leaveParty, which the file writes as true
    private const string Everybody = "true";

    /// <summary>The field of the place number <c>n</c> of a city state's effect: <c>~place:0</c>; one after the last adds a place.</summary>
    internal const string PlaceField = "~place:";

    // "[here]", or "[Ulm] and [Augsburg] [and also at …]": the places a state begins or ends at
    private static IEnumerable<HelpPiece> StatePlaces(JsonObject o, PhraseNames names)
    {
        var places = PlacesOf(o);
        HelpOption here = new("here", "here (on the road: the nearest city)");
        HelpOption[] everywhere = o.ContainsKey("endCityState") ? [new("everywhere", "everywhere it lasts")] : [];
        for (var i = 0; i < places.Count; i++)
        {
            if (i > 0)
            {
                yield return new HelpWords("and");
            }
            // one of several can be taken out again
            HelpOption[] takenOut = places.Count > 1 ? [new(NotThere, "(not this one)")] : [];
            yield return Place(PlaceField + N(i), [.. takenOut, here, .. everywhere, .. names.StatePlaces], places[i], names);
        }
        if (places[0] != "everywhere")
        {
            yield return names.Maps.Count == 0 ? Choice(PlaceField + N(places.Count), [new("", "and also …"), .. names.StatePlaces], "")
                : new PhraseSpot(PlaceField + N(places.Count), names.StatePlaces, names.Maps, "") { Prompt = "and also …", Needed = false };
        }
    }

    // a place in a sentence: the list there is, or, in a mod with a map, the button that opens the places of every land. The words that are
    // no place ("here") stand first among home's
    private static HelpPiece Place(string field, IReadOnlyList<HelpOption> home, string selected, PhraseNames names) =>
        names.Maps.Count == 0 ? Choice(field, home, selected) : new PhraseSpot(field, home, names.Maps, selected);

    // the value that takes a place out of the list
    private const string NotThere = "~none";

    // the places a state's effect names, at least one
    private static List<string> PlacesOf(JsonObject o) => o["at"] switch
    {
        JsonArray { Count: > 0 } list => [.. list.Select(p => Str(p) ?? "")],
        { } one when Str(one) is { Length: > 0 } place => [place],
        _ => ["here"],
    };

    // a place of the effect changed, added after the last, or taken out; "everywhere" stands alone
    private static void SetStatePlace(JsonObject o, int index, string place)
    {
        var places = PlacesOf(o);
        if (place == NotThere)
        {
            places.RemoveAt(index);
        }
        else if (index < places.Count)
        {
            places[index] = place;
        }
        else
        {
            places.Add(place);
        }
        places = place == "everywhere" ? [place] : [.. places.Distinct()];
        o.Remove("at");
        if (places is not ["here"])
        {
            o["at"] = places is [var only] ? only : new JsonArray([.. places.Select(p => JsonValue.Create(p))]);
        }
    }

    // a set's value in the form's words: to a number, up or down by one, to today, or a formula of the modder's own
    private static (string Way, int Number) SetWay(string name, JsonNode? to)
    {
        if (Int(to) is { } n)
        {
            return ("to", n);
        }
        var text = (Str(to) ?? "").Replace(" ", "", StringComparison.Ordinal);
        if (text == "today")
        {
            return ("today", 0);
        }
        var self = "state." + name;
        if (text.StartsWith(self + "+", StringComparison.Ordinal) && int.TryParse(text[(self.Length + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var up))
        {
            return ("up", up);
        }
        if (text.StartsWith(self + "-", StringComparison.Ordinal) && int.TryParse(text[(self.Length + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var down))
        {
            return ("down", down);
        }
        return ("formula", 0);
    }

    // "at [here ▾]" for a value kept per place (a value of the whole game has no place)
    private static IEnumerable<HelpPiece> PlacePieces(JsonObject o, PhraseNames names)
    {
        var name = Str(o["set"]) ?? Str(o["clear"]);
        if (names.State.FirstOrDefault(s => s.Name == name) is { PerPlace: true } || o.ContainsKey("at"))
        {
            yield return new HelpWords("at");
            yield return Place("at", [new("here", "here (on the road: the nearest city)"), .. names.OwnPlaces, .. names.Cities], Str(o["at"]) ?? "here", names);
        }
    }

    // the quests that have what a phrase needs (a reward to pay, a destination), by title
    private static IReadOnlyList<HelpOption> QuestsWith(PhraseNames names, Func<QuestName, bool> has) =>
        [.. names.Quests.Where(has).Select(q => new HelpOption(q.Id, $"“{q.Title}”"))];

    // a quest's effects: started (its entry, its deadline), its journal moved on, ended (done, failed or forgotten)
    private static IReadOnlyList<HelpPiece> QuestPieces(JsonObject o, PhraseNames names, string key)
    {
        var id = Str(o[key]) ?? "";
        var quest = names.Quests.FirstOrDefault(q => q.Id == id);
        var quests = Choice(key, [.. names.Quests.Select(q => new HelpOption(q.Id, $"“{q.Title}”"))], id);
        IReadOnlyList<HelpOption> entries = [.. (quest?.Entries ?? []).Select(e => new HelpOption(e, $"“{e}”"))];
        switch (key)
        {
            case "startQuest":
                var expires = o["expires"] as JsonObject;
                var days = Int(expires?["days"]);
                // without a deadline of its own, the effect gives the quest the one of the quest's form, if it has one
                var without = quest?.Deadline is { } own ? $"with the quest's own deadline ({own})" : "with no deadline";
                return
                [
                    new HelpWords("Start the quest"), quests, new HelpWords("at the journal entry"),
                    Choice("entry", entries, Str(o["entry"]) ?? entries.FirstOrDefault()?.Value ?? ""),
                    .. expires is null
                        ? [Choice("~expiresUnit", [new("", without), new("days", "with a deadline in days"), new("hours", "with a deadline in hours")], "")]
                        : new HelpPiece[]
                        {
                            new HelpWords("to be done within"), new HelpNumber("~expires", days ?? Int(expires["hours"]) ?? 1, days is not null ? (1, 365) : (1, 8760)),
                            Choice("~expiresUnit", [new("", quest?.Deadline is null ? "(no deadline)" : $"({without})"), new("days", "days"), new("hours", "hours")], days is not null ? "days" : "hours"),
                        },
                ];
            case "journal":
                return [new HelpWords("The journal of"), quests, new HelpWords("moves on to"), Choice("entry", entries, Str(o["entry"]) ?? entries.FirstOrDefault()?.Value ?? "")];
            default:
                var forget = o["forget"] is JsonValue f && f.TryGetValue<bool>(out var gone) && gone;
                var outcome = forget ? "forget" : Str(o["outcome"]) ?? "done";
                return
                [
                    new HelpWords("End the quest"), quests, new HelpWords("as"),
                    Choice("~outcome", [new("done", "done"), new("failed", "failed"), new("forget", "forgotten (it may start again)")], outcome),
                    .. forget ? Array.Empty<HelpPiece>() : [new HelpWords("its journal at"), Choice("entry", [new("", "the entry it is at"), .. entries], Str(o["entry"]) ?? "")],
                ];
        }
    }

    /// <summary>
    /// The <c>do</c> with one field of effect <paramref name="row"/> set (a number, a word; null takes the field out), the fields that
    /// hang on it put right. Refused when the value cannot be written so.
    /// </summary>
    public static PhraseChange ChangeEffect(JsonNode? effects, EffectRow row, string field, JsonNode? value, PhraseNames? names = null)
    {
        names ??= PhraseNames.None;
        var objects = Objects(effects).Select(o => (JsonObject)o.DeepClone()).ToList();
        if (row.Object < 0 || row.Object >= objects.Count)
        {
            return PhraseChange.No("There is no such effect.");
        }
        var o = objects[row.Object];
        var key = row.Key;
        if (field.StartsWith("~way:", StringComparison.Ordinal) && Coins.Contains(key))
        {
            var amount = Math.Abs(Int(o[key]) ?? 0);
            o[key] = Str(value) == "pays" ? -amount : amount;
        }
        else if (field.StartsWith("~amount:", StringComparison.Ordinal))
        {
            var sign = (Int(o[key]) ?? 0) < 0 ? -1 : 1;
            o[key] = sign * Math.Abs(Int(value) ?? 0);
        }
        else if (field.StartsWith("~coin:", StringComparison.Ordinal))
        {
            var coin = Str(value) ?? key;
            if (coin != key)
            {
                if (o.ContainsKey(coin))
                {
                    return PhraseChange.No($"This effect already pays or gives {coin}: change that amount instead.");
                }
                Rename(o, key, coin);
            }
        }
        else if (field == "~way:reputation" || field == "~range:reputation")
        {
            var (low, high) = Pair(o["reputation"]) ?? (1, 3);
            var falls = low < 0;
            if (field == "~way:reputation")
            {
                falls = Str(value) == "falls";
            }
            else if (value is JsonArray range)
            {
                (low, high) = (Math.Abs((int)range[0]!), Math.Abs((int)range[1]!));
            }
            (low, high) = (Math.Abs(low), Math.Abs(high));
            if (low > high)
            {
                (low, high) = (high, low);
            }
            o["reputation"] = falls ? new JsonArray(-low, -high) : new JsonArray(low, high);
        }
        else if (field == "~setWay" || field == "~setNumber")
        {
            var name = Str(o["set"]) ?? "";
            var (way, number) = SetWay(name, o["to"]);
            if (field == "~setWay")
            {
                way = Str(value) ?? way;
                number = way is "up" or "down" ? Math.Max(1, Math.Abs(number)) : number;
            }
            else
            {
                number = Int(value) ?? number;
            }
            o["to"] = way switch
            {
                "up" => $"state.{name} + {N(number)}",
                "down" => $"state.{name} - {N(number)}",
                "today" => "today",
                "formula" => Str(o["to"]) is { } kept && !kept.StartsWith("state." + name, StringComparison.Ordinal) && kept != "today" ? kept : $"state.{name} + 1",
                _ => number,
            };
        }
        else if (field is "~for" or "~forUnit")
        {
            Deadline(o, "for", field == "~for" ? Int(value) : null, field == "~forUnit" ? Str(value) : null);
        }
        else if (field.StartsWith(PlaceField, StringComparison.Ordinal) && int.TryParse(field[PlaceField.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var nth))
        {
            // "and also …" left as it is adds nothing
            if (Str(value) is { Length: > 0 } place)
            {
                SetStatePlace(o, nth, place);
            }
        }
        else if (field is "~expires" or "~expiresUnit")
        {
            Deadline(o, "expires", field == "~expires" ? Int(value) : null, field == "~expiresUnit" ? Str(value) : null);
        }
        else if (field is "~in" or "~inUnit")
        {
            Deadline(o, "in", field == "~in" ? Int(value) : null, field == "~inUnit" ? Str(value) : null);
        }
        else if (field == "~outcome")
        {
            o.Remove("forget");
            o.Remove("outcome");
            if (Str(value) == "forget")
            {
                o.Remove("entry");
                o["forget"] = true;
            }
            else
            {
                o["outcome"] = Str(value) ?? "done";
            }
        }
        else if (IsWhoSkill(field, out var whoField))
        {
            var kept = Str(o[whoField]) ?? "best:Religion";
            o[whoField] = kept[..(kept.IndexOf(':', StringComparison.Ordinal) + 1)] + Str(value);
        }
        else
        {
            SetField(o, key, field, value, names);
        }
        return new PhraseChange(Pack(objects), null);
    }

    // a key's value put, or taken out: an empty word for a field that is not the action's own, or the default member
    private static void SetField(JsonObject o, string key, string field, JsonNode? value, PhraseNames names)
    {
        var word = Str(value);
        if (word is "best:" or "worst:")
        {
            value = word + nameof(Skill.Religion);
        }
        if (field is "set" or "clear" && word is not null && Str(o[field]) != word)
        {
            // another value: a set's "to" made to fit its kind (a flag's yes, a counter one up, a date today), its place kept only
            //   for a value kept per place
            var declared = names.State.FirstOrDefault(s => s.Name == word);
            o[field] = word;
            if (field == "set")
            {
                o["to"] = declared?.Kind switch
                {
                    "flag" => true,
                    "date" => "today",
                    _ => $"state.{word} + 1",
                };
            }
            if (declared is { PerPlace: false })
            {
                o.Remove("at");
            }
            return;
        }
        if (field is "startQuest" or "journal" or "endQuest" && word is not null && Str(o[field]) != word)
        {
            // another quest: the entry named must be one of its own
            o[field] = word;
            o.Remove("entry");
            if (field == "journal" && names.Quests.FirstOrDefault(q => q.Id == word) is { Entries.Count: > 0 } quest)
            {
                o["entry"] = quest.Entries[^1];
            }
            return;
        }
        if (field == "sail" && names.Maps.Count > 0 && word is not null)
        {
            // another land has other towns; where no ships of its own sail, the party must be told where it lands
            o["sail"] = word;
            o.Remove("to");
            if (names.Maps.FirstOrDefault(m => m.Id == word)?.TownToName is { } town)
            {
                o["to"] = town;
            }
            return;
        }
        if (field == "until" && word is not null && int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out var hour))
        {
            value = hour;
        }
        if (field == "fame" && word is not null && int.TryParse(word, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var size))
        {
            value = size;
        }
        if (field == "leaveParty" && word == Everybody)
        {
            o[field] = true;
            return;
        }
        if (field == "quietly")
        {
            o.Remove(field);
            if (word == "true")
            {
                o[field] = true;
            }
            return;
        }
        if (field is "to" && key == "set" && word is "true" or "false")
        {
            value = word == "true";
        }
        if (field == "success")
        {
            if (word == "true")
            {
                o.Remove("success");
                return;
            }
            value = false;
        }
        if (value is null || word is { Length: 0 } && field != key || field is "to" or "from" or "who" && word == "leader" && key != "set"
            || field == "at" && word == "here")
        {
            o.Remove(field);
            return;
        }
        o[field] = key != "set" && field is "to" or "from" or "who" or "loseItems" or "keepItems" or "injure" or "heal" ? AsMember(value) : value.DeepClone();
        if (field == "teachFormula" && !IsNewId(word))
        {
            o.Remove("grade");
        }
        else if (field == "teachFormula" && !o.ContainsKey("grade"))
        {
            o["grade"] = 1;
        }
    }

    // a "for" or "expires": { "days": N } or { "hours": N }, its number or its unit changed ("" takes it out)
    private static void Deadline(JsonObject o, string key, int? number, string? unit)
    {
        var now = o[key] as JsonObject;
        var days = Int(now?["days"]);
        var count = number ?? days ?? Int(now?["hours"]) ?? 7;
        unit ??= days is not null || now is null ? "days" : "hours";
        if (unit.Length == 0)
        {
            o.Remove(key);
            return;
        }
        o[key] = new JsonObject { [unit] = Math.Max(1, count) };
    }

    /// <summary>
    /// The <c>do</c> with an effect of kind <paramref name="key"/> added at its end, made so the game reads it (an item the first of
    /// the list, a value the first the mod declares …). Refused when the mod has nothing to name (no state value, no quest).
    /// </summary>
    /// <param name="named">The thing the effect names, or null: the first of the mod's.</param>
    public static PhraseChange AddEffect(JsonNode? effects, string key, PhraseNames names, string? named = null)
    {
        JsonObject? added = key switch
        {
            "groschen" => new JsonObject { ["groschen"] = 1 },
            "hours" => new JsonObject { ["hours"] = 1 },
            "days" => new JsonObject { ["days"] = 1 },
            "until" => new JsonObject { ["until"] = 6 },
            "sound" when names.Sounds.Count > 0 => new JsonObject { ["sound"] = names.Sounds[0].Value },
            // no item chosen for the modder: the sentence says "Choose an item…" until one is, and Check reports it (trip 7)
            "giveItem" or "takeItem" => new JsonObject { [key] = "" },
            "loseItems" => new JsonObject { ["loseItems"] = "leader" },
            "keepItems" => new JsonObject { ["keepItems"] = "leader", ["percent"] = 50 },
            "teachSaint" when names.Saints.Count > 0 => new JsonObject { ["teachSaint"] = names.Saints[0].Value },
            "teachFormula" when names.Formulas.Count > 0 => IsNewId(names.Formulas[0].Value)
                ? new JsonObject { ["teachFormula"] = names.Formulas[0].Value, ["grade"] = 1 } : new JsonObject { ["teachFormula"] = names.Formulas[0].Value },
            "addSkill" => new JsonObject { ["addSkill"] = nameof(Skill.Religion), ["by"] = 1 },
            "addAttribute" => new JsonObject { ["addAttribute"] = nameof(Attribute.Strength), ["by"] = 1 },
            "practice" => new JsonObject { ["practice"] = nameof(Skill.Religion) },
            "injure" => new JsonObject { ["injure"] = "leader", ["endurance"] = 1 },
            "heal" => new JsonObject { ["heal"] = "leader", ["percent"] = 50 },
            "reputation" => new JsonObject { ["reputation"] = new JsonArray(1, 3) },
            "fame" => new JsonObject { ["fame"] = 1 },
            "set" when names.State.Count > 0 => names.State[0].Kind switch
            {
                "flag" => new JsonObject { ["set"] = names.State[0].Name, ["to"] = true },
                "date" => new JsonObject { ["set"] = names.State[0].Name, ["to"] = "today" },
                _ => new JsonObject { ["set"] = names.State[0].Name, ["to"] = $"state.{names.State[0].Name} + 1" },
            },
            "clear" when names.State.Count > 0 => new JsonObject { ["clear"] = names.State[0].Name },
            "startQuest" when names.Quests.Count > 0 => new JsonObject { ["startQuest"] = names.Quests[0].Id },
            "journal" when names.Quests.Count > 0 && names.Quests[0].Entries.Count > 0 => new JsonObject { ["journal"] = names.Quests[0].Id, ["entry"] = names.Quests[0].Entries[^1] },
            "endQuest" when names.Quests.Count > 0 => new JsonObject { ["endQuest"] = names.Quests[0].Id, ["outcome"] = "done" },
            "payReward" when names.Quests.FirstOrDefault(q => q.HasReward) is { } paid => new JsonObject { ["payReward"] = paid.Id },
            "later" when names.Later.Count > 0 => new JsonObject { ["later"] = named ?? names.Later[0].Value, ["in"] = new JsonObject { ["days"] = 7 } },
            "cancelLater" when names.Later.Count > 0 => new JsonObject { ["cancelLater"] = named ?? names.Later[0].Value },
            "cityState" when names.CityStates.Count > 0 => new JsonObject { ["cityState"] = names.CityStates[0].Value, ["for"] = new JsonObject { ["days"] = 30 } },
            "endCityState" when names.CityStates.Count > 0 => new JsonObject { ["endCityState"] = names.CityStates[0].Value },
            // one of the mod's companions, or a name to be written over
            "joinParty" => names.Companions.Count > 0 ? new JsonObject { ["joinParty"] = names.Companions[0].Value, ["for"] = new JsonObject { ["days"] = 30 } }
                : new JsonObject { ["joinParty"] = "Dietmar of Ulm", ["shortName"] = "Dietmar", ["for"] = new JsonObject { ["days"] = 30 } },
            "leaveParty" => new JsonObject { ["leaveParty"] = true },
            "sail" => names.Maps.FirstOrDefault() is { } map
                ? map.TownToName is { } town ? new JsonObject { ["sail"] = map.Id, ["to"] = town } : new JsonObject { ["sail"] = map.Id }
                : new JsonObject { ["sail"] = PlaceLand.Home },
            "saintHelps" when names.Saints.Count > 0 => new JsonObject { ["saintHelps"] = names.Saints[0].Value },
            "rejoin" => new JsonObject { ["rejoin"] = true },
            "dropAway" => new JsonObject { ["dropAway"] = true },
            _ => null,
        };
        if (added is null)
        {
            return PhraseChange.No(key switch
            {
                "set" or "clear" => "The mod declares no value of its own state yet: make one first (the list's “a new value…”, or Story › Quests and state).",
                "startQuest" or "journal" or "endQuest" => "The mod declares no quest yet: make one first (Story › Quests and state).",
                "payReward" => "No quest of the mod promises a reward yet: give it one first (Story › Quests and state, the quest's Reward).",
                "later" or "cancelLater" => "No card of the mod waits to come later yet: choose “Another card comes some days later…” in the same list first.",
                "cityState" or "endCityState" => NoCityState,
                "sound" => "The mod has no sound yet: put an .ogg or .wav file in its sound folder (Pictures and sounds).",
                _ => "There is nothing to name for that effect.",
            });
        }
        var objects = Objects(effects).Select(o => (JsonObject)o.DeepClone()).ToList();
        if (objects.Count >= 20)
        {
            return PhraseChange.No("A page or a choice does at most 20 things.");
        }
        if (key == "sail" && Sails(effects))
        {
            return PhraseChange.No("The party sails already: that is the last thing the card does.");
        }
        // (what is added comes before a voyage, which is the last thing the card does)
        objects.Insert(objects.FindIndex(o => o.ContainsKey("sail")) is >= 0 and var voyage ? voyage : objects.Count, added);
        return new PhraseChange(Pack(objects), null);
    }

    private const string NoCityState = "The mod has no state for cities yet: make one first (Story › City states).";

    /// <summary>The <c>do</c> without effect <paramref name="row"/> (an object left empty goes; a <c>do</c> left empty is taken out).</summary>
    public static PhraseChange RemoveEffect(JsonNode? effects, EffectRow row)
    {
        var objects = Objects(effects).Select(o => (JsonObject)o.DeepClone()).ToList();
        if (row.Object < 0 || row.Object >= objects.Count)
        {
            return PhraseChange.No("There is no such effect.");
        }
        var o = objects[row.Object];
        o.Remove(row.Key);
        foreach (var with in ActionKeys.GetValueOrDefault(row.Key, []))
        {
            o.Remove(with);
        }
        if (!o.Any(p => p.Key != "//"))
        {
            objects.RemoveAt(row.Object);
        }
        return new PhraseChange(Pack(objects), null);
    }

    /// <summary>
    /// The <c>do</c> with effect <paramref name="row"/> moved to place <paramref name="to"/> of the rows (the order the game does
    /// them): the objects split one effect each first, which keeps their order (an object does its coins, hours, sound, action).
    /// </summary>
    public static PhraseChange MoveEffect(JsonNode? effects, EffectRow row, int to)
    {
        var rows = Rows(effects);
        var from = rows.ToList().IndexOf(row);
        if (from < 0 || to < 0 || to >= rows.Count)
        {
            return PhraseChange.No("The effect cannot go there.");
        }
        var objects = Objects(effects);
        var split = rows.Select(r =>
        {
            var source = objects[r.Object];
            var one = new JsonObject { [r.Key] = source[r.Key]?.DeepClone() };
            foreach (var with in ActionKeys.GetValueOrDefault(r.Key, []).Where(source.ContainsKey))
            {
                one[with] = source[with]?.DeepClone();
            }
            return one;
        }).ToList();
        var moved = split[from];
        split.RemoveAt(from);
        split.Insert(to, moved);
        if (split.SkipLast(1).Any(o => o.ContainsKey("sail")))
        {
            return PhraseChange.No("The voyage is the last thing the card does: nothing can come after it.");
        }
        return new PhraseChange(Pack(split), null);
    }

    /// <summary>
    /// Whether a <c>do</c> needs room the party may not have: a <c>giveItem</c>, a <c>payReward</c> whose quest promises an item, or a
    /// <c>joinParty</c>. Only then may its page or choice have an <c>ifNoRoom</c> (docs/MODS.md "Items and saints").
    /// </summary>
    public static bool NeedsRoom(JsonNode? effects, IReadOnlyList<QuestName>? quests) =>
        (effects switch { JsonArray list => list.OfType<JsonObject>(), JsonObject one => [one], _ => [] })
        .Any(o => o.ContainsKey("giveItem") || o.ContainsKey("joinParty") || Str(o["payReward"]) is { } paid && quests?.Any(q => q.Id == paid && q.RewardHasItem) == true);

    // a "do" as mod.json writes it: none, one object, or a list
    private static JsonNode? Pack(List<JsonObject> objects) => objects.Count switch
    {
        0 => null,
        1 => objects[0],
        _ => new JsonArray([.. objects.Cast<JsonNode>()]),
    };

    // ======== conditions (if) ========

    /// <summary>
    /// The clauses of an <c>if</c>, each an object of the form's own (its <c>kind</c> and fields): <c>money</c>, <c>has</c>,
    /// <c>knows</c>, <c>knowsFormula</c>, <c>flag</c>, <c>quest</c>, <c>is</c>, <c>compare</c>, <c>expression</c>.
    /// </summary>
    // the mark of a clause read from an "if" written as a formula
    private const string FromFormula = "~formula";

    public static List<JsonObject> Clauses(JsonNode? condition)
    {
        var clauses = new List<JsonObject>();
        switch (condition)
        {
            case JsonValue v when v.TryGetValue<string>(out var text):
                // each marked as read from a formula, so a change writes the condition back as one (the modder's way kept)
                foreach (var part in AndParts(text))
                {
                    var clause = ExpressionClause(part);
                    clause[FromFormula] = true;
                    clauses.Add(clause);
                }
                break;
            case JsonObject o:
                var who = Str(o["who"]) ?? "leader";
                if (o["//"] is { } comment)
                {
                    clauses.Add(new JsonObject { ["kind"] = "comment", ["text"] = comment.DeepClone() });
                }
                foreach (var coin in Coins.Where(o.ContainsKey))
                {
                    clauses.Add(new JsonObject { ["kind"] = "money", ["coin"] = coin, ["amount"] = Int(o[coin]) ?? 1 });
                }
                clauses.AddRange(TestClauses(o, who, negate: false));
                if (o["not"] is JsonObject not)
                {
                    clauses.AddRange(TestClauses(not, Str(not["who"]) ?? "leader", negate: true));
                }
                break;
            case null:
                break;
            default:
                clauses.Add(new JsonObject { ["kind"] = "expression", ["text"] = condition.ToJsonString() });
                break;
        }
        return clauses;
    }

    // the tests of an "if" object (or of its "not")
    private static IEnumerable<JsonObject> TestClauses(JsonObject o, string who, bool negate)
    {
        if (o["has"] is { } item)
        {
            var clause = new JsonObject { ["kind"] = "has", ["who"] = who, ["item"] = item.DeepClone(), ["negate"] = negate };
            if (o["count"] is { } count)
            {
                clause["count"] = count.DeepClone();
            }
            if (o["quality"] is { } quality)
            {
                clause["quality"] = quality.DeepClone();
            }
            yield return clause;
        }
        if (o["knows"] is { } saint)
        {
            yield return new JsonObject { ["kind"] = "knows", ["who"] = who, ["saint"] = saint.DeepClone(), ["negate"] = negate };
        }
        if (o["knowsFormula"] is { } formula)
        {
            var clause = new JsonObject { ["kind"] = "knowsFormula", ["who"] = who, ["formula"] = formula.DeepClone(), ["negate"] = negate };
            if (o["grade"] is { } grade)
            {
                clause["grade"] = grade.DeepClone();
            }
            yield return clause;
        }
        if (o["state"] is { } flag)
        {
            var clause = new JsonObject { ["kind"] = "flag", ["name"] = flag.DeepClone(), ["negate"] = negate };
            if (o["at"] is { } at)
            {
                clause["at"] = at.DeepClone();
            }
            yield return clause;
        }
    }

    /// <summary>
    /// An <c>if</c> written from its clauses: none takes it out; as an object when they fit one, else as an expression joined by
    /// <c>and</c>. Refused when they fit neither (a formula known, or an item's quality, beside a comparison).
    /// </summary>
    public static PhraseChange WriteCondition(IReadOnlyList<JsonObject> clauses)
    {
        var real = clauses.Where(c => Str(c["kind"]) != "comment").ToList();
        if (real.Count == 0)
        {
            return new PhraseChange(null, null);
        }
        // a condition written as a formula stays one when it can; else the simple form when the clauses fit it
        var formula = real.Any(c => Bool(c[FromFormula])) && real.All(c => AsExpression(c) is not null);
        if (!formula && AsObject(clauses) is { } written)
        {
            return new PhraseChange(written, null);
        }
        var parts = new List<string>();
        foreach (var clause in real)
        {
            if (AsExpression(clause) is not { } part)
            {
                return PhraseChange.No(Str(clause["kind"]) == "knowsFormula"
                    ? "A formula known can only be asked with money, an item, a saint and a flag (the simple form): take out what else is asked (a comparison, a land), or ask it on a page of its own before."
                    : "An item's quality can only be asked with money, a saint and a flag (the simple form): take out what else is asked (a comparison, a land), or ask it on a page of its own before.");
            }
            // a formula alone needs no brackets round its "or"
            parts.Add(real.Count == 1 && Str(clause["kind"]) == "expression" ? Str(clause["text"])! : part);
        }
        var text = string.Join(" and ", parts);
        return text.Length > CardExpression.MaxLength
            ? PhraseChange.No($"The condition is too long for the game ({N(CardExpression.MaxLength)} characters as a formula): ask a part of it on a page before.")
            : new PhraseChange(JsonValue.Create(text), null);
    }

    // the clauses as an "if" object, or null when they do not fit one
    private static JsonObject? AsObject(IReadOnlyList<JsonObject> clauses)
    {
        var tests = new[] { "has", "knows", "knowsFormula", "flag" };
        if (clauses.Any(c => Str(c["kind"]) is not ("comment" or "money") && !tests.Contains(Str(c["kind"]))))
        {
            return null;
        }
        var plain = clauses.Where(c => tests.Contains(Str(c["kind"])) && !Bool(c["negate"])).ToList();
        var negated = clauses.Where(c => tests.Contains(Str(c["kind"])) && Bool(c["negate"])).ToList();
        if (negated.Count > 1 || plain.GroupBy(c => Str(c["kind"])).Any(g => g.Count() > 1)
            || clauses.Where(c => Str(c["kind"]) == "money").GroupBy(c => Str(c["coin"])).Any(g => g.Count() > 1)
            || plain.Where(c => Str(c["kind"]) != "flag").Select(c => Str(c["who"]) ?? "leader").Distinct().Count() > 1)
        {
            return null;
        }
        var o = new JsonObject();
        foreach (var c in clauses.Where(c => Str(c["kind"]) == "comment"))
        {
            o["//"] = c["text"]?.DeepClone();
        }
        foreach (var c in clauses.Where(c => Str(c["kind"]) == "money"))
        {
            o[Str(c["coin"]) ?? "groschen"] = Int(c["amount"]) ?? 1;
        }
        PutTests(o, plain);
        if (negated.Count == 1)
        {
            var not = new JsonObject();
            PutTests(not, negated);
            o["not"] = not;
        }
        return o;
    }

    private static void PutTests(JsonObject o, List<JsonObject> clauses)
    {
        string? who = null;
        foreach (var c in clauses)
        {
            switch (Str(c["kind"]))
            {
                case "has":
                    o["has"] = c["item"]?.DeepClone();
                    if (c["count"] is { } count && Int(count) != 1)
                    {
                        o["count"] = count.DeepClone();
                    }
                    if (c["quality"] is { } quality)
                    {
                        o["quality"] = quality.DeepClone();
                    }
                    who = Str(c["who"]);
                    break;
                case "knows":
                    o["knows"] = c["saint"]?.DeepClone();
                    who = Str(c["who"]);
                    break;
                case "knowsFormula":
                    o["knowsFormula"] = c["formula"]?.DeepClone();
                    if (c["grade"] is { } grade)
                    {
                        o["grade"] = grade.DeepClone();
                    }
                    who = Str(c["who"]);
                    break;
                case "flag":
                    o["state"] = c["name"]?.DeepClone();
                    if (c["at"] is { } at)
                    {
                        o["at"] = at.DeepClone();
                    }
                    break;
            }
        }
        if (who is not null and not "leader")
        {
            o["who"] = AsMember(who);
        }
    }

    // one clause as a part of an expression, or null when an expression cannot say it
    private static string? AsExpression(JsonObject c)
    {
        var not = Bool(c["negate"]) ? "not " : "";
        switch (Str(c["kind"]))
        {
            case "money":
                return $"money >= {N((Int(c["amount"]) ?? 1) * Rate(Str(c["coin"])))}";
            case "has":
                if (c.ContainsKey("quality"))
                {
                    return null;
                }
                var count = Int(c["count"]) ?? 1;
                return count > 1 ? $"{not}count({Member(c["who"])}, {Str(c["item"])}) >= {N(count)}" : $"{not}has({Member(c["who"])}, {Str(c["item"])})";
            case "knows":
                return $"{not}knows({Member(c["who"])}, {Str(c["saint"])})";
            case "flag":
                return $"{not}state.{Str(c["name"])}" + (Str(c["at"]) is { } at && at != "here" ? $"({at})" : "");
            case "quest":
                var status = Str(c["status"]) ?? "active";
                return status.StartsWith('!') ? $"not quest.{Str(c["quest"])}.{status[1..]}" : $"quest.{Str(c["quest"])}.{status}";
            case "questPlace":
                return $"{not}quest.{Str(c["quest"])}.{Str(c["where"]) ?? "atDestination"}";
            case "place":
                return $"{not}at({Str(c["at"])})";
            case LandClause:
                var lands = LandsOf(c).Select(l => $"world({l})").ToList();
                return not + (lands.Count == 1 ? lands[0] : $"({string.Join(" or ", lands)})");
            case "companion":
                return not + (Str(c["who"]) is { Length: > 0 } who && who != Everybody ? $"companion({who})" : "companion");
            case "is":
                var what = Str(c["what"]) ?? "night";
                return what.StartsWith('!') ? "not " + what[1..] : what;
            case "compare":
                return $"{Subject(c)} {Str(c["op"]) ?? ">="} {N(CompareValue(c))}";
            case "expression":
                // a part with an "or" in brackets, so the "and" around it still means all of them
                return Str(c["text"]) is { Length: > 0 } text
                    ? (text.Contains(" or ", StringComparison.Ordinal) && !(text.StartsWith('(') && text.EndsWith(')')) ? $"({text})" : text)
                    : null;
            default:
                return null;
        }
    }

    // a comparison's subject as the expression writes it
    private static string Subject(JsonObject c)
    {
        var subject = Str(c["subject"]) ?? "fame";
        return subject switch
        {
            "skill" => $"skill({Member(c["who"])}, {Str(c["what"]) ?? nameof(Skill.Religion)})",
            "attr" => $"attr({Member(c["who"])}, {Str(c["what"]) ?? nameof(Attribute.Strength)})",
            StandingAt => $"reputation({Str(c["at"])})",
            _ when subject.StartsWith("state:", StringComparison.Ordinal) => "state." + subject[6..] + (Str(c["at"]) is { } at && at != "here" ? $"({at})" : ""),
            _ when subject.StartsWith("since:", StringComparison.Ordinal) => "today - state." + subject[6..],
            _ when subject.StartsWith("daysLeft:", StringComparison.Ordinal) => $"quest.{subject[9..]}.daysLeft",
            _ => subject,
        };
    }

    // the number a comparison writes (money in pfennigs: its unit's rate)
    private static int CompareValue(JsonObject c) => (Int(c["value"]) ?? 0) * (Str(c["subject"]) == "money" ? Rate(Str(c["unit"])) : 1);

    private static int Rate(string? coin) => coin switch
    {
        "florins" => 240,
        "groschen" => 12,
        _ => 1,
    };

    // a member as an expression names one: leader, anyone, chosen, member(2), best(Religion)
    private static string Member(JsonNode? who)
    {
        var w = Str(who) ?? "leader";
        return w switch
        {
            "leader" or "anyone" or "chosen" or "party" => w == "party" ? "anyone" : w,
            _ when w.StartsWith("best:", StringComparison.Ordinal) => $"best({w[5..]})",
            _ when w.StartsWith("worst:", StringComparison.Ordinal) => $"worst({w[6..]})",
            _ => $"member({w})",
        };
    }

    // a member named in an expression, as the object form's "who" writes it
    private static string WhoOf(string member)
    {
        member = member.Trim();
        if (System.Text.RegularExpressions.Regex.Match(member, @"^(best|worst|member)\((\w+)\)$") is { Success: true } m)
        {
            return m.Groups[1].Value == "member" ? m.Groups[2].Value : $"{m.Groups[1].Value}:{m.Groups[2].Value}";
        }
        return member;
    }

    // an expression cut at each "and" outside brackets; one with an "or" outside brackets is kept whole
    private static List<string> AndParts(string text)
    {
        var parts = new List<string>();
        var depth = 0;
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            depth += text[i] == '(' ? 1 : text[i] == ')' ? -1 : 0;
            if (depth == 0 && string.CompareOrdinal(text, i, " or ", 0, 4) == 0)
            {
                return [text.Trim()];
            }
            if (depth == 0 && string.CompareOrdinal(text, i, " and ", 0, 5) == 0)
            {
                parts.Add(text[start..i].Trim());
                start = i + 5;
            }
        }
        parts.Add(text[start..].Trim());
        return parts.Where(p => p.Length > 0).ToList();
    }

    private const string MemberPattern = @"(leader|anyone|chosen|member\(\d\)|best\(\w+\)|worst\(\w+\))";

    // a mod's new place by its id, "old-mill:mill", or a place of a map, "northland:isle", "other-mod:northland:isle"
    private const string OwnPlacePattern = @"[a-z0-9][\w-]*(?::[a-z0-9][a-z0-9-]*){1,2}";

    // a place of any land
    private const string PlacePattern = @"city:\d+|place:\d+|" + OwnPlacePattern;

    // one land, "world(northland)", and several of them, "(world(home) or world(northland))"
    private const string LandPattern = @"world\(\s*([a-z0-9][\w:-]*)\s*\)";

    // one part of an expression as a clause the form knows, else as its own words
    private static JsonObject ExpressionClause(string part)
    {
        var negate = false;
        var text = part;
        if (text.StartsWith("not ", StringComparison.Ordinal))
        {
            negate = true;
            text = text[4..].Trim();
        }
        System.Text.RegularExpressions.Match M(string pattern) => System.Text.RegularExpressions.Regex.Match(text, "^" + pattern + "$");
        // (a "not" before several lands without brackets is the first one's alone)
        if (LandsIn(text) is { Count: > 0 } lands && (!negate || lands.Count == 1 || text.StartsWith('(')))
        {
            return new JsonObject { ["kind"] = LandClause, ["lands"] = string.Join(' ', lands), ["negate"] = negate };
        }
        if (M(@"state\.(\w+)(?:\((here|" + PlacePattern + @")\))?") is { Success: true } flag)
        {
            var clause = new JsonObject { ["kind"] = "flag", ["name"] = flag.Groups[1].Value, ["negate"] = negate };
            if (flag.Groups[2].Success)
            {
                clause["at"] = flag.Groups[2].Value;
            }
            return clause;
        }
        if (M(@"quest\.(\w+)\.(active|started|done|failed|expired)") is { Success: true } quest)
        {
            return new JsonObject { ["kind"] = "quest", ["quest"] = quest.Groups[1].Value, ["status"] = (negate ? "!" : "") + quest.Groups[2].Value };
        }
        if (M(@"quest\.(\w+)\.(atDestination|atGiver)") is { Success: true } questPlace)
        {
            return new JsonObject { ["kind"] = "questPlace", ["quest"] = questPlace.Groups[1].Value, ["where"] = questPlace.Groups[2].Value, ["negate"] = negate };
        }
        if (M(@"at\((" + PlacePattern + @")\)") is { Success: true } place)
        {
            return new JsonObject { ["kind"] = "place", ["at"] = place.Groups[1].Value, ["negate"] = negate };
        }
        if (M(@"companion(?:\(\s*([a-zA-Z]\w*)\s*\))?") is { Success: true } companion)
        {
            return new JsonObject { ["kind"] = "companion", ["who"] = companion.Groups[1].Success ? companion.Groups[1].Value : Everybody, ["negate"] = negate };
        }
        if (M("(night|inCity|festival)") is { Success: true } state)
        {
            return new JsonObject { ["kind"] = "is", ["what"] = (negate ? "!" : "") + state.Groups[1].Value };
        }
        if (M(@"has\(" + MemberPattern + @",\s*([\w:-]+)\)") is { Success: true } has)
        {
            return new JsonObject { ["kind"] = "has", ["who"] = WhoOf(has.Groups[1].Value), ["item"] = has.Groups[2].Value, ["negate"] = negate };
        }
        if (M(@"knows\(" + MemberPattern + @",\s*([\w:-]+)\)") is { Success: true } knows)
        {
            return new JsonObject { ["kind"] = "knows", ["who"] = WhoOf(knows.Groups[1].Value), ["saint"] = knows.Groups[2].Value, ["negate"] = negate };
        }
        if (!negate && M(@"count\(" + MemberPattern + @",\s*([\w:-]+)\)\s*>=\s*(\d+)") is { Success: true } count)
        {
            return new JsonObject { ["kind"] = "has", ["who"] = WhoOf(count.Groups[1].Value), ["item"] = count.Groups[2].Value, ["count"] = int.Parse(count.Groups[3].Value, CultureInfo.InvariantCulture), ["negate"] = false };
        }
        if (!negate && M(@"(.+?)\s*(>=|<=|==|!=|>|<)\s*(-?\d+)") is { Success: true } compare && CompareSubject(compare.Groups[1].Value.Trim()) is { } subject)
        {
            var value = int.Parse(compare.Groups[3].Value, CultureInfo.InvariantCulture);
            subject["kind"] = "compare";
            subject["op"] = compare.Groups[2].Value;
            if (Str(subject["subject"]) == "money")
            {
                var unit = value % 240 == 0 && value != 0 ? "florins" : value % 12 == 0 && value != 0 ? "groschen" : "pfennigs";
                subject["unit"] = unit;
                value /= Rate(unit);
            }
            subject["value"] = value;
            return subject;
        }
        return new JsonObject { ["kind"] = "expression", ["text"] = part };
    }

    // the lands a part of an expression asks for, one or several joined by "or", or null: it asks something else
    private static List<string>? LandsIn(string text)
    {
        if (text.StartsWith('(') && text.EndsWith(')'))
        {
            text = text[1..^1].Trim();
        }
        var parts = text.Split(" or ").Select(p => System.Text.RegularExpressions.Regex.Match(p.Trim(), "^" + LandPattern + "$")).ToList();
        return parts.All(p => p.Success) ? [.. parts.Select(p => p.Groups[1].Value).Distinct()] : null;
    }

    /// <summary>The lands a clause of the kind <see cref="LandClause"/> names.</summary>
    public static IReadOnlyList<string> LandsOf(JsonObject clause) => (Str(clause["lands"]) ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

    // the subject of a comparison the form knows, as the clause's fields, or null
    private static JsonObject? CompareSubject(string text)
    {
        System.Text.RegularExpressions.Match M(string pattern) => System.Text.RegularExpressions.Regex.Match(text, "^" + pattern + "$");
        if (Subjects.Any(s => s.Value == text))
        {
            return new JsonObject { ["subject"] = text };
        }
        if (M(@"state\.(\w+)(?:\((" + PlacePattern + @")\))?") is { Success: true } state)
        {
            return Placed(new JsonObject { ["subject"] = "state:" + state.Groups[1].Value }, state.Groups[2]);
        }
        if (M(@"reputation\((" + PlacePattern + @")\)") is { Success: true } standing)
        {
            return Placed(new JsonObject { ["subject"] = StandingAt }, standing.Groups[1]);
        }
        if (M(@"today\s*-\s*state\.(\w+)") is { Success: true } since)
        {
            return new JsonObject { ["subject"] = "since:" + since.Groups[1].Value };
        }
        if (M(@"quest\.(\w+)\.daysLeft") is { Success: true } left)
        {
            return new JsonObject { ["subject"] = "daysLeft:" + left.Groups[1].Value };
        }
        if (M(@"(skill|attr)\(" + MemberPattern + @",\s*(\w+)\)") is { Success: true } measure)
        {
            return new JsonObject { ["subject"] = measure.Groups[1].Value, ["who"] = WhoOf(measure.Groups[2].Value), ["what"] = measure.Groups[3].Value };
        }
        return null;
    }

    // a clause's fields with the place that was named, if one was
    private static JsonObject Placed(JsonObject clause, System.Text.RegularExpressions.Group place)
    {
        if (place.Success)
        {
            clause["at"] = place.Value;
        }
        return clause;
    }

    // the subject "the standing at", with the place in "at"
    private const string StandingAt = "reputationAt";

    /// <summary>The subjects of a comparison that need no name of the mod's, in words.</summary>
    public static readonly IReadOnlyList<HelpOption> Subjects =
    [
        new("money", "the party's money"),
        new("fame", "the party's fame"),
        new("skill", "the skill of"),
        new("attr", "the attribute of"),
        new("size", "the number of members present"),
        new("reputation", "the standing here"),
        new("lore", "the party's lore rating (1 to 10)"),
        new("hour", "the hour (0 to 23)"),
        new("month", "the month"),
        new("difficulty", "the difficulty (0 Basic to 2 Expert)"),
    ];

    private static readonly IReadOnlyList<HelpOption> Ops =
    [
        new(">=", "is at least"), new("<=", "is at most"), new(">", "is more than"), new("<", "is less than"), new("==", "is"), new("!=", "is not"),
    ];

    /// <summary>The sentence of a clause (the first one reads "If …", the others "and …").</summary>
    public static IReadOnlyList<HelpPiece> ClausePieces(JsonObject c, bool first, PhraseNames names)
    {
        var lead = new HelpWords(first ? "If" : "and");
        var negate = Bool(c["negate"]);
        HelpChoice Yes(string yes, string no) => Choice("~negate", [new("false", yes), new("true", no)], negate ? "true" : "false");
        switch (Str(c["kind"]))
        {
            case "money":
                return [lead, new HelpWords("the party has at least"), new HelpNumber("amount", Int(c["amount"]) ?? 1, (1, 99999)),
                    Choice("coin", [.. Coins.Select(x => new HelpOption(x, x))], Str(c["coin"]) ?? "groschen")];
            case "has":
                return [lead, .. Who(c, "who", AnyOne), Yes("carries", "does not carry"), new HelpNumber("count", Int(c["count"]) ?? 1, (1, 99)), new HelpWords("×"),
                    Choice("item", names.Items, Str(c["item"]) ?? ""),
                    .. c.ContainsKey("quality") ? [new HelpWords("of quality at least"), new HelpNumber("quality", Int(c["quality"]) ?? 1, (1, 99))] : Array.Empty<HelpPiece>()];
            case "knows":
                return [lead, .. Who(c, "who", AnyOne), Yes("knows", "does not know"), new HelpWords("the saint"), Choice("saint", names.Saints, Str(c["saint"]) ?? "")];
            case "knowsFormula":
                return [lead, .. Who(c, "who", AnyOne), Yes("knows", "does not know"), new HelpWords("the formula"), Choice("formula", names.Formulas, Str(c["formula"]) ?? ""),
                    .. c.ContainsKey("grade") ? [new HelpWords("grade"), new HelpNumber("grade", Int(c["grade"]) ?? 1, (1, 3))] : Array.Empty<HelpPiece>()];
            case "flag":
                var name = Str(c["name"]) ?? "";
                // a city state is asked like a yes or no of its place, in its own words
                if (names.CityStates.Any(s => s.Value == name))
                {
                    return [lead, new HelpWords("the state"), Choice("name", names.CityStates, name), Yes("lasts", "does not last"), new HelpWords("at"),
                        Place("at", [new("here", "here (on the road: the nearest city)"), .. names.StatePlaces], Str(c["at"]) ?? "here", names)];
                }
                return [lead, Choice("name", [.. names.State.Where(s => s.Kind == "flag" || s.Name == name).Select(s => new HelpOption(s.Name, $"“{s.Name}”"))], name), Yes("is yes", "is no"),
                    .. names.State.FirstOrDefault(s => s.Name == name) is { PerPlace: true } || c.ContainsKey("at")
                        ? [new HelpWords("at"), Place("at", [new("here", "here"), .. names.OwnPlaces, .. names.Cities], Str(c["at"]) ?? "here", names)] : Array.Empty<HelpPiece>()];
            case "quest":
                return [lead, new HelpWords("the quest"), Choice("quest", [.. names.Quests.Select(q => new HelpOption(q.Id, $"“{q.Title}”"))], Str(c["quest"]) ?? ""),
                    Choice("status", QuestStatuses, Str(c["status"]) ?? "active")];
            case "questPlace":
                var where = Str(c["where"]) ?? "atDestination";
                return [lead, new HelpWords("the party"), Yes("is", "is not"),
                    Choice("where", [new("atDestination", "at the destination"), new("atGiver", "in the place where it was given")], where), new HelpWords("of the quest"),
                    Choice("quest", QuestsWith(names, q => where == "atGiver" ? q.HasDetails : q.HasDestination), Str(c["quest"]) ?? "")];
            case "place":
                return [lead, new HelpWords("the party"), Yes("is at", "is not at"), Place("at", names.StatePlaces, Str(c["at"]) ?? "", names)];
            case LandClause:
                return [lead, new HelpWords("the party"), Yes("is in", "is not in"), Choice("lands", LandChoices(names, Str(c["lands"]) ?? ""), Str(c["lands"]) ?? "")];
            case "companion":
                // the mod's companions by name, one by one; those joined under a typed name only count among "somebody"
                var asked = Str(c["who"]) ?? Everybody;
                List<HelpOption> people = [new(Everybody, "somebody the mod let join"), .. names.Companions];
                if (people.All(p => p.Value != asked))
                {
                    people.Add(new(asked, $"“{asked}”, whom the mod does not describe"));
                }
                return [lead, Choice("who", people, asked), Yes("is with the party", "is not with the party")];
            case "is":
                return [lead, Choice("what", IsWords, Str(c["what"]) ?? "night")];
            case "compare":
                var subject = Str(c["subject"]) ?? "fame";
                IReadOnlyList<HelpOption> subjects = [.. Subjects,
                    .. names.Maps.Count > 0 || subject == StandingAt ? [new HelpOption(StandingAt, "the standing at")] : Array.Empty<HelpOption>(),
                    .. names.State.Where(s => s.Kind != "flag").Select(s => new HelpOption((s.Kind == "date" ? "since:" : "state:") + s.Name, s.Kind == "date" ? $"the days since “{s.Name}”" : $"“{s.Name}”")),
                    .. names.Quests.Select(q => new HelpOption("daysLeft:" + q.Id, $"the days left in “{q.Title}”"))];
                var pieces = new List<HelpPiece> { lead, Choice("subject", subjects, subject) };
                if (subject is "skill" or "attr")
                {
                    pieces.Add(Choice("what", subject == "skill" ? Skills : Attributes, Str(c["what"]) ?? (subject == "skill" ? nameof(Skill.Religion) : nameof(Attribute.Strength))));
                    pieces.Add(new HelpWords("of"));
                    pieces.AddRange(Who(c, "who", ExpressionMembers));
                }
                if (subject == StandingAt)
                {
                    pieces.Add(Place("at", names.StatePlaces, Str(c["at"]) ?? "", names));
                }
                else if (c.ContainsKey("at") || names.Maps.Count > 0 && names.State.Any(s => s.PerPlace && subject == "state:" + s.Name))
                {
                    pieces.Add(new HelpWords("at"));
                    pieces.Add(Place("at", [new("here", "here"), .. names.OwnPlaces, .. names.Cities], Str(c["at"]) ?? "here", names));
                }
                pieces.Add(Choice("op", Ops, Str(c["op"]) ?? ">="));
                pieces.Add(new HelpNumber("value", Int(c["value"]) ?? 0, null));
                if (subject == "money")
                {
                    pieces.Add(Choice("unit", [.. Coins.Select(x => new HelpOption(x, x))], Str(c["unit"]) ?? "groschen"));
                }
                return pieces;
            default:
                return [lead, new HelpWords("the formula"), new PhraseText("text", Str(c["text"]) ?? "",
                    "An expression that says yes or no (docs/MODS.md, Expressions), as fame >= 100 or skill(leader, Religion) > 30. Press Enter.", 300)];
        }
    }

    // the lands to choose from: the game's own, each map, and the several the clause names now
    private static List<HelpOption> LandChoices(PhraseNames names, string now)
    {
        string Name(string land) => land == PlaceLand.Home ? "the game's lands" : names.Maps.FirstOrDefault(m => land == m.Id || land == $"{m.Mod}:{m.Id}")?.Name ?? land;
        List<HelpOption> choices = [new(PlaceLand.Home, Name(PlaceLand.Home)), .. names.Maps.Select(m => new HelpOption(m.Id, m.Name))];
        if (now.Length > 0 && choices.All(c => c.Value != now))
        {
            choices.Add(new(now, string.Join(" or ", now.Split(' ').Select(Name))));
        }
        return choices;
    }

    private static readonly IReadOnlyList<HelpOption> QuestStatuses =
    [
        new("active", "is under way"), new("started", "has been started"), new("done", "is done"), new("failed", "has failed"),
        new("expired", "is past its deadline"), new("!started", "has not been started"), new("!active", "is not under way"),
    ];

    private static readonly IReadOnlyList<HelpOption> IsWords =
    [
        new("night", "it is night"), new("!night", "it is day"), new("inCity", "the party is in a city"), new("!inCity", "the party is not in a city"),
        new("festival", "the city's festival is within 14 days"), new("!festival", "no festival is near"),
    ];

    /// <summary>
    /// What a new "formula of your own" begins with, to be written over: it always holds, so it changes nothing yet, and no phrase says it,
    /// so it stays a formula (what a phrase says is shown as that phrase when it is read again: "fame >= 0" became "the party's fame").
    /// </summary>
    internal const string FirstFormula = "size + 1 > 1";

    /// <summary>A new clause of kind <paramref name="kind"/> made so the game reads it; null with why when the mod has nothing to name.</summary>
    public static JsonObject? NewClause(string kind, PhraseNames names, out string? refused)
    {
        refused = null;
        JsonObject? clause = kind switch
        {
            "money" => new JsonObject { ["coin"] = "groschen", ["amount"] = 1 },
            "has" when names.Items.Count > 0 => new JsonObject { ["who"] = "leader", ["item"] = names.Items[0].Value, ["negate"] = false },
            "knows" when names.Saints.Count > 0 => new JsonObject { ["who"] = "leader", ["saint"] = names.Saints[0].Value, ["negate"] = false },
            "knowsFormula" when names.Formulas.Count > 0 => IsNewId(names.Formulas[0].Value)
                ? new JsonObject { ["who"] = "leader", ["formula"] = names.Formulas[0].Value, ["grade"] = 1, ["negate"] = false }
                : new JsonObject { ["who"] = "leader", ["formula"] = names.Formulas[0].Value, ["negate"] = false },
            "flag" when names.State.FirstOrDefault(s => s.Kind == "flag") is { } flag => new JsonObject { ["name"] = flag.Name, ["negate"] = false },
            // written and read back as a yes or no kept for each place (a "flag")
            "cityState" when names.CityStates.Count > 0 => new JsonObject { ["name"] = names.CityStates[0].Value, ["negate"] = false },
            "quest" when names.Quests.Count > 0 => new JsonObject { ["quest"] = names.Quests[0].Id, ["status"] = "active" },
            "questPlace" when names.Quests.FirstOrDefault(q => q.HasDestination) is { } leads =>
                new JsonObject { ["quest"] = leads.Id, ["where"] = "atDestination", ["negate"] = false },
            "questPlace" when names.Quests.FirstOrDefault(q => q.HasDetails) is { } given => new JsonObject { ["quest"] = given.Id, ["where"] = "atGiver", ["negate"] = false },
            "place" when names.Cities.Count > 0 => new JsonObject { ["at"] = names.Cities[0].Value, ["negate"] = false },
            LandClause when names.Maps.Count > 0 => new JsonObject { ["lands"] = names.Maps[0].Id, ["negate"] = false },
            "companion" => new JsonObject { ["who"] = Everybody, ["negate"] = false },
            "is" => new JsonObject { ["what"] = "night" },
            "compare" => new JsonObject { ["subject"] = "fame", ["op"] = ">=", ["value"] = 10 },
            "expression" => new JsonObject { ["text"] = FirstFormula },
            _ => null,
        };
        if (clause is null)
        {
            refused = kind switch
            {
                "flag" => "The mod declares no yes-or-no value yet: make one first (the effect “Set a value”'s list, or Story › Quests and state).",
                "cityState" => NoCityState,
                "quest" => "The mod declares no quest yet: make one first (Story › Quests and state).",
                "questPlace" => "No quest of the mod leads anywhere yet: give it a destination first (Story › Quests and state, the quest's Where to).",
                _ => "There is nothing to name for that condition.",
            };
            return null;
        }
        clause.Insert(0, "kind", kind == "cityState" ? "flag" : kind);
        return clause;
    }

    /// <summary>
    /// The place a condition asks the party to be at (<c>at(city:12)</c> gives 12, <c>at(place:128)</c> 128), or null when it names none:
    /// where a Try of the line or encounter starts, so that it shows. A mod's new place has no menu of the game's and is no road: none.
    /// </summary>
    public static int? PlaceAsked(JsonNode? condition) =>
        condition is null ? null : Clauses(condition).Where(c => Str(c["kind"]) == "place" && !Bool(c["negate"]))
            .Select(c => Str(c["at"])!).Where(at => at.StartsWith("city:", StringComparison.Ordinal) || at.StartsWith("place:", StringComparison.Ordinal))
            .Select(at => int.TryParse(at[(at.IndexOf(':', StringComparison.Ordinal) + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? (int?)n : null)
            .FirstOrDefault(n => n is not null);

    /// <summary>The quests whose destination a condition asks the party to be at (<c>quest.letter.atDestination</c>), by their ids.</summary>
    public static IReadOnlyList<string> DestinationsAsked(JsonNode? condition) =>
        condition is null ? [] : [.. Clauses(condition).Where(c => Str(c["kind"]) == "questPlace" && !Bool(c["negate"]) && (Str(c["where"]) ?? "atDestination") == "atDestination")
            .Select(c => Str(c["quest"])).OfType<string>()];

    /// <summary>
    /// The mod's new place, or the place of a map, that a condition asks the party to be at (<c>at(old-mill:mill)</c>,
    /// <c>at(northland:isle)</c>), as it is written, or null: a Try starts there.
    /// </summary>
    public static string? OwnPlaceAsked(JsonNode? condition) =>
        condition is null ? null : Clauses(condition).Where(c => Str(c["kind"]) == "place" && !Bool(c["negate"])).Select(c => Str(c["at"])!)
            .FirstOrDefault(at => !at.StartsWith("city:", StringComparison.Ordinal) && !at.StartsWith("place:", StringComparison.Ordinal));

    /// <summary>The clauses with field <paramref name="field"/> of clause <paramref name="index"/> set; the fields that hang on it put right.</summary>
    public static List<JsonObject> ChangeClause(IReadOnlyList<JsonObject> clauses, int index, string field, JsonNode? value)
    {
        var copy = clauses.Select(c => (JsonObject)c.DeepClone()).ToList();
        var c = copy[index];
        var word = Str(value);
        if (field == "~negate")
        {
            c["negate"] = word == "true";
        }
        else if (IsWhoSkill(field, out var whoField))
        {
            var kept = Str(c[whoField]) ?? "best:Religion";
            c[whoField] = kept[..(kept.IndexOf(':', StringComparison.Ordinal) + 1)] + word;
        }
        else if (field == "who" && word is "best:" or "worst:")
        {
            c["who"] = word + nameof(Skill.Religion);
        }
        else if (field == "subject")
        {
            c["subject"] = word;
            c.Remove("who");
            c.Remove("what");
            c.Remove("unit");
            c.Remove("at");
            if (word == StandingAt)
            {
                c["at"] = "city:0";
            }
            if (word is "skill" or "attr")
            {
                c["who"] = "leader";
                c["what"] = word == "skill" ? nameof(Skill.Religion) : nameof(Attribute.Strength);
            }
            else if (word == "money")
            {
                c["unit"] = "groschen";
            }
        }
        else if (field == "formula")
        {
            c["formula"] = value?.DeepClone();
            if (IsNewId(word))
            {
                c["grade"] ??= 1;
            }
            else
            {
                c.Remove("grade");
            }
        }
        else if (field == "at" && word == "here")
        {
            c.Remove("at");
        }
        else
        {
            c[field] = value?.DeepClone();
        }
        return copy;
    }

    // ======== a test ========

    /// <summary>The sentence of a test (a test page's, or an option's): what is tested, of whom, its chance, its practice.</summary>
    public static IReadOnlyList<HelpPiece> TestPieces(JsonNode? test)
    {
        var o = test as JsonObject ?? [];
        var what = Str(o["skill"]) ?? Str(o["attribute"]) ?? nameof(Skill.Religion);
        var isSkill = o.ContainsKey("skill") || !o.ContainsKey("attribute");
        List<HelpPiece> pieces =
        [
            new HelpWords("Test"),
            Choice("~what", [.. Skills, .. Attributes], what),
            new HelpWords("of"),
            .. Who(o, "who", TestMembers, "best"),
            new HelpWords("— the chance:"),
        ];
        var (mode, number) = ChanceMode(o["chance"], what);
        pieces.Add(Choice("~chance", [new("own", isSkill ? "the member's skill" : "the member's attribute"), new("plus", "the member's own plus"),
            new("minus", "the member's own minus"), new("fixed", "always"), new("formula", "the formula")], mode));
        if (mode is "plus" or "minus")
        {
            pieces.Add(new HelpNumber("~chanceNumber", number, (0, 99)));
        }
        else if (mode == "fixed")
        {
            pieces.Add(new HelpNumber("~chanceNumber", number, (1, 99)));
            pieces.Add(new HelpWords("in 100"));
        }
        else if (mode == "formula")
        {
            pieces.Add(new PhraseText("chance", Str(o["chance"]) ?? "", "An expression that gives the chance in 100 (docs/MODS.md, Expressions), as skill(chosen, Religion) / 2 + 20. Press Enter."));
        }
        if (isSkill)
        {
            pieces.Add(Choice("practice", [new("true", "and the skill is practised"), new("false", "without practice")],
                o["practice"] is JsonValue p && p.TryGetValue<bool>(out var practised) && !practised ? "false" : "true"));
        }
        return pieces;
    }

    // a test's chance in the form's words: the member's own, plus or minus a number, a fixed number, or a formula
    private static (string Mode, int Number) ChanceMode(JsonNode? chance, string what)
    {
        if (chance is null)
        {
            return ("own", 0);
        }
        if (Int(chance) is { } n)
        {
            return ("fixed", n);
        }
        var text = (Str(chance) ?? "").Replace(" ", "", StringComparison.Ordinal);
        var own = $"{(SkillNamed(what) ? "skill" : "attr")}(chosen,{what})";
        if (text.StartsWith(own, StringComparison.Ordinal) && text.Length > own.Length + 1
            && int.TryParse(text[(own.Length + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var by))
        {
            return (text[own.Length] == '+' ? "plus" : text[own.Length] == '-' ? "minus" : "formula", by);
        }
        return ("formula", 0);
    }

    /// <summary>The test with one field set (<see cref="TestPieces"/>'s fields), the fields that hang on it put right.</summary>
    public static JsonObject ChangeTest(JsonNode? test, string field, JsonNode? value)
    {
        var o = (JsonObject)(test as JsonObject ?? []).DeepClone();
        var word = Str(value);
        var what = Str(o["skill"]) ?? Str(o["attribute"]) ?? nameof(Skill.Religion);
        var (mode, number) = ChanceMode(o["chance"], what);
        switch (field)
        {
            case "~what":
                var skill = SkillNamed(word ?? "");
                o.Remove("skill");
                o.Remove("attribute");
                o.Insert(0, skill ? "skill" : "attribute", word);
                if (!skill)
                {
                    o.Remove("practice");
                }
                what = word ?? what;
                break;
            case "~chance":
                mode = word ?? mode;
                number = mode == "fixed" ? Math.Clamp(number == 0 ? 50 : number, 1, 99) : number == 0 && mode is "plus" or "minus" ? 10 : number;
                break;
            case "~chanceNumber":
                number = Int(value) ?? number;
                break;
            case "practice":
                if (word == "true")
                {
                    o.Remove("practice");
                }
                else
                {
                    o["practice"] = false;
                }
                return o;
            default:
                if (IsWhoSkill(field, out var whoField))
                {
                    var kept = Str(o[whoField]) ?? "best:Religion";
                    o[whoField] = kept[..(kept.IndexOf(':', StringComparison.Ordinal) + 1)] + word;
                }
                else if (field == "who" && word == "best")
                {
                    o.Remove("who");
                }
                else if (field == "who" && word is "best:" or "worst:")
                {
                    o["who"] = word + nameof(Skill.Religion);
                }
                else
                {
                    o[field] = field == "who" ? AsMember(value) : value?.DeepClone();
                }
                return o;
        }
        // the chance written again for its mode (a formula kept as written while it stays a formula)
        var own = $"{(SkillNamed(what) ? "skill" : "attr")}(chosen, {what})";
        switch (mode)
        {
            case "own":
                o.Remove("chance");
                break;
            case "plus":
                o["chance"] = $"{own} + {N(number)}";
                break;
            case "minus":
                o["chance"] = $"{own} - {N(number)}";
                break;
            case "fixed":
                o["chance"] = Math.Clamp(number, 1, 99);
                break;
            default:
                if (o["chance"] is not JsonValue v || !v.TryGetValue<string>(out _) || field == "~chance")
                {
                    o["chance"] = own;
                }
                break;
        }
        return o;
    }

    // ======== a battle ========

    /// <summary>The battle's fields in words: the five the game's cards fight on, or a field by its number.</summary>
    public static readonly IReadOnlyList<HelpOption> Fields =
    [
        new("road", "on the road"), new("roadside", "at a stop on the road"), new("camp", "at a camp in the open"),
        new("street", "in a city street at night"), new("alley", "in a city chase"),
    ];

    /// <summary>The sentence of a battle's field: "A battle [on the road]".</summary>
    public static IReadOnlyList<HelpPiece> BattleFieldPieces(JsonNode? battle)
    {
        var field = (battle as JsonObject)?["field"];
        var options = Fields.ToList();
        var now = Str(field) ?? (Int(field) is { } n ? N(n) : "road");
        if (options.All(o => o.Value != now))
        {
            options.Add(new HelpOption(now, $"on the game's field {now}"));
        }
        return [new HelpWords("A battle"), Choice("field", options, now)];
    }

    /// <summary>The sentence of a group of foes: "[3] to [5] × [Road robbers] of quality [1]".</summary>
    public static IReadOnlyList<HelpPiece> FoePieces(JsonObject foe, PhraseNames names)
    {
        var pieces = new List<HelpPiece>();
        switch (foe["count"])
        {
            case JsonObject range:
                pieces.Add(new HelpRange("count", Int(range["from"]) ?? 1, Int(range["to"]) ?? 1, (1, 8)));
                break;
            case JsonValue v when v.TryGetValue<string>(out var formula):
                pieces.Add(new PhraseText("count", formula, "An expression that gives how many (docs/MODS.md, Expressions), as lore / 3 + 1. Press Enter.", 160));
                break;
            default:
                pieces.Add(new HelpRange("count", Int(foe["count"]) ?? 1, Int(foe["count"]) ?? 1, (1, 8)));
                break;
        }
        pieces.Add(new HelpWords("×"));
        pieces.Add(Choice("enemy", names.Enemies, Str(foe["enemy"]) ?? ""));
        pieces.Add(new HelpWords("of quality"));
        pieces.Add(foe["quality"] is JsonValue q && q.TryGetValue<string>(out var quality)
            ? new PhraseText("quality", quality, "An expression that gives the quality, 1 to 9 (docs/MODS.md, Expressions), as lore / 4 + 1. Press Enter.", 160)
            : new HelpNumber("quality", Int(foe["quality"]) ?? 1, (1, 9)));
        return pieces;
    }

    /// <summary>A group of foes with one field set: a count range of one number is written as that number.</summary>
    public static JsonObject ChangeFoe(JsonObject foe, string field, JsonNode? value)
    {
        var o = (JsonObject)foe.DeepClone();
        if (field == "count" && value is JsonArray range)
        {
            var (low, high) = ((int)range[0]!, (int)range[1]!);
            if (low > high)
            {
                (low, high) = (high, low);
            }
            o["count"] = low == high ? low : new JsonObject { ["from"] = low, ["to"] = high };
        }
        else if (field == "quality" && Int(value) == 1)
        {
            o.Remove("quality");
        }
        else
        {
            o[field] = value?.DeepClone();
        }
        return o;
    }

    // ======== shared ========

    // who an effect may name: the leader, the party, a member, the best or worst at a skill, the member chosen
    private static readonly IReadOnlyList<HelpOption> OneOrParty =
    [
        new("leader", "the leader"), new("party", "the whole party"), new("chosen", "the member chosen"),
        .. Enumerable.Range(1, 5).Select(i => new HelpOption(N(i), $"member {N(i)}")),
        new("best:", "the best at"), new("worst:", "the worst at"),
    ];

    // who a condition or a taking may name: the leader, anyone, a member, the best or worst, the member chosen
    private static readonly IReadOnlyList<HelpOption> AnyOne =
    [
        new("leader", "the leader"), new("anyone", "anyone"), new("chosen", "the member chosen"),
        .. Enumerable.Range(1, 5).Select(i => new HelpOption(N(i), $"member {N(i)}")),
        new("best:", "the best at"), new("worst:", "the worst at"),
    ];

    // who a comparison of a skill may name (an expression's member: no "anyone")
    private static readonly IReadOnlyList<HelpOption> ExpressionMembers =
    [
        new("leader", "the leader"), new("chosen", "the member chosen"),
        .. Enumerable.Range(1, 5).Select(i => new HelpOption(N(i), $"member {N(i)}")),
        new("best:", "the best at"), new("worst:", "the worst at"),
    ];

    // who a test may ask
    private static readonly IReadOnlyList<HelpOption> TestMembers =
    [
        new("best", "the member best at it"), new("worst", "the member worst at it"), new("leader", "the leader"), new("chosen", "the member chosen"),
        .. Enumerable.Range(1, 5).Select(i => new HelpOption(N(i), $"member {N(i)}")),
        new("best:", "the best at"),
    ];

    // one member, never the whole party: a saint helps the one who prays
    private static readonly IReadOnlyList<HelpOption> OneMember = [.. OneOrParty.Where(w => w.Value != "party")];

    // a member as the file has him: one named by his place in the party is a number (2), which the lists have as a word ("2")
    private static JsonNode? AsMember(JsonNode? who) => Str(who) is [>= '1' and <= '5' and var place] ? place - '0' : who?.DeepClone();

    // a member's pieces: the list, and for "the best at" the skill or attribute
    private static IEnumerable<HelpPiece> Who(JsonObject o, string field, IReadOnlyList<HelpOption> options, string fallback = "leader")
    {
        var who = Str(o[field]) ?? fallback;
        var colon = who.IndexOf(':', StringComparison.Ordinal);
        yield return Choice(field, options, colon > 0 ? who[..(colon + 1)] : who);
        if (colon > 0)
        {
            yield return Choice("~whoSkill:" + field, [.. Skills, .. Attributes], who[(colon + 1)..]);
        }
    }

    private static bool IsWhoSkill(string field, out string whoField)
    {
        whoField = field.StartsWith("~whoSkill:", StringComparison.Ordinal) ? field[10..] : "";
        return whoField.Length > 0;
    }

    /// <summary>The game's skills, as mod.json names them, in words.</summary>
    public static IReadOnlyList<HelpOption> Skills { get; } = [.. Enum.GetValues<Skill>().Select(k => new HelpOption(k.ToString(), SaintHelpForm.Spaced(k.ToString())))];

    /// <summary>The game's attributes, as mod.json names them, in words.</summary>
    public static IReadOnlyList<HelpOption> Attributes { get; } = [.. Enum.GetValues<Attribute>().Select(a => new HelpOption(a.ToString(), SaintHelpForm.Spaced(a.ToString())))];

    private static bool SkillNamed(string name) => Enum.TryParse<Skill>(name, out _) && !Enum.TryParse<Attribute>(name, out _);

    private static readonly IReadOnlyList<HelpOption> FameSizes =
    [
        new("1", "a small prize (3)"), new("2", "a prize (10)"), new("3", "a good prize (25)"), new("4", "a large prize (64)"), new("5", "a great prize (200)"),
        new("-1", "a small cost (1)"), new("-2", "a cost (2)"), new("-3", "a larger cost (4)"), new("-4", "a heavy cost (15)"),
    ];

    /// <summary>An hour of the day in words: "6 o'clock", "noon (12)".</summary>
    public static string HourWords(int hour) => hour switch
    {
        0 => "midnight (0)",
        12 => "noon (12)",
        _ => $"{N(hour)} o'clock",
    };

    // a list whose value is always among its options (a value written by hand that the list lacks is added, as written)
    public static HelpChoice Choice(string field, IReadOnlyList<HelpOption> options, string selected) =>
        options.Any(o => o.Value == selected) ? new HelpChoice(field, options, selected) : new HelpChoice(field, [.. options, new HelpOption(selected, selected.Length > 0 ? selected : "(none)")], selected);

    private static void Rename(JsonObject o, string from, string to)
    {
        var pairs = o.Select(p => (Key: p.Key == from ? to : p.Key, Value: p.Value?.DeepClone())).ToList();
        o.Clear();
        foreach (var (key, value) in pairs)
        {
            o[key] = value;
        }
    }

    private static bool IsNewId(string? id) => id is not null && Darklands.Content.Records.NewItems.IsNewId(id) && !id.StartsWith("formula:", StringComparison.Ordinal)
        && !id.StartsWith("saint:", StringComparison.Ordinal) && !id.StartsWith("enemy:", StringComparison.Ordinal);

    private static (int, int)? Pair(JsonNode? value) => value is JsonArray { Count: 2 } a && Int(a[0]) is { } x && Int(a[1]) is { } y ? (x, y) : null;

    /// <summary>A JSON value as a whole number, or null.</summary>
    public static int? Int(JsonNode? value) => value is JsonValue v && v.TryGetValue<int>(out var n) ? n : null;

    /// <summary>A JSON value as a word (a number as its digits), or null.</summary>
    public static string? Str(JsonNode? value) => value switch
    {
        JsonValue v when v.TryGetValue<string>(out var s) => s,
        JsonValue v when v.TryGetValue<int>(out var n) => N(n),
        JsonValue v when v.TryGetValue<bool>(out var b) => b ? "true" : "false",
        _ => null,
    };

    internal static bool Bool(JsonNode? value) => value is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    /// <summary>A whole number as mod.json and the lists' values write it.</summary>
    public static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
}
