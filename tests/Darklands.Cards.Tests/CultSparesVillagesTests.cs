using System.Globalization;
using System.Text.Json;
using Darklands.Cards.Scripts;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Events;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;
using Darklands.Core.Time;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using static Darklands.Cards.Tests.DragonSparesVillagesTests;

namespace Darklands.Cards.Tests;

/// <summary>
/// The witch cult on a mod's map: a village the mods' stories need counts as one without the evil, wherever the game asks for it
/// (docs/MODS.md "The game's quests on your map"). Which villages those are is the dragon's rule (<see cref="DragonSparesVillagesTests"/>,
/// whose made-up lands are used here). Every other village, and every village at home, is as it always was.
/// </summary>
public sealed class CultSparesVillagesTests
{
    private const int Square = 0x85, Schulz = 0x86, Lodging = 0x89, Chapel = 0x8B;

    /// <summary>The travel map, the village a witch cult has taken, and the cult's altar.</summary>
    private const int Map = 0x0C, Taken = 0x8A, Altar = 0x8E;

    /// <summary>The hours of the visits: mass is held in the morning, and the cult comes to a sleeper late in the day.</summary>
    private const int Morning = 7, Evening = 20;

    /// <summary>Every line that asks for the evil: the card, its line and the hour.</summary>
    private static readonly (int Card, int Line, int Hour)[] Lines =
    [
        (Square, 4, Morning),
        (Schulz, 0, Morning), (Schulz, 2, Morning), (Schulz, 3, Morning),
        (Lodging, 1, Evening), (Lodging, 2, Evening),
        (Chapel, 0, Morning), (Chapel, 1, Morning), (Chapel, 2, Morning),
    ];

    private static readonly string[] Villages = ["eelwick", "holt", "mere"];

    private const string AStoryOfEelwick = """ "arrivals": [ { "at": "northland:eelwick", "card": 366 } ], """;

    /// <summary>What a run of a card did: its next card, what it showed, its battles, and everything it may change.</summary>
    private sealed record Outcome(int Next, string Shown, int Battles, string Places, string Party, string Events, GameDate Date, int Here, int Draws);

    private static Card CardOf(int number) => number switch
    {
        Square => new HamletSquare(), Schulz => new VillageSchulz(), Lodging => new OldWomansLodging(), Chapel => new VillageChapel(),
        _ => throw new ArgumentOutOfRangeException(nameof(number)),
    };

    // the events, all but the evil itself
    private static string Events(GameState s) =>
        string.Join("\n", s.Events.All().Where(e => e.Event.Kind != EventKinds.VillageEvil).Select(e => JsonSerializer.Serialize(e.Event)));

    private static void PutTheEvilOver(GameState s, int village) =>
        s.Events.Create(-2, village, 0, EventKinds.VillageEvil, 0, 0, 0, 26280, 0, 0);

    // before any of the visits' hours, with a saint to pray to and the money for a meal
    private static void MakeReady(GameState s)
    {
        s.Date = s.Date with { Hour = 0 };
        s.Party.Slots[0].Saints.Add(0x42);
        s.Party.Purse = Core.Economy.Money.From(5, 0, 0);
    }

    // a game in the village, with the evil over it or not
    private static GameState Game(WorldData world, string village, bool evil, uint seed = 1, RulePreset preset = RulePreset.Original)
    {
        var s = MadeUpMap.Game(world, seed: seed);
        s.Behaviour = OriginalBehaviour.Of(preset);
        MakeReady(s);
        s.CurrentLocation = Village(s, village).Index;
        s.MapPosition = Village(s, village).Position;
        if (evil)
        {
            PutTheEvilOver(s, s.CurrentLocation);
        }
        return s;
    }

