using System.Text.Json;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Core.Characters;
using Darklands.Core.Rules;
using Darklands.Persistence;
using Darklands.Simulation.Mods;
using Block = Darklands.Core.Rules.SaintHelpBlock;

namespace Darklands.Battles.Tests;

/// <summary>
/// A new saint's help of its own as records/saints.json writes it (decision SAINTS-1; SAINTS-Q6, SAINTS-Q7): every game saint's help
/// written out reads back as written; the check refuses what a block cannot be, with a message naming the block; a saint without a base
/// gives its five numbers and is on St. Januarius; the data layer serves the compiled help, and a prayer to it changes only game state,
/// so a game saved after it loads without the mod as any game (the companion file alone knows the saint). No game text is written here.
/// </summary>
public sealed class SaintOwnHelpTests
{
    private static IReadOnlyList<Block>? Read(string help, out List<string> problems)
    {
        var said = new List<string>();
        using var json = JsonDocument.Parse(help);
        var blocks = SaintHelpText.Read(json.RootElement, "m", (where, message) => said.Add($"{where}: {message}"));
        problems = said;
        return blocks;
    }

    [Fact]
    public void EveryGameSaintsHelpWrittenOutReadsBackAsWritten()
    {
        for (var saint = 0; saint < SaintTable.Count; saint++)
        {
            var text = SaintHelpText.Write(GameSaintHelp.Of(saint));
            var back = Read(text, out var problems);
            Assert.True(problems.Count == 0, $"saint {saint}: {string.Join("; ", problems)}\n{text}");
            Assert.Equal(text, SaintHelpText.Write(back!));
            Assert.All(back!, b => Assert.False(string.IsNullOrEmpty(SaintHelpText.Words(b))));
        }
    }

    [Fact]
    public void EveryKindOfBlockReadsBackAsWritten()
    {
        var help = """
            [
              { "raise": "Woodwise", "by": [10, 20], "hours": 5 }, { "raise": "Endurance", "by": [4, 8] },
              { "raise": "WeaponSkills", "by": [6, 11] }, { "raise": "WeaponSkills", "by": 20 }, { "raise": "AllWeaponSkills", "by": [8, 22] },
              { "raiseByVirtue": "Religion" }, { "lower": "Perception", "by": [5, 9] }, { "lower": "WeaponSkills", "by": [15, 24] },
              { "halve": "Intelligence" }, { "atLeast": "Strength", "value": 9 }, { "heal": "Endurance", "percent": 30 },
              { "healBy": "Strength", "by": [5, 10] }
            ]
            """;
        var more = """
            [
              { "standing": [10, 20], "onlyAt": ["city:4", "city:5"] },
              { "standing": [-1, -5], "onlyIn": "city:85" }, { "standing": [20, 60], "ifCarrying": "instrument" },
              { "standing": [10, 20], "atLearning": true }, { "bankers": [20, 39] }, { "travelBlessing": true }, { "sparedFromAmbush": 168 },
              { "protect": "fire", "prayedFor": 90, "others": 50 }, { "protect": "firewall", "value": 90 }, { "protect": "missiles", "value": 2 },
              { "protect": "woods-travel" }, { "mendArmour": 10 }, { "give": "item:3", "ifNoneOf": "edged-weapon" },
              { "alms": [3, 9] }, { "virtueForAll": 20 }, { "lose": "Virtue", "points": 1 }, { "teach": "m:other" },
              { "if": "open-country", "help": [ { "raise": "Woodwise", "by": [5, 9] }, { "helpOf": "saint:57" } ], "else": [ { "lose": "Strength", "points": 1 } ] }
            ]
            """;
        var blocks = Read(help, out var problems);
        var others = Read(more, out var moreProblems);
        Assert.Empty(problems.Concat(moreProblems));
        Assert.Equal(12 + 21, SaintHelpText.Count(blocks!) + SaintHelpText.Count(others!));
        foreach (var list in new[] { blocks!, others! })
        {
            var text = SaintHelpText.Write(list);
            Assert.Equal(text, SaintHelpText.Write(Read(text, out _)!));
        }
        Assert.Equal(new Block.RaiseWeaponSkillsBy(20), blocks![3]);
        Assert.Equal(new Block.Give(3, 0x1), others![12]);
    }

