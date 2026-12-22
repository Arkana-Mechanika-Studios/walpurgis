namespace Darklands.Content;

/// <summary>
/// The text keys of the names and descriptions of one game's records: <see cref="DataNames"/>' for the game's own, and for a record a
/// played mod adds (an item, a saint, a potion's formula, an enemy type) the key of the mod's own, which the mod's translations give.
/// </summary>
/// <remarks>
/// The numbers of the new records depend on the mods played, so the keys belong to a data layer (<see cref="GameData.Names"/>,
/// <see cref="WorldData.Names"/>) and never to the program: two games with different mods in one process each name their own.
/// </remarks>
// Not in the original: the 1.1 translations and the 1.3 mods' new records.
public sealed class RecordNames
{
    // the layer whose mods' new records are named; null: the game's own records only
    private readonly GameData? _data;

    internal RecordNames(GameData? data) => _data = data;

    /// <summary>The game's own records, without mods.</summary>
    public static RecordNames Game { get; } = new(null);

    /// <summary>An item's name (20 bytes in DARKLAND.LST).</summary>
    public string Item(int code) => _data?.NewItem(code) is { } n ? Records.NewItems.NameKey(n.Item.Id) : DataNames.Item(code);

    /// <summary>An item's short name (10 bytes in DARKLAND.LST).</summary>
    public string ItemShort(int code) => _data?.NewItem(code) is { } n ? Records.NewItems.ShortNameKey(n.Item.Id) : DataNames.ItemShort(code);

    /// <summary>A saint's full name.</summary>
    public string Saint(int index) => _data?.NewSaint(index) is { } n ? Records.NewSaints.NameKey(n.Saint.Id) : DataNames.Saint(index);

    /// <summary>A saint's short name.</summary>
    public string SaintShort(int index) => _data?.NewSaint(index) is { } n ? Records.NewSaints.ShortNameKey(n.Saint.Id) : DataNames.SaintShort(index);

    /// <summary>A saint's description, on the prayer screen.</summary>
    public string SaintDescription(int index) =>
        _data?.NewSaint(index) is { } n ? Records.NewSaints.DescriptionKey(n.Saint.Id) : DataNames.SaintDescription(index);

    /// <summary>A formula's full name (a new potion has three formulae, one a grade).</summary>
    public string Formula(int index) =>
        _data?.NewPotionOfFormula(index) is { } n ? Records.NewPotions.FormulaNameKey(n.Potion.Id, Grade(index)) : DataNames.Formula(index);

    /// <summary>A formula's short name.</summary>
    public string FormulaShort(int index) =>
        _data?.NewPotionOfFormula(index) is { } n ? Records.NewPotions.FormulaShortNameKey(n.Potion.Id, Grade(index)) : DataNames.FormulaShort(index);

    /// <summary>A formula's description, on the alchemy screens.</summary>
    public string FormulaDescription(int index) =>
        _data?.NewPotionOfFormula(index) is { } n ? Records.NewPotions.FormulaDescriptionKey(n.Potion.Id, Grade(index)) : DataNames.FormulaDescription(index);

    /// <summary>An enemy type's name (20 bytes in DARKLAND.ENM).</summary>
    public string EnemyType(int index) => _data?.NewEnemy(index) is { } n ? Records.NewEnemies.NameKey(n.Enemy.Id) : DataNames.EnemyType(index);

    private static int Grade(int formula) => formula % Records.NewPotions.Grades;
}
