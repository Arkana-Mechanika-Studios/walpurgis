using System.Text;
using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Core;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// The details of a mod's quest (docs/MODS.md "Quest details"): its giver, destination, reward and deadline in mod.json; what is drawn
/// when it starts, with the game's running generator and never its made-up-name routine; the $-words; the two conditions on places; the
/// reward paid once; the companion file; and that a quest without details draws nothing and is saved as before there were any.
/// </summary>
public sealed class QuestDetailsTests
{
    // Wittenberg: in the middle of the map, with cities at every distance
    private const int Start = 32;

    /// <summary>A quest with every detail: a merchant gives it, it leads to a near city, and it promises money, an item, fame and standing.</summary>
    private const string Delivery = """
        "delivery": {
          "title": "A parcel for $deliveryDestination",
          "giver": { "draw": "merchant" },
          "destination": { "random": ["city"], "distance": "near" },
          "reward": { "florins": [5, 10], "item": "item:58", "count": 2, "fame": 2, "reputation": [1, 3] },
          "expires": { "days": 30 },
          "journal": { "asked": "$deliveryGiver asked us.", "done": "Done." }
        }
        """;

    /// <summary>A quest as an rc1 mod has it: a title and a journal, with a $ of its own in them.</summary>
    private const string Plain = """ "ring": { "title": "A ring for $5", "journal": { "asked": "The miller lost $his ring." } } """;

    private static ModSet Load(string quests, string pages = """{ "id": "p", "text": "x", "next": 2 }""", string mod = "test-mod", List<string>? log = null) =>
        ModSet.Load([new ModManifest("x", mod, $$"""
            { "version": "1.0", "quests": { {{quests}} }, "cards": [ { "number": 366, "savesAs": 2, "name": "$Test00", "pages": [ {{pages}} ] } ] }
            """, null)], log is null ? null : log.Add);

    private static DataCard Card(string quests, string pages, string mod = "test-mod")
    {
        var lines = new List<string>();
        var set = Load(quests, pages, mod, lines);
        Assert.True(set.Cards.HasModCards, string.Join("\n", lines));
        return (DataCard)set.Cards.Find(366)!;
    }

    private static GameState Game(int place = Start, uint seed = 1)
    {
        var state = CardHarness.NewGame(seed, place);
        state.Data = CardHarness.World!;
        state.Date = new Core.Time.GameDate(8, 10, 3, 1488);
        return state;
    }

    private static CardContext Context(GameState state, ICardScreen? screen = null) =>
        new(state, CardHarness.World!, screen ?? new ScriptedScreen(-1)) { PersonalNames = CardHarness.PersonalNames, OwnWords = text => OriginalMessageText.OwnWords(text)! };

    private static int Do(GameState state, string effects, string quests = Delivery, string mod = "test-mod", string more = "") =>
        Card(quests, $$"""{ "id": "p", "text": "x", "do": {{effects}}, "next": 2 {{more}} }""", mod).Run(Context(state));

    private static bool Holds(GameState state, string condition) =>
        Card(Delivery, $$"""{ "id": "q", "if": "{{condition}}", "next": 2, "otherwise": 3 }""").Run(Context(state)) == 2;

    private static ModQuest Quest(GameState state, string id = "delivery", string mod = "test-mod") => ModStates.All(state)[mod].Quests[id];

    private static int Destination(GameState state, string mod = "test-mod") =>
        Assert.IsType<ModQuestTarget.Place>(Quest(state, mod: mod).Details!.Destination).Index;

    // the next rolls of the game: the same after two histories only when both drew alike
    private static List<int> Rolls(GameState state) => [.. Enumerable.Range(0, 12).Select(_ => state.Random.Below(1000))];

    // ---- the draws -----------------------------------------------------------------------------------------------------------

