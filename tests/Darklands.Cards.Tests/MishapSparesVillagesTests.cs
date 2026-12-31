using System.Text.Json;
using Darklands.Cards.Scripts;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Events;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using static Darklands.Cards.Tests.DragonSparesVillagesTests;
using Attribute = Darklands.Core.Characters.Attribute;

namespace Darklands.Cards.Tests;

/// <summary>
/// An alchemist's accident at a village inn on a mod's map: a village the mods' stories need never burns down, there the smaller accident
/// happens (docs/MODS.md "The game's quests on your map"). Which villages those are is the dragon's rule
/// (<see cref="DragonSparesVillagesTests"/>, whose made-up lands are used here). Everywhere else the card does what it always did.
/// </summary>
public sealed class MishapSparesVillagesTests
{
    /// <summary>The cards that lead to the accident: the inn's room by day and by night, the slums, the village inn, and the camp.</summary>
    private const int InnRoom = 0x1D, InnRoomAtNight = 0x1E, Slums = 0x23, VillageInn = 0x89, Camp = 0x52;

    private const int Map = 0x0C, Burnt = 0x88;

    /// <summary>The card's texts for a village that burns down and for the smaller accident at its inn.</summary>
    private const string TheFire = "text 4", TheStink = "text 5";

    /// <summary>The hours the two accidents are remembered at the place.</summary>
    private const int LongHours = 0x870 + 0x2D0, ShortHours = 0x2D0;

    private static readonly string[] Villages = ["eelwick", "holt", "mere"];

    private const string AStoryOfEelwick = """ "arrivals": [ { "at": "northland:eelwick", "card": 366 } ], """;

    /// <summary>What a run of the card did: its next card, what it showed, and everything it may change.</summary>
    private sealed record Outcome(int Next, string Shown, string Places, string Strengths, string Events, int Here, int Draws);

    private static string Places(GameState s) => string.Join(" ", s.Locations.Select(Look));

    private static string Strengths(GameState s) => string.Join(" ", s.Party.Slots.Select(m => m.Attributes[(int)Attribute.Strength]));

    private static string Events(GameState s) => string.Join("\n", s.Events.All().Select(e => JsonSerializer.Serialize(e.Event)));

    // puts the party into the place with an accident there, as the failed brew leaves it (EventExpiry.AlchemyResult)
    private static void Mishap(GameState s, int place, bool longer, int lodging = 2)
    {
        s.CurrentLocation = place;
        s.Events.Create(-2, place, 0x32, EventKinds.AlchemyMishap, lodging, longer ? 1 : 0, 0, longer ? LongHours : ShortHours, 0, 0);
    }

    // shows the accident's card after the card named
    private static Outcome Run(GameState s, int before = VillageInn)
    {
        (s.PreviousCard, s.CurrentCard) = (before, 0xB5);
        var screen = new ScriptedScreen(1);
        var next = new AlchemyMishap().Run(new CardContext(s, (WorldData)s.Data, screen) { PersonalNames = CardHarness.PersonalNames });
        return new Outcome(next, string.Join("; ", screen.Log), Places(s), Strengths(s), Events(s), s.CurrentLocation, Drawn(s));
    }

    // the event as the smaller accident leaves it: value 0, over 30 days after the brew failed
    private static TimedEvent Small(TimedEvent accident)
    {
        var small = accident.Copy();
        (small.Value, small.End) = (0, small.Start.AddHours(ShortHours));
        return small;
    }

    private static string EventsWithSmallAccidents(GameState s) => string.Join("\n",
        s.Events.All().Select(e => JsonSerializer.Serialize(e.Event.Kind == EventKinds.AlchemyMishap ? Small(e.Event) : e.Event)));

    // the smaller accident: its text, the travel map, and nothing else is changed or drawn; an explosion that was spared is a small one now
    private static void OnlyAStink(GameState s, int before = VillageInn)
    {
        var (places, strengths, events, here, draws) = (Places(s), Strengths(s), EventsWithSmallAccidents(s), s.CurrentLocation, Drawn(s));
        var after = Run(s, before);
        Assert.Contains(TheStink, after.Shown);
        Assert.DoesNotContain(TheFire, after.Shown);
        Assert.Equal((Map, places, strengths, events, here, draws), (after.Next, after.Places, after.Strengths, after.Events, after.Here, after.Draws));
    }

