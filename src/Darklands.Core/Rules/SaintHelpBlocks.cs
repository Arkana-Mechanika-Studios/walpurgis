using Darklands.Core.Characters;
using Attribute = Darklands.Core.Characters.Attribute;

namespace Darklands.Core.Rules;

/// <summary>
/// One building block of a saint's help (decision SAINTS-1): a mod's new saint may list its own help from these, and every game saint's
/// help can be written with them (<see cref="GameSaintHelp"/>). Each block stands for one of the boons the game's saints are made of in
/// <see cref="SaintBook"/>, with the mod's own numbers; <see cref="SaintBook.Compile"/> turns a list of them into those very boons, so a
/// new saint's help runs the code that is checked against the 1992 game. The blocks are granted in list order, and each draws on the
/// game's random generator what its boon draws.
/// </summary>
/// <remarks>The written form of each block (records/saints.json's <c>"help"</c>) and its limits are the data layer's
/// (Content: SaintHelpText); docs/modding/SAINT-HELP.md lists them for modders.</remarks>
// Not in the original: the 1.3 mods' new saints with help of their own.
public abstract record SaintHelpBlock
{
    /// <summary>An attribute raised by <see cref="Least"/>..<see cref="Most"/> points for a day (most saints).</summary>
    public sealed record RaiseAttribute(Attribute Attribute, int Least, int Most) : SaintHelpBlock;

    /// <summary>A skill raised by <see cref="Least"/>..<see cref="Most"/> points for <see cref="Hours"/> (a day; St.Barbara 5 and 10).</summary>
    public sealed record RaiseSkill(Skill Skill, int Least, int Most, int Hours = 24) : SaintHelpBlock;

    /// <summary>The skills of the weapons the member holds raised by <see cref="Least"/>..<see cref="Most"/> for a day (St.Columba).</summary>
    /// <remarks>The game's quirk stays: for a prayer for the party it reaches nobody (unless the Fixed rules' switch).</remarks>
    public sealed record RaiseWeaponSkills(int Least, int Most) : SaintHelpBlock;

    /// <summary>The skills of the weapons the member holds raised by exactly <see cref="Points"/> for a day, no draw (St.Michael: 20).</summary>
    public sealed record RaiseWeaponSkillsBy(int Points) : SaintHelpBlock;

    /// <summary>The seven weapon skills, each raised by <see cref="Least"/>..<see cref="Most"/> for a day, in skill order (St.George).</summary>
    public sealed record RaiseAllWeaponSkills(int Least, int Most) : SaintHelpBlock;

    /// <summary>A skill raised by rnd 4 + Virtue / 5 + 1 for a day (St.John Climacus).</summary>
    public sealed record RaiseByVirtue(Skill Skill) : SaintHelpBlock;

    /// <summary>An attribute lowered by <see cref="Least"/>..<see cref="Most"/> points for a day (St.Columba's Perception).</summary>
    public sealed record LowerAttribute(Attribute Attribute, int Least, int Most) : SaintHelpBlock;

    /// <summary>The skills of the weapons the member holds lowered by <see cref="Least"/>..<see cref="Most"/> for a day (St.Giles).</summary>
    public sealed record LowerWeaponSkills(int Least, int Most) : SaintHelpBlock;

    /// <summary>An attribute lowered by half its maximum for a day (St.Paul, St.Peter).</summary>
    public sealed record HalveAttribute(Attribute Attribute) : SaintHelpBlock;

    /// <summary>An attribute below <see cref="Value"/> set to it (St.Raymond Lull: 9).</summary>
    public sealed record AtLeast(Attribute Attribute, int Value) : SaintHelpBlock;

    /// <summary>Strength or Endurance healed by <see cref="Percent"/> % of what it lacks of its maximum (St.Clare).</summary>
    public sealed record Heal(Attribute Attribute, int Percent) : SaintHelpBlock;

    /// <summary>
    /// Strength or Endurance "healed" by <see cref="Least"/>..<see cref="Most"/> (St.Anthony): in the Original rules a day's raise (the
    /// 1992 game's reading), in the Fixed and Restored rules healing only, up to the maximum.
    /// </summary>
    public sealed record HealBy(Attribute Attribute, int Least, int Most) : SaintHelpBlock;

    /// <summary>
    /// The standing changes by the game's two numbers <see cref="A"/> and <see cref="B"/> (place-standing-adjust: with the chance 100 −
    /// |standing| %, a rise of A..B − 1 when B is above 0, else a fall of |A|..|B| − 1) here, or at the city nearest to the party in the open
    /// country; with <see cref="Places"/>, only when that city is one of them (cities by number).
    /// </summary>
    public sealed record Standing(int A, int B, IReadOnlyList<int> Places) : SaintHelpBlock
    {
        /// <summary>The same block anywhere.</summary>
        public Standing(int a, int b) : this(a, b, []) { }
    }

    /// <summary>The standing changes only while the party is in city <see cref="Place"/> itself (St.Stephen).</summary>
    public sealed record StandingOnlyIn(int Place, int A, int B) : SaintHelpBlock;

    /// <summary>
    /// The standing here changes when the member carries something of the item kinds <see cref="Kinds"/> (the kind bits; St.Cecilia: an
    /// instrument). The game's quirk stays: in the open country it goes nowhere (unless the Fixed rules' switch).
    /// </summary>
    public sealed record StandingIfCarrying(uint Kinds, int A, int B) : SaintHelpBlock;

    /// <summary>The standing changes here (the nearest city in the open country) when that city has a monastery or a university.</summary>
    public sealed record StandingAtLearning(int A, int B) : SaintHelpBlock;

