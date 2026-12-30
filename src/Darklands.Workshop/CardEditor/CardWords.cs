using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The card editor's plain words (WORKSHOP-1, the tutorial review VIDEO-130-F3: "words on screen must match the game"): the game's
/// cards a mod leads to or saves as (12 the travel map, 98 the end of the game, the city gate …), where a page leads, what a
/// condition asks and what an effect does, and the <c>$</c>-words a card's text may use. Names of the game's items and saints are
/// asked of the player's own files (<see cref="Names"/>), never written here.
/// </summary>
// Not in the original: the Workshop's card editor.
internal static partial class CardWords
{
    /// <summary>The travel map: not a card, the place the game goes back to between cards (CardDispatcher.OverlandMap).</summary>
    public const int TravelMap = 12;

    /// <summary>The end of the game (CardDispatcher.EndOfCards).</summary>
    public const int EndOfGame = 98;

    /// <summary>The first number of a mod's new card (CardRegistry.LastOriginalCard + 1).</summary>
    public const int FirstNewCard = 366;

    /// <summary>The highest card number a mod may give a card.</summary>
    public const int LastCardNumber = 32767;

    /// <summary>
    /// The game's cards a mod's card most often saves as or leads to, in plain words: the travel map, and the places a mod may add
    /// a line to (the "ways in" of docs/MODS.md "Attachments", by day and by night).
    /// </summary>
    public static IReadOnlyList<(int Card, string Words)> KnownGameCards { get; } = BuildKnown();

    private static List<(int, string)> BuildKnown()
    {
        var known = new List<(int, string)> { (TravelMap, "the travel map") };
        foreach (var way in WayIn.All)
        {
            var place = WayWords(way.Name);
            known.Add((way.DayCard, way.NightCard is null && way.Hours != WayHours.DayOnly ? place : place + " by day"));
            if (way.NightCard is { } night)
            {
                known.Add((night, place + " by night"));
            }
        }
        return known;
    }

    /// <summary>A way in's name in words ("cityGate" → "the city gate").</summary>
    public static string WayWords(string way) => MenuPlaces.Of(way)?.Words ?? way;

    /// <summary>A game card's number in words: "the travel map", "the city gate by day", "the end of the game", else "the game's card 40".</summary>
    public static string GameCard(int number)
    {
        if (number == EndOfGame)
        {
            return "the end of the game";
        }
        foreach (var (card, words) in KnownGameCards)
        {
            if (card == number)
            {
                return words;
            }
        }
        return number < 0 ? "a battle or the end of play"
            : ClassNames.Value.TryGetValue(number, out var name) ? $"the game's card “{Darklands.Workshop.Cards.CardGraph.Words(name)}”"
            : $"the game's card {N(number)}";
    }

    /// <summary>
    /// Whether a new card may name <paramref name="number"/> as its <c>savesAs</c>, as the game's card registry accepts it: the travel
    /// map, or a card of the game's own (0 to 365, one its scripts define), never the end of the game. A number the game has no card
    /// for would leave the mod unplayed (docs/modding/CARD-NUMBERS.md).
    /// </summary>
    public static bool IsGameCardForSaves(int number) =>
        number == TravelMap || number != EndOfGame && ClassNames.Value.ContainsKey(number);

    /// <summary>
    /// Whether a page or an option may lead to the game's <paramref name="number"/>, as the mod check accepts it: the travel map, the
    /// end of the game, or a card the game's scripts define (docs/modding/CARD-NUMBERS.md).
    /// </summary>
    public static bool IsGameCardToLeadTo(int number) =>
        number is TravelMap or EndOfGame || ClassNames.Value.ContainsKey(number);

    // the game's cards by number, each its class's name ("BeforeTheCityWalls"): the rewrite's own names, said in words (a copied
    //   card's savesAs names the card it was copied from: step 2's review)
    private static readonly Lazy<IReadOnlyDictionary<int, string>> ClassNames = new(() =>
        new Darklands.Simulation.CardRegistry(typeof(Darklands.Cards.CardTable).Assembly).Original.ToDictionary(c => c.Key, c => c.Value.GetType().Name));