    [Theory]
    [InlineData("""[ { "raise": "Woodwise", "by": [10, 10] } ]""", "most above least")]
    [InlineData("""[ { "raise": "Woodwise", "by": [10, 200] } ]""", "from 1 to 150")]
    [InlineData("""[ { "raise": "Endurance", "by": [10, 61] } ]""", "from 1 to 60")]
    [InlineData("""[ { "raise": "Endurance", "by": [4, 8], "hours": 5 } ]""", "has no field \"hours\"")]
    [InlineData("""[ { "raise": "Luck", "by": [4, 8] } ]""", "names an attribute")]
    [InlineData("""[ { "raise": "Woodwise" } ]""", "needs \"by\"")]
    [InlineData("""[ { "pray": "Woodwise" } ]""", "names no block")]
    [InlineData("""[ { "heal": "Agility", "percent": 30 } ]""", "Strength or Endurance")]
    [InlineData("""[ { "heal": "Endurance", "percent": 130 } ]""", "from 1 to 100")]
    [InlineData("""[ { "standing": [10, 11] } ]""", "|a| + 2")]
    [InlineData("""[ { "standing": [-10, 20] } ]""", "the game's pair")]
    [InlineData("""[ { "standing": [10, 20], "onlyIn": "city:93" } ]""", "names cities by number")]
    [InlineData("""[ { "standing": [10, 20], "onlyIn": "city:4", "atLearning": true } ]""", "one of")]
    [InlineData("""[ { "standing": [10, 20], "ifCarrying": "sword" } ]""", "names a kind of item")]
    [InlineData("""[ { "sparedFromAmbush": 12 } ]""", "from 24 to 168")]
    [InlineData("""[ { "protect": "lightning", "value": 2 } ]""", "\"protect\" is one of")]
    [InlineData("""[ { "protect": "missiles", "value": 4 } ]""", "from 1 to 3")]
    [InlineData("""[ { "give": "item:120" } ]""", "not papers, quest items or relics")]
    [InlineData("""[ { "teach": "other:saint" } ]""", "a new saint of this mod")]
    [InlineData("""[ { "teach": "saint:136" } ]""", "\"saint:0\" to \"saint:135\"")]
    [InlineData("""[ { "helpOf": "saint:200" } ]""", "one of the game's saints")]
    [InlineData("""[ { "if": "rain", "help": [] } ]""", "\"if\" is one of")]
    [InlineData("""[ { "if": "woman" } ]""", "gives its help as a list")]
    [InlineData("""[ { "if": "woman", "help": [ { "if": "able-woman", "help": [] } ] } ]""", "cannot stand inside another")]
    [InlineData("""[ { "if": "woman", "help": [ { "raise": "Woodwise", "by": [9, 3] } ] } ]""", "help[0].help[0]")]
    [InlineData("""{ "raise": "Woodwise" }""", "must be a list of blocks")]
    public void TheCheckRefusesWhatABlockCannotBe(string help, string expected)
    {
        Assert.Null(Read(help, out var problems));
        Assert.Contains(problems, p => p.Contains(expected, StringComparison.Ordinal));
    }

