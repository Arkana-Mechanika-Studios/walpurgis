using System.Collections;
using Darklands.Core.Battles;
using Darklands.Core.Characters;
using Darklands.Core.Items;
using Darklands.Core.Randomness;

namespace Darklands.Core.Tests;

/// <summary>
/// A mod's new weapon or armour fights with its own numbers (KINDS-Q2; design note DESIGN-kinds-shops-saints-2026-12-18.md §3.2 and
/// §3.7): the one lookup (<see cref="ItemNumbers"/>) gives a game item the tables' numbers by type, the very reads the battle always made,
/// and a new item its own. A new item whose numbers copy a game weapon's fights draw for draw as that weapon; each number alone
/// changes only what reads it.
/// </summary>
public sealed class NewItemNumbersTests
{
    private const int NewSword = 200, NewArmour = 201, Edged = 5, Body = 68, Javelin = 24;

    // tables of varied small bytes (a skill category stays a skill), so a read of the wrong field or type shows
    private static CombatTables Tables()
    {
        var bytes = new byte[CombatTables.Length];
        var random = new Random(1402);
        for (var k = 0; k < bytes.Length; k++)
        {
            bytes[k] = (byte)random.Next(7);
        }
        return new CombatTables(bytes, [.. Enumerable.Range(1, 16).Select(i => (byte)i)]);
    }

    // the Quick Start's game with new item 200, a sword of the edged type, and 201, a body armour, with the given rules
    private static GameState Game(NewItemRules? sword, NewItemRules? armour)
    {
        var s = TestGame.Create();
        var data = (TestData)s.Data;
        data.Items.Add(data.Items[3] with { Code = NewSword, Type = Edged, NewItem = sword });
        data.Items.Add(data.Items[3] with { Code = NewArmour, Type = Body, Flags = 0x04000000, NewItem = armour });
        return s;
    }

    // a battle of that game whose first combatant holds a sword of type 5 (a game one: code 0, or the new one) and body armour
    private static Battle Battle(GameState game, int swordCode, int armourCode, uint seed = 7)
    {
        var battle = new Battle(Tables(), new MscRandom(seed)) { DifficultyOf = game };
        var c = battle[0];
        c.DefaultWeapon = Edged;
        c.DefaultWeaponCode = swordCode;
        c.ArmourType[0] = Body;
        c.ArmourCode[0] = armourCode;
        c.ArmourType[1] = -1;
        for (var k = 0; k < c.Skills.Length; k++)
        {
            c.Skills[k] = 20;
        }
        for (var k = 0; k < c.Attributes.Length; k++)
        {
            c.Attributes[k] = 25;
        }
        var target = battle[5];
        target.ArmourType[0] = Body;
        target.ArmourType[1] = -1;
        return battle;
    }

    // readies the weapon, then strikes three blows (on the body, the limbs, the body): every number the weapon has is read, and the
    //   blows draw from the battle's generator
    private static (List<object?> Readied, List<int> Damage, uint Generator) Fight(Battle battle)
    {
        var animations = new List<string>();
        Attacks.ReadyWeapon(battle, 0, Edged, 0, animations.Add);
        var readied = Snapshot(battle[0]);
        readied.Add(string.Join(",", animations));
        var damage = new List<int>();
        for (var blow = 0; blow < 3; blow++)
        {
            damage.Add(Attacks.HitDamage(battle, 0, 5, HitResult.Hit, blow % 2));
        }
        return (readied, damage, ((MscRandom)battle.Random).State);
    }

    // every public number and array of a combatant but the new items' codes (which the slots carry), by name
    private static readonly string[] Fields = [.. typeof(Combatant).GetProperties().Where(p => p.GetIndexParameters().Length == 0
            && (p.PropertyType.IsPrimitive || p.PropertyType.IsArray && p.PropertyType.GetElementType()!.IsPrimitive)
            && !p.Name.EndsWith("Code", StringComparison.Ordinal)).Select(p => p.Name)];

    private static List<object?> Snapshot(Combatant c) =>
        [.. Fields.Select(f => typeof(Combatant).GetProperty(f)!.GetValue(c)).Select(v => v is IEnumerable e ? string.Join(",", e.Cast<object>()) : v)];

