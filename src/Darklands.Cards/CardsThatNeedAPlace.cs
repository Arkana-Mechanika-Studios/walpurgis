using System.Collections.Frozen;
using Darklands.Core;

namespace Darklands.Cards;

/// <summary>
/// The game's cards that cannot run while the party is in no place: the streets, houses and gates of the cities, the village square and its
/// people, the lords' castles. They read or change the place the party is in (its standing, its flags, its card on arriving), and in the open
/// country there is none. The game never leads there from the open country, but a mod's card met on the road may name any card.
/// </summary>
/// <remarks>
/// Asked in one place, before the game's card runs (<c>CardDispatcher.RunGameCard</c>): the step is refused and the party goes back to the
/// map. A made-up place in its stead would let the party walk a town without a name, trade there and leave events and a saved game tied to no
/// place. The list was found by running every card in no place, over and over, and by reading the cards for what they ask of the place; the
/// test <c>CardsInNoPlaceTests</c> holds it to the cards, both ways: a card that is not here runs, and a card that is here fails without the
/// refusal.
/// </remarks>
// Not in the original: there a card started so reads and writes the interrupt table (a null pointer, World.NullPage), and only a mod can
// start one so.
public static class CardsThatNeedAPlace
{
    private static readonly FrozenSet<int> Numbers = new[]
    {
        0x00, // InitialTestCard
        0x01, // ChallengedByTheWatch
        0x02, // CityGate
        0x03, // CityGateAtNight
        0x04, // CityOutskirts
        0x05, // BattleStandIn
        0x06, // MainStreet
        0x08, // MainStreetAtNight
        0x09, // SideStreet
        0x0A, // SideStreetAtNight
        0x0B, // RecoveryCamp
        0x0D, // CityDungeon
        0x0E, // CityWallsByDay
        0x0F, // CityWallsByNight
        0x10, // RevolutionHouseByDay
        0x11, // RevolutionHouseAtNight
        0x12, // CitySquareByDay
        0x13, // ChurchDistrict
        0x15, // Marketplace
        0x16, // MarketAtNight
        0x17, // MilitaryCraftsQuarter
        0x18, // PhysiciansHouse
        0x19, // CitySquareAtNight
        0x1A, // CraftsQuarter
        0x1B, // FortressByDay
        0x1D, // InnByDay
        0x1E, // InnAtNight
        0x1F, // Docks
        0x25, // ClothmakersStreet_Cloth00
        0x26, // ClothmakersStreetAtNight_Cloth01
        0x2B, // CouncilHall
        0x2F, // CityWallSallyPort
        0x32, // CathedralByDay
        0x33, // CathedralAtNight_Cathe01
        0x34, // CityChurchByDay
        0x35, // ChurchAtNight_CityC01
        0x36, // Monastery_CityM00
        0x37, // HandbillThugs_Polit01
        0x38, // MonasteryAtNight
        0x3A, // LeavingByTheGate
        0x3B, // LeavingByTheWall
        0x3C, // NightWatch
        0x43, // FuggerBank
        0x45, // MediciBank
        0x47, // HanseaticLeague
        0x4B, // BlacksmithsGuild
        0x4C, // BlacksmithsGuildAtNight
        0x4F, // SwordsmithsGuild
        0x50, // SwordsmithsGuildAtNight
        0x51, // ArmorersGuild
        0x52, // ArmorersGuildAtNight
        0x54, // EscortingTheRebelLeaders
        0x55, // BowyersGuild
        0x56, // BowyersGuildAtNight
        0x57, // ArtificersGuild
        0x58, // ArtificersGuildAtNight
        0x59, // AlchemistsShop
        0x5A, // ArrivalByBoat
        0x5D, // JewelersGuild
        0x5E, // JewelersGuildAtNight
        0x60, // VictoryCelebration
        0x6A, // GuildMastersAudience
        0x6B, // ThugsAtTheGuildhouse
        0x6C, // NightInTheGuildLeadersHouse
        0x6D, // OfficialNotices
        0x6F, // ConvincingTheCleric
        0x73, // BeforeTheCityWalls
        0x74, // FactionLeadersRecruitment
        0x76, // SoldiersClosingInAtTheWall
        0x77, // SallyPortInTheCityWall
        0x78, // CityGateInWartime
        0x79, // FactionPlanningSession
        0x7A, // ChasedByTheCityGuard
        0x7B, // RebelMobInTheStreets
        0x80, // GuardsArrestTheRebelLeader
        0x81, // ChurchSanctuary
        0x83, // PriestVisitsTheCell
        0x84, // ProveYourWorthToTheLord
        0x85, // HamletSquare
        0x86, // VillageSchulz
        0x89, // OldWomansLodging
        0x8C, // BeforeTheMagistrate
        0x8D, // PublicExecution
        0x93, // RobberKnightsTower
        0x94, // InsideTheRobberKnightsTower
        0x95, // RobberKnightsAudience
        0x96, // DragonTidings
        0xAE, // CityNewsAndGossip
        0xB1, // DevilsBridgeCrossing
        0xB6, // CityLordsReward
        0xB7, // ArrestingTheRebels
        0xB8, // RebelsRallyTheCrowd
        0xB9, // RebelMarch
        0xBA, // RebelsBeforeTheFortress
        0xBB, // RebelsBeforeTheCouncilHall
        0xBC, // SiegeOfTheCityLord
        0xBF, // CityPoliticsGossip
        0xC1, // MerchantsOfTheCity
        0xC2, // ForeignTraders
        0xF3, // GuestOfTheCastleLord
        0xF4, // NightAssaultOnTheKeep
        0xF5, // WalledMonasteryApproach
        0x11E, // PrisonCellsRescue
        0x11F, // OutsideThePrison
    }.ToFrozenSet();