    // one choice at the card: the line, once. Prayers are heard, battles are won
    private static Outcome Run(GameState s, int card, int line, int hour)
    {
        s.Date = s.Date with { Hour = (short)hour };
        s.CurrentCard = card;
        var screen = new OneChoice(line);
        var battles = 0;
        var c = new CardContext(s, (WorldData)s.Data, screen)
        {
            PersonalNames = CardHarness.PersonalNames, SaintPrayer = (_, _) => 1,
            Battle = (_, _, _) =>
            {
                battles++;
                return 0;
            },
        };
        try
        {
            CardOf(card).Run(c);
        }
        catch (OneChoice.SecondMenuException)
        {
            // the card stays and asks again: the choice is done
        }
        return new Outcome(c.Next, string.Join("; ", screen.Log), battles, string.Join(" ", s.Locations.Select(Look)),
            string.Join("\n", s.Party.Slots.Select(m => string.Join(",", m.Attributes) + "|" + string.Join(",", m.Skills))), Events(s), s.Date,
            s.CurrentLocation, Drawn(s));
    }

    /// <summary>A screen that takes one line, and ends the card at its second menu.</summary>
    private sealed class OneChoice(int line) : ICardScreen
    {
        public sealed class SecondMenuException : Exception;

        public List<string> Log { get; } = [];

        private bool _chosen;

        public void Show(string cardName, string picture) => Log.Add($"show {cardName} {picture}");

        public void ShowPicture(string picture) => Log.Add($"picture {picture}");

        public void Text(int block, TextFrame frame = TextFrame.OnPicture) => Log.Add($"text {block}");

        public int Choose(int block, IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint = null)
        {
            if (_chosen)
            {
                throw new SecondMenuException();
            }
            Assert.Equal(OptionState.Enabled, options[line]);
            _chosen = true;
            return line;
        }

        public void Tell(GameText message, int member = OptionHint.WholeParty) => Log.Add("tell");

        public void Post(GameMessage message) => Log.Add("post");

        public void PassTime(int hours) => Log.Add($"time {hours}");
    }

    // ---- on a mod's map ----

    /// <summary>
    /// At every line that asks for the evil, in every mode: a needed village under it does what it does without it, to the last draw; a free
    /// one does something else, and is lost where the cult attacks.
    /// </summary>
    [Fact]
    public void ANeededVillageIsAsOneWithoutTheEvil()
    {
        var world = Played(Folder(Villages, AStoryOfEelwick));
        foreach (var preset in Presets)
        {
            foreach (var (card, line, hour) in Lines)
            {
                var different = 0;
                for (var seed = 1u; seed <= 20; seed++)
                {
                    Outcome At(string village, bool evil) => Run(Game(world, village, evil, seed, preset), card, line, hour);
                    var needed = At("eelwick", evil: true);
                    Assert.Equal(At("eelwick", evil: false), needed);
                    Assert.Equal(0, needed.Battles);
                    var free = At("holt", evil: true);
                    different += free != At("holt", evil: false) ? 1 : 0;
                    var attacks = (card, line) is (Schulz, 3) or (Lodging, 1) or (Lodging, 2);
                    Assert.Equal(attacks ? 1 : 0, free.Battles);
                }
                Assert.True(different == 20, $"card 0x{card:X} line {line}: {different} of 20");
            }
        }
    }

    /// <summary>A free village is lost as ever: the cult's card stands there from now on. A needed one keeps its own.</summary>
    [Theory]
    [InlineData(Schulz, 3, Altar)]
    [InlineData(Lodging, 1, Taken)]
    [InlineData(Lodging, 2, Taken)]
    public void OnlyAFreeVillageIsLostToTheCult(int card, int line, int next)
    {
        var world = Played(Folder(Villages, AStoryOfEelwick));
        var (needed, free) = (Game(world, "eelwick", evil: true), Game(world, "holt", evil: true));
        var whole = Look(needed.Here!);
        Run(needed, card, line, Evening);
        Assert.Equal(whole, Look(needed.Here!));
        Assert.Equal(next, Run(free, card, line, Evening).Next);
        Assert.Equal(Taken, free.Here!.ArrivalCard);
    }