    [Fact]
    public void TheDetailsAreDrawnOnceWithTheRunningGeneratorGiverThenDestinationThenReward()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var twin = Game();
        Do(state, """{ "startQuest": "delivery" }""");
        // the same rolls made by hand on a twin of the game: a first name, a merchant family, a city, the florins, the standing. The
        //   generator goes on from them, so nothing seeded it anew (the game's routine for made-up names does)
        var first = twin.Random.Below(0x6C);
        var family = twin.Random.Below(0x10);
        var cities = QuestDetails.Candidates(twin, new QuestDestination(null, ["city"], "near"));
        var city = cities[twin.Random.Below(cities.Count)];
        var florins = 5 + twin.Random.Below(6);
        var standing = 1 + twin.Random.Below(3);
        var details = Quest(state).Details!;
        Assert.Equal("merchant", details.Giver!.List);
        Assert.Equal([first, family], details.Giver.Names);
        Assert.Equal(city, Destination(state));
        Assert.Equal(new ModQuestReward(florins, standing), details.Reward);
        Assert.Equal(Start, details.From);
        Assert.False(details.OnRoad);
        Assert.Equal(Rolls(twin), Rolls(state));
        // the quest's own deadline, as the effect gives none; an effect's own goes before it
        Assert.Equal(Quest(state).StartHour + 30 * 24, Quest(state).DeadlineHour);
        var other = Game();
        Do(other, """{ "startQuest": "delivery", "expires": { "days": 3 } }""");
        Assert.Equal(Quest(other).StartHour + 3 * 24, Quest(other).DeadlineHour);
        // started again: nothing is drawn
        var rolls = Game();
        Do(rolls, """[ { "startQuest": "delivery" }, { "startQuest": "delivery" } ]""");
        Assert.Equal(Rolls(other), Rolls(rolls));
    }

    [Theory]
    [InlineData(Plain, "ring")]
    [InlineData(""" "fixed": { "title": "t", "journal": { "a": "x" }, "giver": { "name": "Brother Anselm" }, "destination": { "place": "city:12" }, "reward": { "florins": 7, "reputation": 2 } } """, "fixed")]
    public void AQuestWithoutDetailsAndOneWithFixedDetailsDrawNothing(string quests, string id)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var twin = Game();
        Do(state, $$"""{ "startQuest": "{{id}}" }""", quests);
        Assert.Equal(id == "ring", Quest(state, id).Details is null);
        Assert.Equal(Rolls(twin), Rolls(state));
    }

    [Fact]
    public void TheRoutineForMadeUpNamesIsNotUsed()
    {
        // CardContext.RandomName seeds the game's generator anew: no code of the mods' quests may call it
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Darklands.slnx")))
        {
            folder = folder.Parent;
        }
        foreach (var file in Directory.EnumerateFiles(Path.Combine(folder!.FullName, "src", "Darklands.Simulation", "Mods"), "*.cs"))
        {
            Assert.DoesNotContain(".RandomName(", File.ReadAllText(file), StringComparison.Ordinal);
        }
    }

    // ---- the words -----------------------------------------------------------------------------------------------------------

    // a text as a running card of the mod shows it
    private static string Shown(GameState state, string text, IReadOnlyList<QuestDeclaration> quests, Action<CardContext>? wire = null)
    {
        var context = Context(state);
        wire?.Invoke(context);
        context.ModWord = QuestWords.For(quests, context);
        return Encoding.ASCII.GetString(TextVariables.Expand(Encoding.ASCII.GetBytes(text), context));
    }

    [Fact]
    public void TheWordsNameWhatWasDrawnAndAreNeutralBeforeTheStart()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var quests = Load(Delivery).Played[0].Quests;
        var state = Game();
        const string text = "$deliveryGiver|$deliveryFrom|$deliveryDestination|$deliveryReward|$deliveryDays|$delivery|$otherGiver|$PlaceName.";
        var here = state.Locations[Start].Name;
        Assert.Equal($"someone|a place|a place|a reward|30|$delivery|$otherGiver|{here}.", Shown(state, text, quests));
        Do(state, """{ "startQuest": "delivery" }""");
        var names = CardHarness.PersonalNames;
        var details = Quest(state).Details!;
        var giver = names.Name(NameTable.MenFirstNames, details.Giver!.Names[0]) + " " + names.Name(NameTable.MerchantFamilies, details.Giver.Names[1]);
        var item = CardHarness.World!.ItemName(58);
        Assert.Equal($"{giver}|{here}|{state.Locations[Destination(state)].Name}|{details.Reward!.Florins} florins, two {ItemInASentence.Many(item)}, fame and a better name in {here}|30|$delivery|$otherGiver|{here}.",
            Shown(state, text, quests));
        // a pack's words for a place, and the program's own texts, are asked for when the text is drawn: numbers are kept, not words
        Assert.Equal("ORT|EIN ORT", Shown(state, "$deliveryDestination|$deliveryFrom", quests, c =>
        {
            c.Translation = key => key == DataNames.Location(Destination(state)) ? "ORT" : key == DataNames.Location(Start) ? "EIN ORT" : null;
        }));
    }

    [Fact]
    public void TheWordsWorkInTheTextsOfTheirOwnModsCardsOnlyAndNotInACardUnderIt()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        CardContext? context = null;
        var seen = new List<string>();
        var screen = new WordScreen(() => seen.Add(TextVariables.ValueShown("deliveryDestination", context!)));
        context = Context(state, screen);
        Card(Delivery, """{ "id": "p", "text": "x", "do": { "startQuest": "delivery" }, "next": 2 }""").Run(context);
        Card(Delivery, """{ "id": "p", "text": "x", "next": 2 }""").Run(context);
        // another mod with no such quest, then no card at all
        Card(Plain, """{ "id": "p", "text": "x", "next": 2 }""", "other-mod").Run(context);
        Assert.Equal(["a place", state.Locations[Destination(state)].Name, "$deliveryDestination"], seen);
        Assert.Null(context.ModWord);
    }

    // a screen that looks at the context whenever a card shows a text
    private sealed class WordScreen(Action shown) : ICardScreen
    {
        public void Show(string cardName, string picture)
        {
        }

        public void ShowPicture(string picture)
        {
        }

        public void Text(int block, TextFrame frame = TextFrame.OnPicture) => shown();

        public int Choose(int block, IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint = null) => 0;

        public void Post(GameMessage message)
        {
        }

        public void Tell(GameText message, int member = OptionHint.WholeParty)
        {
        }

        public void PassTime(int hours)
        {
        }
    }

    [Fact]
    public void AMenuLineHasTheWordsOfItsOwnMod()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var lines = new List<string>();
        var set = ModSet.Load([new ModManifest("x", "test-mod", $$"""
            { "version": "1.0", "quests": { {{Delivery}} },
              "cards": [ { "number": 366, "savesAs": 2, "name": "$Test00", "pages": [ { "id": "p", "text": "x", "next": 2 } ] } ],
              "attachments": [ { "at": "cityGate", "card": 366, "text": "...take the parcel to $deliveryDestination." } ] }
            """, null)], lines.Add);
        Assert.True(set.Attachments.Count == 1, string.Join("\n", lines));
        var state = Game();
        Do(state, """{ "startQuest": "delivery" }""");
        var context = Context(state);
        var line = Assert.Single(new ModAttachments(set.Attachments, context).At(set.Attachments[0].At.DayCard)!);
        // the card that ran before has other words: the line's own mod's count, and the card's come back after
        context.ModWord = _ => "WRONG";
        var drawn = Encoding.ASCII.GetString(line.Expand(context, () => TextVariables.Expand(line.Text, context)));
        Assert.Equal($"...take the parcel to {state.Locations[Destination(state)].Name}.", drawn);
        Assert.Equal("WRONG", context.ModWord("any"));
    }

    [Fact]
    public void ATitleOrAJournalHasOnlyTheQuestWordsFilledIn()
    {
        string? Word(string name) => name == "deliveryGiver" ? "Konrad" : null;
        Assert.Equal("Konrad, $5 and $his ring$", QuestWords.Fill("$deliveryGiver, $5 and $his ring$", Word));
        Assert.Equal("KonradKonrad $deliveryGiverX $", QuestWords.Fill("$deliveryGiver$deliveryGiver $deliveryGiverX $", Word));
        Assert.Equal("", QuestWords.Fill("", Word));
    }

    [Fact]
    public void AQuestGivenOnTheRoadRemembersTheNearestCityAndThatItWasOnTheRoad()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        state.MapPosition = state.Locations[Start].Position with { Y = state.Locations[Start].Y + 6 };
        state.CurrentLocation = GameState.Wilderness;
        Do(state, """{ "startQuest": "delivery" }""");
        var details = Quest(state).Details!;
        Assert.True(details.OnRoad);
        Assert.Equal(LocationRules.NearestCity(state, state.MapPosition.X, state.MapPosition.Y), details.From);
        var quests = Load(Delivery).Played[0].Quests;
        Assert.Equal($"the road near {state.Locations[details.From].Name}", Shown(state, "$deliveryFrom", quests));
    }

    // ---- the conditions ------------------------------------------------------------------------------------------------------

    [Fact]
    public void AtTheDestinationAndAtTheGiversPlaceAskForTheVeryPlaceNotTheRoadNearIt()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Assert.False(Holds(state, "quest.delivery.atDestination or quest.delivery.atGiver"));
        Do(state, """{ "startQuest": "delivery" }""");
        Assert.True(Holds(state, "quest.delivery.atGiver and not quest.delivery.atDestination"));
        var to = Destination(state);
        // outside its walls, where at(city:N) holds already
        state.CurrentLocation = GameState.Wilderness;
        state.MapPosition = state.Locations[to].Position with { Y = state.Locations[to].Y + 1 };
        Assert.False(Holds(state, "quest.delivery.atDestination or quest.delivery.atGiver"));
        state.CurrentLocation = to;
        Assert.True(Holds(state, "quest.delivery.atDestination and not quest.delivery.atGiver"));
        // met on the road beside it: the game names the place it is passing, the party is not in it
        ModStates.SetEncounterUnderWay(state, true);
        Assert.False(Holds(state, "quest.delivery.atDestination"));
    }

    // ---- the reward ----------------------------------------------------------------------------------------------------------

    private static int ItemsHeld(GameState state, int code) =>
        state.Party.Slots.Sum(m => m.Pack.Where(s => s.Code == code).Sum(s => s.Count));

    [Fact]
    public void TheRewardIsPaidOnceInFullWhileActiveOrDone()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Do(state, """{ "payReward": "delivery" }""");
        var (money, items, fame) = (state.Party.Purse.TotalPfennigs, ItemsHeld(state, 58), state.Party.Fame);
        Do(state, """{ "startQuest": "delivery" }""");
        var standing = LocationRules.Reputation(state, Start);
        // paid elsewhere: the standing rises where the quest was given
        state.CurrentLocation = Destination(state);
        Do(state, """[ { "endQuest": "delivery", "outcome": "done" }, { "payReward": "delivery" }, { "payReward": "delivery" } ]""");
        var reward = Quest(state).Details!.Reward!;
        Assert.True(Quest(state).Details!.Paid);
        Assert.Equal(money + reward.Florins * 240, state.Party.Purse.TotalPfennigs);
        Assert.Equal(items + 2, ItemsHeld(state, 58));
        Assert.True(state.Party.Fame > fame);
        Assert.Equal(standing + reward.Reputation, LocationRules.Reputation(state, Start));
        Do(state, """{ "payReward": "delivery" }""");
        Assert.Equal(money + reward.Florins * 240, state.Party.Purse.TotalPfennigs);
        // forgotten and started again: another quest, another reward
        Do(state, """[ { "endQuest": "delivery", "forget": true }, { "startQuest": "delivery" }, { "payReward": "delivery" } ]""");
        Assert.Equal(items + 4, ItemsHeld(state, 58));
    }

    [Theory]
    [InlineData("""{ "endQuest": "delivery", "outcome": "failed" }""", 0)]
    [InlineData("""{ "hours": 1 }""", 31 * 24)]
    public void AFailedOrExpiredQuestPaysNothing(string end, int hoursLater)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Do(state, """{ "startQuest": "delivery" }""");
        Do(state, end);
        state.Date = state.Date.AddHours(hoursLater);
        var money = state.Party.Purse.TotalPfennigs;
        Do(state, """{ "payReward": "delivery" }""");
        Assert.Equal(money, state.Party.Purse.TotalPfennigs);
        Assert.False(Quest(state).Details!.Paid);
    }

    [Fact]
    public void WithNoRoomForTheItemNothingIsPaidAndThePartyCanComeBack()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Do(state, """{ "startQuest": "delivery" }""");
        var full = CardHarness.World!.ItemDefinitions.Where(i => i.Code != 58 && i.Code < 200).Take(Inventory.MaxStacks).ToList();
        foreach (var member in state.Party.Slots.Where(m => m.OccupiesSlot))
        {
            member.Pack.Clear();
            member.Pack.AddRange(full.Select(item => new Core.Characters.ItemStack(item.Code, item.Type, item.Quality, 1, item.Weight)));
        }
        var money = state.Party.Purse.TotalPfennigs;
        Assert.Equal(3, Do(state, """{ "payReward": "delivery" }""", more: """, "ifNoRoom": 3"""));
        Assert.Equal(money, state.Party.Purse.TotalPfennigs);
        Assert.False(Quest(state).Details!.Paid);
        state.Party.Slots[0].Pack.Clear();
        Assert.Equal(2, Do(state, """{ "payReward": "delivery" }""", more: """, "ifNoRoom": 3"""));
        Assert.True(Quest(state).Details!.Paid);
        Assert.Equal(2, ItemsHeld(state, 58));
    }

    [Fact]
    public void TwoQuestsOfOneModAndTheSameIdInTwoModsKeepTheirOwnDetails()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var both = Delivery + "," + Delivery.Replace("\"delivery\"", "\"letter\"", StringComparison.Ordinal);
        Do(state, """[ { "startQuest": "delivery" }, { "startQuest": "letter" } ]""", both);
        Do(state, """{ "startQuest": "delivery" }""", mod: "other-mod");
        Do(state, """{ "payReward": "letter" }""", both);
        Assert.False(Quest(state).Details!.Paid);
        Assert.True(Quest(state, "letter").Details!.Paid);
        Assert.False(Quest(state, mod: "other-mod").Details!.Paid);
        Assert.NotSame(Quest(state).Details, Quest(state, mod: "other-mod").Details);
        Assert.NotEqual(Quest(state).Details!.Giver!.Names, Quest(state, mod: "other-mod").Details!.Giver!.Names);
    }

    // ---- the companion file --------------------------------------------------------------------------------------------------

    internal static (SaveFolder Folder, string Name, JsonObject Quests) Save(GameState state, ModSet set)
    {
        var folder = new SaveFolder(TempCopies.Create("darklands-questdetails-"))
        {
            Mods = new SaveMods
            {
                Active = set.Marks,
                SavedCardOf = n => set.Cards.ModCards.TryGetValue(n, out var r) ? r.SavesAs : null,
                HasCard = set.Cards.Contains,
                State = set.State,
                Quests = set.Quests,
            },
        };
        var name = folder.Save(state, "quest details", music: true, soundEffects: true);
        var json = JsonNode.Parse(File.ReadAllText(Path.Combine(folder.Path, ModdedSaves.CompanionOf(name))))!;
        return (folder, name, FindQuests(json)!);
    }

    private static JsonObject? FindQuests(JsonNode? node) => node switch
    {
        JsonObject o when o["quests"] is JsonObject quests => quests,
        JsonObject o => o.Select(p => FindQuests(p.Value)).FirstOrDefault(q => q is not null),
        JsonArray a => a.Select(FindQuests).FirstOrDefault(q => q is not null),
        _ => null,
    };

    [Fact]
    public void AQuestWithoutDetailsIsSavedAsBeforeThereWereAny()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Do(state, """{ "startQuest": "ring", "expires": { "days": 2 } }""", Plain);
        var start = ModStates.HourNumber(state.Date);
        // the very text 1.3.0 rc1 writes for it
        Assert.Equal($"{{\"ring\":{{\"status\":\"active\",\"start\":{start},\"deadline\":{start + 48},\"entries\":[\"asked\"]}}}}",
            Save(state, Load(Plain)).Quests.ToJsonString());
    }

    [Fact]
    public void TheDetailsAreSavedAsNumbersAndReadBackWithoutADraw()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Do(state, """{ "startQuest": "delivery" }""");
        var details = Quest(state).Details!;
        var (folder, name, quests) = Save(state, Load(Delivery));
        var saved = quests["delivery"]!.AsObject();
        Assert.Equal(["status", "start", "deadline", "entries", "from", "onRoad", "giver", "destination", "reward", "paid"], saved.Select(p => p.Key).Order(StringComparer.Ordinal)
            .OrderBy(k => Array.IndexOf(["status", "start", "deadline", "entries", "from", "onRoad", "giver", "destination", "reward", "paid"], k)));
        // the destination is an object, so another kind of destination can have a key of its own
        Assert.Equal("{\"place\":" + Destination(state) + "}", saved["destination"]!.ToJsonString());
        var back = folder.Load(name, CardHarness.World!);
        Assert.Empty(back.Mods.Notes);
        var twin = folder.Load(name, CardHarness.World!).State;
        var read = Quest(back.State).Details!;
        Assert.Equal((details.From, details.OnRoad, details.Paid, details.Destination, details.Reward), (read.From, read.OnRoad, read.Paid, read.Destination, read.Reward));
        Assert.Equal(details.Giver!.Names, read.Giver!.Names);
        Assert.Equal(Rolls(twin), Rolls(back.State));
    }

    [Fact]
    public void AQuestStartedBeforeItsModHadDetailsKeepsNeutralWordsAndPaysNothing()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Do(state, """{ "startQuest": "delivery" }""", """ "delivery": { "title": "t", "journal": { "asked": "x" } } """);
        var (folder, name, _) = Save(state, Load(Delivery));
        var loaded = folder.Load(name, CardHarness.World!).State;
        loaded.Data = CardHarness.World!;
        Assert.Null(Quest(loaded).Details);
        Assert.Equal("someone to a place", Shown(loaded, "$deliveryGiver to $deliveryDestination", Load(Delivery).Played[0].Quests));
        Assert.False(Holds(loaded, "quest.delivery.atDestination or quest.delivery.atGiver"));
        var money = loaded.Party.Purse.TotalPfennigs;
        Do(loaded, """{ "payReward": "delivery" }""");
        Assert.Equal(money, loaded.Party.Purse.TotalPfennigs);
    }

    // ---- mod.json ------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("""\"giver\": \"Anselm\" """, "\"giver\" must be { \"name\"")]
    [InlineData("""\"giver\": { \"draw\": \"king\" }""", "\"draw\" must be one of man, woman, merchant, merchantWoman, manFirstName, womanFirstName")]
    [InlineData("""\"giver\": { \"name\": \"the $he\" }""", "\"name\" must be a name")]
    [InlineData("""\"giver\": { \"name\": \"Пётр\" }""", "letters the game can show")]
    [InlineData("""\"destination\": \"city:12\" """, "\"destination\" must be { \"place\"")]
    [InlineData("""\"destination\": { \"place\": \"here\" }""", "the party is there already")]
    [InlineData("""\"destination\": { \"place\": \"city:92\" }""", "\"destination\": \"place\" must be")]
    [InlineData("""\"destination\": { \"random\": [ \"lake\" ] }""", "a list of kinds of places, each once: city, village, castle, monastery, miningVillage")]
    [InlineData("""\"destination\": { \"random\": [ \"city\" ], \"distance\": \"close\" }""", "\"distance\" must be one of near, medium, far, any")]
    [InlineData("""\"reward\": {}""", "with one of the first four at least")]
    [InlineData("""\"reward\": { \"hidden\": true }""", "with one of the first four at least")]
    [InlineData("""\"reward\": { \"florins\": [10, 5] }""", "\"florins\" must be a whole number from 1 to 1000")]
    [InlineData("""\"reward\": { \"florins\": 5, \"count\": 2 }""", "\"count\" goes with \"item\"")]
    [InlineData("""\"reward\": { \"item\": \"item:999\" }""", "\"reward\": \"item\" must be one of the game's items")]
    [InlineData("""\"reward\": { \"fame\": 6 }""", "\"fame\" must be a whole number from 1 to 5")]
    [InlineData("""\"reward\": { \"reputation\": 51 }""", "\"reputation\" must be a whole number from 1 to 50")]
    [InlineData("""\"expires\": 30""", "\"expires\" must be { \"days\": N }")]
    public void DetailsTheGameCannotKeepAreAProblemNamingTheQuest(string detail, string problem)
    {
        var lines = new List<string>();
        var set = Load("\"ring\": { \"title\": \"t\", \"journal\": { \"a\": \"x\" }, " + detail.Replace("\\\"", "\"", StringComparison.Ordinal) + " }", log: lines);
        Assert.False(set.Cards.HasModCards);
        Assert.True(lines.Any(l => l.StartsWith("test-mod: quest \"ring\"", StringComparison.Ordinal) && l.Contains(problem, StringComparison.Ordinal)), string.Join("\n", lines));
    }

    [Theory]
    [InlineData("""{ "id": "p", "text": "x", "do": { "payReward": "ring" }, "next": 2 }""", "the quest \"ring\" promises no \"reward\"")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "payReward": "ring", "entry": "asked" }, "next": 2 }""", "\"entry\" goes with")]
    [InlineData("""{ "id": "q", "if": "quest.ring.atDestination", "next": 2, "otherwise": 3 }""", "needs a \"destination\" in the quest \"ring\"")]
    [InlineData("""{ "id": "q", "if": "quest.ring.atGiver", "next": 2, "otherwise": 3 }""", "only then is the place remembered")]
    public void ACardCannotUseADetailItsQuestDoesNotHave(string page, string problem)
    {
        var lines = new List<string>();
        Assert.False(Load(Plain, page, log: lines).Cards.HasModCards);
        Assert.True(lines.Any(l => l.Contains(problem, StringComparison.Ordinal)), string.Join("\n", lines));
    }

    [Fact]
    public void AScenarioStartsAQuestWithItsDetailsAndAChosenDestination()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var quests = Load(Delivery).Played[0].Quests;
        ScenarioQuest quest = new() { Mod = "test-mod", Id = "delivery", Entries = ["asked"] };
        var drawn = Game();
        new GameScenario { Card = 366, Place = Start, ModQuests = [quest] }.Apply(drawn, quests: quests);
        Assert.Equal(Start, Quest(drawn).Details!.From);
        Assert.NotEqual(Start, Destination(drawn));
        // opened at the destination: given in the nearest city, not where the party stands
        var there = Game();
        new GameScenario { Card = 366, Place = Start, ModQuests = [quest with { Destination = Start }] }.Apply(there, quests: quests);
        Assert.True(Holds(there, "quest.delivery.atDestination and not quest.delivery.atGiver"));
    }

    [Fact]
    public void ATypedGiversNameHasAKeyForATranslation()
    {
        Assert.Equal("mod:test-mod/quest-delivery-giver", ModTextKeys.QuestGiver("test-mod", "delivery"));
        var quest = new QuestDeclaration("test-mod", "delivery", "t", []) { Giver = new QuestGiver("Brother Anselm", null) };
        var speech = new QuestSpeech
        {
            Words = t => t.Id, Place = _ => "", Spot = (_, _) => null, Item = _ => "", Name = (_, _) => "", Money = _ => "",
            ModText = key => key == "mod:test-mod/quest-delivery-giver" ? "Bruder Anselm" : null,
        };
        Assert.Equal("Bruder Anselm", QuestWords.GiverName(quest, new ModQuestDetails(), speech));
    }
}
