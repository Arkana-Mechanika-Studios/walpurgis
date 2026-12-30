using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Battles.Dungeons;
using Darklands.Core.Characters;
using Darklands.Core.Events;
using Darklands.Core.Items;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// A companion file somebody changed by hand, or that a disk damaged: the saved game always loads. What cannot be read makes the whole
/// file unused (the game is then exactly the plain saved game), or is told in a note; nothing is put back halfway or changed in silence.
/// </summary>
public sealed class DamagedCompanionTests
{
    // a mod with something of every kind a companion file keeps
    private const string Json = """
        { "name": "Test", "version": "1.0",
          "cards": [ { "number": 366, "savesAs": 12, "name": "$Test00", "pages": [
              { "id": "in", "dungeon": { "kind": "mine", "size": "medium", "example": 3, "foes": [ { "enemy": "enemy:7", "count": 2 } ] },
                "won": "out", "beaten": "out", "fled": "out", "surrendered": "out" }, { "id": "out", "text": "$Out", "next": 12 } ] } ],
          "places": { "mill": { "name": "Old Mill", "kind": "village", "at": [152, 410], "card": 366 } },
          "state": { "met": { "kind": "counter" }, "blessed": { "kind": "flag", "scope": "place" } },
          "quests": { "q": { "title": "To $qDestination", "giver": { "name": "the miller" }, "destination": { "place": "test-mod:mill" }, "journal": { "x": "x", "y": "y" } } },
          "cityStates": { "fair": { "title": "A fair", "conditions": ["fair"] } } }
        """;

    private const string Items = """ { "test-mod:badge": { "kind": "trinket", "name": "Badge", "shortName": "Badge", "value": 8 } } """;

    private const string Saints = """ { "test-mod:patron": { "base": "saint:81", "name": "St. Wayfarer" } } """;

    private const string Grade = """{ "mysticNumber": 30, "risk": 0, "ingredient1Count": 1, "ingredient1Item": 80 }""";

    private const string Formulae = $$""" { "test-mod:draught": { "base": "item:115", "name": "Draught", "grades": [ {{Grade}}, {{Grade}}, {{Grade}} ] } } """;

    private static ModSet Mod(GameFiles files)
    {
        var folder = Path.Combine(TempCopies.Create("darklands-damaged-mod-"), "test-mod");
        var records = Path.Combine(folder, "records");
        Directory.CreateDirectory(records);
        File.WriteAllText(Path.Combine(folder, "mod.json"), Json);
        File.WriteAllText(Path.Combine(records, "items.json"), Items);
        File.WriteAllText(Path.Combine(records, "saints.json"), Saints);
        File.WriteAllText(Path.Combine(records, "formulae.json"), Formulae);
        var set = ModSet.Load([ModFolders.Read(folder)], game: GameData.For(files));
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        return set;
    }