    /// <summary>The standing with the Fugger and with the Medici bankers each rise by <see cref="Least"/>..<see cref="Most"/> (St.Matthew).</summary>
    public sealed record BankersFavor(int Least, int Most) : SaintHelpBlock;

    /// <summary>A day's travel blessing for the party (St.Julian).</summary>
    public sealed record TravelBlessing : SaintHelpBlock;

    /// <summary>The party is spared ambushes here for <see cref="Hours"/> (St.Genevieve: a week).</summary>
    public sealed record SparedFromAmbush(int Hours) : SaintHelpBlock;

    /// <summary>
    /// Fire protection (St.Charity, St.Erasmus, St.Pantaleon): in the Fixed and Restored rules about a day of it, <see cref="PrayedFor"/> for
    /// the one prayed for and <see cref="Others"/> for the rest of the party; in the Original rules the 1992 game's charm nibble only.
    /// </summary>
    public sealed record FireProtection(int PrayedFor, int Others) : SaintHelpBlock;

    /// <summary>
    /// The firewall for all (St.Polycarp): in the Original rules every member's fire charm at strength <see cref="Strength"/>, for good; in
    /// the Fixed and Restored rules fire protection <see cref="Strength"/> for the party for about a day.
    /// </summary>
    public sealed record Firewall(int Strength) : SaintHelpBlock;

    /// <summary>A day's protection of <see cref="Kind"/> of strength <see cref="Value"/>.</summary>
    public sealed record Protection(ProtectionKind Kind, int Value) : SaintHelpBlock;

    /// <summary>A week of faster travel for the one prayed for (Fixed and Restored only): overland (St.Christopher) or through woods (St.Eustace).</summary>
    public sealed record TravelWeek(bool ThroughWoods) : SaintHelpBlock;

    /// <summary>The body and limb armour of every present member gain <see cref="Points"/> quality for good (St.Crispin: 10).</summary>
    public sealed record MendArmour(int Points) : SaintHelpBlock;

    /// <summary>
    /// Game item <see cref="Item"/> given to the member, if the member carries nothing of the kinds <see cref="IfNoneOf"/> (St.Dorothy: a long
    /// sword to a member without an edged weapon); with no kinds (0) always.
    /// </summary>
    public sealed record Give(int Item, uint IfNoneOf) : SaintHelpBlock;

    /// <summary>A party with no florins and no groschen gets <see cref="Least"/>..<see cref="Most"/> groschen (St.Alexis).</summary>
    public sealed record Alms(int Least, int Most) : SaintHelpBlock;

    /// <summary>Every present member's Virtue raised to <see cref="Level"/>, for a quarter of the purse (St.Edward the Confessor: 20).</summary>
    public sealed record VirtueForAll(int Level) : SaintHelpBlock;

    /// <summary>A cost for good: <see cref="Points"/> of an attribute's current value (St.Giles of Portugal: a point of Strength).</summary>
    public sealed record LoseAttribute(Attribute Attribute, int Points) : SaintHelpBlock;

    /// <summary>A cost for good: <see cref="Points"/> of Virtue (St.Giles of Portugal: one).</summary>
    public sealed record LoseVirtue(int Points) : SaintHelpBlock;

    /// <summary>
    /// The member learns saint <see cref="Saint"/> (St.Cosmas and St.Damian teach each other): a game saint (<c>saint:27</c>) or a new
    /// saint of the same mod by its id.
    /// </summary>
    public sealed record Teach(string Saint) : SaintHelpBlock;

    /// <summary>
    /// A condition around part of the help (decision SAINTS-Q7): <see cref="Help"/> when <see cref="If"/> holds, else <see cref="Else"/>
    /// (may be empty). Conditions draw nothing; the blocks inside draw as they would outside.
    /// </summary>
    public sealed record Condition(HelpCondition If, IReadOnlyList<SaintHelpBlock> Help, IReadOnlyList<SaintHelpBlock> Else) : SaintHelpBlock;

    /// <summary>
    /// The whole help of game saint <see cref="Saint"/> as the game has it, its quirks and its rules-preset differences included: for the
    /// saints whose help is not made of blocks alone (St.Christopher, St.Dismas, St.Eustace, St.Gertrude, St.John Nepomuk, St.Nicholas,
    /// St.Theodore Tiro, St.Thomas Aquinas, St.Vitus).
    /// </summary>
    public sealed record HelpOf(int Saint) : SaintHelpBlock;
}

/// <summary>The day-long protections the Fixed rules give as the game's texts say (DayProtections).</summary>
public enum ProtectionKind
{
    /// <summary>St.Patrick: armour against missiles for the one prayed for (Original: added to the member's charm byte, for good).</summary>
    Missiles,

    /// <summary>St.Dunstan: better quality of the party's metal armour (Original: one point on the member's charm byte, for good).</summary>
    MetalArmour,

    /// <summary>St.Pantaleon: armour against wolves, boars, bears and spiders for the party (Original: nothing).</summary>
    Animals,

    /// <summary>St.Michael: the party's weapons and armour count better in quality (Original: nothing).</summary>
    ArmsQuality,
}

/// <summary>What a condition of a saint's help asks.</summary>
public enum HelpCondition
{
    /// <summary>
    /// The one prayed for is a woman (St.Agatha). The game's quirk stays: a prayer for the party takes the "else" help, as it
    /// takes the man's in the game.
    /// </summary>
    Woman,

    /// <summary>An able woman is in the party (St.Agnes).</summary>
    AbleWoman,

    /// <summary>
    /// The party is in the open country, not in a city or another place (the test the game's saints make before they give standing to
    /// the nearest city).
    /// </summary>
    OpenCountry,
}
