using Darklands.Core.Time;
using Darklands.Core.World;

namespace Darklands.Content.Maps;

/// <summary>Who rules a town, as the game's texts tell it. The numbers are the game's own (<see cref="CityRecord.CityType"/>).</summary>
public enum TownRule
{
    /// <summary>A lord's seat: the texts call him by the name the author gives (<c>leader</c> of its <c>names</c>).</summary>
    Named = 0,

    /// <summary>A lord's town: his bailiff rules it, under one of the game's titles for such a man.</summary>
    Bailiff = 1,

    /// <summary>A free town: its council rules it, under one of the game's titles for a mayor or councillor.</summary>
    Council = 2,
}

/// <summary>
/// What the author says of a town's own set of buildings and shops. Each part is null where the file is silent: the town then has that part
/// from the game's town it is like, or, like none, from <see cref="Usual"/>.
/// </summary>
/// <param name="Rule">Who rules it.</param>
/// <param name="Fair">The month of its fair, 1 to 12; 0: it has none.</param>
/// <param name="Buildings">All it has, but for what every town has (<see cref="Everywhere"/>) and the docks, which follow its ships.</param>
/// <param name="Shops">How good each shop is. Of the four that not every town has, those not named are missing.</param>
public sealed record TownSet(TownRule? Rule, int? Fair, CityContents? Buildings, IReadOnlyDictionary<CityShop, int>? Shops)
{
    /// <summary>A town of which the file says nothing of this kind.</summary>
    public static readonly TownSet Silent = new(null, null, null, null);

    /// <summary>What a town has that is like none of the game's and says nothing itself: a small one under its council.</summary>
    public static readonly TownSet Usual = new(TownRule.Council, NoFair, CityContents.TownHall, new Dictionary<CityShop, int>());

    /// <summary>The size of such a town, by the game's own number.</summary>
    public const int UsualSize = 4;

    /// <summary>How good a shop is of which the file says nothing: the middle of the game's own.</summary>
    public const int UsualQuality = 25;

    /// <summary>The month of a town without a fair.</summary>
    public const int NoFair = 0;

    /// <summary>The worst and the best shop a map may have. The game's own are between 13 and 53.</summary>
    public const int WorstShop = 1, BestShop = 99;

    /// <summary>
    /// The buildings a town may have or not, by the words of the map's file: those of its <c>names</c>. The order is the one in which a
    /// player comes by them.
    /// </summary>
    public static readonly IReadOnlyList<(string Word, CityContents Building)> BuildingWords =
    [
        ("townHall", CityContents.TownHall), ("fortress", CityContents.Fortress), ("cathedral", CityContents.Cathedral),
        ("monastery", CityContents.Monastery), ("university", CityContents.University), ("pawnshop", CityContents.Pawnshop), ("barracks", CityContents.Barracks),
        ("slum", CityContents.Slums), ("mint", CityContents.Mint),
    ];

    /// <summary>
    /// What every town has, so that the file need not say it. (One town of the game has no square by its record, but that takes the line away
    /// in its streets only: the church district and the fortress lead to the square of every town.)
    /// </summary>
    public static readonly IReadOnlyList<string> Everywhere = ["market", "square", "church", "inn"];

    /// <summary>The same in the game's own record, which has no bit for a church and an inn.</summary>
    public const CityContents InEveryTown = CityContents.Market | CityContents.Square;

    /// <summary>
    /// The shops by the words of the map's file; <c>Always</c>: every town has one, as the game's menus offer it without asking, and only how
    /// good it is can be chosen. The game's gunsmith and jeweller are not among them: no menu leads to one.
    /// </summary>
    public static readonly IReadOnlyList<(string Word, CityShop Shop, bool Always)> ShopWords =
    [
        ("blacksmith", CityShop.Blacksmith, false), ("swordsmith", CityShop.Swordsmith, false), ("armourer", CityShop.Armorer, false),
        ("bowyer", CityShop.Bowyer, false), ("merchant", CityShop.Merchant, true), ("artificer", CityShop.Tinker, true), ("clothmaker", CityShop.Clothier, true),
    ];

    /// <summary>Who rules, by the words of the map's file.</summary>
    public static readonly IReadOnlyList<(string Word, TownRule Rule)> RuleWords =
        [("council", TownRule.Council), ("bailiff", TownRule.Bailiff), ("named", TownRule.Named)];

    /// <summary>
    /// Why a town cannot have just these buildings, in plain words, or null. Its lord needs a seat: in the town hall or, without one, in the
    /// fortress; no town of the game is without both, and its tales of uprisings lead there.
    /// </summary>
    public static string? WhyNot(CityContents buildings) =>
        (buildings & (CityContents.TownHall | CityContents.Fortress)) == 0 ? "it needs a \"townHall\" or a \"fortress\": its lord sits in one of them" : null;

    /// <summary>
    /// The game's number for a fair in a month, 1 to 12: the days of the year before it. The game holds a fair in the months that begin
    /// within 14 days of its number, so this one is held in that month and no other. Without a fair: a day no month comes near.
    /// </summary>
    public static int FairDay(int month) => month == NoFair ? DayOfNoFair : DaysBefore(month - 1);

    /// <summary>
    /// The month, 1 to 12, in which the game holds the fair of a town with this number; <see cref="NoFair"/> when it never does.
    /// </summary>
    public static int FairMonth(int day) => Enumerable.Range(1, GameDate.MonthsPerYear).FirstOrDefault(m => Math.Abs(day - DaysBefore(m - 1)) <= 14);

    private const int DayOfNoFair = -100;

    private static int DaysBefore(int month) => Enumerable.Range(0, month).Sum(GameDate.DaysInMonth);
}