    /// <summary>
    /// What a saved game does with a card that saves as <paramref name="savesAs"/>, in a sentence (the tutorial review: "explain
    /// savesAs"): "In a saved game this card is recorded as card 12, the travel map, so a game without the mod returns to the map."
    /// </summary>
    public static string SavesAsSentence(int? savesAs)
    {
        if (savesAs is not { } n)
        {
            return "This card replaces one of the game's own, so a saved game simply names that one.";
        }
        var start = $"In a saved game this card is recorded as card {N(n)}, {GameCard(n)}";
        return n == TravelMap
            ? start + ", so a game saved here and loaded without the mod returns to the map where the party stood."
            : start + $", so a game saved here and loaded without the mod wakes at {GameCard(n)}.";
    }

    /// <summary>Why saved games need it, in a sentence (the hover help of "Saved games record it as").</summary>
    public const string SavesAsWhy = "Saved games keep the 1992 game's format, so a game saved on a card of a mod still loads in the 1992 game and "
        + "without the mod. The save file names one of the game's own cards in this card's place; the mod remembers the rest. Pick the "
        + "card the party was at before: the map (12) for a card met on the road, the gate for a card reached from the gate.";

    /// <summary>Where a page or an option leads, in words.</summary>
    /// <param name="target">The target.</param>
    /// <param name="ownCards">The mod's own card numbers (a card of the mod is named as such).</param>
    public static string Target(PageTarget target, IReadOnlyCollection<int>? ownCards = null) => target.Kind switch
    {
        TargetKind.Page => $"page “{target.Page}”",
        TargetKind.OtherModsCard => $"another mod's card, {target.Page}",
        TargetKind.Previous => "back where the party came from",
        TargetKind.Original => "the game's own card under this one",
        TargetKind.Arrival => "the card the place itself shows",
        TargetKind.Card when ownCards?.Contains(target.Card) == true => $"card {N(target.Card)} of this mod",
        TargetKind.Card => $"{GameCard(target.Card)} (card {N(target.Card)})",
        _ => "nowhere yet",
    };

    /// <summary>A way out's key in words on the graph's line: "goes on", "if it holds", "otherwise", "won" …</summary>
    public static string Exit(PageExit exit, PageKind kind) => (exit.Field, exit.Option) switch
    {
        ("ifNoRoom", _) => "no room",
        ("next", int o) => $"choice {N(o + 1)}",
        ("otherwise", int o) => $"choice {N(o + 1)} fails",
        ("next", null) => kind switch
        {
            PageKind.Chance => "by chance",
            PageKind.Condition or PageKind.PreviousCard => "if so",
            PageKind.Test => "passes",
            _ => "goes on",
        },
        ("otherwise", null) => kind == PageKind.Test ? "fails" : "otherwise",
        ("won", _) => "won",
        ("fled", _) => "fled",
        ("beaten", _) => "beaten",
        ("surrendered", _) => "gave up",
        _ => exit.Field,
    };

    /// <summary>
    /// A way out as the drawer says it, as the words before the place it leads to: "Leads to" (a choice), "Then goes to", "If passed,
    /// goes to", "If the party has no room: go to" …
    /// </summary>
    /// <param name="exit">The way (its key and which option it belongs to).</param>
    /// <param name="kind">The kind of page it is a way of.</param>
    public static string Leads(PageExit exit, PageKind kind) => (exit.Field, exit.Option is not null) switch
    {
        ("next", true) => "Leads to",
        ("otherwise", true) => "If the test fails, leads to",
        ("ifNoRoom", _) => "If the party has no room: go to",
        ("next", false) => kind switch
        {
            PageKind.Chance => "By chance, goes to",
            PageKind.Condition or PageKind.PreviousCard => "If yes, goes to",
            PageKind.Test => "If passed, goes to",
            _ => "Then goes to",
        },
        ("otherwise", false) => kind switch
        {
            PageKind.Test => "If failed, goes to",
            PageKind.Chance => "Otherwise, goes to",
            _ => "If no, goes to",
        },
        ("won", _) => "If won, goes to",
        ("fled", _) when kind == PageKind.Dungeon => "If the party left early, goes to",
        ("fled", _) => "If the party fled, goes to",
        ("beaten", _) => "If beaten, goes to",
        ("surrendered", _) => "If the party gave up, goes to",
        _ => exit.Field + " goes to",
    };

