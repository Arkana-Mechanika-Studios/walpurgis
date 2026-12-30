using Darklands.Cards;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Characters;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Presentation.Views;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// A mod's story in two lands, played through the whole game with its docks, its ships and its saved games: a letter taken at home opens the
/// passage, somebody comes along, a card waits on the other shore, the letter is handed over in a town there, there is a fight, and a card
/// takes everybody home.
/// </summary>
/// <remarks>With DARKLANDS_SEA_SHOTS set to a folder the pictures of the way are kept there.</remarks>
public sealed class StoryOverTheSeaPlayTests
{
    // Groningen, whose docks have four lines free; the docks' card and the travel map's; the first, second and third card of the mod
    private const int Quay = 0, Docks = 0x1F, Map = 0x0C, Letter = 366, Shore = 367, Handover = 368;

    private const string Land = "sea-tale:northland";

    private const string Manifest = """
        { "id": "sea-tale", "name": "Sea Tale", "version": "1.0.0", "maps": { "northland": { } },
          "state": { "open": { "kind": "flag" } },
          "companions": { "anna": { "name": "Anna of the Mill", "shortName": "Anna", "woman": true, "figure": "F60", "attributes": { "Strength": 35 } } },
          "quests": { "letter": { "title": "A letter to $letterDestination", "destination": { "place": "northland:hill" },
            "journal": { "asked": "An old sailor asked us to take a letter to his daughter in $letterDestination.", "done": "The letter is in her hands." } } },
          "passages": [ { "to": "northland", "if": "state.open" } ],
          "arrivals": [ { "at": "northland:harbour", "card": 367, "if": "quest.letter.active" } ],
          "attachments": [ { "at": "mainStreet", "card": 366, "text": "...look for the old sailor.", "if": "world(northland)" } ],
          "encounters": [ { "card": 366, "terrain": ["road", "plains"], "weight": 30, "if": "world(northland)" } ],
          "events": [ { "id": "midsummer", "on": { "day": 2, "month": 6 }, "card": 366, "if": "world(northland)" } ],
          "mapEvents": [ { "id": "stone", "at": { "world": "northland", "square": [14, 30] }, "within": 3, "card": 366, "mark": true } ],
          "cityStates": { "fair": { "title": "at the fair", "conditions": ["fair"], "in": ["northland:harbour"], "dates": [ { "from": { "day": 1, "month": 1 }, "days": 300 } ] } },
          "cards": [
            { "number": 366, "savesAs": 12, "picture": "xms107", "pages": [
              { "id": "asked", "text": "An old sailor holds out a letter. His daughter lives far over the sea.", "options": [
                { "text": "\"We shall carry it.\"", "do": [ { "startQuest": "letter" }, { "set": "open", "to": true }, { "joinParty": "anna", "for": { "days": 90 } } ], "ifNoRoom": 12, "next": 31 } ] } ] },
            { "number": 367, "savesAs": 12, "picture": "xms107", "pages": [
              { "id": "shore", "text": "A cold wind blows over the quay of $PlaceName. Nobody here has seen a ship from the south this year.", "next": "arrival" } ] },
            { "number": 368, "savesAs": 12, "picture": "xms107", "pages": [
              { "id": "door", "text": "A young woman opens the door.", "options": [
                { "text": "Give her the letter.", "if": "quest.letter.atDestination", "do": { "endQuest": "letter", "outcome": "done", "entry": "done" }, "next": "fight" },
                { "text": "Go on.", "next": 12 } ] },
              { "id": "fight", "battle": { "foes": [ { "enemy": "enemy:7", "count": 2 } ] }, "won": "ship", "beaten": "ship" },
              { "id": "ship", "text": "She knows of a ship that sails tonight.", "options": [
                { "text": "Sail home.", "do": { "sail": "home" }, "next": "arrival", "otherwise": 12 } ] } ] } ] }
        """;

    private const string World = """
        { "id": "northland", "number": 1, "name": "The Northland", "map": "terrain.txt", "crossings": [ { "city": "harbour", "homeCity": 0 } ],
          "cities": [
            { "id": "harbour", "name": "Skerryhaven", "like": 12, "x": 18, "y": 20, "exit": [18, 23], "size": 5, "docks": [] },
            { "id": "hill", "name": "Hollowhill", "like": 12, "x": 12, "y": 40, "exit": [12, 43], "size": 3 } ] }
        """;

