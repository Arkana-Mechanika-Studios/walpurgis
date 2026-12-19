namespace Darklands.Core.Battles;

/// <summary>
/// The numbers a weapon fights with, as the weapon tables hold them for a weapon type (<see cref="CombatTables"/>): what
/// <see cref="Attacks.ReadyWeapon"/> copies into the combatant when it readies the weapon. The game's items take them from the tables
/// by type (<see cref="FromTables"/>); a mod's new weapon has its own (KINDS-Q2), and <see cref="ItemNumbers"/> chooses.
/// </summary>
/// <param name="Speed">The blow time (table 0x7669; higher is slower; 0 for thrown weapons, crossbows and handguns).</param>
/// <param name="Class">High nibble the hands (1: one hand, a shield may be used; 2: two hands), low nibble the penetration (0x76A8).</param>
/// <param name="Damage">The damage of a blow (0x76E7).</param>
/// <param name="MinimumSkill">The skill below which the weapon fights worse (0x7726).</param>
/// <param name="MinimumStrength">The Strength below which it is too heavy (0x7765).</param>
/// <param name="FullStrength">The Strength above which blows hit harder; 99: never (0x77A4).</param>
/// <param name="Range">The missile weapons' reload: the aim starts Range × 4 ticks after the reload starts (0x77E3; 0 for hand weapons).</param>
public readonly record struct WeaponNumbers(byte Speed, byte Class, sbyte Damage, sbyte MinimumSkill, sbyte MinimumStrength, sbyte FullStrength, sbyte Range)
{
    /// <summary>
    /// The numbers of weapon type <paramref name="type"/> from the tables, read by the very accessors (and index) the battle has always
    /// used, so an odd or negative type reads the same bytes as before (OddWeaponTypeTests).
    /// </summary>
    public static WeaponNumbers FromTables(CombatTables tables, int type)
    {
        ArgumentNullException.ThrowIfNull(tables);
        return new(tables.WeaponSpeed(type), tables.WeaponClass(type), tables.WeaponDamage(type), tables.MinimumSkill(type),
            tables.MinimumStrength(type), tables.FullStrength(type), tables.WeaponRange(type));
    }

    /// <summary>The hands it is held with: 1 (a shield may be used) or 2.</summary>
    public int Hands => Class >> 4;

    /// <summary>How well it pierces armour, against the armour's protection.</summary>
    public int Penetration => Class & 0x0F;
}