    /// <summary>
    /// What a saved game does with the card, in the card settings' words: "A game saved during this card reopens at the city gate by
    /// day, so it still loads without the mod."
    /// </summary>
    public static string SavedGamesSentence(int? savesAs) => savesAs is not { } n
        ? "This card replaces one of the game's own: a game saved during it reopens at the game's card, so it still loads without the mod."
        : $"A game saved during this card reopens at {GameCard(n)}, so it still loads without the mod.";

    /// <summary>
    /// Where the player finds the card, in the card settings' words: "A line on the menu at the city gate, by day." Several ways are
    /// joined; none says nothing leads there yet.
    /// </summary>
    /// <param name="manifest">The mod.json as the editor holds it (its "attachments", "encounters" and "mapEvents").</param>
    /// <param name="cards">The mod's cards as the editor holds them.</param>
    /// <param name="number">The card.</param>
    /// <param name="placeName">The name of a place of a map by its word (<c>northland:isle</c>), or null: the word is said.</param>
    public static string FoundSentence(JsonObject? manifest, IReadOnlyList<ModCard> cards, int number, Func<string, string?>? placeName = null)
    {
        var ways = new List<string>();
        if (cards.FirstOrDefault(c => c.Number == number) is { Overrides: true })
        {
            ways.Add($"it replaces the game's card {N(number)}, wherever the game shows that card");
        }
        bool Is(JsonNode? value) => value is JsonValue v && v.TryGetValue<int>(out var n) && n == number;
        // lines at the same place and time are said once with their count
        var lines = (manifest?["attachments"] as JsonArray ?? []).OfType<JsonObject>().Where(a => Is(a["card"]))
            .Select(a => $"on the menu at {WayWords(Plain(a["at"]))}{Plain(a["when"]) switch { "day" => ", by day", "night" => ", by night", _ => "" }}")
            .GroupBy(w => w);
        foreach (var line in lines)
        {
            ways.Add(line.Count() == 1 ? $"a line {line.Key}" : $"{N(line.Count())} lines {line.Key}");
        }
        if ((manifest?["encounters"] as JsonArray ?? []).OfType<JsonObject>().Any(e => Is(e["card"])))
        {
            ways.Add("the party meets it on the road");
        }
        var spots = (manifest?["mapEvents"] as JsonArray ?? []).OfType<JsonObject>().Count(e => Is(e["card"]));
        if (spots > 0)
        {
            ways.Add(spots == 1 ? "it comes up at a spot on the travel map" : $"it comes up at {N(spots)} spots on the travel map");
        }
        foreach (var e in StoryWays.Events(manifest ?? [], number))
        {
            ways.Add("it starts by itself " + EventWords.When(e.Event) + EventWords.Where(e.Event));
        }
        foreach (var state in StoryWays.ArrivingAt(manifest ?? [], number))
        {
            ways.Add($"the party sees it on arriving at a place while the state “{state.Title}” lasts there");
        }
        ways.AddRange(StoryWays.PlacesOf(manifest, number).Select(place => $"it opens when the party arrives at {place}, a new place on the travel map"));
        ways.AddRange(StoryWays.Arrivals(manifest ?? [], number).Select(a => Plain(a.Arrival["at"])).Select(at => $"the party sees it on coming to {placeName?.Invoke(at) ?? at}"));
        foreach (var other in cards.Where(c => c.Number != number && c.Pages.Any(p => p.AllExits.Any(x => x.Target.Kind == TargetKind.Card && x.Target.Card == number))))
        {
            ways.Add($"card {N(other.Number)} leads here");
        }
        return ways.Count == 0
            ? "Nothing leads here yet: the game never shows this card. Give it a line on a menu, meet it on the road, put it at a spot on the map, start it on a date, or lead to it from another card."
            : char.ToUpperInvariant(ways[0][0]) + string.Join("; ", ways)[1..] + ".";
    }