    /// <summary>
    /// The square notes the evil as ever, over a needed village too, for the same three years and with the same draws. There it is marked as
    /// spared (type 1), and that is all that differs.
    /// </summary>
    [Fact]
    public void TheEvilIsNotedAsEver()
    {
        var (story, bare) = (Played(Folder(Villages, AStoryOfEelwick)), Played(Folder(Villages)));
        var evil = 0;
        for (var partySeed = 0; partySeed < 40; partySeed++)
        {
            GameState After(WorldData world)
            {
                var s = Game(world, "eelwick", evil: false);
                s.Party.Seed = partySeed;
                Run(s, Square, 5, Morning);
                return s;
            }
            var (needed, free) = (After(story), After(bare));
            var noted = free.Events.At(EventKinds.VillageEvil, free.CurrentLocation);
            static IEnumerable<string> Noted(GameState s, int type) => s.Events.All().Select(e => JsonSerializer.Serialize(e.Event)
                + (e.Event.Kind == EventKinds.VillageEvil && e.Event.Type != type ? "wrong type" : ""));
            Assert.Equal(Noted(free, 0).Select(e => e.Replace("\"Kind\":61,\"Type\":0", "\"Kind\":61,\"Type\":1", StringComparison.Ordinal)), Noted(needed, 1));
            Assert.Equal(Drawn(free), Drawn(needed));
            Assert.Equal(noted, MapQuests.IsUnderTheEvil(free, free.CurrentLocation));
            Assert.False(MapQuests.IsUnderTheEvil(needed, needed.CurrentLocation));
            evil += noted ? 1 : 0;
        }
        Assert.InRange(evil, 2, 20);
    }

    /// <summary>
    /// The days in an old woman's house: in a free village under the evil the first one does not pass (the cult comes that night), in a
    /// needed one they pass as in any village.
    /// </summary>
    [Fact]
    public void TheStayInANeededVillageGoesOn()
    {
        var world = Played(Folder(Villages, AStoryOfEelwick));
        StayEnd FirstDay(string village, bool evil) => new CampStay(Game(world, village, evil), CampPlace.OtherLodging).SpendDay();
        Assert.Equal(StayEnd.Over, FirstDay("holt", evil: true));
        Assert.Equal(StayEnd.None, FirstDay("holt", evil: false));
        Assert.Equal(StayEnd.None, FirstDay("eelwick", evil: true));
    }

