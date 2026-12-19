using System.Globalization;
using System.Text;
using Darklands.Core.Characters;
using Darklands.Core.Economy;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Attribute = Darklands.Core.Characters.Attribute;
using Block = Darklands.Core.Rules.SaintHelpBlock;

namespace Darklands.Core.Tests;

/// <summary>
/// The key test of decision SAINTS-1: a saint's help written in the saints' own building blocks is the game's. For every one of the 136
/// game saints, a mod's new saint whose help is that saint's row written out (<see cref="GameSaintHelp"/>) leaves the same state, posts
/// the same messages and draws the same random numbers as a prayer to the game saint, under every rules preset and over a set of party
/// situations (a woman and a man prayed for, a prayer for the party, no able woman, a city and the open country, the places some saints
/// name, a penniless party, a member carrying an instrument). Then the conditions with their "else", a saint with no base, and a new
/// saint's condition-free chance on saint 2.
/// </summary>
public sealed class SaintHelpBlocksTests
{
    private const int NewSaint = SaintTable.Count;
    private const int Agnes = 2, Januarius = 74;

    /// <summary>The test data with one new saint, number 136, whose save file records <paramref name="saveFileSaint"/> and whose help is <paramref name="help"/>.</summary>
    private sealed class WithOwnHelp(IGameData inner, int saveFileSaint, SaintBook.Boon[] help) : IGameData
    {
        public IReadOnlyList<Items.ItemDefinition> ItemDefinitions => inner.ItemDefinitions;

        public CityRecord LoadCity(int city) => inner.LoadCity(city);

        public SaintInfo Saint(int saint) => SaintTable.Of(saint == NewSaint ? saveFileSaint : saint);

        public int SaintCount => SaintTable.Count + 1;

        public int SaintOrigin(int saint) => saint == NewSaint ? saveFileSaint : saint;

        public SaintBook.Boon[]? SaintOwnHelp(int saint) => saint == NewSaint ? help : null;
    }

    /// <summary>A party situation a prayer is said in: who it is for, and how the game is set up first.</summary>
    public sealed record Situation(string Name, int Who, Action<GameState> Setup)
    {
        public override string ToString() => Name;
    }

    // the places some saints name: Nancy (St.Nicholas), Prague (St.John Nepomuk), city 0x55 (St.Stephen), city 0x43 (St.Florian's list)
    private const int Nancy = 0x59, Prague = 0x46, StephensCity = 0x55, Passau = 0x43;

    private static readonly Situation[] Situations =
    [
        new("a woman in a city", 0, _ => { }),
        new("a man in a city", 1, _ => { }),
        new("the party in a city", Who.Leader, _ => { }),
        new("a woman in the open country", 0, s => OpenCountry(s)),
        new("the party in the open country", Who.Leader, s => OpenCountry(s)),
        new("a man in Nancy", 1, s => s.CurrentLocation = Nancy),
        new("a woman in Prague", 0, s => s.CurrentLocation = Prague),
        new("a man in St.Stephen's city", 1, s => s.CurrentLocation = StephensCity),
        new("a man in Passau", 1, s => s.CurrentLocation = Passau),
        new("no able woman", 1, s => NoAbleWoman(s)),
        new("a penniless party", 1, s => s.Party.Purse = new Money(0, 0, 5)),
        new("a man with an instrument, no edged weapon", 1, s => WithAnInstrument(s)),
    ];

    private static void OpenCountry(GameState s)
    {
        s.CurrentLocation = GameState.Wilderness;
        s.MapPosition = new MapPosition(Nancy % 300 + 3, Nancy * 2 + 1);   // nearest Nancy (TestGame places city i at (i % 300, 2i))
    }

    private static void NoAbleWoman(GameState s)
    {
        foreach (var m in s.Party.Slots.Where(m => m.OccupiesSlot && m.IsFemale))
        {
            m.Status = CharacterStatus.Unconscious;
        }
    }

    // item 66 made a musical instrument (St.Cecilia's kind bits), given to member 1, whose pack is emptied of edged weapons first
    private static void WithAnInstrument(GameState s)
    {
        var data = (TestData)s.Data;
        data.Items[66] = data.Items[66] with { Flags = 0x2000_0300 };
        var pack = s.Party.Slot(1).Pack;
        for (var i = pack.Count - 1; i >= 0; i--)
        {
            if ((s.Item(pack[i].Code & 0xFFF).Flags & 0x1) != 0)
            {
                Inventory.RemoveStackAt(s, 1, i);
            }
        }
        Inventory.Add(s, 1, 66);
    }

    public static TheoryData<RulePreset> Presets() => [RulePreset.Faithful, RulePreset.Original, RulePreset.Fixed, RulePreset.Restored];

