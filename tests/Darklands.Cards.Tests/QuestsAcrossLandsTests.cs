using Darklands.Cards.Scripts;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Lands;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Simulation;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// Quests that lead to another land (docs/MODS.md "Quest details"): begun at home for a place or a square of the made-up map
/// (<see cref="MadeUpMap"/>), begun on it for a place at home, and drawn on it. The home of these games is made up too, but where the
/// player's own copy of the game is needed.
/// </summary>
public sealed class QuestsAcrossLandsTests
{
    private const int Quay = 8;

    private static readonly WorldData Northland = MadeUpMap.FinishedWithout();

    private const string Quests = """
        "quests": {
          "isle": { "title": "To $isleDestination", "destination": { "place": "northland:isle" }, "journal": { "asked": "Asked." } },
          "spot": { "title": "To $spotDestination", "destination": { "world": "northland", "square": [30, 41] }, "journal": { "asked": "Asked." } },
          "home": { "title": "To $homeDestination", "destination": { "place": "city:12" }, "journal": { "asked": "Asked." } },
          "town": { "title": "To $townDestination", "destination": { "random": ["city"], "distance": "near" }, "journal": { "asked": "Asked." } },
          "wild": { "title": "To $wildDestination", "destination": { "random": "spot" }, "journal": { "asked": "Asked." } }
        },
        """;

    private static ModFolder Read(string quests, string more = "") =>
        ModFolder.From(ModFolders.Read(MadeUpMap.Write(manifest: MadeUpMap.Manifest(more: quests + more))));

    private static ModFolder Mod { get; } = Read(Quests);

    private static GameState AtHome()
    {
        var s = MadeUpMap.Game(MadeUpMap.Home, Quay);
        s.Behaviour = OriginalBehaviour.Of(RulePreset.Fixed);
        s.MapPosition = s.Here!.Position;
        return s;
    }

    private static ModQuest Begin(GameState s, string id)
    {
        var declared = Mod.Quests.Single(q => q.Id == id);
        var quest = new ModQuest { Status = QuestStatus.Active, StartHour = ModStates.HourNumber(s.Date), Details = QuestDetails.Draw(s, s.Random.Below, declared) };
        quest.Reach("asked");
        ModStates.Of(s, MadeUpMap.Mod).Quests[id] = quest;
        return quest;
    }

    // as the game says it, on the quest screen and in the texts of cards
    private static string? Leads(GameState s, ModQuest quest)
    {
        var c = new CardContext(s, (WorldData)s.Data, new ScriptedScreen(0))
        {
            OwnWords = text => Darklands.Content.Formats.Text.Strings.OriginalMessageText.OwnWords(text)!,
            Charts = map => map == MadeUpMap.FullName ? Northland.Map : null,
        };
        return QuestWords.DestinationName(quest.Details!, QuestSpeech.Of(c));
    }

    private static void Sail(GameState s) => LandChange.Sail(s, MapStart.FilesOf(Northland), MadeUpMap.Harbour);

    private static SaveMods Saves(WorldData? world) => new()
    {
        Active = [new(MadeUpMap.Mod, "Test Land", "1.0.0")],
        Maps = world is null ? new Dictionary<string, Func<LandFiles>>() : new Dictionary<string, Func<LandFiles>> { [MadeUpMap.FullName] = () => MapStart.FilesOf(world) },
        Quests = new Dictionary<string, IReadOnlyList<ModQuestDeclaration>> { [MadeUpMap.Mod] = [.. Mod.Quests.Select(q => new ModQuestDeclaration(q.Id, ["asked"]))] },
    };

    private static LoadedGame Kept(GameState s, SaveMods? written = null, SaveMods? read = null)
    {
        var path = Path.Combine(TempCopies.Create("rw-quest-lands-"), "SAVES");
        new SaveFolder(path) { Mods = written ?? Saves(Northland), RecordRules = true }.Save(s, "QUESTS", true, true);
        return new SaveFolder(path) { Mods = read ?? Saves(Northland), RecordRules = true }.Load("DKSAVE0.SAV", MadeUpMap.Home);
    }

    private static ModQuest Of(LoadedGame game, string id) => ModStates.All(game.State)[MadeUpMap.Mod].Quests[id];

