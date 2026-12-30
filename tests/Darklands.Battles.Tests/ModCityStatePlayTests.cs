using Darklands.Cards;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.World;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// The mods' city states in the game itself (docs/MODS.md "City states"): a menu with its lines left out, a shop greyed, another picture and
/// other words; everything back when the state ends or without the mod, to the pixel; and the texts of the player's files the menus are drawn
/// from. With DARKLANDS_CITY_SHOTS set to a folder the pictures are saved there.
/// </summary>
public sealed class ModCityStatePlayTests
{
    private const int Square = 0x12, Market = 0x15;

    private static ModSet Mod(string state) => ModSet.Load([new ModManifest("x", "sieges", $$"""
        { "name": "Sieges", "version": "1.0",
          "cards": [ { "number": 366, "savesAs": 4, "pages": [ { "text": "Smoke.", "do": { "cityState": "besieged" }, "next": "previous" } ] } ],
          "cityStates": { "besieged": {{state}} } }
        """, null)]);

    private const string Besieged = """
        { "conditions": ["siege"], "prices": { "buy": 200 }, "closedShops": ["foreign-trader"],
          "menus": [ { "at": "citySquare", "hide": ["townHall", "university"], "picture": "xms107",
                       "text": "Carts block the square of $PlaceName. Men carry stones to the wall, and nobody has time for strangers." },
                     { "at": "marketplace", "hide": ["pawnshop"], "text": "Half of the stalls are empty." } ] }
        """;