    /// <summary>What a kind of page does, in a sentence.</summary>
    public static string Kind(PageKind kind) => kind switch
    {
        PageKind.Text => "A page of text: the player reads it, then the card goes on.",
        PageKind.Options => "A page of text with choices: the player picks one, and each leads somewhere.",
        PageKind.Chance => "A roll of the dice, no text: it goes one way by chance, else the other.",
        PageKind.PreviousCard => "A check of where the party came from, no text: one way if the card before was one of a list, else the other.",
        PageKind.Condition => "A condition, no text: one way if it holds, else the other.",
        PageKind.Test => "A skill or attribute test, no text: one way if it passes, else the other.",
        PageKind.Dungeon => "A dungeon: the party goes into a castle or a mine, then the card goes on at the page of how it came out.",
        _ => "A battle: the party fights, then the card goes on at the page of the result.",
    };

    /// <summary>A short name of a kind of page (the graph's boxes).</summary>
    public static string KindShort(PageKind kind) => kind switch
    {
        PageKind.Text => "text",
        PageKind.Options => "choices",
        PageKind.Chance => "chance",
        PageKind.PreviousCard => "where from",
        PageKind.Condition => "if",
        PageKind.Test => "test",
        PageKind.Dungeon => "dungeon",
        _ => "battle",
    };

    /// <summary>Finds the name of a game's or mod's item, saint, enemy type or formula by its id ("item:58"); null when unknown.</summary>
    public delegate string? Names(string id);

    // ---- conditions ----

    /// <summary>A page's or an option's <c>if</c> in words ("needs 1 groschen", "if anyone carries Candle", "if not blessed here").</summary>
    public static string Condition(JsonNode? condition, Names? names = null)
    {
        switch (condition)
        {
            case JsonValue v when v.TryGetValue<string>(out var expression):
                return "if " + Expression(expression, names);
            case JsonObject o:
                var parts = new List<string>();
                foreach (var (key, value) in o)
                {
                    parts.Add(key switch
                    {
                        "florins" or "groschen" or "pfennigs" => $"needs {Amount(value)} {key}",
                        "has" => $"if {Who(o["who"], "the leader")} carries {Name(value, names)}",
                        "knows" => $"if {Who(o["who"], "the leader")} knows {Name(value, names)}",
                        "state" => $"if “{Plain(value)}” is set",
                        "not" => "if not: " + Condition(value, names).Replace("if ", "", StringComparison.Ordinal),
                        "who" or "//" => "",
                        _ => $"{key} {Plain(value)}",
                    });
                }
                return string.Join(", ", parts.Where(p => p.Length > 0));
            case null:
                return "";
            default:
                return "if " + Plain(condition);
        }
    }

    /// <summary>
    /// A condition in the fewest words, for the grey note after a choice on the board ("has 1 groschen", "carries Candle",
    /// "not “blessed”"): the same facts as <see cref="Condition"/>, without its "if" and "needs".
    /// </summary>
    public static string ConditionShort(JsonNode? condition, Names? names = null)
    {
        switch (condition)
        {
            case JsonValue v when v.TryGetValue<string>(out var expression):
                return Expression(expression, names);
            case JsonObject o:
                var parts = new List<string>();
                foreach (var (key, value) in o)
                {
                    var part = key switch
                    {
                        "florins" or "groschen" or "pfennigs" => $"has {Amount(value)} {key}",
                        "has" => $"{(o["who"] is null ? "the leader" : Who(o["who"], "the leader"))} carries {Name(value, names)}",
                        "knows" => $"{(o["who"] is null ? "the leader" : Who(o["who"], "the leader"))} knows {Name(value, names)}",
                        "state" => $"“{Plain(value)}”",
                        "not" => "not " + ConditionShort(value, names),
                        "who" or "//" => "",
                        _ => $"{key} {Plain(value)}",
                    };
                    if (part.Length > 0)
                    {
                        parts.Add(part);
                    }
                }
                return string.Join(" and ", parts);
            case null:
                return "";
            default:
                return Plain(condition);
        }
    }