    [Fact]
    public void AGameItemReadsTheTablesByTypeAsBefore()
    {
        var tables = Tables();
        var battle = Battle(Game(null, null), 0, 0);
        Attacks.ReadyWeapon(battle, 0, Edged, 0);
        var c = battle[0];
        Assert.Equal(WeaponNumbers.FromTables(tables, Edged), new WeaponNumbers(c.WeaponSpeed, c.WeaponClass, c.WeaponDamage, c.ReadiedMinimumSkill,
            c.MinimumStrength, (sbyte)c.FullStrength, c.WeaponRange));
        Assert.Equal(tables.ArmourValue(Body), c.ArmourValue[0]);
        Assert.Equal(tables.ArmourValue(0), c.ArmourValue[1]);
    }

    [Fact]
    public void ANewWeaponAndArmourCopyingAGameItemsNumbersFightDrawForDrawAsIt()
    {
        var tables = Tables();
        var copy = Game(new NewItemRules("m:sword") { Weapon = WeaponNumbers.FromTables(tables, Edged) },
            new NewItemRules("m:mail") { Protection = tables.ArmourValue(Body) });
        var game = Fight(Battle(copy, 0, 0));
        var own = Fight(Battle(copy, NewSword, NewArmour));
        Assert.Equal(game.Readied, own.Readied);
        Assert.Equal(game.Damage, own.Damage);
        Assert.Equal(game.Generator, own.Generator);
    }

    [Theory]
    [InlineData(nameof(WeaponNumbers.Speed), nameof(Combatant.WeaponSpeed))]
    [InlineData(nameof(WeaponNumbers.Class), nameof(Combatant.WeaponClass))]
    [InlineData(nameof(WeaponNumbers.Damage), nameof(Combatant.WeaponDamage))]
    [InlineData(nameof(WeaponNumbers.MinimumSkill), nameof(Combatant.ReadiedMinimumSkill))]
    [InlineData(nameof(WeaponNumbers.MinimumStrength), nameof(Combatant.MinimumStrength))]
    [InlineData(nameof(WeaponNumbers.FullStrength), nameof(Combatant.FullStrength))]
    [InlineData(nameof(WeaponNumbers.Range), nameof(Combatant.WeaponRange))]
    public void EachNumberAloneChangesOnlyWhatReadsIt(string number, string field)
    {
        var tables = Tables();
        var numbers = WeaponNumbers.FromTables(tables, Edged);
        var changed = number switch
        {
            nameof(WeaponNumbers.Speed) => numbers with { Speed = (byte)(numbers.Speed ^ 0x11) },
            nameof(WeaponNumbers.Class) => numbers with { Class = (byte)(numbers.Class ^ 0x11) },
            nameof(WeaponNumbers.Damage) => numbers with { Damage = (sbyte)(numbers.Damage ^ 0x11) },
            nameof(WeaponNumbers.MinimumSkill) => numbers with { MinimumSkill = (sbyte)(numbers.MinimumSkill ^ 0x11) },
            nameof(WeaponNumbers.MinimumStrength) => numbers with { MinimumStrength = (sbyte)(numbers.MinimumStrength ^ 0x11) },
            nameof(WeaponNumbers.FullStrength) => numbers with { FullStrength = (sbyte)(numbers.FullStrength ^ 0x11) },
            _ => numbers with { Range = (sbyte)(numbers.Range ^ 0x11) },
        };
        var game = Battle(Game(new NewItemRules("m:sword") { Weapon = changed }, null), 0, 0);
        var own = Battle(Game(new NewItemRules("m:sword") { Weapon = changed }, null), NewSword, 0);
        Attacks.ReadyWeapon(game, 0, Edged, 0);
        Attacks.ReadyWeapon(own, 0, Edged, 0);
        var before = Snapshot(game[0]);
        var after = Snapshot(own[0]);
        var differ = Fields.Where((_, k) => !Equals(before[k], after[k])).ToList();
        // the field itself, and nothing else the readying sets but, for the least strength, the least skill and the full strength, the
        //   fighting and aiming values worked out from them (too weak, unskilled, strong)
        var derived = number is nameof(WeaponNumbers.MinimumStrength) or nameof(WeaponNumbers.MinimumSkill) or nameof(WeaponNumbers.FullStrength)
            ? new[] { nameof(Combatant.FightingValue), nameof(Combatant.AimingValue) } : [];
        Assert.Equal([field], differ.Except(derived));
    }