    /// <summary>
    /// A village no mod names, under the evil, with the party in it all the while: it is dangerous, then a quest is given there and the
    /// Schulz can be accused without harm; so it stays until the reward is fetched. When the party has not been on the square meanwhile, the
    /// evil is back then. When it has, the village stays spared: its people do not fall upon the party the night the quest is paid.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AVillageCountsAsNeededOnlyAsLongAsItsQuestLasts(bool onTheSquare)
    {
        var folder = Folder(Villages, """
            "quests": { "hunt": { "title": "The hunt", "destination": { "random": ["village"] }, "reward": { "florins": 5 }, "journal": { "asked": "Go." } } },
            """);
        var world = Played(folder);
        var definition = ModSet.Load([ModFolders.Read(folder)]).Played.Single().Quests.Single();
        var s = Game(world, "holt", evil: true);
        Assert.True(MapQuests.IsUnderTheEvil(s, s.CurrentLocation));

        var details = QuestDetails.Draw(s, s.Random.Below, definition)!;
        var quest = new ModQuest { StartHour = ModStates.HourNumber(s.Date), Details = details, Status = QuestStatus.Active };
        ModStates.Of(s, MadeUpMap.Mod).Quests["hunt"] = quest;
        var goal = Village(s, ((ModQuestTarget.OnAMap)details.Destination!).Id).Index;
        PutTheEvilOver(s, goal);
        Assert.False(MapQuests.IsUnderTheEvil(s, s.CurrentLocation));
        Assert.False(MapQuests.IsUnderTheEvil(s, goal));
        var accused = Run(s, Schulz, 3, Morning);
        Assert.Equal((Map, 0), (accused.Next, accused.Battles));
        Assert.NotEqual(Taken, s.Here!.ArrivalCard);
        if (onTheSquare)
        {
            Run(s, Square, 5, Morning);
        }

        // done, but not paid yet: the goal is free, the giver's village is not
        ModStates.Of(s, MadeUpMap.Mod).Quests["hunt"] = new ModQuest { StartHour = quest.StartHour, Details = details, Status = QuestStatus.Done };
        Assert.True(MapQuests.IsUnderTheEvil(s, goal));
        Assert.False(MapQuests.IsUnderTheEvil(s, s.CurrentLocation));

        details.Paid = true;
        Assert.Equal(!onTheSquare, MapQuests.IsUnderTheEvil(s, s.CurrentLocation));
        // (back on the square, now that nothing needs the village: that changes nothing either)
        Run(s, Square, 5, Morning);
        var last = Run(s, Lodging, 1, Evening);
        Assert.Equal(onTheSquare ? 0 : 1, last.Battles);
        Assert.Equal(!onTheSquare, s.Here!.ArrivalCard == Taken);
        if (!onTheSquare)
        {
            return;
        }

        // the three years over, the village is judged anew
        foreach (var (slot, _) in s.Events.All().Where(e => e.Event.Kind == EventKinds.VillageEvil && e.Event.Location == s.CurrentLocation).ToList())
        {
            s.Events.Put(slot, null);
        }
        s.Party.Seed = -(s.Here.X + s.Here.Y);
        Run(s, Square, 5, Morning);
        Assert.True(MapQuests.IsUnderTheEvil(s, s.CurrentLocation));
    }

    /// <summary>
    /// The spared evil is in the saved game of the map: after loading, with the mod's story gone from the mod, the village is still spared.
    /// </summary>
    [Fact]
    public void ASparedVillageIsSparedInTheSavedGame()
    {
        var s = AshoreIn(Played(Folder(Villages, AStoryOfEelwick)), "eelwick");
        MakeReady(s);
        PutTheEvilOver(s, s.CurrentLocation);
        Run(s, Square, 5, Morning);
        var loaded = SavedAndLoaded(s, Played(Folder(Villages)));
        Assert.True(loaded.Events.At(EventKinds.VillageEvil, loaded.CurrentLocation));
        Assert.Empty(loaded.Data.Map!.NamedInStories);
        Assert.False(MapQuests.IsUnderTheEvil(loaded, loaded.CurrentLocation));
        Assert.Equal(0, Run(loaded, Lodging, 1, Evening).Battles);
    }

    /// <summary>
    /// A village the cult had taken before a story needed it stays the cult's: its card is shown, and leads to the altar as ever.
    /// </summary>
    [Fact]
    public void AVillageAlreadyLostStaysLost()
    {
        var s = Game(Played(Folder(Villages, AStoryOfEelwick)), "eelwick", evil: true);
        s.Here!.ArrivalCard = Taken;
        s.CurrentCard = Taken;
        var c = new CardContext(s, (WorldData)s.Data, new ScriptedScreen(0)) { PersonalNames = CardHarness.PersonalNames, Battle = (_, _, _) => 0 };
        Assert.Equal(Altar, new WitchCultVillage().Run(c));
        Assert.Equal(Taken, s.Here!.ArrivalCard);
    }

    // ---- the main story ----