    private static (RcPlayTests.RcHost Host, GameState State)? Play(int card, ModSet? mods, ScenarioCityState? on, params string[] script)
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var host = new RcPlayTests.RcHost(script);
        var game = new DarklandsGame(host, files)
        {
            Seed = () => 27, PartyTicks = () => 27, PlayOpening = false, ShowStartUp = false, Behaviour = OriginalBehaviour.Faithful, Mods = mods ?? ModSet.None(),
            SaveDirectory = TempCopies.Create("darklands-city-play-"),
            StartAt = StartAt.FromScenario(new GameScenario { Title = "city", Card = card, Place = 3, Hour = 12, DayOfYear = 100, CityStates = on is null ? null : [on] }),
        };
        game.Ui.KeyboardCardMenus = true;
        GameState? state = null;
        host.EveryFrame = _ => state = game.Playing ?? state;
        game.Run();
        return (host, state!);
    }

    private static readonly string[] Look = ["w:20", "k:space", "w:60", "k:space", "w:60"];

    private static readonly ScenarioCityState On = new("sieges", "besieged", 3);

    [Fact]
    public void TheMenuShowsTheStateAndIsTheGamesOwnWithoutIt()
    {
        var mod = Mod(Besieged);
        Assert.True(mod.Played.Count == 1, string.Join("\n", mod.Log));
        foreach (var (card, name) in new[] { (Square, "square"), (Market, "market") })
        {
            if (Play(card, null, null, Look) is not var (plain, plainState))
            {
                return;
            }
            var (resting, restingState) = Play(card, mod, null, Look)!.Value;
            Assert.Equal(plain.Shown!.Value.Pixels, resting.Shown!.Value.Pixels);
            var elsewhere = Play(card, mod, On with { Place = 4 }, Look)!.Value;
            Assert.Equal(plain.Shown!.Value.Pixels, elsewhere.Host.Shown!.Value.Pixels);
            var (stated, statedState) = Play(card, mod, On, Look)!.Value;
            Assert.NotEqual(plain.Shown!.Value.Pixels, stated.Shown!.Value.Pixels);
            Shot(plain, $"state-{name}-before");
            Shot(stated, $"state-{name}-besieged");
            // the place is not written, and showing the menu draws the same
            Assert.Equal(plainState.Locations[3].Flags, statedState.Locations[3].Flags);
            var next = plainState.Random.NextRaw();
            Assert.Equal(next, restingState.Random.NextRaw());
            Assert.Equal(next, statedState.Random.NextRaw());
        }
    }

    /// <summary>
    /// The game's own card before the walls names the city's lord: the other one with <c>otherLord</c>, and the mod's with <c>lord</c>. At rest, the
    /// picture is the game's; the mark of a rising is never written.
    /// </summary>
    [Fact]
    public void TheGamesCardBeforeTheWallsNamesTheOtherLord()
    {
        const int BeforeTheWalls = 4;
        if (Play(BeforeTheWalls, null, null, Look) is not var (plain, plainState))
        {
            return;
        }
        var (other, named) = (Mod("""{ "conditions": ["otherLord"] }"""), Mod("""{ "conditions": ["otherLord"], "lord": "Duke of Brabant" }"""));
        Assert.Equal(plain.Shown!.Value.Pixels, Play(BeforeTheWalls, other, null, Look)!.Value.Host.Shown!.Value.Pixels);
        var risen = Play(BeforeTheWalls, other, On, Look)!.Value;
        var duke = Play(BeforeTheWalls, named, On, Look)!.Value;
        Shot(plain, "lord-before");
        Shot(risen.Host, "lord-other");
        Shot(duke.Host, "lord-named");
        Assert.NotEqual(plain.Shown!.Value.Pixels, risen.Host.Shown!.Value.Pixels);
        Assert.NotEqual(risen.Host.Shown!.Value.Pixels, duke.Host.Shown!.Value.Pixels);
        Assert.Equal(plainState.Locations[3].Flags, risen.State.Locations[3].Flags);
        Assert.Equal(plainState.Random.NextRaw(), risen.State.Random.NextRaw());
    }

    /// <summary>A mod of nothing but a city state by the calendar is played, as a gameplay mod: the city changes on its days and is itself on others.</summary>
    [Fact]
    public void AStateByTheCalendarNeedsNoCard()
    {
        // (the scenario's day 100 of the year is in April)
        static ModSet Dated(int month) => ModSet.Load([new ModManifest("x", "risings", $$"""
            { "spec": 1, "id": "risings", "name": "Risings", "version": "1.0.0", "author": "A", "engine": ">=1.3.0 <2.0.0", "kinds": ["cards"],
              "cityStates": { "risen": { "conditions": ["otherLord"], "lord": "Duke of Brabant", "dates": [ { "from": { "day": 1, "month": {{month}} }, "days": 30 } ], "in": ["city:3"] } } }
            """, null)]);
        var (april, may) = (Dated(4), Dated(5));
        Assert.True(april.Played.Count == 1 && april.Played[0].IsGameplay, string.Join("\n", april.Log));
        if (Play(4, null, null, Look) is not var (plain, _))
        {
            return;
        }
        Assert.NotEqual(plain.Shown!.Value.Pixels, Play(4, april, null, Look)!.Value.Host.Shown!.Value.Pixels);
        Assert.Equal(plain.Shown!.Value.Pixels, Play(4, may, null, Look)!.Value.Host.Shown!.Value.Pixels);
    }

    /// <summary>
    /// The mod check reads the game's own city records: ten cities have no title for another lord, where a state without a <c>lord</c> is refused; in 40
    /// the title stays the same, which the author is told; with a <c>lord</c> there is nothing to say.
    /// </summary>
    [Fact]
    public void TheCheckAsksForALordWhereTheGameHasNoTitle()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var game = GameData.For(files);
        ModSet Load(int city, string lord) => ModSet.Load([new ModManifest("x", "risings", $$"""
            { "name": "Risings", "version": "1.0", "engine": ">=1.3.0 <2.0.0", "cards": [],
              "cityStates": { "risen": { "conditions": ["otherLord"]{{lord}}, "dates": [ { "from": { "day": 1, "month": 5 }, "days": 3 } ], "in": ["city:{{city}}"] } } }
            """, null)], game: game);
        var (refused, told) = (0, 0);
        for (var city = 0; city < 92; city++)
        {
            var bare = Load(city, "");
            Assert.True(bare.Log.Any(l => l.Contains("no title", StringComparison.Ordinal)) || bare.Played.Count == 1, string.Join("\n", bare.Log));
            refused += bare.Log.Any(l => l.Contains("no title for another lord", StringComparison.Ordinal)) ? 1 : 0;
            told += bare.Log.Any(l => l.Contains("same title before and after", StringComparison.Ordinal)) ? 1 : 0;
            Assert.Equal(bare.Log.Any(l => l.Contains("no title for another lord", StringComparison.Ordinal)) ? 0 : 1, bare.Played.Count);
            var named = Load(city, ", \"lord\": \"Duke of Brabant\"");
            Assert.Single(named.Played);
            Assert.DoesNotContain(named.Log, l => l.Contains("title", StringComparison.Ordinal));
        }
        Assert.Equal((10, 40), (refused, told));
    }

    [Fact]
    public void WhenTheStateEndsAtTheMenuTheGamesPictureAndWordsComeBack()
    {
        // the grove, whose first lines wait there: a state of a day, seen, then gone after hours of waiting
        const int Grove = 0x21;
        var mod = Mod("""{ "menus": [ { "at": "grove", "hide": ["bell"], "picture": "xms107", "text": "Tents stand among the trees." } ] }""");
        string[] wait = [.. Look, "k:1", "w:200", "k:space", "w:60"];
        if (Play(Grove, mod, On, wait) is not var (still, _))
        {
            return;
        }
        Shot(still, "state-grove");
        var plain = Play(Grove, null, null, wait)!.Value;
        Assert.NotEqual(plain.Host.Shown!.Value.Pixels, still.Shown!.Value.Pixels);
        var ended = Play(Grove, Mod("""
            { "menus": [ { "at": "grove", "when": "night", "hide": ["bell"], "picture": "xms107", "text": "Tents stand among the trees." } ] }
            """), On, wait)!.Value;
        Assert.Equal(plain.Host.Shown!.Value.Pixels, ended.Host.Shown!.Value.Pixels);
    }

    /// <summary>
    /// Every text a menu card draws its lines from: a passage shown on a condition never reaches over the first option line, so a state's
    /// own words can take the place of all before it, and the lines stay byte for byte.
    /// </summary>
    [Fact]
    public void TheMenusTextsEndTheirOpeningAtTheFirstLine()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var assets = new Content.GameAssets(files);
        foreach (var card in CityMenuLines.OfCard.Keys)
        {
            // two cards of the table have no name of their own: their scripts name the file
            var file = card switch { 0x16 => "$Marke01", 0x34 => "$CityC00", _ => CardTable.Find(card)!.Value.Name };
            var menus = assets.Messages(file)!.Blocks.Select(b => TextCodes.OfBytes(b.Text)).Where(b => b.Any(CardTextLayout.IsOptionMarker)).ToList();
            Assert.NotEmpty(menus);
            foreach (var block in menus)
            {
                var opening = block[..CardBlockText.OpeningEnd(block)];
                Assert.True(opening.Count(c => c == 0x01) == opening.Count(c => c == 0x13), $"card {card}: {opening.Count(c => c == 0x01)} passages open, {opening.Count(c => c == 0x13)} close");
                Assert.Contains(block[opening.Length..], c => CardTextLayout.IsOptionMarker(c));
            }
        }
    }

    /// <summary>A state is kept in the companion file: the game's own file is byte for byte the same with it and without it, and without the mod the city is itself.</summary>
    [Fact]
    public void ASaveKeepsTheStateBesideTheGamesFileOnly()
    {
        if (GameFolder.Files is not { } files || !File.Exists(Path.Combine(files.Root, "SAVES", "DKSAVE1.SAV")))
        {
            return;
        }
        var set = Mod(Besieged);
        var mods = new Persistence.SaveMods
        {
            Active = set.Marks, SavedCardOf = _ => null, HasCard = set.Cards.Contains, State = set.State, Quests = set.Quests,
        };
        var world = GameData.For(files).World;
        byte[] Saved(bool on, out GameState back, out GameState without)
        {
            var folder = TempCopies.Create("darklands-city-state-saves-");
            File.Copy(Path.Combine(files.Root, "SAVES", "DKSAVE1.SAV"), Path.Combine(folder, "DKSAVE1.SAV"));
            var state = new Persistence.SaveFolder(folder) { Mods = mods }.Load("DKSAVE1.SAV", world).State;
            state.CityStates = ModCityStates.Of(state, set.CityStates, world.CreateLocations(), []);
            ModStates.Of(state, "sieges").Write("besieged", 3, on ? 1 : 0, on ? ModStates.HourNumber(state.Date) + 48 : null);
            Assert.Equal(on, state.CityStates!.At(3).Any());
            var name = new Persistence.SaveFolder(folder) { Mods = mods }.Save(state, "a siege", true, true);
            back = new Persistence.SaveFolder(folder) { Mods = mods }.Load(name, world).State;
            without = new Persistence.SaveFolder(folder).Load(name, world).State;
            return File.ReadAllBytes(Path.Combine(folder, name.ToUpperInvariant()));
        }
        var with = Saved(true, out var loaded, out var plain);
        Assert.Equal(Saved(false, out _, out _), with);
        Assert.True(ModCityStates.IsOn(loaded, set.CityStates[0].Look, 3));
        loaded.Date = loaded.Date.AddHours(48);
        Assert.False(ModCityStates.IsOn(loaded, set.CityStates[0].Look, 3));
        Assert.Null(plain.CityStates);
        Assert.Equal(0, Core.Rules.LocationRules.Query(plain, 3, 32) & 3);
    }

    private static void Shot(RcPlayTests.RcHost host, string name)
    {
        if (Environment.GetEnvironmentVariable("DARKLANDS_CITY_SHOTS") is not { Length: > 0 } folder || host.Shown is not var (pixels, palette))
        {
            return;
        }
        const int Factor = 3;
        Directory.CreateDirectory(folder);
        var argb = new uint[Screen.Width * Factor * Screen.Height * Factor];
        for (var i = 0; i < argb.Length; i++)
        {
            argb[i] = palette[pixels[i / (Screen.Width * Factor) / Factor * Screen.Width + i % (Screen.Width * Factor) / Factor]] | 0xFF000000u;
        }
        Darklands.Rendering.PngCodec.Write(new Darklands.Rendering.RgbaImage(Screen.Width * Factor, Screen.Height * Factor, argb), Path.Combine(folder, name + ".png"));
    }
}
