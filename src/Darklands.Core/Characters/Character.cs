using Darklands.Core.Items;
namespace Darklands.Core.Characters;

/// <summary>The seven attributes, in the game's order.</summary>
public enum Attribute
{
    Endurance,
    Strength,
    Agility,
    Perception,
    Intelligence,
    Charisma,
    DivineFavor,
}

/// <summary>The nineteen skills, in the game's order.</summary>
public enum Skill
{
    EdgedWeapons,
    ImpactWeapons,
    FlailWeapons,
    Polearms,
    ThrownWeapons,
    Bows,
    MissileDevices,
    Alchemy,
    Religion,
    Virtue,
    SpeakCommon,
    SpeakLatin,
    ReadWrite,
    Healing,
    Artifice,
    Stealth,
    Streetwise,
    Riding,
    Woodwise,
}

/// <summary>Whether a party slot holds someone and what state they are in.</summary>
public enum CharacterStatus
{
    Empty = 0,
    Able = 1,
    Unconscious = 2,
    Dead = 3,
    Away = 5,
}

/// <summary>An equipped item: its item type and quality; type -1 means nothing equipped.</summary>
/// <param name="Type">The item's type (−1: nothing), as the member record keeps it.</param>
/// <param name="Quality">The item's quality.</param>
/// <param name="NewCode">
/// A mod's new item equipped: its number (200 and up), so a new sword and a game dagger of one type and quality in a pack are never
/// taken for each other and the battle reads the sword's own numbers (KINDS-Q2). 0 for a game item (or nothing): what every slot holds
/// in a game without new items. Memory only: the member record keeps type and quality as the 1992 game does; a saved game's companion
/// file keeps the number (<c>"equipped"</c>).
/// </param>
// Not in the original: NewCode (the 1.3 mods' new items).
public readonly record struct EquippedItem(int Type, int Quality, int NewCode = 0)
{
    /// <summary>The number a slot holds for an equipped stack: its item's number when it is a mod's new item, else 0.</summary>
    public static int NewCodeOf(ItemStack stack) => (stack.Code & 0xFFF) >= FirstNewItem ? stack.Code & 0xFFF : 0;

    /// <summary>The first number of a mod's new item: the game's list has 200 items.</summary>
    public const int FirstNewItem = 200;

    /// <summary>
    /// Whether <paramref name="stack"/> is the item this slot holds, by type and quality as the game compares them, and for a new item
    /// also by its number; a slot holding a game item takes only the game's stacks. Without new items in a pack this is the game's test.
    /// </summary>
    public bool IsStack(ItemStack stack) => stack.Type == Type && stack.Quality == Quality && NewCodeOf(stack) == NewCode;

    public static EquippedItem None => new(-1, 25);

    public bool IsEmpty => Type < 0;
}

/// <summary>A stack of identical items in a pack.</summary>
public sealed record ItemStack(int Code, int Type, int Quality, int Count, int Weight)
{
    private readonly int _count = Count;

    /// <summary>How many items the stack holds.</summary>
    public int Count
    {
        get => _count;
        init
        {
            Absent = AbsentItems.After(Absent, _count, value);
            _count = value;
        }
    }

    /// <summary>Those of its items that are a mod's, whose mod is not played now; null for none.</summary>
    // Not in the original (docs/MODS.md "Saved games of a modded game"): no rule reads it.
    public AbsentItems? Absent { get; init; }
}

/// <summary>A party member.</summary>
// orig: party DS:9C69
// C: IsFemale is record byte +3 (the "women" queries test it == 1); Age is the word before the 0x80-byte record.
public sealed class Character
{
    public const int AttributeCount = 7;
    public const int SkillCount = 19;
    public const int SaintCount = 160;
    public const int FormulaCount = 66;
    public const int PackSize = 64;

    /// <summary>The member record's size (the combatant record of the party slot), the head of the character's record.</summary>
    public const int MemberRecordSize = 0x80;

    public string Name { get; set; } = "";

    /// <summary>The short name shown in lists and on cards ("Gretch").</summary>
    public string ShortName { get; set; } = "";

    /// <summary>
    /// The full name as the player typed it in the character generator while a translation pack was on, or null (a name the game made:
    /// the Quickstart's, a random one; or one read from a saved game with no record of it). It may hold letters the record cannot
    /// (Cyrillic): <see cref="Name"/> then holds its Latin stand-in (<see cref="TypedNames.StandIn(string, bool)"/>). Shown, and never
    /// translated, while <see cref="Name"/> is still the typed name or its stand-in (Content's MemberNames).
    /// </summary>
    // Not in the original's record: kept in the save's companion file ("names", Persistence's TypedNameSaves); GitHub issue 20.
    public string? TypedName { get; set; }

    /// <summary>The short name as the player typed it, as <see cref="TypedName"/> is the full name (<see cref="ShortName"/> its stand-in).</summary>
    public string? TypedShortName { get; set; }

    public int Age { get; set; }