    // land with the ground of the two towns on it, and the sea along the harbour's side
    private static string Terrain()
    {
        var rows = Enumerable.Range(0, 60).Select(_ => (new string('_', 24) + new string('~', 16)).ToCharArray()).ToArray();
        foreach (var (column, row) in new[] { (18, 20), (12, 40) })
        {
            for (var y = row - 1; y <= row + 1; y++)
            {
                Array.Fill(rows[y], '*', column - 1, 3);
            }
        }
        return string.Join("\n", rows.Select(r => new string(r)));
    }

    private static ModSet Mod(GameFiles files, string manifest = Manifest)
    {
        var folder = Path.Combine(TempCopies.Create("darklands-sea-tale-"), "sea-tale");
        var world = Directory.CreateDirectory(Path.Combine(folder, "world", "northland")).FullName;
        File.WriteAllText(Path.Combine(folder, "mod.json"), manifest);
        File.WriteAllText(Path.Combine(world, "world.json"), World);
        File.WriteAllText(Path.Combine(world, "terrain.txt"), Terrain());
        var set = ModSet.Load([ModFolders.Read(folder)], game: GameData.For(files));
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        return set;
    }

    /// <summary>What was seen at each step <c>x:</c> of the script, and the game at its end.</summary>
    private sealed record Leg(List<string> Seen, GameState State);

    // from a saved game, or from the card at the quay at home on the second day of June, when the ship sails
    private static Leg Play(GameFiles files, ModSet mods, string folder, string? save, int card, params string[] script)
    {
        var host = new RcPlayTests.RcHost(["w:60", .. script]);
        var game = new DarklandsGame(host, files)
        {
            Seed = () => 27, PartyTicks = () => 27, PlayOpening = false, ShowStartUp = false, Behaviour = OriginalBehaviour.Of(RulePreset.Fixed), Mods = mods,
            SaveDirectory = folder, StartWithSave = save,
            StartAt = save is not null ? null
                : StartAt.FromScenario(new GameScenario { Title = "sea tale", Card = card, PreviousCard = 6, Place = Quay, Hour = 9, DayOfYear = 153 }),
        };
        game.Ui.KeyboardCardMenus = true;
        var leg = new Leg([], null!);
        var walking = 0;
        host.EveryFrame = _ =>
        {
            leg = leg with { State = game.Playing ?? leg.State };
            // eastwards on the travel map, a key every third frame
            if (walking > 0 && walking-- % 3 == 0 && leg.State?.CurrentCard == Map)
            {
                host.Press(Darklands.Platform.Keys.Right);
            }
        };
        // a battle: once it is on the screen everybody that fights falls, until a card is back
        var fighting = 0;
        host.Hold = () =>
        {
            if (!game.Fighting || game.Battles?.Current?.Tactics is not { } battle)
            {
                return false;
            }
            var fighters = $"{battle.Battle.Combatants.Take(Combatant.PartySlots).Count(m => m.IsAble)} of the party fight";
            if (!leg.Seen.Contains(fighters))
            {
                leg.Seen.Add(fighters);
            }
            if (++fighting < 40)
            {
                return true;
            }
            if (fighting == 40)
            {
                Shot("battle", host.Shown!.Value.Pixels, host.Shown.Value.Palette);
            }
            battle.PendingOrderMember = -1;
            if (battle.Paused)
            {
                battle.TogglePause();
            }
            ModDungeonPlayTests.Strike(battle);
            if (host.Frames % 40 == 39)
            {
                host.Press(Darklands.Platform.Keys.Escape);
            }
            return true;
        };
        host.Reached = what =>
        {
            if (what == "walk")
            {
                walking = 110;
                return;
            }
            var s = game.Playing!;
            leg.Seen.Add(what switch
            {
                "where" => $"{s.Data.Map?.FullName ?? "home"}, {s.Here?.Name}, card {s.CurrentCard}, {s.Party.Occupied.Count()} in the party",
                "quests" => Quests(game),
                "told" => $"told {s.CurrentCard} {Bytes(s)} {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(host.Shown!.Value.Pixels))}",
                _ => what,
            });
            Shot(what, host.Shown!.Value.Pixels, host.Shown.Value.Palette);
        };
        game.Run();
        return leg;
    }