    // the village burns as in 1992: its text, the ruin on the map with its card, three points of everybody's Strength, no draw
    private static void AFire(GameState s)
    {
        var (events, here, draws, village) = (Events(s), s.CurrentLocation, Drawn(s), s.Here!);
        var places = s.Locations.Select(p => p == village ? (Burnt, Icons.RuinedVillage, p.Flags) : Look(p)).ToList();
        var strengths = s.Party.Slots.Select(m => m.OccupiesSlot ? m.Attributes[(int)Attribute.Strength] - 3 : m.Attributes[(int)Attribute.Strength]).ToList();
        var after = Run(s);
        Assert.Contains(TheFire, after.Shown);
        Assert.DoesNotContain(TheStink, after.Shown);
        Assert.Equal((Map, events, here, draws), (after.Next, after.Events, after.Here, after.Draws));
        Assert.Equal(places, s.Locations.Select(Look));
        Assert.Equal(strengths, s.Party.Slots.Select(m => m.Attributes[(int)Attribute.Strength]));
    }

    // ---- on a mod's map ----

    /// <summary>Both accidents at the inn of a needed village and of a free one, in every mode.</summary>
    [Fact]
    public void ANeededVillageHasOnlyTheSmallerAccident()
    {
        var world = Played(Folder(Villages, AStoryOfEelwick));
        foreach (var preset in Presets)
        {
            GameState At(string village, bool longer)
            {
                var s = MadeUpMap.Game(world);
                s.Behaviour = OriginalBehaviour.Of(preset);
                Mishap(s, Village(s, village).Index, longer);
                return s;
            }
            OnlyAStink(At("eelwick", longer: true));
            OnlyAStink(At("eelwick", longer: false));
            AFire(At("holt", longer: true));
            OnlyAStink(At("holt", longer: false));
        }
    }

    /// <summary>
    /// The failed brew draws the same with and without a story. A story's village has the smaller accident's event at once: the party may be
    /// elsewhere in the village when the brew fails, and stay at the inn only when nothing needs the village any more.
    /// </summary>
    [Fact]
    public void TheFailedBrewIsTheSameWithAndWithoutAStory()
    {
        var (needed, free) = (Played(Folder(Villages, AStoryOfEelwick)), Played(Folder(Villages)));
        var (longer, shorter) = (0, 0);
        foreach (var preset in Presets)
        {
            for (var seed = 1u; seed <= 60; seed++)
            {
                GameState AfterTheBrew(WorldData world)
                {
                    var s = MadeUpMap.Game(world, world.Map!.NumberOf("eelwick")!.Value, seed);
                    s.Behaviour = OriginalBehaviour.Of(preset);
                    // a brew at a village inn (camp mode 2) with a high-risk formula and no hope
                    var brew = s.Events[s.Events.Create(0, s.CurrentLocation, 3, EventKinds.Brew, 7, -1, (int)ExpiryHandler.AlchemyResult, 5, 1, 0)]!;
                    (brew.Data1, brew.Data2) = (2, 2);
                    EventExpiry.AlchemyResult(s, brew);
                    return s;
                }
                var (with, without) = (AfterTheBrew(needed), AfterTheBrew(free));
                Assert.Equal((EventsWithSmallAccidents(without), Drawn(without)), (Events(with), Drawn(with)));
                if (!with.Events.At(EventKinds.AlchemyMishap, with.CurrentLocation))
                {
                    continue;
                }
                if (without.Events.ValueOfTypeAt(EventKinds.AlchemyMishap, 2, without.CurrentLocation) != 0)
                {
                    longer++;
                    AFire(without);
                }
                else
                {
                    shorter++;
                    OnlyAStink(without);
                }
                OnlyAStink(with);
                Assert.Equal((EventsWithSmallAccidents(without), Drawn(without)), (Events(with), Drawn(with)));
            }
        }
        Assert.True(longer > 10 && shorter > 10, $"{longer} long, {shorter} short");
    }