    // everything a game can remember of the mod, in a game being played inside its dungeon
    private static void Fill(GameState state, GameData layer)
    {
        int badge = layer.NewItems[0].Code, hour = ModStates.HourNumber(state.Date);
        var mill = NewPlaces.Find(state.Locations, "test-mod:mill")!.Value;
        var made = state.Roster.Characters[0].Copy();
        (made.Name, made.ShortName, made.TypedName, made.TypedShortName) = (TypedNames.StandIn("Иван", false), TypedNames.StandIn("Ваня", true), "Иван", "Ваня");
        state.CurrentLocation = mill;
        InnRoster.AddNew(state, made);
        made.Pack.Clear();
        made.Pack.Add(new ItemStack(badge, layer.World.Items.Items[badge].Type, 25, 2, 1));
        made.Pack.Add(new ItemStack(60, layer.World.Items.Items[60].Type, 25, 5, 1) { Absent = new AbsentItems("gone-mod:nail", 2) });
        made.Saints.Add(layer.NewSaints[0].Number);
        made.NewFormulas.Add(layer.NewPotions[0].FirstFormula);
        var place = state.Locations[mill];
        (place.Reputation, place.Flags, place.Mark, place.LocalValues[1], place.Recorded[0]) = (-7, 0x20, 3, 40, 2);
        state.ItemStores.Close(place, [new StoredItem(58, 20, 7), new StoredItem(badge, 25, 2)], OriginalBehaviour.Of(RulePreset.Fixed), state.Locations);
        state.ItemStores.Close(state.Locations[3], [new StoredItem(badge, 25, 1)], OriginalBehaviour.Of(RulePreset.Fixed), state.Locations);
        state.Locations[5].ArrivalCard = 366;
        state.Battlefield.LastLocation = mill;
        state.Events.Put(298, new TimedEvent { Kind = EventKinds.LocationFact, Type = 9, Location = mill, Value = 5, Tag = 0x77, Start = state.Date, End = state.Date.AddHours(5000) });
        state.Events.Put(297, new TimedEvent { Kind = EventKinds.Brew, Type = layer.NewPotions[0].FirstFormula + 1, Location = mill, Extra = 1, Start = state.Date, End = state.Date.AddHours(5000) });
        state.Events.Put(299, new TimedEvent { Kind = EventKinds.Brew, Type = layer.NewPotions[0].FirstFormula, Location = 3, Extra = 1, Start = state.Date, End = state.Date.AddHours(5000) });
        var mod = ModStates.Of(state, "test-mod");
        mod.Game["met"] = 2;
        mod.Write("blessed", mill, 1, hour + 90);
        mod.Write("fair", 3, 1, hour + 200);
        mod.Quests["q"] = new ModQuest
        {
            Status = QuestStatus.Active, StartHour = 5, DeadlineHour = hour + 500,
            Details = new ModQuestDetails { From = 3, Giver = new ModQuestGiver("merchant", [1, 2]), Destination = new ModQuestTarget.Place(mill), Reward = new ModQuestReward(5, 2) },
        };
        mod.Quests["q"].Reach("x");
        mod.EncountersMet[366] = hour - 5;
        mod.MapEvents["hermit"] = new MapEventMemory(hour - 7, true);
        (mod.Events.Since["one"], mod.Events.Due["one"], mod.Events.Shown["one"]) = (hour - 9, hour + 9, hour - 8);
        mod.Dungeons["366/in"] = new DungeonMemory(state.BattleFile!, "a dungeon", true, false);
        (mod.Companions["anna"], mod.Companions["Dietmar of Ulm"]) = (100, 101);
        mod.EndedStates["fair"] = new() { ["3"] = hour + 60, ["test-mod:mill"] = hour + 60 };
        ModStates.KeepDormant(state, "gone-mod", """{ "version": "1", "game": { "x": 1 } }""");
        ModStates.SetInterrupted(state, new InterruptedMenu(366, 12));
        ModStates.SetEncounterUnderWay(state, true);
        ModStates.SetPlacesFrom(state, ["gone-mod"]);
        var journal = QuestJournals.Of(state);
        journal.Heard(QuestKind.Errand, new QuestSubject(3, 2, 1, 10, 5), new QuestTelling
        {
            Hour = hour, At = 1, Card = "$Made00", Block = 1, Text = "some words", Conditions = [true],
            Values = new Dictionary<string, TellingValue> { ["PlaceName"] = new("Place", [new TellingPart("Place", "loc:001.name"), new TellingPart(" near")]) },
        });
        (state.SavedCard, state.PreviousCard) = (366, 366);
    }

    // the paths of every part of the file; of a list its first and last entries, which stand for the others
    private static IEnumerable<object[]> Paths(JsonNode? node, object[] path)
    {
        if (path.Length > 0)
        {
            yield return path;
        }
        IEnumerable<(object Key, JsonNode? Node)> parts = node switch
        {
            JsonObject o => o.Select(p => ((object)p.Key, p.Value)),
            JsonArray { Count: > 0 } a => new[] { 0, a.Count - 1 }.Distinct().Select(i => ((object)i, a[i])),
            _ => [],
        };
        foreach (var (key, part) in parts)
        {
            foreach (var deeper in Paths(part, [.. path, key]))
            {
                yield return deeper;
            }
        }
    }

