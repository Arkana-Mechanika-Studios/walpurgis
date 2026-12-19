using Darklands.Core.Characters;
using static Darklands.Core.Characters.Attribute;
using static Darklands.Core.Characters.Skill;
using Attribute = Darklands.Core.Characters.Attribute;
using Block = Darklands.Core.Rules.SaintHelpBlock;

namespace Darklands.Core.Rules;

/// <summary>
/// Every game saint's help written out in building blocks (decision SAINTS-1, <see cref="SaintHelpBlock"/>): what the Workshop shows as
/// "what St. X does" and copies into a new saint's help ("Start from a game saint's help"), and what the key test of the blocks
/// compares with the game's own rows (a new saint whose help is a game saint's row written out helps exactly as that saint, draw for
/// draw, under every rules preset).
/// </summary>
/// <remarks>
/// <para>Written once from <see cref="SaintBook"/>'s table, row for row, in the same order, and kept as data: the table itself is the
/// game's and is not built from these. A row whose help is not made of blocks alone is <see cref="Block.HelpOf"/> its saint (nine of
/// them: their Fixed rules change more than one block can say, or they start an event whose meaning is not established).</para>
/// <para>The game's rows that differ between the rules presets are written with the protections and pairs of the blocks
/// (<see cref="Block.HealBy"/>, <see cref="Block.FireProtection"/>, <see cref="Block.Protection"/>, <see cref="Block.VirtueForAll"/>,
/// <see cref="Block.Firewall"/>), which follow the switch of the saint each comes from (SaintBook.Blocks.cs).</para>
/// </remarks>
// Not in the original: the 1.3 mods' new saints with help of their own.
public static class GameSaintHelp
{
    /// <summary>Game saint <paramref name="saint"/>'s help (0 to 135) written out in blocks.</summary>
    public static IReadOnlyList<SaintHelpBlock> Of(int saint) => Rows[saint];

    /// <summary>Whether game saint <paramref name="saint"/>'s help is written in blocks of its own (not as its whole row, <see cref="Block.HelpOf"/>).</summary>
    public static bool IsWrittenOut(int saint) => Rows[saint] is not [Block.HelpOf];

    // the saints St.Cosmas and St.Damian teach each other
    private const int Cosmas = 27, Damian = 30;

    // the long sword (item 3), and the item kind bits of an edged weapon and of a musical instrument (the game's tests: St.Dorothy's and
    //   St.Cecilia's)
    private const int LongSword = 3;
    private const uint EdgedWeapon = 0x1, Instrument = 0x2000_0000;

    // ---- the blocks, by the words the rows are written in ----

    private static Block Raise(Attribute a, int least, int most) => new Block.RaiseAttribute(a, least, most);

    private static Block Raise(Skill k, int least, int most, int hours = 24) => new Block.RaiseSkill(k, least, most, hours);

    private static Block RaiseAllWeapons(int least, int most) => new Block.RaiseAllWeaponSkills(least, most);

    private static Block RaiseHeldWeapons(int least, int most) => new Block.RaiseWeaponSkills(least, most);

    private static Block RaiseHeldWeaponsBy(int points) => new Block.RaiseWeaponSkillsBy(points);

    private static Block LowerHeldWeapons(int least, int most) => new Block.LowerWeaponSkills(least, most);

    private static Block RaiseByVirtue(Skill k) => new Block.RaiseByVirtue(k);

    private static Block Lower(Attribute a, int least, int most) => new Block.LowerAttribute(a, least, most);

    private static Block Halve(Attribute a) => new Block.HalveAttribute(a);

    private static Block AtLeast(Attribute a, int value) => new Block.AtLeast(a, value);

    private static Block Heal(Attribute a, int percent) => new Block.Heal(a, percent);

    private static Block HealBy(Attribute a, int least, int most) => new Block.HealBy(a, least, most);

    private static Block Standing(int a, int b, params int[] places) => new Block.Standing(a, b, places);

    private static Block StandingOnlyIn(int place, int a, int b) => new Block.StandingOnlyIn(place, a, b);