    /// <summary>
    /// The cards the travel map can start (the encounters of <c>OverlandTravel</c>, a quest's and a night's among them) and those a card
    /// leads to as it leaves the place it was in: where the game's own play begins with the party in no place. None of them needs one.
    /// </summary>
    public static IReadOnlySet<int> MetOnTheRoad { get; } = new[]
    {
        0x24, 0x3D, 0x41, 0x7F, 0x8F, 0x97, 0x9B, 0x9C, 0x9E, 0xA0, 0xA1, 0xA5, 0xA6, 0xA7, 0xA8, 0xA9, 0xC3, 0xF0, 0x102, 0x103, 0x104, 0x105, 0x106, 0x107, 0x108,
        0x111, 0x112, 0x113, 0x116, 0x117, 0x118, 0x119, 0x11B, 0x122, 0x126, 0x163, 0x169, 0x16A,
    }.ToFrozenSet();

    /// <summary>The cards' numbers, for the lists of the modding guide and the tests.</summary>
    public static IReadOnlySet<int> All => Numbers;

    /// <summary>Whether the game's card <paramref name="number"/> needs the party to be in a place.</summary>
    public static bool Contains(int number) => Numbers.Contains(number);

    /// <summary>
    /// Whether the game's card <paramref name="number"/> is not to be started now: it needs a place, and the party is in none. Never in the
    /// faithful game of the testers and oracles, which runs the card and ends there: a refusal could hide a difference from the original.
    /// </summary>
    // Not in the original: a safety of our program, on in every rule set a player chooses. It has no switch of its own and goes with the
    //   damaged saved game's (OriginalBehaviour.FixDamagedSavedGame): what a cut file leaves is the way to such a card without a mod.
    public static bool CannotRun(GameState state, int number) =>
        state.Behaviour.FixDamagedSavedGame && state.Here is null && Numbers.Contains(number);

    /// <summary>
    /// The log's line for a refused card, with the card's name in brackets when it has one (a card without a text file has none).
    /// </summary>
    public static string RefusalForTheLog(int number)
    {
        var name = CardTable.Find(number)?.Name;
        return $"card {number}{(string.IsNullOrEmpty(name) ? "" : $" ({name})")} needs a place, and the party is in none: "
            + "a mod's card led there from the open country. The party goes on its way on the map";
    }
}