    /// <summary>
    /// A card expression a little plainer: <c>state.visits &gt;= 1 and not quest.pilgrimage.started</c> becomes "“visits” ≥ 1 and
    /// not quest “pilgrimage” started". The words stay the expression's: nothing is guessed.
    /// </summary>
    public static string Expression(string expression, Names? names = null)
    {
        // the land and the place first: their codes are no words of the rest
        expression = LandWord().Replace(expression, m => "the party is in " + (m.Groups[1].Value == PlaceLand.Home ? "the game's lands" : Name(m.Groups[1].Value, names)));
        expression = PlaceWord().Replace(expression, m => (m.Groups[1].Value == "at" ? "the party is at " : "the standing at ") + Name(m.Groups[2].Value, names));
        var text = QuestWord().Replace(expression, m => $"quest “{m.Groups[1].Value}” {QuestState(m.Groups[2].Value)}");
        text = StateWord().Replace(text, m => $"“{m.Groups[1].Value}”");
        return text.Replace(">=", "≥", StringComparison.Ordinal).Replace("<=", "≤", StringComparison.Ordinal)
            .Replace("==", "=", StringComparison.Ordinal).Replace("!=", "≠", StringComparison.Ordinal);
    }

    private static string QuestState(string word) => word switch
    {
        "daysLeft" => "days left",
        "expired" => "past its time",
        "atDestination" => "at its destination",
        "atGiver" => "at the place where it was given",
        _ => word,
    };

    [GeneratedRegex(@"quest\.([A-Za-z0-9_-]+)\.([A-Za-z]+)")]
    private static partial Regex QuestWord();

    [GeneratedRegex(@"\bworld\(\s*([a-z0-9][\w:-]*)\s*\)")]
    private static partial Regex LandWord();

    [GeneratedRegex(@"\b(at|reputation)\(\s*([a-z0-9][\w-]*(?::[\w-]+){1,2})\s*\)")]
    private static partial Regex PlaceWord();

    [GeneratedRegex(@"state\.([A-Za-z0-9_-]+)")]
    private static partial Regex StateWord();

    // ---- effects ----

