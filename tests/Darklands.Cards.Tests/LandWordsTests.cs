using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Lands;
using Darklands.Core.Time;
using Darklands.Core.World;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// A mod's cards name the land the party is in and the places of a map (docs/MODS.md "Naming a land and a place"): from home, on the map, and before
/// the party has ever been there; and which of a mod's entries count in which land.
/// </summary>
public sealed class LandWordsTests
{
    private const string Where = """
        "state": { "met": { "kind": "counter", "scope": "place" } },
        "cityStates": { "besieged": { "title": "besieged", "conditions": ["siege"] },
          "held": { "title": "held by the duke", "conditions": ["otherLord"], "lord": "Duke of Nowhere", "dates": [{ "from": { "day": 1, "month": 11 }, "days": 10 }], "in": ["northland:isle", "city:7"] } },
        """;

    /// <summary>The made-up map with an id for its cave, as a mod with these entries and a card 366 that does <paramref name="effects"/>.</summary>
    internal static string Written(string effects = "{ \"hours\": 1 }", string more = "", string map = "{ }", string states = Where, string? world = null) =>
        MadeUpMap.Write((world ?? MadeUpMap.World()).Replace("""{ "name": "The cave",""", """{ "id": "cave", "name": "The cave",""", StringComparison.Ordinal)
                .Replace("\"places\": [", """ "crossings": [{ "city": "harbour", "homeCity": 8 }], "places": [""", StringComparison.Ordinal),
            manifest: MadeUpMap.Manifest(map, $$"""
                {{states}} {{more}}
                "cards": [{ "number": 366, "savesAs": 12, "pages": [
                  { "id": "a", "text": "A.", "do": [{{effects}}], "options": [{ "text": "...go on.", "next": 12 }] }] }],
                """).Replace("\"kinds\": [\"world\"]", "\"kinds\": [\"cards\", \"world\"]", StringComparison.Ordinal));

    internal static ModFolder Mod(string effects = "{ \"hours\": 1 }", string more = "", string map = "{ }", string states = Where, string? world = null) =>
        ModFolder.From(ModFolders.Read(Written(effects, more, map, states, world)));

    private static readonly WorldData Northland = MadeUpMap.Finished(MadeUpMap.Read(Written()));

    internal static CardContext Context(GameState s) => new(s, (WorldData)s.Data, new ScriptedScreen(0));

    /// <summary>A party at the quay of city 8 at home.</summary>
    private static GameState AtHome()
    {
        var s = MadeUpMap.Game(MadeUpMap.Home, 8);
        s.Behaviour = OriginalBehaviour.Of(RulePreset.Fixed);
        return s;
    }

    private static void ToTheMap(GameState s, int city = MadeUpMap.Harbour) => LandChange.Sail(s, MapStart.FilesOf(Northland), city);

    private static void ToHome(GameState s) => LandChange.Sail(s, new(s.Lands.Home!.Data, () => s.Lands.Home!.Places), 8);

    private static void Do(ModFolder mod, GameState s)
    {
        Assert.Empty(mod.Problems);
        foreach (var action in mod.Cards[0].Pages[0].Effects.Actions)
        {
            action.Apply(Context(s));
        }
    }

    private static CardExpression Read(string text, bool condition = true)
    {
        var mod = Mod($"{{ \"hours\": 1 }}", $$""" "attachments": [{ "at": "church", "card": 366, "text": "...look.", "if": "{{(condition ? text : text + " == 0")}}" }], """);
        Assert.Empty(mod.Problems);
        return ((CardTest.Expression)mod.Attachments[0].If!.Tests[0]).Condition;
    }

    private static bool Holds(string text, GameState s) => Read(text).Holds(Context(s));

    // ---- the words ----

    [Theory]
    [InlineData("world(home)", true, false)]
    [InlineData("world(northland)", false, true)]
    [InlineData("world(test-land:northland)", false, true)]
    [InlineData("at(northland:harbour)", false, true)]
    [InlineData("at(test-land:northland:harbour)", false, true)]
    [InlineData("at(northland:isle)", false, false)]
    [InlineData("at(city:8)", true, false)]
    // the harbour of the map has the number 0: city 0 at home is another town
    [InlineData("at(city:0)", false, false)]
    public void ALandAndAPlaceAreAskedForInBothLands(string condition, bool home, bool onTheMap)
    {
        var s = AtHome();
        Assert.Equal(home, Holds(condition, s));
        ToTheMap(s);
        Assert.Equal(onTheMap, Holds(condition, s));
        ToHome(s);
        Assert.Equal(home, Holds(condition, s));
    }