    /// <summary>In a town of the map, in its slums and at a camp the accident is as it was, though a story names the place.</summary>
    [Theory]
    [InlineData(InnRoom, 0)]
    [InlineData(InnRoomAtNight, 0)]
    [InlineData(Slums, 3)]
    [InlineData(Camp, 1)]
    public void InATownAndAtACampNothingChanges(int before, int lodging)
    {
        // the camp is made beside the needed village, the rest is in the harbour town, which the story names too
        const string Story = """ "arrivals": [ { "at": "northland:eelwick", "card": 366 }, { "at": "northland:harbour", "card": 367 } ], """;
        var (named, bare) = (Played(Folder(Villages, Story)), Played(Folder(Villages)));
        Assert.Equal(2, named.Map!.NamedInStories.Count);
        foreach (var longer in new[] { true, false })
        {
            for (var seed = 1u; seed <= 20; seed++)
            {
                Outcome After(WorldData world)
                {
                    var s = MadeUpMap.Game(world, seed: seed);
                    Mishap(s, before == Camp ? Village(s, "eelwick").Index : MadeUpMap.Harbour, longer, lodging);
                    var strengths = Strengths(s);
                    var after = Run(s, before);
                    Assert.Equal(longer, strengths != after.Strengths);
                    return after;
                }
                Assert.Equal(After(bare), After(named));
            }
        }
    }

    // ---- needed by a quest alone ----

    /// <summary>
    /// Villages no mod names, needed by a quest that runs: the one it leads to by chance and the one where it was given. Once it is done the
    /// goal can burn; the giver's village only when the reward is paid. The third village can burn all the while.
    /// </summary>
    [Theory]
    [InlineData(QuestStatus.Active, false, true, true)]
    [InlineData(QuestStatus.Done, false, false, true)]
    [InlineData(QuestStatus.Done, true, false, false)]
    [InlineData(QuestStatus.Failed, false, false, false)]
    public void AVillageOfAQuestIsSparedAsLongAsItIsNeeded(QuestStatus status, bool paid, bool goalNeeded, bool giverNeeded)
    {
        var folder = Folder(Villages, """
            "quests": { "hunt": { "title": "The hunt", "destination": { "random": ["village"] }, "reward": { "florins": 5 }, "journal": { "asked": "Go." } } },
            """);
        var world = Played(folder);
        Assert.Empty(world.Map!.NamedInStories);
        var quest = ModSet.Load([ModFolders.Read(folder)]).Played.Single().Quests.Single();
        for (var seed = 1u; seed <= 20; seed++)
        {
            GameState Game(out string goal)
            {
                var s = MadeUpMap.Game(world, world.Map.NumberOf("holt")!.Value, seed);
                s.MapPosition = Village(s, "holt").Position;
                var details = QuestDetails.Draw(s, s.Random.Below, quest)!;
                details.Paid = paid;
                goal = ((ModQuestTarget.OnAMap)details.Destination!).Id;
                ModStates.Of(s, MadeUpMap.Mod).Quests["hunt"] = new ModQuest { StartHour = ModStates.HourNumber(s.Date), Details = details, Status = status };
                return s;
            }
            Game(out var goal);
            foreach (var id in world.Map.Places.Where(p => p.Kind == "village").Select(p => p.Id))
            {
                var s = Game(out _);
                Mishap(s, Village(s, id).Index, longer: true);
                if ((id == goal && goalNeeded) || (id == "holt" && giverNeeded))
                {
                    OnlyAStink(s);
                }
                else
                {
                    AFire(s);
                }
            }
        }
    }

    // ---- the stays after it ----

    /// <summary>
    /// What ends the need of a village: its quest is paid, or it has failed, or the mod that named the village is taken out.
    /// </summary>
    public enum Ending
    {
        Paid,
        Failed,
        ModTakenOut,
    }