    /// <summary>A <c>do</c> in words, one phrase per action ("pays 1 groschen", "1 hour passes", "gives Candle").</summary>
    public static IReadOnlyList<string> Effects(JsonNode? effects, Names? names = null)
    {
        var said = new List<string>();
        foreach (var one in effects is JsonArray list ? list.OfType<JsonObject>() : effects is JsonObject o ? [o] : [])
        {
            foreach (var (key, value) in one)
            {
                var phrase = key switch
                {
                    "florins" or "groschen" or "pfennigs" => Money(value, key),
                    "hours" => $"{Plain(value)} hour{(Plain(value) == "1" ? "" : "s")} pass{(Plain(value) == "1" ? "es" : "")}",
                    "sound" => $"plays {Path.GetFileName(Plain(value))}",
                    "giveItem" => $"gives {Count(one["count"])}{Name(value, names)}" + To(one["to"], " to "),
                    "takeItem" => $"takes {Count(one["count"])}{Name(value, names)}" + To(one["from"], " from "),
                    "teachSaint" => $"teaches the saint {Name(value, names)}" + To(one["to"], " to "),
                    "teachFormula" => $"teaches the formula {Name(value, names)}" + To(one["to"], " to "),
                    "loseItems" => $"{Who(value, "the leader")} loses things",
                    "keepItems" => $"{Who(value, "the leader")} keeps each thing with a chance of {Plain(one["percent"])} in 100",
                    "set" => $"sets “{Plain(value)}” to {SetValue(one["to"])}" + (one["for"] is JsonObject f && f["days"] is { } d ? $" for {Plain(d)} days" : ""),
                    "clear" => $"clears “{Plain(value)}”",
                    "startQuest" => $"starts the quest “{Plain(value)}”" + (one["expires"] is JsonObject e && e["days"] is { } days ? $", {Plain(days)} days to do it" : ""),
                    "journal" => $"the quest “{Plain(value)}”'s journal moves on" + (one["entry"] is { } entry ? $" (“{Plain(entry)}”)" : ""),
                    "endQuest" => $"ends the quest “{Plain(value)}”" + (one["outcome"] is { } outcome ? $" ({Plain(outcome)})" : ""),
                    "payReward" => $"pays the reward of the quest “{Plain(value)}”",
                    "later" => $"another card (“{Plain(value)}”) comes {EventWords.Time(one["in"])} later",
                    "cityState" => $"the state “{Plain(value)}” begins{StatePlaces(one["at"], names)}{StateTime(one["for"])}",
                    "endCityState" => $"the state “{Plain(value)}” ends{StatePlaces(one["at"], names)}",
                    "cancelLater" => $"the card that was to come later (“{Plain(value)}”) no longer comes",
                    "reputation" => $"standing here changes by {Range(value)}",
                    "fame" => $"fame changes by {Plain(value)}",
                    "joinParty" => $"{Plain(value)} joins the party{StateTime(one["for"])}",
                    "leaveParty" => (value is JsonValue all && all.TryGetValue<bool>(out _) ? "everybody the mod let join" : Plain(value)) + " leaves the party",
                    "saintHelps" => (value is JsonArray ? "a saint's help" : $"the help of {Name(value, names)}") + (To(one["to"], " to ") is { Length: > 0 } to ? " comes" + to : " comes"),
                    "sail" => $"the party sails {(Plain(value) == "home" ? "home" : "to " + Name(value, names))}" + (one["to"] is { } town
                        ? $", to {(Plain(value) == "home" || names?.Invoke($"{Plain(value)}:{Plain(town)}") is not { } inIt ? Name(town, names) : inIt)}" : ""),
                    "rejoin" => "the members who left the field come back",
                    "dropAway" => "the members who left the field are lost",
                    "addSkill" or "addAttribute" or "practice" or "injure" or "heal" or "days" or "until" => $"{key} {Plain(value)}",
                    // the keys that only go with another (count, to, from …) are said with it
                    _ => "",
                };
                if (phrase.Length > 0)
                {
                    said.Add(phrase);
                }
            }
        }
        return said;
    }

    /// <summary>A test (a page's or an option's <c>test</c>) in words: "a Religion test by the best member".</summary>
    public static string Test(JsonNode? test)
    {
        if (test is not JsonObject o)
        {
            return "a test";
        }
        var what = o["skill"] is { } skill ? Plain(skill) : o["attribute"] is { } attribute ? Plain(attribute) : "skill";
        var who = o["who"] is { } w ? Plain(w) switch
        {
            "best" => " by the best member",
            "worst" => " by the worst member",
            "leader" => " by the leader",
            "chosen" => " by the member chosen",
            var other => " by " + other,
        } : "";
        var chance = o["chance"] is { } c ? $", chance {Expression(Plain(c))}" : "";
        return $"a {what} test{who}{chance}";
    }