    [Theory]
    [InlineData("world(southland)", "the mod has no map \"southland\"")]
    [InlineData("world(nortland)", "did you mean \"northland\"?")]
    [InlineData("world()", "a land is needed here")]
    [InlineData("at(northland:ile)", "no city or place with the id \"ile\"; did you mean \"isle\"?")]
    [InlineData("at(northland:nowhere-at-all)", "no city or place with the id \"nowhere-at-all\"")]
    [InlineData("state.met(northland:ile) == 1", "did you mean \"isle\"?")]
    [InlineData("reputation(test-land:southland:isle) == 1", "the mod has no map \"southland\"")]
    public void AWrongNameIsSaidWithTheNearestOne(string condition, string problem) => Assert.Contains(problem,
        Assert.Single(Mod(more: $$""" "attachments": [{ "at": "church", "card": 366, "text": "...look.", "if": "{{condition}}" }], """).Problems), StringComparison.Ordinal);

    [Theory]
    [InlineData("""{ "set": "met", "to": 1, "at": "northland:ile" }""")]
    [InlineData("""{ "clear": "met", "at": "northland:ile" }""")]
    [InlineData("""{ "reputation": [1, 2], "at": "northland:ile" }""")]
    [InlineData("""{ "cityState": "besieged", "at": "northland:ile" }""")]
    [InlineData("""{ "endCityState": "besieged", "at": ["northland:isle", "northland:ile"] }""")]
    public void EveryEffectSaysAWrongPlace(string effect) => Assert.Contains("did you mean \"isle\"?", Assert.Single(Mod(effect).Problems), StringComparison.Ordinal);

    /// <summary>The game rolls a change of the standing for the place around the party, so it works in that land only: the author is told.</summary>
    [Fact]
    public void AStandingInAnotherLandIsNotChanged()
    {
        const string Told = "changes only while the party is on that map";
        Assert.Contains(Mod("""{ "reputation": [1, 2], "at": "northland:isle" }""").Warnings, w => w.Contains(Told, StringComparison.Ordinal));
        Assert.DoesNotContain(Mod("""{ "reputation": [1, 2] }""").Warnings, w => w.Contains(Told, StringComparison.Ordinal));
    }

    /// <summary>
    /// The same the other way round: a standing at home does not change from a map, so the author is told of a card that can come up there,
    /// by an attachment, over other cards, or after a voyage; not of one that stays at home, that asks for home first, or that comes after
    /// the voyage home.
    /// </summary>
    [Theory]
    [InlineData("world(northland)", """{ "text": "...go.", "do": { "reputation": [1, 2], "at": "city:9" }, "next": 12 }""", true)]
    [InlineData("world(northland)", """{ "text": "...go.", "do": { "reputation": [1, 2] }, "next": 12 }""", false)]
    [InlineData("world(northland)", """{ "text": "...go.", "next": 368 }""", true)]
    [InlineData("fame > 3", """{ "text": "...go.", "next": 368 }""", false)]
    [InlineData("fame > 3", """{ "text": "...go.", "do": { "sail": "northland", "to": "isle" }, "next": 368, "otherwise": 12 }""", true)]
    [InlineData("fame > 3", """{ "text": "...go.", "do": { "sail": "northland", "to": "isle" }, "next": 12, "otherwise": 368 }""", false)]
    [InlineData("world(northland)", """{ "text": "...go.", "do": { "sail": "home", "to": "city:9" }, "next": 368, "otherwise": 12 }""", false)]
    [InlineData("world(northland)", """{ "text": "...go.", "if": "world(home) and fame > 3", "next": 368 }""", false)]
    [InlineData("world(northland)", """{ "text": "...go.", "if": "not world(home)", "next": 368 }""", true)]
    [InlineData("world(northland)", """{ "text": "...go.", "next": 369 }""", false)]
    [InlineData("world(home)", """{ "text": "...go.", "next": 368 }""", false)]
    [InlineData("world(home) and fame > 3", """{ "text": "...go.", "next": 368 }""", false)]
    [InlineData("world(home) or fame > 3", """{ "text": "...go.", "next": 368 }""", true)]
    public void AStandingAtHomeIsNotChangedFromAMap(string way, string option, bool told)
    {
        var mod = ModFolder.From(ModFolders.Read(MadeUpMap.Write(manifest: MadeUpMap.Manifest("{ }", $$"""
            "attachments": [ { "at": "church", "card": 366, "text": "...look.", "if": "{{way}}" } ],
            "cards": [
              { "number": 366, "savesAs": 12, "pages": [ { "id": "a", "text": "A.", "options": [ {{option}}, { "text": "...stay.", "next": 12 } ] } ] },
              { "number": 368, "savesAs": 12, "pages": [ { "id": "b", "text": "B.", "do": { "reputation": [1, 2], "at": "city:9" }, "next": 12 } ] },
              { "number": 369, "savesAs": 12, "pages": [ { "id": "b", "if": "world(northland)", "next": 12, "otherwise": "c" },
                { "id": "c", "text": "C.", "do": { "reputation": [1, 2], "at": "city:9" }, "next": 12 } ] } ],
            """).Replace("\"kinds\": [\"world\"]", "\"kinds\": [\"cards\", \"world\"]", StringComparison.Ordinal))));
        Assert.Empty(mod.Problems);
        Assert.True(told == mod.Warnings.Any(w => w.Contains("\"city:9\" does nothing when the card comes up on a map", StringComparison.Ordinal)), string.Join("\n", mod.Warnings));
    }