    private static JsonNode? At(JsonNode? root, IEnumerable<object> path) => path.Aggregate(root, (n, key) => key is int i ? n![i] : n![(string)key]);

    /// <summary>The ways a part is damaged; null when it is not one for this part.</summary>
    private static readonly (string Name, bool MayPassUnseen, Func<JsonNode?, (bool Applies, JsonNode? Value)> Change)[] Damages =
    [
        ("null", false, _ => (true, null)),
        ("wrong type", false, n => (true, n!.GetValueKind() switch
        {
            JsonValueKind.Object => new JsonArray(), JsonValueKind.Array => new JsonObject(), JsonValueKind.String => JsonValue.Create(true), _ => JsonValue.Create("x"),
        })),
        ("no whole number", false, n => (n!.GetValueKind() == JsonValueKind.Number, JsonNode.Parse(n.ToJsonString().Length % 2 == 0 ? "99999999999999999999" : "1.5"))),
        // a number or a list like any other may be what the game really had: it only has to do no harm
        ("huge", true, n => (n!.GetValueKind() == JsonValueKind.Number, JsonValue.Create(int.MaxValue))),
        ("negative", true, n => (n!.GetValueKind() == JsonValueKind.Number, JsonValue.Create(int.MinValue))),
        ("too short", true, n => n switch
        {
            JsonArray a => (true, new JsonArray([.. a.Take(a.Count - 1).Select(e => e?.DeepClone())])),
            JsonValue when n.GetValueKind() == JsonValueKind.String => (true, JsonValue.Create(((string)n!)[..(((string)n!).Length / 2)])),
            _ => (false, null),
        }),
        // (removed: see the test)
        ("missing", true, _ => (true, null)),
    ];

