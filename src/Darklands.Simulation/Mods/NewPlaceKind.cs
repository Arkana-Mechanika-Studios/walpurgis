namespace Darklands.Simulation.Mods;

/// <summary>
/// What a mod's new place is (docs/MODS.md "New places"): its word in mod.json, and what the place gets from it when the mod says nothing
/// else.
/// </summary>
/// <param name="Word">The word in mod.json's <c>kind</c>.</param>
/// <param name="Title">What the Workshop calls it.</param>
/// <param name="Icon">The game's map icon it is drawn with: the one the game's own places of the kind have.</param>
/// <param name="Picture">The game's picture behind the plain card of a place without a card of its own (its number in PictureNames).</param>
public sealed record NewPlaceKind(string Word, string Title, int Icon, int Picture)
{
    /// <summary>The word of a town made of cards, the one kind the party information screen's small map has a dot for.</summary>
    public const string Town = "town";

    /// <summary>
    /// Every kind. The ones a quest's random destination may ask for (<see cref="QuestDestination.KindIcons"/>) have the same words
    /// here, so "a village" means both the game's and the mod's own. There is no city: a town is a place made of cards.
    /// </summary>
    public static IReadOnlyList<NewPlaceKind> All { get; } =
    [
        new("village", "Village", 8, 27),
        // (walls and towers, which stand clear of the land in front: a village's roofs hardly show)
        new(Town, "Town made of cards", 22, 27),
        new("castle", "Castle", 1, 67),
        new("monastery", "Monastery", 3, 179),
        new("miningVillage", "Mining village", 6, 209),
        new("ruins", "Ruined village", 9, 128),
        new("ruinedCastle", "Ruined castle", 26, 67),
        new("hermitage", "Hermitage", 18, 155),
        new("shrine", "Shrine", 18, 155),
        new("cave", "Cave", 5, 331),
        new("tomb", "Tomb", 13, 286),
        new("spring", "Spring", 16, 111),
        new("lake", "Lake", 17, 100),
        new("altar", "Heathen altar", 20, 61),
    ];

    /// <summary>The kind of that word, or null.</summary>
    public static NewPlaceKind? Of(string word) => All.FirstOrDefault(k => k.Word == word);
}
