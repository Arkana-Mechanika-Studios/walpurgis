using System.Security.Cryptography;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Characters;
using Darklands.Core.Events;
using Darklands.Core.Items;
using Darklands.Core.Time;
using Darklands.Persistence;
using Darklands.Simulation;

namespace Darklands.Cards.Tests;

/// <summary>
/// A game that never leaves home is saved to the byte as before the mods' maps, whether a mod with a map is played or not: compared with
/// what the program of that time wrote, not with another save of today's.
/// </summary>
public sealed class SavesAtHomeTests
{
    private const string Mod = "test-land";

    private static readonly GameFiles? Files =
        Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is { } folder && GameFiles.IsGameFolder(folder) ? new GameFiles(folder) : null;

    /// <summary>
    /// The first half of each file's SHA-256 sum, written down from the program as it was before it knew of maps (commit 7aaa7c15): the .SAV,
    /// the .BSV and the companion file. In a battle that program wrote the journal wrong (docs/FIXED.md), so its companion file is no measure.
    /// </summary>
    [Theory]
    [InlineData(RulePreset.Fixed, true, false, "7E701B6CC3F8BC62 CBEFC8D814145031 6CC2CBBCD3845A5E")]
    [InlineData(RulePreset.Fixed, false, false, "7E701B6CC3F8BC62 CBEFC8D814145031 BF3C1B9EE8AE1B92")]
    [InlineData(RulePreset.Original, false, false, "D48C7A41DD21EDDE CBEFC8D814145031 C4AE58DCE3FEB822")]
    [InlineData(RulePreset.Fixed, true, true, "9640C7831C699EEC 79CB4C4AF6661F88")]
    [InlineData(RulePreset.Original, false, true, "0EE2B8D23262FC86 79CB4C4AF6661F88")]
    public void AGameAtHomeIsWrittenAsBeforeThereWereMaps(RulePreset rules, bool modded, bool inBattle, string expected)
    {
        if (Files is null)
        {
            return;
        }
        var state = Lived(rules, modded);
        var saves = new SaveFolder(Path.Combine(TempCopies.Create("darklands-home-"), "SAVES")) { Mods = modded ? Mods() : null };
        saves.Save(state, "at home", true, true, inBattle ? Fight(state) : null);
        string Sum(string name) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(saves.Path, name))))[..16];
        Assert.Equal(expected, string.Join(' ', new[] { "DKSAVE0.SAV", "DKSAVE0.BSV", "DKSAVE0.MODS.JSON" }.Take(inBattle ? 2 : 3).Select(Sum)));
    }

    private static SaveMods Mods() => new()
    {
        Active = [new ModMark(Mod, "Test Land", "1.0.0")],
        // (the program of that time knew no such thing: a map that is only played changes no file)
        Maps = new Dictionary<string, Func<Core.Lands.LandFiles>> { [MadeUpMap.FullName] = () => throw new InvalidOperationException("nobody asked for the map") },
        State = new Dictionary<string, IReadOnlyList<ModStateDeclaration>> { [Mod] = [new("met", "counter", true), new("chapter", "counter", false)] },
        Quests = new Dictionary<string, IReadOnlyList<ModQuestDeclaration>> { [Mod] = [new("errand", ["asked"])] },
    };

    /// <summary>A game with something in every part of its files: things left, opinions, events, a friend at an inn, the journal, a mod's values and quest.</summary>
    private static GameState Lived(RulePreset rules, bool modded)
    {
        var world = GameData.For(Files!).World;
        var s = NewGame.Quickstart(world, 7);
        s.Data = world;
        s.Behaviour = OriginalBehaviour.Of(rules);
        s.Date = new GameDate(9, 10, 5, 1402);
        (s.CurrentLocation, s.CurrentCard) = (8, 0x1F);
        s.MapPosition = s.Locations[8].Position;
        s.Roster.Reconcile(s.Party);
        s.Roster.Characters.Add(new Character { Name = "Homebody", ShortName = "Hom", Status = CharacterStatus.Away, RosterLocation = 20 });
        s.Locations[7].Reputation = -40;
        s.ItemStores.Close(s.Locations[7], [new StoredItem(3, 20, 2)], null, s.Locations);
        s.Events.Put(3, Event(EventKinds.Hostile, 7));
        s.Events.Put(4, Event(EventKinds.Quest, 200, tag: 3, value: 5));
        s.Events.Put(6, Event(EventKinds.ResolvedQuest, 5, tag: 10, data2: 210));
        s.Events.Put(9, Event(EventKinds.Brew, 8));
        var journal = QuestJournals.Of(s);
        foreach (var subject in new[] { new QuestSubject(3, 200, 5, -2, 0), new QuestSubject(10, 210, 5, -2, 0), new QuestSubject(3, 201, 5, -2, 0) })
        {
            journal.Heard(subject.Tag == 3 ? QuestKind.RobberKnight : QuestKind.Errand, subject,
                new QuestTelling { Hour = 10, At = 5, Card = "$Test", Block = 1, Text = "A task." });
        }
        if (modded)
        {
            ModStates.Of(s, Mod).Write("met", 41, 5, null);
            ModStates.Of(s, Mod).Write("chapter", null, 2, null);
            var quest = new ModQuest { Status = QuestStatus.Active, StartHour = 1 };
            quest.Reach("asked");
            ModStates.Of(s, Mod).Quests["errand"] = quest;
        }
        return s;
    }

    // the battle the game is saved in, its events in the work file as a real battle has them
    private static Battle Fight(GameState s)
    {
        s.BattleFile = new BattleFile();
        s.BattleFile.Levels.Add(new LevelFiles([0], [4], [1, 2, 3]));
        s.BattleFile.Variables[BattleVariables.LevelCount] = 1;
        s.Events.Shutdown();
        s.Events.Put(12, Event(EventKinds.PotionBonus, -1));
        var battle = new Battle(new CombatTables(new byte[CombatTables.Length], new byte[16]), s.Random) { Leader = 1 };
        for (var i = 0; i < 4; i++)
        {
            CombatantSetup.FromMember(battle[i], s.Party.Slots[i]);
            battle[i].Member = s.Party.Slots[i];
            battle[i].Position = new MapPoint(100 + i, 50);
        }
        return battle;
    }

    private static TimedEvent Event(int kind, int location, int tag = 0, int value = 0, int data2 = 0) => new()
    {
        Kind = kind, Location = location, Tag = tag, Value = value, Data2 = data2, Owner = -2,
        Created = new(9, 10, 5, 1402), Start = new(9, 10, 5, 1402), End = new GameDate(9, 10, 5, 1402).AddHours(2400),
    };
}