    /// <summary>What a page that only chooses where to go asks, in words (its condition, test, chance, the card before, its battle).</summary>
    public static string Question(ModPage page, Names? names = null) => page.Kind switch
    {
        PageKind.Chance => $"{Plain(page.Json["chance"])} in 100",
        PageKind.PreviousCard => "if the card before was " + string.Join(" or ", Numbers(page.Json["ifPreviousCard"]).Select(n => $"{GameCardOrOwn(n)}")),
        PageKind.Condition => Condition(page.Json["if"], names),
        PageKind.Test => Test(page.Json["test"]),
        PageKind.Battle => Battle(page.Json["battle"], names),
        PageKind.Dungeon => DungeonForm.Words(page.Json["dungeon"], names),
        _ => "",
    };

    private static string GameCardOrOwn(int n) => n >= FirstNewCard ? $"card {N(n)} of a mod" : $"{GameCard(n)} ({N(n)})";

    /// <summary>A battle in words: "a battle on the road with 3 to 5 Road robbers".</summary>
    public static string Battle(JsonNode? battle, Names? names = null)
    {
        if (battle is not JsonObject o)
        {
            return "a battle";
        }
        var foes = o["foes"] is JsonArray list
            ? string.Join(" and ", list.OfType<JsonObject>().Select(f => $"{Range(f["count"])} {Name(f["enemy"], names)}"))
            : "foes";
        var field = o["field"] is { } f ? $" on the {Plain(f)}" : " on the road";
        return $"a battle{field} with {foes}";
    }

    // ---- the $-words of a card's text ----

    /// <summary>
    /// The game's text names a mod's card may use (docs/MODS.md "Texts", src/Darklands.Cards/TextVariables.cs): each with what it
    /// says and an example the preview shows in its place. The examples are the Workshop's own, not the game's.
    /// </summary>
    public static IReadOnlyList<(string Word, string Says, string Example)> Variables { get; } =
    [
        ("$PlaceName", "the town or place the party is at", "Augsburg"),
        ("$ChosenOneName", "the member the last test or pick chose", "Anna"),
        ("$LeaderName", "the party's leader", "Konrad"),
        ("$ItemName", "the item just given, taken or tested (in the player's language)", "a candle"),
        ("$he", "he or she: the member chosen", "she"),
        ("$his", "his or her: the member chosen", "her"),
        ("$him", "him or her: the member chosen", "her"),
        ("$He", "He or She, at the start of a sentence", "She"),
        ("$His", "His or Her, at the start of a sentence", "Her"),
        ("$Money1", "a sum the card's text names", "3 groschen"),
        ("$MonthName", "the month of the year", "May"),
        ("$CurrentBell", "the time of day, as the bells ring it", "Sext"),
        ("$NearestCity", "the nearest city", "Ulm"),
        ("$cityChurch", "the city's church", "St. Lorenz"),
        ("$Inn", "the city's inn", "the Golden Lamb"),
        ("$CityLordName", "the city's lord", "Graf Ulrich"),
    ];

    /// <summary>The <c>$</c>-words a text uses, each once, in order.</summary>
    public static IReadOnlyList<string> UsedVariables(string text) => [.. DollarWord().Matches(text).Select(m => m.Value).Distinct(StringComparer.Ordinal)];

    /// <summary>The text with each known <c>$</c>-word put as its example (the preview), the unknown ones as written.</summary>
    /// <param name="quests">The mod's quests, for their own words (docs/MODS.md "Quest details").</param>
    public static string WithExamples(string text, IReadOnlyList<QuestName>? quests = null) => DollarWord().Replace(text, m =>
        Variables.FirstOrDefault(v => v.Word == m.Value) is { Word.Length: > 0 } known ? known.Example : QuestWordOf(m.Value, quests)?.Example ?? m.Value);

    /// <summary>What a <c>$</c>-word says, or null when the editor does not know it (it may still be one of the game's: TextVariables.cs).</summary>
    public static string? Says(string word, IReadOnlyList<QuestName>? quests = null) =>
        Variables.FirstOrDefault(v => v.Word == word) is { Word.Length: > 0 } known ? known.Says : QuestWordOf(word, quests)?.Says;