    // the saved game's bytes and the state of the dice
    private static string Bytes(GameState state)
    {
        var (sav, bsv) = OriginalSaves.Write(state, "test", true, true, staysInMemory: true);
        return $"{((Core.Randomness.MscRandom)state.Random).State:X8} {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData([.. sav, .. bsv]))}";
    }

    // the quest screen as the player opens it: its picture is kept, and its first row with the page is told
    private static string Quests(DarklandsGame game)
    {
        var view = game.QuestsView();
        Assert.NotNull(view);
        var screen = new Screen();
        view.Draw(screen);
        Shot("quest-screen-" + (game.Playing!.Data.Map is null ? "at-home" : "on-the-map"), screen.Pixels.ToArray(), screen.Palette.ToArray());
        var letter = ModStates.All(game.Playing!)["sea-tale"].Quests["letter"];
        return $"{letter.Status}, there: {QuestDetails.AtDestination(game.Playing!, letter)}";
    }

    private static void Shot(string name, byte[] pixels, uint[] palette)
    {
        if (Environment.GetEnvironmentVariable("DARKLANDS_SEA_SHOTS") is { Length: > 0 } folder)
        {
            SmallMapOnAMapTests.Save(folder, $"3b-sea-{name}", pixels, palette);
        }
    }

    /// <summary>
    /// The same mod, all of whose words are for its map, with a player who never hears of it: the docks, the streets, a night and the road at
    /// home are the game without it, picture for picture, byte for byte and draw for draw.
    /// </summary>
    [Theory]
    [InlineData(Docks)]
    [InlineData(6)]
    [InlineData(29)]
    [InlineData(Map)]
    public void AtHomeNobodyNoticesTheMod(int card)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        // a line chosen, a card read, keys on the road; what is seen and kept is told after each step
        string[] steps = [.. new[] { "k:space", "k:1", "k:space", "k:2", "k:space", "k:3", "k:space", "x:walk", "k:space", "x:walk", "k:enter", "k:space", "k:1", "k:space", "k:2" }
            .SelectMany(key => new[] { key, "w:120", "x:told" })];
        var (without, with) = (Play(files, ModSet.None(), TempCopies.Create("darklands-sea-none-"), null, card, steps), Play(files, Mod(files), TempCopies.Create("darklands-sea-mod-"), null, card, steps));
        Assert.Equal(15, without.Seen.Count(s => s.StartsWith("told", StringComparison.Ordinal)));
        Assert.True(without.Seen.Distinct().Count() > 3, "the game went on");
        Assert.Equal(without.Seen, with.Seen);
    }

    // the game's own save, written over the last one
    private static readonly string[] Saved = ["c:1F00", "w:30", "k:enter", "w:100"];

    /// <summary>
    /// Hollowhill has no docks and is besieged, and so is Nördlingen at home: a party that a card brings there sees the siege as it lands, on
    /// its first visit abroad, and at home after a new program has loaded the game on the map.
    /// </summary>
    [Fact]
    public void ABesiegedTownShowsItsSiegeOnLanding()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        const int Siege = Shore, Nordlingen = 61;
        var mods = Mod(files, $$"""
            { "id": "sea-tale", "name": "Sea Tale", "version": "1.0.0", "maps": { "northland": { } },
              "cityStates": { "besieged": { "title": "besieged", "conditions": ["siege"], "arrival": {{Siege}}, "in": ["northland:hill", "city:{{Nordlingen}}"],
                "dates": [ { "from": { "day": 1, "month": 1 }, "days": 365 } ] } },
              "cards": [
                { "number": {{Letter}}, "savesAs": 12, "picture": "xms107", "pages": [ { "id": "ship", "text": "A ship lies ready.", "options": [
                  { "text": "Go aboard.", "do": { "sail": "northland", "to": "hill" }, "otherwise": 12 } ] } ] },
                { "number": {{Siege}}, "savesAs": 12, "picture": "xms107", "pages": [ { "id": "siege", "text": "Tents stand before the walls.", "options": [
                  { "text": "Sail away.", "do": { "sail": "home", "to": "city:{{Nordlingen}}" }, "otherwise": 12 } ] } ] } ] }
            """);
        var folder = TempCopies.Create("darklands-sea-siege-");
        var saves = new SaveFolder(folder) { Mods = ModDungeonSaveTests.SaveMods(files, mods) };
        var ashore = Play(files, mods, folder, null, Letter, ["k:space", "w:60", "k:space", "w:60", "k:1", "w:200", "k:space", "w:100", "x:siege-abroad", "x:where", .. Saved]);
        Assert.Equal(["siege-abroad", $"{Land}, Hollowhill, card {Siege}, 4 in the party"], ashore.Seen);
        var home = Play(files, mods, folder, saves.Names()[^1], 0, ["k:space", "w:60", "k:space", "w:60", "k:1", "w:600", "k:space", "w:100", "x:siege-at-home", "x:where"]);
        Assert.Equal(["siege-at-home", $"home, Nördlingen, card {Siege}, 4 in the party"], home.Seen);
    }

    [Fact]
    public void ALetterIsCarriedOverTheSea()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = Mod(files);
        var folder = TempCopies.Create("darklands-sea-tale-saves-");
        var saves = new SaveFolder(folder) { Mods = ModDungeonSaveTests.SaveMods(files, mods) };
        // the last saved game with a change, as the days between two steps of the story would leave it
        string Later(Action<GameState> change)
        {
            var state = saves.Load(saves.Names()[^1], GameData.With(files, mods.Records).World).State;
            change(state);
            return saves.Save(state, "later", true, true);
        }

        // the docks before the letter: no line for the Northland
        Assert.Equal(["docks-closed"], Play(files, mods, folder, null, Docks, "k:space", "w:60", "k:space", "w:60", "x:docks-closed").Seen);

        // the letter taken, Anna along, and saved at the docks, which have the line now
        var asked = Play(files, mods, folder, null, Letter, ["k:space", "w:60", "k:space", "w:60", "x:asked", "k:1", "w:80", "k:space", "w:60", "k:space", "w:60",
            "x:where", "x:docks-open", "x:quests", .. Saved]);
        Assert.Equal(["asked", $"home, Groningen, card {Docks}, 5 in the party", "docks-open", "Active, there: False"], asked.Seen);

        // the voyage in a new program, and the card on the other shore, saved while it is shown
        var ashore = Play(files, mods, folder, saves.Names()[^1], 0, ["k:space", "w:60", "k:1", "w:200", "k:space", "w:100", "k:space", "w:100",
            "x:arrival-card", "x:where", .. Saved]);
        Assert.Equal(["arrival-card", $"{Land}, Skerryhaven, card {Shore}, 5 in the party"], ashore.Seen);
        // loaded, it leads on to the wharf, not to the gate
        var wharf = Play(files, mods, folder, saves.Names()[^1], 0, ["k:space", "w:100", "k:space", "w:100", "x:wharf", "x:where", .. Saved]);
        Assert.Equal(["wharf", $"{Land}, Skerryhaven, card {CardContext.Wharf}, 5 in the party"], wharf.Seen);

        // some days later in the other town: the letter handed over, the fight, in which Anna strikes too, and home over the sea
        var save = Later(s =>
        {
            s.Date = s.Date.AddHours(24 * 5);
            (s.CurrentLocation, s.MapPosition, s.CurrentCard) = (1, s.Locations[1].Position, Handover);
            s.City = s.Data.LoadCity(1);
        });
        var home = Play(files, mods, folder, save, 0, ["k:space", "w:60", "k:space", "w:60", "x:door", "x:quests", "k:1", "w:60", "w:60", "k:space", "w:60", "x:ship", "x:where", "k:1", "w:600", "x:home", "x:where"]);
        Assert.Equal(["door", "Active, there: True", "5 of the party fight", "ship", $"{Land}, Hollowhill, card {Handover}, 5 in the party", "home",
            $"home, Groningen, card {CardContext.Wharf}, 5 in the party"], home.Seen);
        Assert.Equal(QuestStatus.Done, ModStates.All(home.State)["sea-tale"].Quests["letter"].Status);
    }
}