    /// <summary>A quest for a town of a map nobody has seen: named with its land, saved by its name, and reached there and nowhere else.</summary>
    [Fact]
    public void AQuestLeadsFromHomeToATownOfTheMap()
    {
        Assert.Empty(Mod.Problems);
        var s = AtHome();
        var quest = Begin(s, "isle");
        Assert.Equal("Isle Town (The Northland)", Leads(s, quest));
        var loaded = Kept(s);
        Assert.Equal(quest.Details!.Destination, Of(loaded, "isle").Details!.Destination);
        Assert.Equal("Isle Town (The Northland)", Leads(loaded.State, Of(loaded, "isle")));

        // the city of the same number at home is another place
        s.CurrentLocation = MadeUpMap.Isle;
        Assert.False(QuestDetails.AtDestination(s, quest));
        s.CurrentLocation = Quay;
        Sail(s);
        Assert.False(QuestDetails.AtDestination(s, quest));
        s.CurrentLocation = MadeUpMap.Isle;
        Assert.True(QuestDetails.AtDestination(s, quest));
        Assert.Equal("Isle Town", Leads(s, quest));
        // it was given at home: that is where the giver is
        Assert.False(QuestDetails.AtGiver(s, quest));
        Assert.True(QuestDetails.AtDestination(Kept(s).State, Of(Kept(s), "isle")));
    }

    /// <summary>A square of the map: from home only its land is told, on the map the way to it.</summary>
    [Fact]
    public void AQuestLeadsFromHomeToASquareOfTheMap()
    {
        var s = AtHome();
        var quest = Begin(s, "spot");
        Assert.Equal("a spot in The Northland", Leads(s, quest));
        Assert.Equal(new ModQuestTarget.Square(30, 41) { Map = MadeUpMap.FullName }, Of(Kept(s), "spot").Details!.Destination);
        var at = new MapSpot.QuestDestination(MadeUpMap.Mod, "spot");
        Assert.Null(at.In(s));
        Sail(s);
        Assert.Equal((30, 41), at.In(s));
        Assert.DoesNotContain("The Northland", Leads(s, quest)!, StringComparison.Ordinal);
    }

    /// <summary>From the map home: named with the land's name, and saved as any place at home is.</summary>
    [Fact]
    public void AQuestLeadsFromTheMapHome()
    {
        var s = AtHome();
        Sail(s);
        var quest = Begin(s, "home");
        Assert.Equal(new ModQuestTarget.Place(12), quest.Details!.Destination);
        Assert.Equal((MadeUpMap.FullName, MadeUpMap.Harbour), (quest.Details.Map, quest.Details.From));
        Assert.EndsWith(" (Germany)", Leads(s, quest)!, StringComparison.Ordinal);
        s.CurrentLocation = 12;
        Assert.False(QuestDetails.AtDestination(s, quest));
        s.CurrentLocation = MadeUpMap.Harbour;
        var loaded = Kept(s);
        Assert.Equal(quest.Details.Destination, Of(loaded, "home").Details!.Destination);
        LandChange.Sail(s, LandFilesOfHome(), Quay);
        s.CurrentLocation = 12;
        Assert.True(QuestDetails.AtDestination(s, quest));
    }

    /// <summary>
    /// A scenario (the Workshop's Try) says where a quest leads in any land, whatever land it opens in; a number alone counts in that land.
    /// </summary>
    [Fact]
    public void AScenariosQuestLeadsToAnyLand()
    {
        var wild = Mod.Quests.Single(q => q.Id == "town");
        ScenarioQuest quest = new() { Mod = MadeUpMap.Mod, Id = "town" };
        var isle = new ModQuestTarget.OnAMap(MadeUpMap.FullName, "isle");
        ModQuestTarget? Leads(GameState s, ScenarioQuest to)
        {
            // as the program reads it from the scenario's file
            var read = GameScenario.FromJson(new GameScenario { Card = 366, ModQuests = [to] }.ToJson(), out var error);
            Assert.Null(error);
            return Assert.Single(read!.ModQuests!).Details(s, wild)!.Destination;
        }
        var away = AtHome();
        Sail(away);
        foreach (var s in new[] { AtHome(), away })
        {
            Assert.Equal(isle, Leads(s, quest with { DestinationAt = $"{MadeUpMap.FullName}:isle" }));
            Assert.Equal(new ModQuestTarget.Place(12), Leads(s, quest with { Destination = 12, DestinationMap = "home" }));
            Assert.Equal(new ModQuestTarget.Square(30, 41) { Map = MadeUpMap.FullName },
                Leads(s, quest with { DestinationSquare = [30, 41], DestinationMap = MadeUpMap.FullName }));
        }
        Assert.Equal(new ModQuestTarget.Place(12), Leads(AtHome(), quest with { Destination = 12 }));
        Assert.Equal(isle, Leads(away, quest with { Destination = MadeUpMap.Isle }));
    }

