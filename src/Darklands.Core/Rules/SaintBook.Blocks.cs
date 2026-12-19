using Darklands.Core.Characters;
using Block = Darklands.Core.Rules.SaintHelpBlock;

namespace Darklands.Core.Rules;

/// <summary>
/// A saint's help written in building blocks (decision SAINTS-1, <see cref="SaintHelpBlock"/>), compiled to the boons of the game's own
/// table: each block calls the very factory a game saint's row calls, with the block's numbers, so a mod's new saint runs the code
/// that is checked against the 1992 game (Oracle:saint-help.json) and draws what it draws, in list order.
/// </summary>
/// <remarks>
/// <para>The protections that differ between the rules presets follow one switch each: the switch of the game saint the block
/// comes from (fire: St.Charity's, the firewall: St.Polycarp's, missiles: St.Patrick's, metal armour: St.Dunstan's, animals:
/// St.Pantaleon's, arms quality: St.Michael's, travel: St.Christopher's and St.Eustace's, "healed by": St.Anthony's). Every preset
/// turns those switches on or off together, so a written-out game saint helps as the game saint under each preset; custom rules that
/// set one and not another are the one place they can differ.</para>
/// <para>Fire protection is a running protection keyed by a saint's number (DayProtections.SaintFire + saint): a new saint's is keyed
/// by the game saint its save file records (its base, or St.Januarius without one), so two new saints on one base share one fire
/// protection, as two prayers to one game saint do.</para>
/// </remarks>
// Not in the original: the 1.3 mods' new saints with help of their own.
public static partial class SaintBook
{
    /// <summary>
    /// The event kind of St.Genevieve's week (EventHere(0x4F, 168) in her row, and St.Drogo's, St.Godfrey's, St.Wilfrid's and St.Willehad's):
    /// the kind that spares the party an ambush on the road (the Footpads card tests it).
    /// </summary>
    private const int SparedFromAmbushKind = 0x4F;

    /// <summary>
    /// The boons of a help written in blocks: <paramref name="saveFileSaint"/> is the game saint the save file records for the saint (what
    /// a running fire protection is keyed by); <paramref name="saintNumber"/> gives the number of a saint a block teaches by id
    /// (<c>saint:27</c> or a new saint's id).
    /// </summary>
    /// <remarks>The blocks are taken as checked (the data layer refuses what is out of range); a condition's blocks are compiled in
    /// place, so its draws come where they stand in the list.</remarks>
    public static Boon[] Compile(IReadOnlyList<SaintHelpBlock> help, int saveFileSaint, Func<string, int> saintNumber)
    {
        ArgumentNullException.ThrowIfNull(help);
        ArgumentNullException.ThrowIfNull(saintNumber);
        var boons = new List<Boon>();
        foreach (var block in help)
        {
            boons.AddRange(Compile(block, saveFileSaint, saintNumber));
        }
        return [.. boons];
    }