    /// <summary>
    /// The same by an encounter, an event and a map event, in a mod with a map: one that asks for home, and one at a square at home, do not come
    /// up on the map.
    /// </summary>
    [Theory]
    [InlineData(""" "encounters": [ { "card": 366, "terrain": ["road"], "weight": 30, "if": "world(northland)" } ], """, true)]
    [InlineData(""" "encounters": [ { "card": 366, "terrain": ["road"], "weight": 30, "if": "world(home)" } ], """, false)]
    [InlineData(""" "events": [ { "id": "e", "on": { "day": 2, "month": 6 }, "card": 366, "if": "world(northland)" } ], """, true)]
    [InlineData(""" "events": [ { "id": "e", "on": { "day": 2, "month": 6 }, "card": 366, "if": "world(home) and fame > 3" } ], """, false)]
    [InlineData(""" "mapEvents": [ { "id": "e", "at": { "world": "northland", "square": [14, 30] }, "card": 366 } ], """, true)]
    [InlineData(""" "mapEvents": [ { "id": "e", "at": { "world": "northland", "square": [14, 30] }, "card": 366, "if": "world(home)" } ], """, false)]
    [InlineData(""" "mapEvents": [ { "id": "e", "at": [152, 410], "card": 366 } ], """, false)]
    public void AStandingAtHomeInACardThatStartsByItself(string entries, bool told)
    {
        var mod = ModFolder.From(ModFolders.Read(MadeUpMap.Write(manifest: MadeUpMap.Manifest("{ }", entries + StandingCards(""))
            .Replace("\"kinds\": [\"world\"]", "\"kinds\": [\"cards\", \"world\"]", StringComparison.Ordinal))));
        Assert.Empty(mod.Problems);
        Assert.True(told == mod.Warnings.Any(IsOfAStandingAtHome), string.Join("\n", mod.Warnings));
    }

    /// <summary>
    /// The same where a quest leads: at its square on the map, not at one at home. A random spot is in the land the quest began in, so its event
    /// counts once a card that comes up on the map begins the quest.
    /// </summary>
    [Theory]
    [InlineData("""{ "world": "northland", "square": [14, 30] }""", "world(home)", true)]
    [InlineData("""{ "square": [152, 410] }""", "world(northland)", false)]
    [InlineData("""{ "random": "spot", "distance": "near" }""", "world(home)", false)]
    [InlineData("""{ "random": "spot", "distance": "near" }""", "world(northland)", true)]
    public void AStandingAtHomeWhereAQuestLeads(string destination, string begunIn, bool told)
    {
        var mod = ModFolder.From(ModFolders.Read(MadeUpMap.Write(manifest: MadeUpMap.Manifest("{ }", $$"""
            "quests": { "q": { "title": "Q", "destination": {{destination}}, "journal": { "a": "A." } } },
            "mapEvents": [ { "id": "e", "at": { "quest": "q" }, "card": 366 } ],
            "attachments": [ { "at": "church", "card": 367, "text": "...look.", "if": "{{begunIn}}" } ],
            {{StandingCards(""" "do": { "startQuest": "q" }, """)}}
            """).Replace("\"kinds\": [\"world\"]", "\"kinds\": [\"cards\", \"world\"]", StringComparison.Ordinal))));
        Assert.Empty(mod.Problems);
        Assert.True(told == mod.Warnings.Any(IsOfAStandingAtHome), string.Join("\n", mod.Warnings));
    }