    [Theory]
    [MemberData(nameof(Presets))]
    public void EveryGameSaintsHelpWrittenInBlocksIsTheGamesOwn(RulePreset preset)
    {
        var differences = new List<string>();
        for (var saint = 0; saint < SaintTable.Count; saint++)
        {
            var help = SaintBook.Compile(GameSaintHelp.Of(saint), saint, Number);
            foreach (var situation in Situations)
            {
                var game = Prepared(preset, situation);
                var mod = Prepared(preset, situation);
                mod.Data = new WithOwnHelp(mod.Data, saint, help);
                SaintBook.Help(game, situation.Who, saint);
                SaintBook.Help(mod, situation.Who, NewSaint);
                if (Fingerprint(game) != Fingerprint(mod))
                {
                    differences.Add($"saint {saint}, {situation}");
                }
            }
        }
        Assert.True(differences.Count == 0, $"{differences.Count} prayer(s) differ under {preset}:\n" + string.Join("\n", differences.Take(30)));
    }

    [Fact]
    public void AllButNineGameSaintsAreWrittenInBlocksOfTheirOwn()
    {
        var whole = Enumerable.Range(0, SaintTable.Count).Where(s => !GameSaintHelp.IsWrittenOut(s)).ToList();
        Assert.Equal([22, 35, 47, 57, 78, 99, 123, 125, 128], whole);
        Assert.All(whole, s => Assert.Equal([new Block.HelpOf(s)], GameSaintHelp.Of(s)));
    }

    [Fact]
    public void ASaintsHelpIsWhatThePrayerGrants()
    {
        // the data layer's own help is what SaintBook.Help grants: the written-out help of St.Adrian on St.Januarius's number
        var help = SaintBook.Compile(GameSaintHelp.Of(0), Januarius, Number);
        var mod = Prepared(RulePreset.Original, Situations[0]);
        mod.Data = new WithOwnHelp(mod.Data, Januarius, help);
        var game = Prepared(RulePreset.Original, Situations[0]);
        SaintBook.Help(mod, 0, NewSaint);
        SaintBook.Help(game, 0, 0);
        Assert.Equal(Fingerprint(game), Fingerprint(mod));
    }

    [Theory]
    [InlineData(HelpCondition.Woman, 0, true)]
    [InlineData(HelpCondition.Woman, 1, false)]
    [InlineData(HelpCondition.Woman, Who.Leader, false)]   // the game's quirk: a prayer for the party takes the "else" help
    [InlineData(HelpCondition.AbleWoman, 1, true)]
    [InlineData(HelpCondition.OpenCountry, 1, false)]
    public void AConditionGivesItsHelpOrItsElse(HelpCondition condition, int who, bool holds)
    {
        Block[] help = [new Block.Condition(condition, [new Block.RaiseAttribute(Attribute.Charisma, 10, 11)], [new Block.RaiseAttribute(Attribute.Agility, 3, 4)])];
        var s = TestGame.Create();
        s.Data = new WithOwnHelp(s.Data, Januarius, SaintBook.Compile(help, Januarius, Number));
        var twin = TestGame.Twin(s);
        SaintBook.Help(s, who, NewSaint);
        var boost = Assert.Single(s.Events.All().Select(e => e.Event), e => e.Kind == Events.EventKinds.AttributeBoost);
        Assert.Equal(holds ? (int)Attribute.Charisma : (int)Attribute.Agility, boost.Type);
        // the condition draws nothing: the raise's draw, then its duration's
        Assert.Equal((holds ? 10 : 3) + twin.Below(2), boost.Value);
        twin.Below(3);
        Assert.Equal(twin.State, ((Randomness.MscRandom)s.Random).State);
    }

    [Fact]
    public void TheOpenCountryConditionHoldsOutsideAnyPlace()
    {
        Block[] help = [new Block.Condition(HelpCondition.OpenCountry, [new Block.Alms(4, 5)], [])];
        var s = TestGame.Create();
        OpenCountry(s);
        s.Party.Purse = new Money(0, 0, 0);
        s.Data = new WithOwnHelp(s.Data, Januarius, SaintBook.Compile(help, Januarius, Number));
        SaintBook.Help(s, 1, NewSaint);
        Assert.InRange(s.Party.Purse.Groschen, 4, 5);
    }

    [Fact]
    public void AnElseWithNoAbleWomanIsTheNewSaintsOwn()
    {
        Block[] help = [new Block.Condition(HelpCondition.AbleWoman, [], [new Block.Heal(Attribute.Endurance, 100)])];
        var s = TestGame.Create();
        NoAbleWoman(s);
        s.Party.Slot(1).Attributes[(int)Attribute.Endurance] = 1;
        s.Data = new WithOwnHelp(s.Data, Januarius, SaintBook.Compile(help, Januarius, Number));
        SaintBook.Help(s, 1, NewSaint);
        Assert.Equal(s.Party.Slot(1).AttributeMaximums[(int)Attribute.Endurance], s.Party.Slot(1).Attributes[(int)Attribute.Endurance]);
    }