    /// <summary>
    /// The quest a <c>$</c>-word belongs to but whose detail is still missing, with what is missing ("has no giver yet"), or null.
    /// </summary>
    public static (QuestName Quest, string Lacks)? Missing(string word, IReadOnlyList<QuestName> quests)
    {
        foreach (var quest in quests)
        {
            if (quest.Missing.FirstOrDefault(w => w.Word == word) is { } missing)
            {
                return (quest, missing.Says);
            }
        }
        return null;
    }

    // a $-word of one of the mod's quests, or null
    private static QuestWord? QuestWordOf(string word, IReadOnlyList<QuestName>? quests) => quests?.SelectMany(q => q.Words).FirstOrDefault(w => w.Word == word);

    [GeneratedRegex(@"\$[A-Za-z0-9]+")]
    private static partial Regex DollarWord();

    // ---- small pieces ----

    /// <summary>A number as the Workshop writes it.</summary>
    internal static string Number(int n) => N(n);

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);

    /// <summary>A JSON value as plain text (a string without its quotes).</summary>
    public static string Plain(JsonNode? value) => value switch
    {
        JsonValue v when v.TryGetValue<string>(out var s) => s,
        null => "",
        _ => value.ToJsonString(),
    };

    private static string Amount(JsonNode? value) => Plain(value);

    private static string Money(JsonNode? value, string coin) =>
        value is JsonValue v && v.TryGetValue<int>(out var n) && n < 0 ? $"pays {N(-n)} {coin}" : $"gets {Plain(value)} {coin}";

    private static string Count(JsonNode? count) => count is null ? "" : Range(count) + " × ";

    private static string Range(JsonNode? value) => value switch
    {
        JsonArray { Count: 2 } a => $"{Plain(a[0])} to {Plain(a[1])}",
        JsonObject o when o["from"] is { } from && o["to"] is { } to => $"{Plain(from)} to {Plain(to)}",
        _ => Plain(value),
    };

    private static string SetValue(JsonNode? value) => value is JsonValue v && v.TryGetValue<string>(out var s) ? Expression(s) : Plain(value);

    // "anyone", "the leader", "the party", "member 2", "the best at Alchemy"
    private static string Who(JsonNode? who, string fallback) => who is null ? fallback : Plain(who) switch
    {
        "leader" => "the leader",
        "anyone" => "anyone",
        "party" => "the party",
        "chosen" => "the member chosen",
        var s when s.StartsWith("best:", StringComparison.Ordinal) => $"the best at {s[5..]}",
        var s when s.StartsWith("worst:", StringComparison.Ordinal) => $"the worst at {s[6..]}",
        var s => "member " + s,
    };

    private static string To(JsonNode? who, string word) => who is null ? "" : word + Who(who, "the leader");

    // " here", " at Ulm and Augsburg", " everywhere": where an effect begins or ends a city state
    private static string StatePlaces(JsonNode? at, Names? names) => at switch
    {
        null => " here",
        JsonArray list => " at " + string.Join(" and ", list.Select(p => StatePlace(p, names))),
        _ when Plain(at) == "everywhere" => " everywhere",
        _ when Plain(at) == "here" => " here",
        _ => " at " + Name(at, names),
    };

    private static string StatePlace(JsonNode? place, Names? names) => Plain(place) == "here" ? "the place the party is in" : Name(place, names);

    // ", for 30 days", or nothing: until a card ends it
    private static string StateTime(JsonNode? time) => time is JsonObject ? $", for {EventWords.Time(time)}" : "";

    private static string Name(JsonNode? id, Names? names)
    {
        var text = Plain(id);
        return names?.Invoke(text) is { Length: > 0 } name ? name : text;
    }

    private static IEnumerable<int> Numbers(JsonNode? value) => value switch
    {
        JsonArray a => a.OfType<JsonValue>().Select(v => v.TryGetValue<int>(out var n) ? n : -1),
        JsonValue v when v.TryGetValue<int>(out var n) => [n],
        _ => [],
    };
}