    public bool IsFemale { get; set; }

    public CharacterStatus Status { get; set; } = CharacterStatus.Able;

    /// <summary>The letter of the heraldic shield picture (pics\shield&lt;letter&gt;.pic).</summary>
    public char ShieldLetter { get; set; } = 'A';

    /// <summary>The figure the member is drawn with (pics\<code>small.pic, the <code>C.CAT sprites): "F01", "F60", "A00", "C00".</summary>
    // orig: member-shield-picture[slot] (DS:A668, 4 bytes per party slot); saved with the party block of charactr.tmp
    public string Image { get; set; } = "F01";

    /// <summary>The figure's own colours: 8 VGA triples (0..63) for colours 235..242.</summary>
    // orig: member-colours = R136+0x33FC[slot] (24 bytes)
    public byte[] ImagePalette { get; set; } = new byte[24];

    public int[] Attributes { get; } = new int[AttributeCount];

    public int[] AttributeMaximums { get; } = new int[AttributeCount];

    public int[] Skills { get; } = new int[SkillCount];

    public EquippedItem VitalArmor { get; set; } = EquippedItem.None;

    public EquippedItem LimbArmor { get; set; } = EquippedItem.None;

    public EquippedItem Weapon { get; set; } = EquippedItem.None;

    public EquippedItem MissileWeapon { get; set; } = EquippedItem.None;

    public EquippedItem Shield { get; set; } = EquippedItem.None;

    /// <summary>
    /// Battle charms (member record byte +0x41): the low nibble is set by the Hardarmor potion,
    /// the high nibble by Firewall (+1) and by saints (0xA, 0xB); battle shows "+" on the armour
    /// names while bits 0..6 are set. The same byte as <see cref="ArmourPotions"/>.
    /// </summary>
    // C: the writers of each nibble are listed above; what the nibbles do in battle is not established.
    public byte BattleCharms
    {
        get => (byte)ArmourPotions;
        set => ArmourPotions = value;
    }

    /// <summary>The strength of a battle charm (member record byte +0x10: Firewall 50/70/90, St.Polycarp 90); the same byte as <see cref="FirewallStrength"/>.</summary>
    // C: named after the potion and saint that set it; no reader of it is known.
    public byte CharmStrength
    {
        get => (byte)FirewallStrength;
        set => FirewallStrength = value;
    }

    /// <summary>Total weight of the equipped items.</summary>
    // orig: party DS:9C69
    // C: record byte +0x35 is a signed char (member-tiredness cbw): values above 127 read back negative.
    public int Encumbrance { get; set; }

    /// <summary>Weapon potions in effect (record +0x34): high nibble the damage bonus, low nibble the penetration bonus.</summary>
    public int WeaponPotions { get; set; }

    /// <summary>Armour potions in effect (record +0x41): high nibble the Firewalls, low nibble the Hardarmor bonus.</summary>
    // orig: the same record byte as BattleCharms (+0x41): one storage, two names (potions and saints write it); a byte, so writes wrap.
    public int ArmourPotions
    {
        get => _armourPotions;
        set => _armourPotions = (byte)value;
    }

    private byte _armourPotions;

    /// <summary>Strength of the last Firewall drunk (record +0x10).</summary>
    // orig: the same record byte as CharmStrength (+0x10); in battle it is the combatant's +0x24 (R019 reads it against fire); a byte.
    public int FirewallStrength
    {
        get => _firewallStrength;
        set => _firewallStrength = (byte)value;
    }

    private byte _firewallStrength;

    /// <summary>The pack: 64 entries and a signed stack count, as the original keeps them (see <see cref="Characters.Pack"/>).</summary>
    public Pack Pack { get; } = new();

    /// <summary>
    /// Where the character was left (the record's first word: the location when the character
    /// was made or last left the party); the inn's roster lists the characters left there.
    /// </summary>
    // orig: struct chr +0x00 (R037 seg 1462): R037+0x38AA stores location-now for a new character, party-leave R037+0x3B58 for one who leaves
    public int RosterLocation { get; set; }

    /// <summary>
    /// The land <see cref="RosterLocation"/> is a place of: a mod's map by its full name, or null, the game's own. City 3 of a map is another
    /// town than city 3 at home, and a character waits in one of them only.
    /// </summary>
    // Not in the original: the 1.3 mods' second map.
    public string? RosterMap { get; set; }

    /// <summary>
    /// The 0x22A-byte record this character was read from (CHARACTR.TMP / a saved game), kept by
    /// the persistence layer so that the bytes this model does not name are written back as
    /// they were; for a hireling, the member record (at least <see cref="MemberRecordSize"/>
    /// bytes) with what <c>join-party-member</c> stores there. What the model names is written over
    /// it wherever it is used; the rules never read it. Null for characters made by this program.
    /// </summary>
    public byte[]? OriginalRecord { get; set; }