    // one block: the boon (or, for all seven weapon skills, the seven boons) a game saint's row has for it
    private static IEnumerable<Boon> Compile(SaintHelpBlock block, int saveFileSaint, Func<string, int> saintNumber) => block switch
    {
        Block.RaiseAttribute b => [Boost(b.Attribute, b.Least, b.Most)],
        Block.RaiseSkill b => [Boost(b.Skill, b.Least, b.Most, b.Hours)],
        Block.RaiseWeaponSkills b => [WeaponSkills(b.Least, b.Most)],
        Block.RaiseWeaponSkillsBy b => [WeaponSkillsBy(b.Points)],
        Block.RaiseAllWeaponSkills b => AllWeapons(b.Least, b.Most),
        Block.RaiseByVirtue b => [VirtueBoost(b.Skill)],
        Block.LowerAttribute b => [Lower(b.Attribute, b.Least, b.Most)],
        Block.LowerWeaponSkills b => [LowerWeaponSkills(b.Least, b.Most)],
        Block.HalveAttribute b => [LowerByHalf(b.Attribute)],
        Block.AtLeast b => [RaiseToNine(b.Attribute, b.Value)],
        Block.Heal b => [Heal(b.Attribute, b.Percent)],
        // St.Anthony's pair: the original's day-long raise, or the Fixed rules' healing only
        Block.HealBy b => [Either(r => r.FixAnthonyHealingOnly, Boost(b.Attribute, b.Least, b.Most), HealBy(b.Attribute, b.Least, b.Most))],
        Block.Standing b => [Standing(b.A, b.B, [.. b.Places])],
        Block.StandingOnlyIn b => [StandingOnlyAt(b.Place, b.A, b.B)],
        Block.StandingIfCarrying b => [StandingHereIfCarrying(b.Kinds, b.A, b.B)],
        Block.StandingAtLearning b => [StandingAtLearning(b.A, b.B)],
        Block.BankersFavor b => [BankersFavor(b.Least, b.Most)],
        Block.TravelBlessing => [TravelBlessing],
        Block.SparedFromAmbush b => [EventHere(SparedFromAmbushKind, b.Hours)],
        // St.Charity's pair: the original's charm nibble, or the Fixed rules' day of fire protection
        Block.FireProtection b => [Either(r => r.FixCharityFire, SetCharm(0xA0), FireForTheParty(saveFileSaint, b.PrayedFor, b.Others))],
        // St.Polycarp's pair: the original's firewall charm for good, or the Fixed rules' day of fire protection for the party
        Block.Firewall b => [Either(r => r.FixPolycarpFireForADay, FirewallForAll(b.Strength), FireForTheParty(saveFileSaint, b.Strength, b.Strength))],
        Block.Protection b => [Protection(b.Kind, b.Value)],
        Block.TravelWeek b => [b.ThroughWoods ? Either(r => r.FixEustaceHelp, None, WoodsTravelWeek)
            : Either(r => r.FixChristopherTravelAndHealing, None, ChristophersTravel)],
        Block.MendArmour b => [MendArmor(b.Points)],
        Block.Give b => [GiftForTheUnarmed(b.Item, b.IfNoneOf)],
        Block.Alms b => [AlmsForThePenniless(b.Least, b.Most)],
        // St.Edward's pair: the original's price (a quarter of the low 16 bits of the purse), or the Fixed rules' true quarter
        Block.VirtueForAll b => [Either(r => r.FixEdwardPurse, VirtueForAllAtAPrice(b.Level), VirtueForAllAtATrueQuarter(b.Level))],
        Block.LoseAttribute b => [LoseAttribute(b.Attribute, b.Points)],
        Block.LoseVirtue b => [LoseVirtue(b.Points)],
        Block.Teach b => [Teach(saintNumber(b.Saint))],
        Block.Condition b => [Condition(b.If, Compile(b.Help, saveFileSaint, saintNumber), Compile(b.Else, saveFileSaint, saintNumber))],
        Block.HelpOf b => [All(Table[b.Saint].Boons)],
        _ => throw new ArgumentException($"no such block of a saint's help: {block}", nameof(block)),
    };

    // a day's protection as the game saint who gives it has it: the original's side (a charm, or nothing) or the Fixed rules' protection
    private static Boon Protection(ProtectionKind kind, int value) => kind switch
    {
        // St.Patrick's pair: points on the member's charm byte for good, or a day's armour against missiles for the one prayed for
        ProtectionKind.Missiles => Either(r => r.FixPatrickMissileArmour, AddCharm(value), ForTheOnePrayedFor(DayProtections.MissileArmour, value)),
        // St.Dunstan's pair: one point on the member's charm byte for good, or a day's better metal armour for the party
        ProtectionKind.MetalArmour => Either(r => r.FixDunstanMetalArmour, AddCharm(1), ForTheParty(DayProtections.MetalQuality, value)),
        // St.Pantaleon's: nothing in the original, a day's armour against the four animals for the party in the Fixed rules
        ProtectionKind.Animals => Either(r => r.FixPantaleonFireAndAnimals, None, ForTheParty(DayProtections.AnimalArmour, value)),
        // St.Michael's: nothing in the original, a day's better weapons and armour for the party in the Fixed rules
        ProtectionKind.ArmsQuality => Either(r => r.FixMichaelArmsQuality, None, ArmsQualityForTheParty(value)),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "no such protection"),
    };

    // a condition around part of the help: the game's own tests (IfWoman, IfAbleWomen), and the open country (the test the game's saints
    //   make before giving standing to the nearest city)
    private static Boon Condition(HelpCondition condition, Boon[] help, Boon[] otherwise) => condition switch
    {
        HelpCondition.Woman => IfWoman(help, otherwise),
        HelpCondition.AbleWoman => IfAbleWomen(help, otherwise),
        HelpCondition.OpenCountry => (s, who, given) => Grant(s, who, given, s.CurrentLocation == GameState.Wilderness ? help : otherwise),
        _ => throw new ArgumentOutOfRangeException(nameof(condition), condition, "no such condition"),
    };
}