    [Fact]
    public void AnArmoursOwnProtectionIsReadForItsSlotOnly()
    {
        var battle = Battle(Game(null, new NewItemRules("m:mail") { Protection = 9 }), 0, NewArmour);
        Attacks.ReadyWeapon(battle, 0, Edged, 0);
        Assert.Equal(9, battle[0].ArmourValue[0]);
        Assert.Equal(Tables().ArmourValue(0), battle[0].ArmourValue[1]);
        // the same armour type in a game item's slot reads the table
        var game = Battle(Game(null, new NewItemRules("m:mail") { Protection = 9 }), 0, 0);
        Attacks.ReadyWeapon(game, 0, Edged, 0);
        Assert.Equal(Tables().ArmourValue(Body), game[0].ArmourValue[0]);
    }

    [Fact]
    public void ANumberIsReadOnlyWhileTheSlotHoldsTheItemsType()
    {
        // a slot whose type changed in the battle (a weapon picked up, a slot emptied) keeps no new item's numbers
        var battle = Battle(Game(new NewItemRules("m:sword") { Weapon = new WeaponNumbers(99, 0x29, 19, 1, 1, 99, 0) }, null), NewSword, 0);
        battle[0].DefaultWeapon = 7;
        Attacks.ReadyWeapon(battle, 0, Edged, 0);
        Assert.Equal(Tables().WeaponSpeed(Edged), battle[0].WeaponSpeed);
        // and a battle without a game (the oracles) reads the tables
        var bare = new Battle(Tables(), new MscRandom(7));
        bare[0].DefaultWeapon = Edged;
        bare[0].DefaultWeaponCode = NewSword;
        Attacks.ReadyWeapon(bare, 0, Edged, 0);
        Assert.Equal(Tables().WeaponSpeed(Edged), bare[0].WeaponSpeed);
    }

    [Fact]
    public void ANewWeaponBorrowsTheAnimationItNames()
    {
        var tables = Tables();
        var battle = Battle(Game(new NewItemRules("m:sword") { Weapon = WeaponNumbers.FromTables(tables, Edged), AnimationType = 14 }, null), NewSword, 0);
        string? drawn = null;
        Attacks.ReadyWeapon(battle, 0, Edged, 0, a => drawn = a);
        Assert.Equal(battle.AnimationCode(14), drawn);
    }

    [Fact]
    public void ASlotTellsANewItemFromAGameItemOfItsTypeAndQuality()
    {
        var game = Game(null, null);
        var member = game.Party.Slot(0)!;
        member.Pack.Clear();
        member.Pack.Add(new ItemStack(3, Edged, 25, 1, 4));
        member.Pack.Add(new ItemStack(NewSword, Edged, 25, 1, 4));
        Rules.PackRules.Equip(game, 0, 1);
        Assert.Equal(new EquippedItem(Edged, 25, NewSword), member.Weapon);
        Assert.True(member.Weapon.IsStack(member.Pack[1]));
        Assert.False(member.Weapon.IsStack(member.Pack[0]));
        // a game slot takes only the game's stacks
        Assert.False(new EquippedItem(Edged, 25).IsStack(member.Pack[1]));
        Assert.True(new EquippedItem(Edged, 25).IsStack(member.Pack[0]));
    }

    [Fact]
    public void AThrownNewWeaponSpendsItselfNotAGameJavelin()
    {
        var battle = new Battle(Tables(), new MscRandom(7));
        battle[0].Items.Add(new ItemStack(Javelin, Javelin, 25, 2, 3));
        battle[0].Items.Add(new ItemStack(NewSword, Javelin, 25, 1, 3));
        Assert.Equal(-1, Attacks.ConsumeItem(battle, 0, Javelin, 25, NewSword));
        Assert.Equal(2, battle[0].Items.Single().Count);
        Assert.Equal(1, Attacks.ConsumeItem(battle, 0, Javelin, 25, 0));
        // without a number (ammunition, potions) any stack of the type and quality, as the original
        Assert.Equal(-1, Attacks.ConsumeItem(battle, 0, Javelin, 25));
    }
}