    /// <summary>
    /// The limits the Workshop's form shows beside a block's boxes (<see cref="SaintHelpText.Limit"/>) are those the check reads with:
    /// each number at its least and its most is taken, one below and one above is refused (a range probed at both ends).
    /// </summary>
    [Fact]
    public void TheLimitsTheFormShowsAreThoseTheCheckReadsWith()
    {
        // a block with "{0}" where the probed number goes, its kind, the field and the word its limits hang on
        (string Block, string Key, string Field, string? What)[] cases =
        [
            ("""{ "raise": "Endurance", "by": [{0}, {1}] }""", "raise", "by", "Endurance"),
            ("""{ "raise": "Woodwise", "by": [{0}, {1}] }""", "raise", "by", "Woodwise"),
            ("""{ "raise": "Woodwise", "by": [10, 20], "hours": {0} }""", "raise", "hours", "Woodwise"),
            ("""{ "raise": "WeaponSkills", "by": {0} }""", "raise", "by", "WeaponSkills"),
            ("""{ "raise": "AllWeaponSkills", "by": [{0}, {1}] }""", "raise", "by", "AllWeaponSkills"),
            ("""{ "lower": "Perception", "by": [{0}, {1}] }""", "lower", "by", "Perception"),
            ("""{ "lower": "WeaponSkills", "by": [{0}, {1}] }""", "lower", "by", "WeaponSkills"),
            ("""{ "atLeast": "Strength", "value": {0} }""", "atLeast", "value", null),
            ("""{ "heal": "Endurance", "percent": {0} }""", "heal", "percent", null),
            ("""{ "healBy": "Strength", "by": [{0}, {1}] }""", "healBy", "by", null),
            ("""{ "bankers": [{0}, {1}] }""", "bankers", "bankers", null),
            ("""{ "sparedFromAmbush": {0} }""", "sparedFromAmbush", "sparedFromAmbush", null),
            ("""{ "protect": "fire", "prayedFor": {0}, "others": 50 }""", "protect", "prayedFor", "fire"),
            ("""{ "protect": "fire", "prayedFor": 90, "others": {0} }""", "protect", "others", "fire"),
            ("""{ "protect": "firewall", "value": {0} }""", "protect", "value", "firewall"),
            ("""{ "protect": "missiles", "value": {0} }""", "protect", "value", "missiles"),
            ("""{ "protect": "metal-armour", "value": {0} }""", "protect", "value", "metal-armour"),
            ("""{ "protect": "animals", "value": {0} }""", "protect", "value", "animals"),
            ("""{ "protect": "arms-quality", "value": {0} }""", "protect", "value", "arms-quality"),
            ("""{ "mendArmour": {0} }""", "mendArmour", "mendArmour", null),
            ("""{ "alms": [{0}, {1}] }""", "alms", "alms", null),
            ("""{ "virtueForAll": {0} }""", "virtueForAll", "virtueForAll", null),
            ("""{ "lose": "Strength", "points": {0} }""", "lose", "points", null),
        ];
        foreach (var (block, key, field, what) in cases)
        {
            var (least, most) = SaintHelpText.Limit(key, field, what) ?? throw new Xunit.Sdk.XunitException($"{block}: no limits");
            var range = block.Contains("{1}", StringComparison.Ordinal);
            // a single number probed alone; a range at its low end (with the most above it) and at its high end (the least below it)
            string Low(int n) => block.Replace("{0}", n.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("{1}", (n + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
            string High(int n) => block.Replace("{0}", (n - 1).ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("{1}", n.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
            bool Taken(string text) => SaintHelpText.ReadOne(text, "m", out _) is not null;
            Assert.True(Taken(Low(least)), $"{Low(least)}: its least is refused");
            Assert.False(Taken(Low(least - 1)), $"{Low(least - 1)}: below its least is taken");
            Assert.True(Taken(range ? High(most) : Low(most)), $"{block}: its most, {most}, is refused");
            Assert.False(Taken(range ? High(most + 1) : Low(most + 1)), $"{block}: above its most is taken");
        }
        // the standing's pair and the names have no such limits
        Assert.Null(SaintHelpText.Limit("standing", "standing"));
        Assert.Null(SaintHelpText.Limit("give", "give"));
    }

    [Fact]
    public void AHelpHoldsTwentyFourBlocksAtMost()
    {
        var many = "[" + string.Join(", ", Enumerable.Repeat("""{ "raise": "Woodwise", "by": [1, 2] }""", 25)) + "]";
        Assert.Null(Read(many, out var problems));
        Assert.Contains(problems, p => p.Contains("24 at most", StringComparison.Ordinal));
    }

    [Fact]
    public void TheNotesSayWhatTheOriginalRulesDoNotGive()
    {
        Assert.Contains(SaintHelpText.Notes([], "m:x"), n => n.Contains("does nothing", StringComparison.Ordinal));
        Assert.Contains(SaintHelpText.Notes([new Block.Teach("m:x")], "m:x"), n => n.Contains("teaches itself", StringComparison.Ordinal));
        Assert.Contains(SaintHelpText.Notes([new Block.Condition(HelpCondition.Woman, [new Block.TravelWeek(false)], [])], "m:x"),
            n => n.Contains("give nothing", StringComparison.Ordinal));
        Assert.Contains(SaintHelpText.Notes([new Block.FireProtection(50, 50)], "m:x"), n => n.Contains("charm bits", StringComparison.Ordinal));
        Assert.Empty(SaintHelpText.Notes(GameSaintHelp.Of(81), "m:x"));
    }

    [Fact]
    public void EveryBlockTheWorkshopAddsIsAccepted()
    {
        foreach (var key in SaintHelpText.Keys)
        {
            var block = SaintHelpText.Example(key);
            var back = SaintHelpText.ReadOne(SaintHelpText.Write(block, ""), "m", out var problem);
            Assert.True(problem is null, $"{key}: {problem}");
            Assert.Equal(SaintHelpText.Write(block), SaintHelpText.Write(back!));
        }
        Assert.Null(SaintHelpText.ReadOne("{ \"raise\": ", "m", out var bad));
        Assert.StartsWith("not JSON", bad, StringComparison.Ordinal);
    }

    // ---- with the game's files: the saints' file, the layer, a saved game ----

    private static string Mod(string id, string saints)
    {
        var folder = Path.Combine(TempCopies.Create("darklands-saint-help-mod-"), id);
        Directory.CreateDirectory(Path.Combine(folder, RecordPatchFiles.Folder));
        File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), $$"""{ "name": "{{id}}", "version": "1" }""");
        File.WriteAllText(Path.Combine(folder, RecordPatchFiles.Folder, "saints.json"), saints);
        return folder;
    }

    private const string WithoutABase = """
        { "m:wayfarer": { "name": "St. Wayfarer", "feastDay": 245, "background": 3, "minFavor": 25, "maxFavor": 60, "minVirtue": 45,
                          "baseChance": 30, "help": [ { "raise": "Endurance", "by": [4, 8] }, { "teach": "m:pilgrim" } ] },
          "m:pilgrim": { "base": "saint:81", "name": "St. Pilgrim", "help": [ { "protect": "fire", "prayedFor": 60, "others": 30 } ] } }
        """;

    [Theory]
    [InlineData("""{ "m:x": { "name": "St. X", "help": [], "feastDay": 1, "minFavor": 1, "maxFavor": 2, "minVirtue": 1 } }""", "baseChance")]
    [InlineData("""{ "m:x": { "name": "St. X" } }""", "names no base and no help")]
    [InlineData("""{ "m:x": { "base": "saint:81", "name": "St. X", "help": [ { "teach": "m:y" } ] } }""", "which this file does not add")]
    [InlineData("""{ "m:x": { "base": "saint:81", "name": "St. X", "help": [ { "raise": "Woodwise", "by": [3, 2] } ] } }""", "help[0]")]
    public void TheCheckRefusesWhatANewSaintsHelpCannotBe(string saints, string expected)
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var read = RecordPatchFiles.Read(Mod("m", saints), GameData.For(new GameFiles(shared.Root)).Original, "m");
        Assert.Contains(read.Findings, f => f.Message.Contains(expected, StringComparison.Ordinal) || f.Where.Contains(expected, StringComparison.Ordinal));
    }

    /// <summary>
    /// A saint without a base: its five numbers its own, on St. Januarius (the game saint its save file records), its help served by the
    /// layer compiled; a saint with a base and its own help keeps the base as the save file's saint. Written back, both read the same.
    /// </summary>
    [Fact]
    public void ASaintWithoutABaseIsOnStJanuariusWithItsOwnNumbersAndHelp()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files).Original;
        var read = RecordPatchFiles.Read(Mod("m", WithoutABase), game, "m");
        Assert.Empty(read.Findings);
        var layer = GameData.With(files, [new ModRecords("m", "m", "1", read.Patches) { NewSaints = read.NewSaints }]);
        var (wayfarer, pilgrim) = (layer.NewSaints[0], layer.NewSaints[1]);
        Assert.False(wayfarer.Saint.HasBase);
        Assert.Equal(NewSaints.NoBase, layer.World.SaintOrigin(wayfarer.Number));
        Assert.Equal(81, layer.World.SaintOrigin(pilgrim.Number));
        Assert.Equal((245, 3, 25, 60, 45, 30), (layer.Saints[wayfarer.Number].FeastDay, layer.Saints[wayfarer.Number].Background,
            layer.Saints[wayfarer.Number].MinFavor, layer.Saints[wayfarer.Number].MaxFavor, layer.Saints[wayfarer.Number].MinVirtue,
            layer.Saints[wayfarer.Number].BaseChance));
        Assert.NotNull(layer.World.SaintOwnHelp(wayfarer.Number));
        Assert.Null(layer.World.SaintOwnHelp(0));
        Assert.Null(GameData.For(files).World.SaintOwnHelp(136));
        Assert.Contains(NewSaints.Notes(pilgrim.Saint), n => n.Contains("charm bits", StringComparison.Ordinal));

        var text = RecordPatchFiles.Text(RecordCatalogue.Kind("saint")!, [], newSaints: read.NewSaints);
        Assert.DoesNotContain("\"base\": \"saint:74\"", text, StringComparison.Ordinal);
        var again = RecordPatchFiles.Read(Mod("m", text), game, "m");
        Assert.Empty(again.Findings);
        Assert.Equal(text, RecordPatchFiles.Text(RecordCatalogue.Kind("saint")!, [], newSaints: again.NewSaints));
    }