    [Fact]
    public void ANewSaintWithItsOwnHelpOnSaint2HasNoneOfItsConditions()
    {
        // on St.Agnes's number, with help of its own: the chance asks no able woman (its help may, with a condition)
        var s = TestGame.Create();
        s.Data = new WithOwnHelp(s.Data, Agnes, []);
        NoAbleWoman(s);
        Assert.True(Saints.Chance(s, 1, NewSaint, 99) > 0);
        Assert.Equal(0, Saints.Chance(s, 1, Agnes, 99));
    }

    [Fact]
    public void AFireProtectionIsKeyedByTheSaveFileSaint()
    {
        // without a base the save file records St.Januarius: the Fixed rules' fire protection is his number's
        Block[] help = [new Block.FireProtection(70, 40)];
        var s = TestGame.Create();
        s.Behaviour = OriginalBehaviour.Of(RulePreset.Fixed);
        s.Data = new WithOwnHelp(s.Data, Januarius, SaintBook.Compile(help, Januarius, Number));
        SaintBook.Help(s, 0, NewSaint);
        Assert.Contains(s.Events.All(), e => e.Event.Type == DayProtections.SaintFire + Januarius);
        Assert.Equal(70, DayProtections.Amount(s, 0, DayProtections.SaintFire + Januarius));
        Assert.Equal(40, DayProtections.Amount(s, 1, DayProtections.SaintFire + Januarius));
    }

    [Fact]
    public void ANewSaintTeachesAnotherByNumber()
    {
        Block[] help = [new Block.Teach("saint:27"), new Block.Teach("mod:other")];
        var s = TestGame.Create();
        s.Data = new WithOwnHelp(s.Data, Januarius, SaintBook.Compile(help, Januarius, id => id == "mod:other" ? NewSaint : Number(id)));
        SaintBook.Help(s, 2, NewSaint);
        Assert.Contains(27, s.Party.Slot(2).Saints);
        Assert.Contains(NewSaint, s.Party.Slot(2).Saints);
    }

    // the number of a saint a block teaches: "saint:<n>" (the tests teach only game saints, but for ANewSaintTeachesAnotherByNumber)
    private static int Number(string id) => int.Parse(id.AsSpan("saint:".Length), CultureInfo.InvariantCulture);

    // a game in situation `situation` under the rules preset, with the saintly changes reported
    private static GameState Prepared(RulePreset preset, Situation situation)
    {
        var s = TestGame.Create(seed: 12345);
        s.Behaviour = OriginalBehaviour.Of(preset);
        s.ShowSaintlyChanges = true;
        s.Messages = new GameMessageLog();
        situation.Setup(s);
        return s;
    }

    /// <summary>Everything a saint's help can change, as text: the members, their packs and saint bytes, the purse, the events, the places' standing, the bankers, the messages, the generator.</summary>
    private static string Fingerprint(GameState s)
    {
        var text = new StringBuilder();
        foreach (var m in s.Party.Slots)
        {
            text.Append(CultureInfo.InvariantCulture, $"{m.Status} {string.Join(',', m.Attributes)} / {string.Join(',', m.AttributeMaximums)} / ")
                .Append(CultureInfo.InvariantCulture, $"{string.Join(',', m.Skills)} / {m.ArmourPotions} {m.FirewallStrength} {m.WeaponPotions} ")
                .Append(CultureInfo.InvariantCulture, $"{m.VitalArmor} {m.LimbArmor} {m.Weapon}\n");
        }
        for (var offset = 0; offset < 0x890; offset++)
        {
            text.Append(s.Party.MemoryByte(offset).ToString("X2", CultureInfo.InvariantCulture));
        }
        text.Append(CultureInfo.InvariantCulture, $"\n{s.Party.Purse} {s.FuggerStanding} {s.MediciStanding}\n");
        foreach (var (slot, e) in s.Events.All())
        {
            text.Append(CultureInfo.InvariantCulture, $"{slot}: {e.Kind} {e.Type} {e.Owner} {e.Location} {e.Value} {e.Extra} {e.Flags} {e.ExpiryHandler} ")
                .Append(CultureInfo.InvariantCulture, $"{e.Tag} {e.Data1} {e.Data2} {e.Data3} {e.Start} {e.End}\n");
        }
        text.AppendJoin(',', s.Locations.Select(l => l.Reputation)).Append('\n');
        foreach (var message in ((GameMessageLog)s.Messages).Posted)
        {
            text.Append(CultureInfo.InvariantCulture, $"{message.Id} {message.Member} {message.Kind} {message.Good} ")
                .AppendJoin(',', message.Args.OrderBy(a => a.Key, StringComparer.Ordinal).Select(a => $"{a.Key}={a.Value}")).Append('\n');
        }
        return text.Append(((Randomness.MscRandom)s.Random).State.ToString("X8", CultureInfo.InvariantCulture)).ToString();
    }
}