    /// <summary>
    /// A village that was spared does not burn at a later stay either, once the story needs it no more: nobody has brewed anything since. The
    /// inn smells for 30 days from the failed brew, not for 120, then a stay is as any other. The game saved and loaded in between, or not.
    /// </summary>
    [Theory]
    [InlineData(Ending.Paid, false)]
    [InlineData(Ending.Failed, false)]
    [InlineData(Ending.ModTakenOut, true)]
    public void ASparedVillageDoesNotBurnLater(Ending ending, bool saved)
    {
        const string AHunt = """
            "quests": { "hunt": { "title": "The hunt", "destination": { "random": ["village"] }, "reward": { "florins": 5 }, "journal": { "asked": "Go." } } },
            """;
        var bare = Played(Folder(Villages));
        var world = ending == Ending.ModTakenOut ? Played(Folder(Villages, AStoryOfEelwick)) : bare;
        // (a game with the Original rules is never saved on a map: they know one world)
        foreach (var preset in Presets.Where(p => !saved || p != RulePreset.Original))
        {
            var s = AshoreIn(world, "eelwick");
            s.Behaviour = OriginalBehaviour.Of(preset);
            var village = s.CurrentLocation;
            ModQuestDetails? details = null;
            void Quest(QuestStatus status) =>
                ModStates.Of(s, MadeUpMap.Mod).Quests["hunt"] = new ModQuest { StartHour = ModStates.HourNumber(s.Date), Details = details, Status = status };
            if (ending != Ending.ModTakenOut)
            {
                details = QuestDetails.Draw(s, s.Random.Below, ModSet.Load([ModFolders.Read(Folder(Villages, AHunt))]).Played.Single().Quests.Single());
                Quest(QuestStatus.Active);
            }
            Assert.True(MapQuests.IsNeededByAStory(s, village));
            Mishap(s, village, longer: true);
            var failedAt = s.Date;
            OnlyAStink(s);

            switch (ending)
            {
                case Ending.Paid:
                    Quest(QuestStatus.Done);
                    details!.Paid = true;
                    break;
                case Ending.Failed:
                    Quest(QuestStatus.Failed);
                    break;
            }
            if (saved)
            {
                s = SavedAndLoaded(s, bare);
            }
            Assert.False(MapQuests.IsNeededByAStory(s, village));

            // the next stay, within the 30 days: the inn still smells, and the village stands
            s.CurrentLocation = village;
            Assert.True(s.Events.At(EventKinds.AlchemyMishap, village));
            OnlyAStink(s);
            Assert.NotEqual(Burnt, s.Locations[village].ArrivalCard);

            // on the thirtieth day it is over
            var accident = s.Events.All().Single(e => e.Event.Kind == EventKinds.AlchemyMishap).Event;
            Assert.Equal((0, failedAt.AddHours(ShortHours)), (accident.Value, accident.End));
        }
    }

    /// <summary>
    /// Two explosions in one village: both become small, not only the one the card reads. A new brew that explodes once the village is free
    /// burns it as ever.
    /// </summary>
    [Fact]
    public void EveryExplosionOfASparedVillageIsSmallAndANewOneIsNot()
    {
        var world = Played(Folder(Villages, AStoryOfEelwick));
        var s = MadeUpMap.Game(world);
        var village = Village(s, "eelwick").Index;
        Mishap(s, village, longer: true);
        Mishap(s, village, longer: true);
        Mishap(s, Village(s, "holt").Index, longer: true);
        s.CurrentLocation = village;
        Run(s);
        Assert.Equal([0, 0, 1], s.Events.All().Where(e => e.Event.Kind == EventKinds.AlchemyMishap).Select(e => e.Event.Value));

        s.Data = Played(Folder(Villages));
        foreach (var (slot, _) in s.Events.All().Where(e => e.Event.Location == village).ToList())
        {
            s.Events.Put(slot, null);
        }
        Mishap(s, village, longer: true);
        AFire(s);
    }

    // ---- at home ----

    /// <summary>
    /// In the game's own lands every village burns as it did, in every mode, though a mod's story names it and a quest was given there and
    /// leads there.
    /// </summary>
    [Fact]
    public void AtHomeEveryVillageStillBurns()
    {
        if (Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is not { } game || !GameFiles.IsGameFolder(game))
        {
            return;
        }
        var files = new GameFiles(game);
        var villages = GameData.For(files).Original.World.CreateLocations().Where(p => p.Icon == Icons.Village).Select(p => p.Index).Take(30).ToList();
        var story = string.Join(", ", villages.Select(v => $$"""{ "at": "villageSquare", "card": 366, "text": "...ask.", "if": "at(place:{{v}})" }"""));
        var set = ModSet.Load([ModFolders.Read(Folder(["eelwick"], $$""" "attachments": [ {{story}} ], """))], game: GameData.For(files));
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        var world = GameData.With(files, set.Records).World;
        foreach (var preset in Presets)
        {
            foreach (var village in villages)
            {
                GameState Game(bool longer)
                {
                    var s = NewGame.Quickstart(world, (uint)village);
                    (s.Data, s.Behaviour) = (world, OriginalBehaviour.Of(preset));
                    ModStates.Of(s, MadeUpMap.Mod).Quests["hunt"] = new ModQuest
                    {
                        Details = new ModQuestDetails { From = village, Destination = new ModQuestTarget.Place(village) },
                    };
                    Mishap(s, village, longer);
                    return s;
                }
                AFire(Game(longer: true));
                OnlyAStink(Game(longer: false));
            }
        }
    }
}