    [Fact]
    public void ADamagedFileIsUsedWholeOrNotAtAllAndTheGameAlwaysLoads()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var set = Mod(files);
        var layer = GameData.With(files, set.Records);
        var mods = ModDungeonSaveTests.SaveMods(files, set);
        var folder = TempCopies.Create("darklands-damaged-saves-");
        string? name = null;
        Presentation.DarklandsGame? running = null;
        ModDungeonPlayTests.Play(files, set, game => running = game, (battle, frame) =>
        {
            if (name is null && frame > 30)
            {
                battle.WriteBattleFile(running!.Playing!.BattleFile ??= new Core.Battles.BattleFile(), inBattle: true, 0, 0);
                Fill(running.Playing!, layer);
                name = ModDungeonSaveTests.Save(folder, mods, running.Playing!, battle);
            }
            if (name is not null)
            {
                ModDungeonPlayTests.WalkOut(battle, frame);
            }
        });
        var companion = Path.Combine(folder, ModdedSaves.CompanionOf(name!));
        var text = File.ReadAllText(companion);
        if (Environment.GetEnvironmentVariable("DARKLANDS_STORY_SHOTS") is { Length: > 0 } evidence)
        {
            Directory.CreateDirectory(evidence);
            File.WriteAllText(Path.Combine(evidence, "whole-companion.json"), text);
        }
        var saves = new SaveFolder(folder) { Mods = mods };
        LoadedGame Load(string? file)
        {
            if (file is null)
            {
                File.Delete(companion);
            }
            else
            {
                File.WriteAllText(companion, file);
            }
            return saves.Load(name!, layer.World);
        }
        // what a game is, by what a save writes of it (the .SAV, the battle file and the companion file less its own name and sum)
        var again = TempCopies.Create("darklands-damaged-again-");
        string Is(LoadedGame game)
        {
            var saved = new SaveFolder(again) { Mods = mods }.Save(game.State, "again", true, true);
            var written = Directory.GetFiles(again).Order(StringComparer.Ordinal).ToList();
            var all = new StringBuilder();
            foreach (var one in written)
            {
                if (one.EndsWith(ModdedSaves.Ending, StringComparison.Ordinal))
                {
                    var json = JsonNode.Parse(File.ReadAllText(one))!.AsObject();
                    json.Remove("sha256");
                    all.Append(json.ToJsonString());
                }
                else
                {
                    all.Append(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(one))));
                }
                File.Delete(one);
            }
            return all.ToString();
        }
        var undamaged = Load(text);
        Assert.Null(undamaged.Mods.Problem);
        var (whole, notes, plain) = (Is(undamaged), undamaged.Mods.Notes.Count, Is(Load(null)));
        Assert.NotEqual(whole, plain);
        // (the brew of the mod's potion comes after the event at the mod's place, which the .SAV does not have)
        Assert.Contains(undamaged.State.Events.All(), e => e.Event.Kind == EventKinds.Brew && e.Event.Type == layer.NewPotions[0].FirstFormula);
        // the file has something of everything
        foreach (var key in new[] { "items", "saints", "formulae", "brews", "state", "newPlaces", "interrupted", "encounterUnderWay", "dungeon", "placesFrom", "placeCards", "names", "journal" })
        {
            Assert.True(JsonNode.Parse(text)![key] is not null, $"the file has no {key}");
        }

        var bad = new List<string>();
        var paths = Paths(JsonNode.Parse(text), []).ToList();
        foreach (var path in paths)
        {
            foreach (var (kind, mayPass, change) in Damages)
            {
                var file = JsonNode.Parse(text)!;
                var holder = At(file, path[..^1]);
                var (applies, value) = change(At(file, path));
                if (!applies)
                {
                    continue;
                }
                switch (holder, path[^1])
                {
                    case (JsonObject o, string key) when kind == "missing":
                        o.Remove(key);
                        break;
                    case (JsonArray a, int i) when kind == "missing":
                        a.RemoveAt(i);
                        break;
                    case (JsonObject o, string key):
                        o[key] = value;
                        break;
                    case (JsonArray a, int i):
                        a[i] = value;
                        break;
                }
                var where = $"{string.Join("/", path)} {kind}";
                try
                {
                    var loaded = Load(file.ToJsonString());
                    if (loaded.Mods.Problem is not null && kind != "wrong type")
                    {
                        // (the game as it was is looked at once for each part: writing it takes the most time here)
                        continue;
                    }
                    var now = Is(loaded);
                    if (loaded.Mods.Problem is not null)
                    {
                        if (now != plain)
                        {
                            bad.Add($"{where}: refused ({loaded.Mods.Problem}), but part of it was put back");
                        }
                    }
                    // (the values of a mod not played now are kept as they are, and are read and noted when it is back)
                    else if (!mayPass && loaded.Mods.Notes.Count <= notes && now != whole && !where.StartsWith("state/gone-mod/game/", StringComparison.Ordinal))
                    {
                        bad.Add($"{where}: the game is another, and nothing says so");
                    }
                    if (mayPass)
                    {
                        continue;
                    }
                    // without the mod too, the game loads and can be saved
                    var without = new SaveFolder(folder).Load(name!, GameData.For(files).World);
                    new SaveFolder(again).Save(without.State, "again", true, true);
                    Array.ForEach(Directory.GetFiles(again), File.Delete);
                }
                catch (Exception e)
                {
                    bad.Add($"{where}: {e.GetType().Name} {e.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("Darklands", StringComparison.Ordinal))?.Trim()}");
                    Array.ForEach(Directory.GetFiles(again), File.Delete);
                }
            }
        }
        Assert.True(bad.Count == 0, $"{bad.Count} of the damages to {paths.Count} parts\n{string.Join("\n", bad)}");
        // a file cut short, one with a part twice, and none at all
        foreach (var broken in new[] { "", "[]", "{}", "{", text[..(text.Length / 2)], text[..^3], text.Insert(1, "\"format\": 1,"), text.Insert(1, "\"newPlaces\": {},") })
        {
            Assert.Equal(plain, Is(Load(broken)));
            Assert.False(ModdedSaves.IsCompanionOf(broken, File.ReadAllBytes(Path.Combine(folder, name!.ToUpperInvariant()))) && broken.Length < 10);
        }
    }
}