    /// <summary>
    /// The cult's people let slip where and when the next sabbat is. Where a story needs every village nobody of them speaks: the sabbat is
    /// planned the same, and the witch met on the road still tells its place.
    /// </summary>
    [Fact]
    public void TheMainStoryDoesNotNeedAVillageOfTheCult()
    {
        var places = MadeUpMap.StoryWorld("village");
        var end = places.LastIndexOf(']');
        places = places[..end].TrimEnd() + string.Concat(Villages.Select((id, i) =>
            string.Create(CultureInfo.InvariantCulture, $$""", { "id": "{{id}}", "name": "{{id}}", "kind": "village", "x": {{33 + 3 * i}}, "y": 50 }"""))) + "\n  " + places[end..];
        WorldData World(string parts) => Played(MadeUpMap.Write(places, manifest: MadeUpMap.Manifest(more:
                $$""" {{parts}} "cards": [ { "number": 366, "savesAs": 12, "pages": [ { "id": "a", "text": "A.", "next": 12 } ] } ], """)
            .Replace("\"kinds\": [\"world\"]", "\"kinds\": [\"cards\", \"world\"]", StringComparison.Ordinal)));
        var all = World($$""" "arrivals": [ {{string.Join(", ", Villages.Select(v => $$"""{ "at": "northland:{{v}}", "card": 366 }"""))}} ], """);
        Assert.Equal(Villages.Length, all.Map!.NamedInStories.Count);
        for (var seed = 1u; seed <= 20; seed++)
        {
            GameState Begun(WorldData world)
            {
                var s = MadeUpMap.Game(world, GameState.Wilderness, seed);
                Quests.StartSabbat(s);
                return s;
            }
            var (needed, free) = (Begun(all), Begun(World("")));
            Assert.True(Quests.SabbatSite(needed) >= Location.CityCount);
            Assert.Equal((Quests.SabbatSite(free), Quests.SabbatDayOfMonth(free), Quests.SabbatMonth(free), Drawn(free)),
                (Quests.SabbatSite(needed), Quests.SabbatDayOfMonth(needed), Quests.SabbatMonth(needed), Drawn(needed)));

            needed.CurrentCard = 291;
            var told = new ScriptedScreen(2);
            var c = new CardContext(needed, all, told) { PersonalNames = CardHarness.PersonalNames };
            new WitchAtYourMercy().Run(c);
            Assert.Contains("text 3", told.Log);
            Assert.Equal(Quests.SabbatSite(needed), c.Variables.Location);
        }
    }

    // ---- at home ----

    /// <summary>
    /// In the game's own lands every village under the evil is the cult's, in every mode, though a mod's story names it and a quest was given
    /// there and leads there: the same as without the mod.
    /// </summary>
    [Fact]
    public void AtHomeTheCultHoldsItsVillagesAsEver()
    {
        if (Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is not { } game || !GameFiles.IsGameFolder(game))
        {
            return;
        }
        var files = new GameFiles(game);
        var own = GameData.For(files).Original.World;
        var villages = own.CreateLocations().Where(p => p.Icon == Icons.Village).Select(p => p.Index).Take(10).ToList();
        var story = string.Join(", ", villages.Select(v => $$"""{ "at": "villageSquare", "card": 366, "text": "...ask.", "if": "at(place:{{v}})" }"""));
        var set = ModSet.Load([ModFolders.Read(Folder(["eelwick"], $$""" "attachments": [ {{story}} ], """))], game: GameData.For(files));
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        var world = GameData.With(files, set.Records).World;
        foreach (var preset in Presets)
        {
            foreach (var village in villages)
            {
                foreach (var (card, line, hour) in Lines)
                {
                    Outcome At(WorldData data, bool quest)
                    {
                        var s = NewGame.Quickstart(data, (uint)village);
                        (s.Data, s.Behaviour) = (data, OriginalBehaviour.Of(preset));
                        MakeReady(s);
                        (s.CurrentLocation, s.MapPosition) = (village, s.Locations[village].Position);
                        PutTheEvilOver(s, village);
                        if (quest)
                        {
                            ModStates.Of(s, MadeUpMap.Mod).Quests["hunt"] = new ModQuest
                            {
                                Details = new ModQuestDetails { From = village, Destination = new ModQuestTarget.Place(village) },
                            };
                        }
                        Assert.True(MapQuests.IsUnderTheEvil(s, village));
                        return Run(s, card, line, hour);
                    }
                    Assert.Equal(At(own, quest: false), At(world, quest: true));
                }
            }
        }
    }
}