    /// <summary>
    /// A mod without a map of its own is told too, when its entry asks for another mod's; one that names no map is not, whatever it lays its
    /// cards over.
    /// </summary>
    [Theory]
    [InlineData("""{ "at": "church", "card": 366, "text": "...look.", "if": "world(test-land:northland)" }""", true)]
    [InlineData("""{ "at": "church", "card": 366, "text": "...look.", "if": "world(home)" }""", false)]
    [InlineData("""{ "at": "church", "card": 366, "text": "...look." }""", false)]
    public void AStandingAtHomeInAModForAnothersMap(string attachment, bool told)
    {
        var folder = Path.Combine(TempCopies.Create("rw-map-guest-"), "guest");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "mod.json"), $$"""
            { "id": "guest", "name": "Guest", "version": "1.0.0", {{StandingCards("")}} "attachments": [ {{attachment}} ] }
            """);
        var mod = ModFolder.From(ModFolders.Read(folder));
        Assert.Empty(mod.Problems);
        Assert.Equal(told, mod.Warnings.Any(IsOfAStandingAtHome));
    }

    // 366 changes a standing at home; 367 does what is given, or nothing
    private static string StandingCards(string begins) => $$"""
        "cards": [
          { "number": 366, "savesAs": 12, "pages": [ { "id": "a", "text": "A.", "do": { "reputation": [1, 2], "at": "city:9" }, "next": 12 } ] },
          { "number": 367, "savesAs": 12, "pages": [ { "id": "b", "text": "B.", {{begins}} "next": 12 } ] } ],
        """;

    private static bool IsOfAStandingAtHome(string warning) => warning.Contains("\"city:9\" does nothing when the card comes up on a map", StringComparison.Ordinal);

    /// <summary>A map called like its mod and a new place at home called like a place of the map: the name would mean both.</summary>
    [Fact]
    public void ANameOfTwoPlacesIsRefused()
    {
        var manifest = MadeUpMap.Manifest("{ }", """ "places": { "harbour": { "kind": "village", "name": "Harbour", "at": [152, 410] } }, """)
            .Replace("\"northland\"", "\"test-land\"", StringComparison.Ordinal);
        var folder = MadeUpMap.Write(MadeUpMap.World().Replace("\"id\": \"northland\"", "\"id\": \"test-land\"", StringComparison.Ordinal), manifest: manifest);
        Directory.Move(Path.Combine(folder, "world", "northland"), Path.Combine(folder, "world", "test-land"));
        Assert.Contains(ModFolder.From(ModFolders.Read(folder)).Problems, p => p.Contains("is a new place of the mod and a place of its map", StringComparison.Ordinal));
    }

    /// <summary>Another mod's map is looked for among the mods played, and should be required.</summary>
    [Fact]
    public void AnotherModsMapMustBePlayed()
    {
        var land = ModFolders.Read(Written());
        ModManifest Story(string condition, string requires = "") => new("x", "story", $$"""
            { "name": "Story", "version": "1", {{requires}} "cards": [{ "number": 366, "savesAs": 12, "pages": [
              { "id": "a", "text": "A.", "options": [{ "text": "...go on.", "next": 12, "if": "{{condition}}" }, { "text": "...stay.", "next": 12 }] }] }] }
            """, null);
        ModSet Load(params ModManifest[] mods) => ModSet.Load(mods);
        Assert.Equal(["test-land", "story"], Load(land, Story("at(test-land:northland:isle) and world(test-land:northland)")).Played.Select(m => m.Source.Id));
        Assert.Contains(Load(land, Story("world(test-land:northland)")).Mods[1].Warnings, w => w.Contains("write it in \"requires\"", StringComparison.Ordinal));
        foreach (var wrong in new[] { "at(test-land:northland:ile)", "world(test-land:southland)", "at(no-such-mod:northland:isle)" })
        {
            var set = Load(land, Story(wrong));
            Assert.Equal(["test-land"], set.Played.Select(m => m.Source.Id));
            Assert.Contains(set.Log, l => l.Contains("which no played mod adds", StringComparison.Ordinal));
        }
    }

    // ---- values and standing in another land ----

    /// <summary>
    /// A value of a place of the map is set and read at home before the first visit, on the map, and at home afterwards; and the other way
    /// round.
    /// </summary>
    [Fact]
    public void AValuePerPlaceIsReachedFromEveryLand()
    {
        var set = Mod("""{ "set": "met", "to": 4, "at": "northland:isle" }, { "set": "met", "to": 2, "at": "northland:cave", "for": { "days": 3 } }, { "set": "met", "to": 9, "at": "city:2" }""");
        var s = AtHome();
        Do(set, s);
        void Has(int isle, int cave, int home, bool here = false)
        {
            var c = Context(s);
            Assert.Equal((isle, cave, home), (Value("northland:isle"), Value("northland:cave"), Value("city:2")));
            int Value(string place) => Enumerable.Range(0, 10).Single(n => Read($"state.met({place}) == {n}").Holds(c));
        }
        Has(4, 2, 9);
        ToTheMap(s, MadeUpMap.Isle);
        // the city the party is in, by its number there; home's city 2 is another one
        Assert.True(Holds("state.met == 4", s));
        Has(4, 2, 9);
        Assert.Empty(ModStates.Of(s, MadeUpMap.Mod).Ahead);
        s.Date = s.Date.AddHours(72);
        Has(4, 0, 9);
        Do(Mod("""{ "set": "met", "to": 5 }, { "clear": "met", "at": "city:2" }"""), s);
        Has(5, 0, 0);
        ToHome(s);
        Has(5, 0, 0);
        Do(Mod("""{ "set": "met", "to": 6, "at": "northland:isle" }, { "set": "met", "to": 7, "at": "city:8" }"""), s);
        Has(6, 0, 0);
        Assert.True(Holds("state.met == 7", s));
        ToTheMap(s, MadeUpMap.Isle);
        Assert.True(Holds("state.met == 6", s));
        Assert.True(Holds("state.met(city:8) == 7", s));
    }

    [Fact]
    public void TheStandingInAnotherLandIsTheOneThePartyLeft()
    {
        var s = AtHome();
        s.Locations[7].Reputation = 60;
        Assert.True(Holds("reputation(northland:isle) == 0", s));
        ToTheMap(s);
        s.Locations[MadeUpMap.Isle].Reputation = -30;
        var draws = ((Core.Randomness.MscRandom)s.Random).State;
        Assert.True(Holds("reputation(city:7) == 60 and reputation(northland:isle) == -30", s));
        Assert.True(Holds("standingBand(city:7) < standingBand(northland:isle)", s));
        // the game's rule rolls its dice for the place around the party: elsewhere nothing happens
        Do(Mod("""{ "reputation": [5, 9], "at": "city:7" }"""), s);
        Assert.Equal((60, draws), (s.Lands.Home!.Places[7].Reputation, ((Core.Randomness.MscRandom)s.Random).State));
        ToHome(s);
        Assert.True(Holds("reputation(city:7) == 60 and reputation(northland:isle) == -30", s));
    }

    /// <summary>A voyage that fails leaves what was set for the map as it was.</summary>
    [Fact]
    public void AFailedVoyageKeepsWhatWasSetAhead()
    {
        var s = AtHome();
        Do(Mod("""{ "set": "met", "to": 4, "at": "northland:isle" }"""), s);
        Assert.ThrowsAny<Exception>(() => LandChange.Sail(s, new(Northland, () => throw new InvalidDataException()), 0));
        Assert.True(Holds("state.met(northland:isle) == 4", s));
        ToTheMap(s);
        Assert.True(Holds("state.met(northland:isle) == 4", s));
    }

    // ---- city states ----

    /// <summary>A state begun from home is on when the party comes; it ends from any land; everywhere is every land.</summary>
    [Fact]
    public void ACityStateIsOnAtAPlaceOfAMap()
    {
        var mod = Mod("""{ "cityState": "besieged", "at": ["northland:isle", "city:2"], "for": { "days": 40 } }""");
        var s = AtHome();
        void Layer() => s.CityStates = ModCityStates.Of(s, mod.CityStates, ((WorldData)s.Data).CreateLocations(), []);
        Layer();
        Do(mod, s);
        Assert.Equal((CityConditions.Siege, CityConditions.None), (s.CityStates!.ConditionsAt(2), s.CityStates.ConditionsAt(0)));
        Assert.True(Holds("state.besieged(northland:isle)", s));
        ToTheMap(s);
        Layer();
        Assert.Equal((CityConditions.Siege, CityConditions.None), (s.CityStates.ConditionsAt(MadeUpMap.Isle), s.CityStates.ConditionsAt(MadeUpMap.Harbour)));
        Do(Mod("""{ "endCityState": "besieged", "at": "city:2" }"""), s);
        Assert.True(Holds("state.besieged(northland:isle) and not state.besieged(city:2)", s));
        ToHome(s);
        Do(Mod("""{ "cityState": "besieged", "at": "city:2" }, { "endCityState": "besieged", "at": "everywhere" }"""), s);
        Assert.False(Holds("state.besieged(northland:isle) or state.besieged(city:2)", s));
        // and for a map nobody has been to
        var fresh = AtHome();
        Do(mod, fresh);
        Do(Mod("""{ "endCityState": "besieged", "at": "everywhere" }"""), fresh);
        Assert.False(Holds("state.besieged(northland:isle)", fresh));
    }

    /// <summary>
    /// A state by the calendar is on at the place of the map and at home's city, and at no other of the same number; ended here, it is over
    /// here only.
    /// </summary>
    [Fact]
    public void ADatedCityStateIsOnInItsLandOnly()
    {
        var mod = Mod("""{ "endCityState": "held" }""");
        var s = AtHome();
        void Layer() => s.CityStates = ModCityStates.Of(s, mod.CityStates, ((WorldData)s.Data).CreateLocations(), []);
        Layer();
        Assert.Null(s.CityStates!.OtherLordAt(7));
        s.Date = new GameDate(9, 3, 10, 1402);
        Assert.Equal("Duke of Nowhere", s.CityStates.OtherLordAt(7)?.Lord);
        Assert.Null(s.CityStates.OtherLordAt(MadeUpMap.Isle));
        Assert.True(Holds("state.held(northland:isle)", s));
        ToTheMap(s, MadeUpMap.Isle);
        Layer();
        Assert.Equal("Duke of Nowhere", s.CityStates.OtherLordAt(MadeUpMap.Isle)?.Lord);
        Assert.Null(s.CityStates.OtherLordAt(7));
        Do(mod, s);
        Assert.Null(s.CityStates.OtherLordAt(MadeUpMap.Isle));
        Assert.True(Holds("state.held(city:7) and not state.held", s));
    }

    /// <summary>A city that changes hands: its leader's name before, its ruler's while a state has the other lord there.</summary>
    [Fact]
    public void ACityThatChangesHandsHasTwoLords()
    {
        var world = MadeUpMap.World().Replace("\"docks\": [\"harbour\"] }", "\"docks\": [\"harbour\"], \"changesHands\": true, \"names\": { \"leader\": \"Old Council\", \"ruler\": \"Lord Marshal\" } }",
            StringComparison.Ordinal);
        const string states = """ "cityStates": { "taken": { "title": "taken", "conditions": ["otherLord"] } }, """;
        var folder = Written("""{ "cityState": "taken", "at": "northland:isle" }""", states: states, world: world);
        var mod = ModFolder.From(ModFolders.Read(folder));
        Assert.DoesNotContain(mod.Warnings, w => w.Contains("changesHands", StringComparison.Ordinal));
        var land = MadeUpMap.Finished(MadeUpMap.Read(folder));
        Assert.Empty(ModCityStates.CheckLords(mod, MadeUpMap.Home.Cities.Cities, [land]).Refused);
        Assert.Empty(ModCityStates.CheckLords(mod, MadeUpMap.Home.Cities.Cities, [land]).Known);
        var s = MadeUpMap.Game(land, MadeUpMap.Isle);
        s.City = land.LoadCity(MadeUpMap.Isle);
        s.CityStates = ModCityStates.Of(s, mod.CityStates, land.CreateLocations(), []);
        string Lord() => TextVariables.ValueShown("CityLordTitle", Context(s))!;
        Assert.Equal("Old Council", Lord());
        Do(mod, s);
        Assert.Equal("Lord Marshal", Lord());
    }

    // ---- which entries count where ----

    private const string Entries = """
        "attachments": [{ "at": "church", "card": 366, "text": "...home." }, { "at": "church", "card": 366, "text": "...map.", "if": "world(northland)" },
          { "at": "church", "card": 366, "text": "...both.", "if": "not world(home) or true" }],
        "encounters": [{ "card": 366, "terrain": ["road"], "notAgainDays": 1 }, { "card": 366, "terrain": ["road"], "notAgainDays": 2, "if": "world(northland)" }],
        "events": [{ "id": "home", "card": 366, "on": { "day": 11, "month": 6 } }, { "id": "map", "card": 366, "on": { "day": 11, "month": 6 }, "if": { "not": { "expression": "world(home)" } } }],
        "mapEvents": [{ "id": "square", "card": 366, "at": [18, 30] }, { "id": "there", "card": 366, "at": { "world": "northland", "square": [18, 30] } },
          { "id": "isle", "card": 366, "at": "northland:isle", "mark": true }],
        """;

    /// <summary>
    /// An entry without a word of the land counts at home alone; one that asks for the land is asked everywhere; a map event is where its
    /// place is.
    /// </summary>
    [Fact]
    public void OnlyAnEntryThatAsksForTheLandCountsOnAMap()
    {
        var mod = Mod(more: Entries.Replace("""{ "not": { "expression": "world(home)" } }""", "\"not world(home)\"", StringComparison.Ordinal));
        Assert.Empty(mod.Problems);
        Assert.Contains(mod.Warnings, w => w.Contains("1 of its \"attachments\", 1 of its \"encounters\", 1 of its \"events\" count in the game's own lands only", StringComparison.Ordinal));
        var s = AtHome();
        List<string> Lines() => [.. (new ModAttachments(mod.Attachments, Context(s)).At(0x34) ?? []).Select(l => System.Text.Encoding.ASCII.GetString(l.Text))];
        List<int?> Met() => [.. new ModEncounters(mod.Encounters, Context(s)).Applying(Terrain.Road).Select(e => e.NotAgainDays)];
        string? Walks() => new ModMapEvents(mod.MapEvents, Context(s)).At(18, 30)?.Id;
        s.Date = new GameDate(9, 10, 5, 1402);
        var dated = new ModEvents(mod.Events, Context(s));
        Assert.Equal(["...home.", "...both."], Lines());
        Assert.Equal([1], Met());
        Assert.Equal("square", Walks());
        ToTheMap(s);
        Assert.Equal(["...map.", "...both."], Lines());
        Assert.Equal([2], Met());
        Assert.Equal("there", Walks());
        Assert.Equal([(35, 30)], new ModMapEvents(mod.MapEvents, Context(s)).Marks());
        ModStates.SetEncounterUnderWay(s, false);
        // both events fall due on the map: the map's comes there, home's once the party is back
        s.Date = new GameDate(9, 12, 5, 1402);
        dated = new ModEvents(mod.Events, Context(s));
        Assert.Equal(366, dated.AtMenu(0x34));
        Assert.Equal(["map"], ModStates.Of(s, MadeUpMap.Mod).Events.Shown.Keys);
        ModStates.SetInterrupted(s, null);
        Assert.Null(dated.AtMenu(0x34));
        ToHome(s);
        dated = new ModEvents(mod.Events, Context(s));
        Assert.Equal(366, dated.AtMenu(0x34));
        Assert.Equal(["home", "map"], ModStates.Of(s, MadeUpMap.Mod).Events.Shown.Keys.Order());
    }

    [Theory]
    [InlineData(""" "northland:ile" """, "did you mean \"isle\"?")]
    [InlineData("""{ "world": "southland", "square": [1, 2] }""", "the mod has no map \"southland\"")]
    [InlineData("""{ "world": "northland" }""", "\"at\" on a map is")]
    public void AMapEventsPlaceIsChecked(string at, string problem) =>
        Assert.Contains(problem, Assert.Single(Mod(more: $$""" "mapEvents": [{ "id": "a", "card": 366, "at": {{at}} }], """).Problems), StringComparison.Ordinal);

    /// <summary>A square in the sea of the map: the event could never come up.</summary>
    [Fact]
    public void AMapEventsSquareIsLookedAtOnItsMap()
    {
        var mod = Mod(more: """ "mapEvents": [{ "id": "a", "card": 366, "within": 0, "at": { "world": "northland", "square": [31, 5] } }], """);
        Assert.Empty(ModMapEvents.Check(mod.MapEvents, null!).Problems);
        Assert.Contains("[31, 5] of test-land:northland is", Assert.Single(ModMapEvents.CheckOnMap(mod.MapEvents, Northland).Problems), StringComparison.Ordinal);
    }
}