    /// <summary>A random town and a random spot begun on the map are of the map, and never the town the party is in.</summary>
    [Fact]
    public void WhatIsDrawnOnTheMapIsOnTheMap()
    {
        var towns = new HashSet<string>();
        for (uint seed = 1; seed <= 24; seed++)
        {
            var s = MadeUpMap.Game(Northland, MadeUpMap.Hill, seed);
            var town = Assert.IsType<ModQuestTarget.OnAMap>(Begin(s, "town").Details!.Destination);
            Assert.Equal(MadeUpMap.FullName, town.Map);
            towns.Add(town.Id);
            var spot = Assert.IsType<ModQuestTarget.Square>(Begin(s, "wild").Details!.Destination);
            Assert.Equal(MadeUpMap.FullName, spot.Map);
        }
        Assert.DoesNotContain("hill", towns);
        Assert.NotEmpty(towns);
    }

    /// <summary>
    /// The town is not in the mod's next version: the quest goes on without a destination, and what was saved is kept for the version that
    /// has it.
    /// </summary>
    [Fact]
    public void ATownThatIsGoneLeavesTheQuestWithoutADestination()
    {
        var renamed = MadeUpMap.Finished(MadeUpMap.Read(MadeUpMap.Write(MadeUpMap.World().Replace("\"id\": \"isle\"", "\"id\": \"rock\"", StringComparison.Ordinal)
            .Replace("[\"isle\"]", "[\"rock\"]", StringComparison.Ordinal))));
        var s = AtHome();
        Begin(s, "isle");
        Sail(s);
        var loaded = Kept(s, read: Saves(renamed));
        Assert.Equal((QuestStatus.Active, null), (Of(loaded, "isle").Status, Of(loaded, "isle").Details!.Destination));
        Assert.Contains(loaded.Mods.Notes, n => n.Contains("\"isle\" led to", StringComparison.Ordinal));
    }

    /// <summary>What the mod check says of destinations that cannot be.</summary>
    [Theory]
    [InlineData("""{ "place": "northland:nowhere" }""", "nowhere")]
    [InlineData("""{ "world": "elsewhere", "square": [30, 41] }""", "elsewhere")]
    [InlineData("""{ "world": "northland", "square": [30] }""", "square")]
    public void AFaultyDestinationIsSaid(string destination, string said)
    {
        var mod = Read($$""" "quests": { "q": { "title": "Q", "destination": {{destination}}, "journal": { "asked": "Asked." } } }, """);
        Assert.Contains(mod.Problems, p => p.Contains("quest \"q\"", StringComparison.Ordinal) && p.Contains(said, StringComparison.Ordinal));
    }

    /// <summary>A quest's square in the sea of the map is said, and a kind of place the map has none of.</summary>
    [Fact]
    public void TheMapItselfIsAskedForWhereAQuestLeads()
    {
        var mod = Read("""
            "quests": {
              "wet": { "title": "Q", "destination": { "world": "northland", "square": [0, 0] }, "journal": { "asked": "Asked." } },
              "none": { "title": "Q", "destination": { "random": ["village"] }, "journal": { "asked": "Asked." } } },
            """);
        var (problems, warnings) = ModMapEvents.CheckOnMap([], MadeUpMap.FinishedWithout("village"), mod.Quests);
        Assert.Contains(problems, p => p.Contains("\"wet\": the square [0, 0] of test-land:northland", StringComparison.Ordinal));
        Assert.Contains(warnings, w => w.Contains("\"none\": test-land:northland has no village", StringComparison.Ordinal));
    }

    private static LandFiles LandFilesOfHome() => MapStart.FilesOf(MadeUpMap.Home);
}