    /// <summary>
    /// A prayer to a new saint with its own help in a saved game (decision SAINTS-1, design note 4.5): its effects are the game's own
    /// state (a day's raise is a timed event, a fire protection one keyed by the game saint the save file records, a saint taught is a
    /// known saint), so the game saved after it loads without the mod with the same events; the saints it taught are known only with the
    /// mod (the companion file).
    /// </summary>
    [Fact]
    public void APrayersEffectsLoadWithoutTheMod()
    {
        if (GameFolder.Files is not { } shared || !File.Exists(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV")))
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var folder = TempCopies.Create("darklands-saint-help-saves-");
        var set = ModSet.Load([ModFolders.Read(Mod("m", WithoutABase))], game: game);
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        var layer = GameData.With(files, set.Records);
        var mods = new SaveMods
        {
            Active = set.Marks,
            Records = [.. set.Records.Select(r => (r.ModId, r.Kinds))],
            NewSaints = [.. layer.NewSaints.Select(n => new SavedNewSaint(n.Number, n.Saint.Id))],
        };
        File.Copy(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV"), Path.Combine(folder, "DKSAVE1.SAV"));
        var state = new SaveFolder(folder) { Mods = mods }.Load("DKSAVE1.SAV", layer.World).State;
        state.Behaviour = Core.OriginalBehaviour.Of(Core.RulePreset.Fixed);
        var before = state.Events.All().Count();
        SaintBook.Help(state, 0, layer.NewSaints[0].Number);   // St. Wayfarer: Endurance for a day, teaches St. Pilgrim
        SaintBook.Help(state, 0, layer.NewSaints[1].Number);   // St. Pilgrim: fire protection, on saint 81's number
        Assert.Contains(layer.NewSaints[1].Number, state.Party.Slots[0].Saints);
        var events = Events(state);
        Assert.True(events.Count > before);
        Assert.Contains(state.Events.All(), e => e.Event.Type == DayProtections.SaintFire + 81);
        var name = new SaveFolder(folder) { Mods = mods }.Save(state, "after the prayers", true, true);

        var without = new SaveFolder(folder).Load(name, game.World);
        Assert.Equal(events, Events(without.State));
        Assert.DoesNotContain(without.State.Party.Slots[0].Saints, n => n >= NewSaints.FirstNumber);
        var withMod = new SaveFolder(folder) { Mods = mods }.Load(name, layer.World);
        Assert.Equal(events, Events(withMod.State));
        Assert.Contains(layer.NewSaints[1].Number, withMod.State.Party.Slots[0].Saints);
    }

    private static List<string> Events(Core.GameState s) =>
        [.. s.Events.All().Select(e => $"{e.Slot} {e.Event.Kind} {e.Event.Type} {e.Event.Owner} {e.Event.Value} {e.Event.End}")];
}