    private static Block StandingIfCarrying(uint kinds, int a, int b) => new Block.StandingIfCarrying(kinds, a, b);

    private static Block BankersFavor(int least, int most) => new Block.BankersFavor(least, most);

    private static readonly Block TravelBlessing = new Block.TravelBlessing();

    private static Block SparedFromAmbush(int hours) => new Block.SparedFromAmbush(hours);

    private static Block FireProtection(int prayedFor, int others) => new Block.FireProtection(prayedFor, others);

    private static Block Firewall(int strength) => new Block.Firewall(strength);

    private static Block Protect(ProtectionKind kind, int value) => new Block.Protection(kind, value);

    private static Block MendArmour(int points) => new Block.MendArmour(points);

    private static Block Give(int item, uint ifNoneOf) => new Block.Give(item, ifNoneOf);

    private static Block Alms(int least, int most) => new Block.Alms(least, most);

    private static Block VirtueForAll(int level) => new Block.VirtueForAll(level);

    private static Block LoseAttribute(Attribute a, int points) => new Block.LoseAttribute(a, points);

    private static Block LoseVirtue(int points) => new Block.LoseVirtue(points);

    private static Block Teach(int saint) => new Block.Teach("saint:" + saint.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private static Block IfWoman(Block[] woman, Block[] otherwise) => new Block.Condition(HelpCondition.Woman, woman, otherwise);

    private static Block IfAbleWoman(Block[] help) => new Block.Condition(HelpCondition.AbleWoman, help, []);

    private static Block HelpOf(int saint) => new Block.HelpOf(saint);

    // ---- the rows, in saint order ----

    private static readonly Block[][] Rows =
    [
        // 0 St.Adrian
        [Raise(Endurance, 8, 15), Raise(Charisma, 6, 11), RaiseAllWeapons(15, 29)],
        // 1 St.Agatha
        [IfWoman([Raise(Endurance, 12, 23)], [Raise(Endurance, 6, 11)]), Raise(Charisma, 6, 11)],
        // 2 St.Agnes
        [IfAbleWoman([Standing(10, 20), Raise(Charisma, 10, 29)])],
        // 3 St.Aidan
        [Raise(Woodwise, 25, 29)],
        // 4 St.Albert the Great
        [Raise(Intelligence, 8, 15), Raise(Perception, 6, 11), Raise(Alchemy, 30, 44), Raise(SpeakLatin, 15, 29),
            Raise(ReadWrite, 15, 29)],
        // 5 St.Alcuin
        [Raise(Intelligence, 6, 11), Raise(SpeakLatin, 20, 39), Raise(ReadWrite, 20, 39)],
        // 6 St.Alexis
        [Standing(10, 20), Raise(Charisma, 6, 11), Alms(3, 9)],
        // 7 St.Andrew
        [Raise(Endurance, 6, 11), Raise(Charisma, 8, 15)],
        // 8 St.Andrew the Tribune
        [Raise(EdgedWeapons, 15, 29), Raise(ImpactWeapons, 15, 29), Raise(Polearms, 15, 29), Raise(ThrownWeapons, 15, 29),
            Raise(Bows, 15, 29)],
        // 9 St.Anthony
        [HealBy(Endurance, 4, 9), HealBy(Strength, 5, 10), Raise(Charisma, 1, 10), Raise(SpeakCommon, 10, 19),
            Raise(SpeakLatin, 10, 19), Raise(ReadWrite, 20, 39)],
        // 10 St.Anthony of Padua
        [Raise(Perception, 6, 11), Raise(Strength, 4, 7), Raise(Charisma, 15, 24), Raise(SpeakCommon, 20, 29),
            Raise(SpeakLatin, 10, 19), Raise(ImpactWeapons, 10, 19)],
        // 11 St.Arnulf
        [Raise(Perception, 6, 11), Raise(Strength, 4, 7), Raise(Intelligence, 4, 7), RaiseAllWeapons(10, 19), Raise(Streetwise, 6, 11),
            Raise(SpeakLatin, 6, 11), Raise(ReadWrite, 8, 15), Raise(Riding, 8, 15)],
        // 12 St.Apollinarius
        [Raise(Strength, 2, 4), Raise(Endurance, 8, 23)],
        // 13 St.Barbara
        [Raise(Artifice, 15, 29, hours: 5), Raise(MissileDevices, 20, 39, hours: 10)],
        // 14 St.Bathildis
        [Raise(Intelligence, 4, 8), Raise(Perception, 3, 6)],
        // 15 St.Boniface
        [Raise(Charisma, 8, 15), RaiseAllWeapons(10, 19), Raise(SpeakCommon, 8, 15)],
        // 16 St.Catherine
        [Raise(Charisma, 8, 15), Raise(Intelligence, 8, 15), Raise(SpeakCommon, 40, 99)],
        // 17 St.Catherine of Siena
        [Raise(Charisma, 1, 15), Raise(Perception, 1, 15), Raise(SpeakCommon, 10, 29)],
        // 18 St.Cecilia
        [Raise(Charisma, 3, 10), StandingIfCarrying(Instrument, 20, 60)],
        // 19 St.Ceolwulf
        [Raise(Perception, 3, 5), Raise(Strength, 6, 11), Raise(Intelligence, 3, 5), RaiseAllWeapons(6, 11), Raise(SpeakLatin, 6, 11)],
        // 20 St.Charity
        [Standing(10, 20), Raise(FlailWeapons, 15, 29), Raise(Charisma, 6, 11), FireProtection(prayedFor: 90, others: 50)],
        // 21 St.Christina, Astonish.
        [Raise(Agility, 8, 15), Raise(Charisma, 1, 10)],
        // 22 St.Christopher: the game's whole row (his Fixed rules heal as well as speed travel)
        [HelpOf(22)],
        // 23 St.Clare
        [Heal(Endurance, 100), Heal(Strength, 100)],
        // 24 St.Clotilda
        [Heal(Endurance, 25), Heal(Strength, 50), Raise(Healing, 10, 19), Raise(Charisma, 6, 11)],
        // 25 St.Colman of Cloyne
        [Raise(SpeakCommon, 30, 89), Raise(SpeakLatin, 6, 11), Raise(ReadWrite, 10, 19), Raise(Charisma, 8, 15)],
        // 26 St.Columba
        [Raise(Endurance, 8, 15), Raise(Strength, 6, 13), Raise(Charisma, 4, 7), Lower(Perception, 5, 9), RaiseHeldWeapons(10, 19)],
        // 27 St.Cosmas
        [Heal(Endurance, 10), Heal(Strength, 10), Raise(Healing, 40, 79), Raise(Perception, 4, 7), Teach(Damian)],
        // 28 St.Crispin
        [MendArmour(10)],
        // 29 St.Cyprian
        [Raise(Alchemy, 5, 9), Raise(Intelligence, 5, 9)],
        // 30 St.Damian
        [Teach(Cosmas), Heal(Endurance, 100), Heal(Strength, 30)],
        // 31 St.David
        [Raise(Intelligence, 4, 7), Raise(Charisma, 1, 6), Raise(Perception, 6, 11), RaiseHeldWeapons(8, 15), Raise(Riding, 6, 11)],
        // 32 St.Denis
        [Heal(Strength, 100), Raise(SpeakCommon, 25, 49), Raise(Charisma, 15, 44)],
        // 33 St.Derfel Gadarn
        [Raise(Strength, 5, 14), RaiseHeldWeapons(20, 59), Heal(Endurance, 30)],
        // 34 St.Devota
        [Heal(Endurance, 100), Heal(Strength, 20), Raise(Charisma, 15, 29)],
        // 35 St.Dismas: the game's whole row (his Fixed rules help the whole party)
        [HelpOf(35)],
        // 36 St.Dominic
        [Raise(SpeakCommon, 10, 19), Raise(SpeakLatin, 10, 19), Raise(ReadWrite, 20, 39), Raise(Intelligence, 10, 19)],
        // 37 St.Dorothy of Montau
        [Raise(Charisma, 10, 19), Raise(Perception, 6, 11), Raise(Healing, 10, 19), Give(LongSword, ifNoneOf: EdgedWeapon)],
        // 38 St.Drogo
        [Raise(Perception, 6, 11), Raise(Healing, 10, 19), Raise(Woodwise, 20, 39), SparedFromAmbush(168)],
        // 39 St.Dunstan
        [RaiseHeldWeapons(6, 11), Raise(Perception, 6, 11), Raise(Artifice, 25, 74), Raise(Streetwise, 6, 11), Raise(Alchemy, 5, 14),
            Protect(ProtectionKind.MetalArmour, 20)],
        // 40 St.Dymphna
        [Heal(Endurance, 30), Raise(Agility, 4, 7), Raise(Stealth, 15, 29), Raise(Healing, 10, 19)],
        // 41 St.Edward, Confessor
        [HealBy(Endurance, 4, 7), Raise(Intelligence, 6, 11), Raise(Perception, 8, 15), Raise(Riding, 8, 15), RaiseAllWeapons(6, 11),
            VirtueForAll(20)],
        // 42 St.Eligius
        [Raise(Artifice, 25, 74), Raise(Alchemy, 8, 15)],
        // 43 St.Emydius
        [Raise(SpeakCommon, 20, 39), Raise(Charisma, 15, 29)],
        // 44 St.Engelbert
        [Raise(Charisma, 5, 9), Raise(Riding, 10, 19), Raise(SpeakCommon, 6, 11), Raise(Woodwise, 10, 19), TravelBlessing],
        // 45 St.Erasmus
        [Raise(Agility, 6, 11), Raise(Perception, 6, 11), FireProtection(prayedFor: 50, others: 50)],
        // 46 St.Eric
        [Raise(Strength, 8, 23), Raise(Charisma, 4, 7), RaiseHeldWeapons(15, 24), Raise(Riding, 6, 11), Raise(SpeakCommon, 6, 11)],
        // 47 St.Eustace: the game's whole row (his Fixed rules change his skills)
        [HelpOf(47)],
        // 48 St.Felix of Nola
        [Raise(Stealth, 40, 119), Raise(Woodwise, 10, 19), Raise(Agility, 8, 15)],
        // 49 St.Finbar
        [Raise(SpeakLatin, 10, 19), Raise(Charisma, 8, 15), Raise(Perception, 6, 11)],
        // 50 St.Finnian
        [Raise(Streetwise, 4, 7), Raise(SpeakCommon, 6, 11), Raise(ReadWrite, 6, 11), Raise(Agility, 8, 15), Raise(Charisma, 6, 11),
            TravelBlessing],
        // 51 St.Florian
        [Standing(15, 25, 0x43, 0x51, 0x52, 0x53, 0x54, 0x56), RaiseHeldWeapons(6, 11), Raise(Riding, 6, 11), TravelBlessing],
        // 52 St.Francis
        [Heal(Endurance, 30), Heal(Strength, 10), Raise(SpeakCommon, 4, 7), Raise(Healing, 10, 19), Raise(Artifice, 12, 23),
            Raise(Woodwise, 4, 7), Raise(Perception, 6, 11), Raise(Charisma, 15, 29), Raise(Endurance, 6, 11)],
        // 53 St.Gabriel
        [Raise(Intelligence, 10, 29), Raise(Perception, 10, 29)],
        // 54 St.Genevieve
        [Heal(Endurance, 30), Heal(Strength, 20), SparedFromAmbush(168)],
        // 55 St.George
        [Raise(Strength, 10, 14), Raise(Agility, 5, 9), RaiseAllWeapons(25, 49), Raise(Riding, 25, 49)],
        // 56 St.Gerlac
        [Heal(Endurance, 30), Heal(Strength, 20), Raise(Healing, 20, 39), RaiseHeldWeapons(15, 24)],
        // 57 St.Gertrude o'Nivelles: the game's whole row (her hour-long event 0x5D, whose meaning is not established)
        [HelpOf(57)],
        // 58 St.Giles
        [Heal(Endurance, 40), Heal(Strength, 10), LowerHeldWeapons(15, 24), Lower(Agility, 4, 7), Raise(Stealth, 30, 59),
            Raise(Woodwise, 5, 9), Raise(Streetwise, 50, 89)],
        // 59 St.Giles of Portugal
        [LoseAttribute(Strength, 1), LoseVirtue(1), Raise(Alchemy, 40, 59), Raise(Artifice, 10, 19), Raise(Intelligence, 5, 9),
            Raise(Perception, 15, 24)],
        // 60 St.Godehard
        [Heal(Endurance, 30), Raise(SpeakLatin, 20, 39), Raise(ReadWrite, 25, 49)],
        // 61 St.Godfrey
        [Heal(Endurance, 20), Raise(SpeakCommon, 15, 29), Raise(Artifice, 10, 19), SparedFromAmbush(168)],
        // 62 St.Gottschalk
        [Standing(20, 40, 4, 5, 6, 7, 10, 11, 12), RaiseAllWeapons(15, 29)],
        // 63 St.Gregory Thaumaturg.
        [Raise(Charisma, 8, 15), Raise(Alchemy, 10, 19), Raise(Artifice, 20, 39), Raise(SpeakCommon, 10, 19)],
        // 64 St.Hedwig
        [Standing(30, 50, 0x25, 0x48, 0x49, 0x4B), Raise(Healing, 20, 29)],
        // 65 St.Henry
        [RaiseAllWeapons(10, 19), Raise(Intelligence, 8, 23)],
        // 66 St.Heribert
        [Raise(Charisma, 10, 19), Raise(Strength, 4, 7)],
        // 67 St.Herve
        [Raise(Perception, 15, 29)],
        // 68 St.Hildegard
        [Raise(Perception, 20, 59)],
        // 69 St.Hubert
        [Raise(Polearms, 15, 29), Raise(ThrownWeapons, 15, 29), Raise(Bows, 15, 29), Raise(MissileDevices, 10, 19),
            Raise(Stealth, 25, 49), Raise(Woodwise, 40, 79)],
        // 70 St.Illtyd
        [Raise(Charisma, 15, 29), RaiseAllWeapons(10, 19), Raise(SpeakCommon, 10, 19), Raise(Riding, 5, 9)],
        // 71 St.Isidore
        [Raise(Streetwise, 10, 19), Raise(SpeakCommon, 5, 9), Raise(Charisma, 8, 15)],
        // 72 St.Ita
        [Heal(Endurance, 50), Heal(Strength, 100), Raise(Healing, 20, 39), Raise(Charisma, 8, 15)],
        // 73 St.James
        [Heal(Endurance, 20), Heal(Strength, 10), Raise(Virtue, 20, 34), Raise(Strength, 4, 7), Raise(Charisma, 3, 5),
            Raise(Endurance, 4, 7)],
        // 74 St.Januarius
        [],
        // 75 St.John of Bridlington
        [IfWoman([Heal(Endurance, 100), Heal(Strength, 20), Raise(Endurance, 5, 9), Raise(Strength, 4, 7)], [Heal(Endurance, 30),
            Heal(Strength, 10)])],
        // 76 St.John Chrysostom
        [Raise(SpeakCommon, 30, 59), Raise(SpeakLatin, 30, 59), Raise(Charisma, 8, 15), Lower(Perception, 6, 11)],
        // 77 St.John Climacus
        [RaiseByVirtue(Alchemy), RaiseByVirtue(Religion), RaiseByVirtue(SpeakCommon), RaiseByVirtue(SpeakLatin),
            RaiseByVirtue(ReadWrite), RaiseByVirtue(Healing), RaiseByVirtue(Stealth), RaiseByVirtue(Artifice), RaiseByVirtue(Woodwise),
            RaiseByVirtue(Streetwise)],
        // 78 St.John Nepolmuchen: the game's whole row (his standing in Prague, with its bug)
        [HelpOf(78)],
        // 79 St.Joseph
        [Raise(Artifice, 30, 59), Raise(Streetwise, 30, 59), Raise(Charisma, 6, 11)],
        // 80 St.Jude
        [Raise(Endurance, 4, 8), Raise(Charisma, 4, 8), Raise(Strength, 4, 8), Raise(Perception, 4, 8), Raise(Agility, 4, 8),
            Raise(Intelligence, 4, 8), RaiseHeldWeapons(15, 24), Raise(Alchemy, 6, 11), Raise(Religion, 6, 11),
            Raise(SpeakCommon, 6, 11), Raise(SpeakLatin, 6, 11), Raise(ReadWrite, 6, 11), Raise(Healing, 6, 11), Raise(Stealth, 6, 11),
            Raise(Artifice, 6, 11), Raise(Woodwise, 6, 11), Raise(Streetwise, 6, 11)],
        // 81 St.Julian, Hospitaler
        [Raise(Woodwise, 20, 39), Raise(Riding, 6, 11), TravelBlessing],
        // 82 St.Kessog
        [Heal(Endurance, 40), Heal(Strength, 20), Raise(Charisma, 6, 11), Raise(SpeakCommon, 15, 29), Raise(Riding, 4, 7),
            Raise(Healing, 10, 19)],
        // 83 St.Lasdislaus
        [Raise(SpeakCommon, 6, 11), Raise(Riding, 10, 19), Raise(Strength, 4, 7), Raise(Agility, 3, 5), RaiseHeldWeapons(15, 24)],
        // 84 St.Lawrence
        [Heal(Endurance, 100), Raise(SpeakCommon, 10, 19), Raise(Streetwise, 10, 19), Raise(Charisma, 12, 19)],
        // 85 St.Lazarus
        [Heal(Endurance, 30), Heal(Strength, 100)],
        // 86 St.Longinius
        [RaiseAllWeapons(10, 19)],
        // 87 St.Lucy
        [Heal(Endurance, 100), Heal(Strength, 100), Raise(Perception, 6, 11)],
        // 88 St.Luke
        [Heal(Endurance, 50), Heal(Strength, 30), Raise(Healing, 20, 39)],
        // 89 St.Lutgardis
        [Raise(Charisma, 6, 11), Raise(Perception, 8, 15), Raise(Virtue, 6, 17), Raise(Endurance, 5, 9)],
        // 90 St.Margaret
        [IfWoman([Heal(Endurance, 100), Heal(Strength, 50), Raise(Endurance, 3, 6), Raise(Charisma, 3, 6), Raise(Strength, 3, 6),
            Raise(Perception, 3, 6), Raise(Agility, 3, 6), Raise(Intelligence, 3, 6), Raise(Alchemy, 5, 10), Raise(Religion, 5, 10),
            Raise(SpeakCommon, 5, 10), Raise(SpeakLatin, 5, 10), Raise(ReadWrite, 5, 10), Raise(Healing, 5, 10), Raise(Stealth, 5, 10),
            Raise(Artifice, 5, 10), Raise(Woodwise, 5, 10), Raise(Streetwise, 5, 10)], [Heal(Endurance, 10), Heal(Strength, 10)])],
        // 91 St.Margaret of Cortona
        [Heal(Endurance, 100), Heal(Strength, 40), Raise(Healing, 20, 39), Raise(SpeakCommon, 10, 19)],
        // 92 St.Mark
        [Raise(ReadWrite, 15, 29), Raise(Agility, 12, 23)],
        // 93 St.Martin of Tours
        [Heal(Endurance, 30), Heal(Strength, 30), Raise(Charisma, 8, 15), Raise(Perception, 12, 19), Raise(SpeakCommon, 25, 49),
            Raise(Riding, 20, 39)],
        // 94 St.Matthew
        [Raise(SpeakLatin, 15, 29), Raise(ReadWrite, 25, 49), Raise(Intelligence, 8, 15), BankersFavor(20, 39)],
        // 95 St.Maurice
        [Raise(EdgedWeapons, 20, 39), Raise(Alchemy, 10, 19)],
        // 96 St.Michael
        [RaiseHeldWeaponsBy(20), Raise(Healing, 20, 39), Raise(Charisma, 12, 19), Standing(20, 40),
            Protect(ProtectionKind.ArmsQuality, 20)],
        // 97 St.Milburga
        [Raise(Healing, 20, 39), Raise(Charisma, 10, 19), TravelBlessing],
        // 98 St.Moses the Black
        [RaiseAllWeapons(15, 29), Raise(Stealth, 20, 39), Raise(Woodwise, 10, 19), Raise(Streetwise, 10, 19)],
        // 99 St.Nicholas: the game's whole row (his Fixed rules change his help)
        [HelpOf(99)],
        // 100 St.Odilia
        [Raise(Perception, 6, 11), Standing(15, 25, 0x36, 0x4C)],
        // 101 St.Odo
        [RaiseAllWeapons(8, 22), Raise(SpeakCommon, 8, 15), Raise(Perception, 10, 19), Raise(Charisma, 4, 8)],
        // 102 St.Olaf
        [Heal(Endurance, 30), RaiseAllWeapons(8, 22)],
        // 103 St.Pantaleon
        [Heal(Endurance, 30), Heal(Strength, 30), Raise(Alchemy, 10, 19), Raise(Healing, 15, 29), Raise(Charisma, 6, 11),
            TravelBlessing, FireProtection(prayedFor: 30, others: 30), Protect(ProtectionKind.Animals, 1)],
        // 104 St.Patrick
        [Raise(EdgedWeapons, 15, 29), Raise(ImpactWeapons, 15, 29), Raise(Polearms, 15, 29), Raise(SpeakCommon, 15, 29),
            Raise(SpeakLatin, 15, 29), Raise(ReadWrite, 15, 29), Raise(Charisma, 15, 24), Raise(Strength, 12, 19),
            Protect(ProtectionKind.Missiles, 2)],
        // 105 St.Paul
        [Heal(Endurance, 100), Heal(Strength, 100), Halve(Intelligence)],
        // 106 St.Paul the Simple
        [Raise(SpeakCommon, 12, 26), Raise(SpeakLatin, 12, 26), Raise(ReadWrite, 15, 29), Raise(Healing, 10, 19),
            Raise(Intelligence, 12, 23)],
        // 107 St.Perpetua
        [Raise(Charisma, 15, 29)],
        // 108 St.Peter
        [Raise(SpeakCommon, 10, 19), Raise(SpeakLatin, 10, 19), Raise(Healing, 10, 19), Raise(EdgedWeapons, 15, 29),
            Raise(Charisma, 8, 15), Raise(Strength, 12, 19), Halve(Perception)],
        // 109 St.Peter of Atroa
        [Raise(Alchemy, 10, 19), Raise(Stealth, 40, 79), Raise(Riding, 10, 19), Raise(Intelligence, 6, 11), Raise(Perception, 6, 11),
            Standing(-1, -5)],
        // 110 St.Polycarp
        [Firewall(90)],
        // 111 St.Raphael
        [Heal(Endurance, 100), Heal(Strength, 100), Raise(Healing, 50, 139), Raise(Agility, 8, 15), Raise(Perception, 6, 11)],
        // 112 St.Raymond Penafort
        [Raise(ReadWrite, 30, 89), Raise(Intelligence, 15, 29), TravelBlessing],
        // 113 St.Raymond Lull
        [Raise(Alchemy, 20, 39), Raise(ReadWrite, 30, 59), Raise(Intelligence, 12, 19), AtLeast(Endurance, 9), AtLeast(Strength, 9)],
        // 114 St.Reinold
        [Heal(Endurance, 30), Lower(Charisma, 6, 11), Raise(Alchemy, 6, 17), Raise(Artifice, 35, 69)],
        // 115 St.Roch
        [Heal(Endurance, 20), Heal(Strength, 20), Raise(Healing, 10, 19), Raise(Artifice, 8, 15)],
        // 116 St.Sabas the Goth
        [Heal(Endurance, 100), Heal(Strength, 100), Raise(Charisma, 10, 19)],
        // 117 St.Sebastian
        [Heal(Endurance, 10), Heal(Strength, 10), Raise(Bows, 20, 39), Raise(Riding, 10, 19), Raise(Agility, 12, 19)],
        // 118 St.Stanislaus
        [Heal(Endurance, 20), Heal(Strength, 10), Raise(SpeakCommon, 30, 59), Raise(SpeakLatin, 20, 39), Raise(Charisma, 6, 11)],
        // 119 St.Stephen
        [RaiseHeldWeapons(15, 24), StandingOnlyIn(0x55, 15, 25), Raise(SpeakCommon, 6, 11), Raise(Riding, 10, 19),
            Raise(Charisma, 6, 11), Raise(Intelligence, 8, 15)],
        // 120 St.Swithbert
        [Heal(Endurance, 20), Heal(Strength, 10), Raise(SpeakCommon, 25, 49), Raise(Charisma, 10, 19)],
        // 121 St.Tarachus
        [Heal(Endurance, 40), Heal(Strength, 20), Raise(Charisma, 6, 11)],
        // 122 St.Thalelaeus,Merciful
        [Heal(Endurance, 40), Heal(Strength, 20), Raise(Healing, 30, 59)],
        // 123 St.Theodore Tiro: the game's whole row (his Fixed rules change his help)
        [HelpOf(123)],
        // 124 St.Thomas the Apostle
        [Raise(SpeakCommon, 4, 7), Raise(Healing, 10, 19), Raise(Artifice, 12, 23), Raise(Woodwise, 4, 7), Raise(Strength, 4, 8),
            Raise(Endurance, 4, 8)],
        // 125 St.Thomas Aquinas: the game's whole row (his Fixed rules add Religion and standing)
        [HelpOf(125)],
        // 126 St.Valentine
        [Heal(Endurance, 10), Heal(Strength, 10), Raise(Stealth, 6, 11), Raise(Healing, 6, 11), Raise(SpeakCommon, 6, 11),
            Raise(Charisma, 10, 19)],
        // 127 St.Victor o'Marseilles
        [Heal(Endurance, 100), Heal(Strength, 20), RaiseHeldWeapons(15, 24), Raise(SpeakCommon, 10, 19), Raise(Charisma, 8, 15)],
        // 128 St.Vitus: the game's whole row (his hour-long event 0x5D, whose meaning is not established)
        [HelpOf(128)],
        // 129 St.Wenceslaus
        [Raise(Riding, 8, 15), RaiseHeldWeapons(8, 15), Raise(Perception, 6, 11), Raise(Intelligence, 8, 13), Raise(Strength, 6, 11),
            Standing(15, 25, 0x44, 0x45, 0x46, 0x47, 0x49, 0x4A)],
        // 130 St.Wilfrid
        [Heal(Endurance, 20), Raise(Artifice, 6, 11), Raise(SpeakCommon, 20, 39), Raise(Charisma, 6, 11), SparedFromAmbush(168)],
        // 131 St.Willehad
        [Raise(Woodwise, 8, 15), Raise(Riding, 10, 19), Raise(Agility, 8, 15), SparedFromAmbush(168)],
        // 132 St.Willebald
        [Raise(Woodwise, 6, 11), Raise(SpeakCommon, 25, 49), Raise(Charisma, 10, 19)],
        // 133 St.Williborord
        [Raise(Woodwise, 8, 15), Raise(SpeakCommon, 20, 39), Raise(Charisma, 10, 19)],
        // 134 St.Wolfgang
        [Raise(Woodwise, 6, 11), Raise(Riding, 6, 11), Raise(SpeakCommon, 20, 39), Raise(Charisma, 8, 15), Raise(Intelligence, 6, 11)],
        // 135 St.Zita
        [Heal(Endurance, 20), Heal(Strength, 5), Raise(Streetwise, 6, 11), Raise(Perception, 6, 11)],
    ];
}
