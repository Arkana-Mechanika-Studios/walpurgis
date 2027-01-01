namespace Darklands.Content.Maps;

/// <summary>
/// A map of a mod's own, as its author wrote it (docs/MODS.md "A map of your own"): <c>world/&lt;id&gt;/world.json</c> and the terrain file
/// beside it, read and checked (<see cref="ModMapReader"/>). It names towns and places by the author's words; <see cref="ModMapBuilder"/>
/// makes from it, and from the player's own copy of the game, what the game reads.
/// </summary>
/// <param name="FullName">The map's name for good: the mod's id and the map's own, "my-mod:northland".</param>
/// <param name="Id">The map's own id: its folder's name.</param>
/// <param name="Number">The number the author gives it, from 1. Kept for the words of stories; the program tells maps apart by <paramref name="FullName"/>.</param>
/// <param name="Name">What the player reads.</param>
/// <param name="Terrain">The land.</param>
/// <param name="Cities">Its cities, 2 to 92, in the author's order: their numbers in the game.</param>
/// <param name="Places">Its other places, at most 322, in the author's order: their numbers follow the 92 of the cities.</param>
/// <param name="Crossings">The sea passages to the game's own lands and back, each once.</param>
// Not in the original: the 1.3 mods' second map.
public sealed record ModMap(string FullName, string Id, int Number, string Name, MapTerrain Terrain, IReadOnlyList<ModMapCity> Cities,
    IReadOnlyList<ModMapPlace> Places, IReadOnlyList<ModMapCrossing> Crossings)
{
    /// <summary>Its borders with other lands, which the party crosses on foot, in the author's order.</summary>
    public IReadOnlyList<ModMapBorder> Borders { get; init; } = [];

    /// <summary>Where a new game may begin on this map (<c>newGame</c> in mod.json), or null: only testers can begin here.</summary>
    public ModMapStart? NewGame { get; init; }

    /// <summary>The file of the author's own picture for the small map on F6 (<c>smallMap</c>), or null: the program draws the land.</summary>
    public string? SmallMap { get; init; }

    /// <summary>
    /// The author's own pictures for the land and the place icons (<c>tiles</c>), or null: the game's own, from the player's copy.
    /// </summary>
    public MapTileFiles? Tiles { get; init; }

    /// <summary>The game's own quests that do not begin here (<c>gameQuests</c> in mod.json).</summary>
    public Core.World.GameQuests SwitchedOff { get; init; }

    /// <summary>
    /// The ids of its places that the stories of the played mods name (<see cref="Core.World.MapInfo.NamedInStories"/>). The map's own file
    /// does not say it: the mod loader adds it once it knows which mods are played.
    /// </summary>
    public IReadOnlySet<string> NamedInStories { get; init; } = System.Collections.Frozen.FrozenSet<string>.Empty;

    /// <summary>Whether the game's main story can be played here (<see cref="Core.World.MapInfo.HasMainStory"/>).</summary>
    public bool HasMainStory => Core.World.MapInfo.TellsTheMainStory(SwitchedOff, Places.Select(p => p.Kind.Word));

    /// <summary>The key a translation names the map by: <c>mod:my-mod/map-northland-name</c>.</summary>
    public string NameKey => Core.World.MapInfo.KeyOf(FullName);

    /// <summary>What a saved game calls each of the 414 numbers (<see cref="Core.World.MapInfo.Places"/>).</summary>
    public IReadOnlyList<Core.World.MapPlaceName> PlaceNames()
    {
        var names = new Core.World.MapPlaceName[Core.World.Location.GameCount];
        Array.Fill(names, new("", ""));
        for (var i = 0; i < Cities.Count; i++)
        {
            names[i] = new(Cities[i].Id, "city") { Name = Cities[i].Name };
        }
        for (var i = 0; i < Places.Count; i++)
        {
            var place = Places[i];
            names[Core.World.Location.CityCount + i] = new(place.Id
                ?? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{place.Kind.Word}@{place.X},{place.Y}"), place.Kind.Word) { Name = place.Name };
        }
        return names;
    }

    /// <summary>The number of the city called <paramref name="id"/>, or −1.</summary>
    public int CityNumber(string id)
    {
        for (var i = 0; i < Cities.Count; i++)
        {
            if (Cities[i].Id == id)
            {
                return i;
            }
        }
        return -1;
    }
}

/// <summary>Where a new game begins: the city of that number, or, when <paramref name="City"/> is null, any city of the map by chance.</summary>
public sealed record ModMapStart(int? City);

/// <summary>A city of a mod's map.</summary>
/// <param name="Id">Its name for good.</param>
/// <param name="Name">Its name on the map and in the texts, at most 20 letters.</param>
/// <param name="FullName">Its long name.</param>
/// <param name="Like">The game's city, 0 to 91, whose shops, buildings and festival it has where the file does not say them itself; null:
/// none.</param>
/// <param name="X">Its column.</param>
/// <param name="Y">Its row.</param>
/// <param name="ExitX">The column of the square outside its gate.</param>
/// <param name="ExitY">The row of the square outside its gate; the party appears one row below.</param>
/// <param name="Size">The game's own size number, or null: as large as the city it is like, or <see cref="TownSet.UsualSize"/>.</param>
/// <param name="Docks">The numbers of the cities its ships sail to.</param>
/// <param name="Description">The line the city's gate card tells of it.</param>
/// <param name="Names">The names of its buildings and lords, in the game's order (<see cref="CityNames"/>); null where the author gave none.</param>
/// <param name="ChangesHands">Whether a story may give it to its ruler for a time: the texts then call its lord by the names the author gave
/// the leader and the ruler.</param>
/// <param name="Own">What the file itself says of its buildings, its shops, its rule and its fair.</param>
public sealed record ModMapCity(string Id, string Name, string FullName, int? Like, int X, int Y, int ExitX, int ExitY, int? Size,
    IReadOnlyList<int> Docks, string Description, IReadOnlyList<string?> Names, bool ChangesHands, TownSet Own);

/// <summary>A place of a mod's map that is no city.</summary>
/// <param name="Id">Its name for the stories, or null.</param>
/// <param name="Name">Its name on the map, at most 20 letters.</param>
/// <param name="Kind">What it is.</param>
/// <param name="X">Its column.</param>
/// <param name="Y">Its row.</param>
/// <param name="Size">The game's own size number, or null: as the game's places of its kind.</param>
public sealed record ModMapPlace(string? Id, string Name, MapPlaceKind Kind, int X, int Y, int? Size);

/// <summary>A sea passage: from a city of the map (its number) to a city of the game's own lands (0 to 91).</summary>
public sealed record ModMapCrossing(int City, int HomeCity);

/// <summary>
/// A border between two lands as the file of one of them has it (<c>borders</c>): a square on each, and the party that steps onto one comes
/// out beside the other.
/// </summary>
/// <param name="X">The column of the square on this map.</param>
/// <param name="Y">Its row.</param>
/// <param name="ToLand">The other land: a mod's map by its full name, or null, the game's own lands.</param>
/// <param name="ToX">The column of the square there.</param>
/// <param name="ToY">Its row.</param>
public sealed record ModMapBorder(int X, int Y, string? ToLand, int ToX, int ToY)
{
    /// <summary>Whether the travel map marks both squares.</summary>
    public bool HasMark { get; init; } = true;

    /// <summary>The mod's own picture for the mark, as its author names it, or null: the red pennant.</summary>
    public string? Mark { get; init; }

    /// <summary>What the player is asked on this map's side.</summary>
    public ModMapBorderCard Card { get; init; } = ModMapBorderCard.Plain;

    /// <summary>What the player is asked on the other side.</summary>
    public ModMapBorderCard CardBack { get; init; } = ModMapBorderCard.Plain;
}

/// <summary>
/// The small card that asks whether the party crosses a border, as its author wrote it; null for what the program says itself.
/// </summary>
/// <param name="Text">The words before the two lines.</param>
/// <param name="Cross">The line that crosses.</param>
/// <param name="Stay">The line that stays.</param>
/// <param name="Picture">One of the game's pictures, by its number or name, or one of the mod's own by its name.</param>
/// <param name="LightText">Whether the words are white, for a dark picture of the mod's own.</param>
public sealed record ModMapBorderCard(string? Text, string? Cross, string? Stay, string? Picture, bool LightText)
{
    /// <summary>A card of which the author wrote nothing.</summary>
    public static readonly ModMapBorderCard Plain = new(null, null, null, null, false);
}

/// <summary>A kind of place a map may have: the author's word and the game's icon for it.</summary>
public sealed record MapPlaceKind(string Word, int Icon)
{
    /// <summary>Every kind, as the map files name them.</summary>
    public static readonly IReadOnlyList<MapPlaceKind> All =
    [
        new("castle", 0x01), new("robber-castle", 0x02), new("monastery", 0x03), new("devils-stone", 0x04), new("cave", 0x05), new("mine", 0x06),
        new("village", 0x08), new("tomb", 0x0D), new("dragon-lair", 0x0F), new("spring", 0x10), new("lake", 0x11), new("shrine", 0x12),
        new("hermit-cave", 0x13), new("pagan-altar", 0x14), new("sabbat-site", 0x15), new("templar-fortress", 0x16), new("last-castle", 0x17),
    ];

    /// <summary>The kind the author calls <paramref name="word"/>, or null.</summary>
    public static MapPlaceKind? Of(string word) => All.FirstOrDefault(k => k.Word == word);
}

/// <summary>
/// The sixteen names a city's record holds, in the game's order. The game's texts say "the $marketplace", so a plain word without an
/// article stands for a name the author left out; the name of the city it is like must never show. Many of the texts then say what the
/// building is ("the $councilHall, the town hall"), so the plain word is another one than theirs: "the council house, the town hall".
/// </summary>
public static class CityNames
{
    /// <summary>The author's word for each name (null: the third one, which no text of the game shows), and the plain word in its stead.</summary>
    public static readonly IReadOnlyList<(string? Word, string Plain)> All =
    [
        ("leader", "council"), ("ruler", "lord"), (null, "place"), ("square", "great square"), ("townHall", "council house"), ("fortress", "citadel"),
        ("cathedral", "minster"), ("church", "parish church"), ("market", "market place"), ("mint", "mint"), ("slum", "poor quarter"), ("barracks", "barracks"),
        ("pawnshop", "pawnbroker's"), ("monastery", "monastery"), ("inn", "hostelry"), ("university", "schools"),
    ];

    /// <summary>
    /// The program's text id of the plain word that stands for the name <paramref name="word"/> (market): a language pack translates it.
    /// </summary>
    public static string WordId(string word) => $"id:rw.map.building.{word}";
}
