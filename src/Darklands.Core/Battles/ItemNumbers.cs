using Darklands.Core.Items;

namespace Darklands.Core.Battles;

/// <summary>
/// The one lookup for "the numbers of this equipped item" (KINDS-Q2; design note DESIGN-kinds-shops-saints-2026-12-18.md §3.2): a game
/// item takes the weapon and armour tables by its type, exactly the reads the battle has always made; a mod's new weapon or armour that
/// has numbers of its own takes those. An item is known by its type and, beside it, the number of the new item it is (0 for a game
/// item: <see cref="Combatant.DefaultWeaponCode"/> and the others).
/// </summary>
/// <remarks>
/// <para>
/// A new item's type stays its category's plain type (STANDIN-1): the skill, the slot, the ammunition, the shield rules and every
/// test by type read the category's behaviour; only the numbers here are the item's own. A battle without a game (the oracles, the rule
/// tests) has no items: every read takes the tables.
/// </para>
/// <para>Not in the original: the 1.3 mods' new items.</para>
/// </remarks>
public sealed class ItemNumbers(Battle battle)
{
    /// <summary>
    /// The weapon numbers of type <paramref name="type"/> held as item <paramref name="code"/>: a new weapon's own when it has them (and
    /// is still of that type), else the tables' by type (any type, odd or negative, read as before).
    /// </summary>
    public WeaponNumbers Weapon(int type, int code) =>
        Rules(type, code)?.Weapon is { } own ? own : WeaponNumbers.FromTables(battle.Tables, type);

    /// <summary>
    /// The protection of armour type <paramref name="type"/> held as item <paramref name="code"/>: a new armour's own, else the armour
    /// table's by type (−1, nothing worn, reads type 0 as the original does).
    /// </summary>
    public sbyte ArmourValue(int type, int code) =>
        Rules(type, code)?.Protection is { } own ? own : battle.Tables.ArmourValue(Math.Max(type, 0));

    /// <summary>The weapon type whose animation the weapon is drawn with: a new weapon's borrowed one (KINDS-W5), else its own type.</summary>
    public int AnimationType(int type, int code) => Rules(type, code)?.AnimationType ?? type;

    /// <summary>The definition of new item <paramref name="code"/> in the battle's game, or null (a game item, or a battle without a game).</summary>
    public ItemDefinition? NewItem(int code) =>
        code >= Characters.EquippedItem.FirstNewItem && battle.DifficultyOf is { } game ? game.Item(code) : null;

    // a new item's own rules, when the slot still holds an item of its type (a slot emptied in the battle keeps no number's numbers)
    private NewItemRules? Rules(int type, int code) =>
        NewItem(code) is { NewItem: { } rules } definition && definition.Type == type ? rules : null;
}