    /// <summary>Saints the character knows (0..159), kept as the record's 20 bytes.</summary>
    public KnownBits Saints { get; } = KnownBits.SaintTable();

    /// <summary>
    /// The original's own bits 136 to 159 of the record's saint bytes (bytes 17 to 19), set aside while the played mods add saints
    /// (release 1.3 R5b): there those bits are the mods' saints, so the bits the original sets there (the witch card's formula
    /// overflow, S116) are kept here instead, never read as a saint, and written back into the .SAV as the original leaves them.
    /// All zero without saint mods: the original's bits are then in <see cref="Saints"/>, as the original keeps them.
    /// </summary>
    // Not in the original: the 1.3 mods' new saints.
    public byte[] SetAsideSaintBits { get; } = new byte[SetAsideSaintBytes];

    /// <summary>How many saint bytes are past the game's 136 saints (bytes 17 to 19 of 20: bits 136 to 159).</summary>
    public const int SetAsideSaintBytes = 3;

    /// <summary>Alchemical formulas the character knows (0..65: potion = f / 3, grade = f % 3), kept as the record's 22 bytes.</summary>
    public KnownBits Formulas { get; } = KnownBits.FormulaTable();

    /// <summary>
    /// The played mods' new formulae the character knows (release 1.3 step R5c), by their numbers in this game: 66 and up, three to a new
    /// potion. They are never in the record's bytes (the original reads the 22 bytes whole: a bit there would read as a game formula); a
    /// saved game's companion file lists them. Empty without such a mod.
    /// </summary>
    // Not in the original: the 1.3 mods' new potions.
    public SortedSet<int> NewFormulas { get; } = [];

    /// <summary>Whether the character knows formula <paramref name="formula"/>: a game formula's bit, or a mod's new formula (66 and up).</summary>
    public bool KnowsFormula(int formula) => formula < FormulaCount ? Formulas.Contains(formula) : NewFormulas.Contains(formula);

    /// <summary>The character learns formula <paramref name="formula"/>: a game formula's bit, or a mod's new formula (66 and up).</summary>
    public void LearnFormula(int formula)
    {
        if (formula < FormulaCount)
        {
            Formulas.Add(formula);
        }
        else
        {
            NewFormulas.Add(formula);
        }
    }

    public int this[Attribute a]
    {
        get => Attributes[(int)a];
        set => Attributes[(int)a] = value;
    }

    public int this[Skill s]
    {
        get => Skills[(int)s];
        set => Skills[(int)s] = value;
    }

    public int Maximum(Attribute a) => AttributeMaximums[(int)a];

    /// <summary>The record holds a member (status not empty): true for dead and away members as well, unlike <see cref="IsAble"/>.</summary>
    public bool OccupiesSlot => Status != CharacterStatus.Empty;

    /// <summary>A separate copy (the party slot's record read from the roster).</summary>
    public Character Copy()
    {
        var copy = new Character
        {
            Name = Name, ShortName = ShortName, Age = Age, IsFemale = IsFemale, Status = Status, ShieldLetter = ShieldLetter,
            Image = Image, ImagePalette = [.. ImagePalette],
            VitalArmor = VitalArmor, LimbArmor = LimbArmor, Weapon = Weapon, MissileWeapon = MissileWeapon, Shield = Shield,
            Encumbrance = Encumbrance, WeaponPotions = WeaponPotions, ArmourPotions = ArmourPotions,
            FirewallStrength = FirewallStrength, RosterLocation = RosterLocation, RosterMap = RosterMap, OriginalRecord = OriginalRecord,
            TypedName = TypedName, TypedShortName = TypedShortName,
        };
        Attributes.CopyTo(copy.Attributes, 0);
        AttributeMaximums.CopyTo(copy.AttributeMaximums, 0);
        Skills.CopyTo(copy.Skills, 0);
        copy.Pack.CopyFrom(Pack);
        Saints.Bytes.CopyTo(copy.Saints.Bytes, 0);
        Formulas.Bytes.CopyTo(copy.Formulas.Bytes, 0);
        copy.NewFormulas.UnionWith(NewFormulas);
        SetAsideSaintBits.CopyTo(copy.SetAsideSaintBits, 0);
        return copy;
    }

    public bool IsAble => Status == CharacterStatus.Able;

    /// <summary>
    /// The part of the record after the member record (saints, formulas, the 64 pack entries) becomes <paramref name="file"/>'s; the
    /// member record (the item count with it) stays this character's.
    /// </summary>
    public void KeepRecordTail(Character file)
    {
        var stacks = Pack.Stacks;
        Pack.CopyFrom(file.Pack);
        Pack.Stacks = stacks;
        file.Saints.Bytes.CopyTo(Saints.Bytes, 0);
        file.Formulas.Bytes.CopyTo(Formulas.Bytes, 0);
        NewFormulas.Clear();
        NewFormulas.UnionWith(file.NewFormulas);
        file.SetAsideSaintBits.CopyTo(SetAsideSaintBits, 0);
    }
}
