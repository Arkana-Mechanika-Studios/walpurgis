using System.Globalization;
using Avalonia.Media;
using Darklands.Content.Maps;
using Darklands.Core.Time;
using Darklands.Core.World;

namespace Darklands.Workshop.Maps;

/// <summary>Kinds of places that are shown and hidden together on the page of maps, in one colour.</summary>
/// <param name="Key">Its name in the program.</param>
/// <param name="Words">What the page calls it ("Castles").</param>
/// <param name="Colour">The colour of its marks.</param>
/// <param name="Kinds">Its kinds: the word of the file, the letter on the mark, the words for one of them.</param>
internal sealed record MapKindGroup(string Key, string Words, Color Colour, IReadOnlyList<(string Kind, string Letter, string Words)> Kinds);

/// <summary>
/// The words of the page of maps for what a map's file says in codes and numbers. Every mark on the map has a letter besides its colour, for
/// those who do not tell the colours apart.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal static class MapWords
{
    /// <summary>The kinds in their groups, in the order the page shows them. No two have the same letter.</summary>
    public static readonly IReadOnlyList<MapKindGroup> Groups =
    [
        new("towns", "Towns", Color.Parse("#c83a30"), [(OwnSpot.Town, "T", "town")]),
        new("villages", "Villages", Color.Parse("#8a5a24"), [("village", "V", "village")]),
        new("castles", "Castles", Color.Parse("#4a4f9e"),
            [("castle", "C", "castle"), ("robber-castle", "R", "robber knight's castle"), ("templar-fortress", "F", "fortress of the Templars"), ("last-castle", "E", "castle of the main story's end")]),
        new("holy", "Holy", Color.Parse("#7a4a9a"), [("monastery", "M", "monastery"), ("shrine", "S", "shrine"), ("hermit-cave", "H", "hermit's cave")]),
        new("dark", "Dark places", Color.Parse("#3a3a40"),
            [("tomb", "G", "tomb"), ("devils-stone", "D", "devil's stone"), ("pagan-altar", "A", "pagan altar"), ("sabbat-site", "B", "site of the witches' sabbat"), ("dragon-lair", "W", "dragon's lair")]),
        new("nature", "Caves, waters", Color.Parse("#1f6e6a"), [("cave", "O", "cave"), ("mine", "N", "mine"), ("spring", "P", "spring"), ("lake", "L", "lake")]),
    ];

    /// <summary>The group a kind is in; a kind the game does not know is with the last.</summary>
    public static MapKindGroup GroupOf(string kind) => Groups.FirstOrDefault(g => g.Kinds.Any(k => k.Kind == kind)) ?? Groups[^1];

    /// <summary>The letter of a kind's mark; "?" for one the game does not know.</summary>
    public static string LetterOf(string kind) => Groups.SelectMany(g => g.Kinds).FirstOrDefault(k => k.Kind == kind).Letter ?? "?";

    /// <summary>What a kind is, for one of it: "robber knight's castle".</summary>
    public static string Kind(string kind) => Groups.SelectMany(g => g.Kinds).FirstOrDefault(k => k.Kind == kind).Words
        ?? (kind.Length > 0 ? $"\"{kind}\", which the game does not know" : "place of no kind");

    /// <summary>
    /// The name a place of a kind has until its author gives it one: "New castle". Where the words for the kind make a longer name than a
    /// map's file may have (ModMapBuilder.MostName), a shorter word stands for it.
    /// </summary>
    public static string NewName(string kind) => "New " + kind switch
    {
        "robber-castle" => "robber castle",
        "templar-fortress" => "Templar fortress",
        "last-castle" => "last castle",
        "sabbat-site" => "sabbat site",
        _ => Kind(kind),
    };

    /// <summary>The same with "a" or "an" before it.</summary>
    public static string AKind(string kind) => (Kind(kind)[0] is 'a' or 'e' or 'i' or 'o' or 'u' ? "an " : "a ") + Kind(kind);

    /// <summary>What the page says of a kind that is hidden at first in play, or null.</summary>
    public static string? HiddenUntil(string kind) => kind switch
    {
        "dragon-lair" => "Hidden from the player until a dragon has moved in.",
        "sabbat-site" => "Hidden from the player until the main story tells of the sabbat.",
        "templar-fortress" or "last-castle" => "Hidden from the player until the main story leads there.",
        _ => null,
    };

    /// <summary>The game's number for a town's size, 3 to 8, in words.</summary>
    public static string Size(int size) => size switch
    {
        <= 3 => "a small town",
        4 => "a town",
        5 => "a large town",
        6 => "a city",
        7 => "a large city",
        _ => "one of the greatest cities",
    };

    /// <summary>
    /// What a town may name, by the words of the file: its buildings and its lords, called what they are ("town hall"). The word the game
    /// writes for one without a name is another (<see cref="CityNames"/>: "council house").
    /// </summary>
    public static string Building(string word) => word switch
    {
        "leader" => "lord",
        "ruler" => "other lord",
        "market" => "marketplace",
        "square" => "main square",
        "townHall" => "town hall",
        "slum" => "poor quarter",
        _ => word,
    };

    /// <summary>Who rules a town.</summary>
    public static string Rule(TownRule rule) => rule switch
    {
        TownRule.Council => "its own council",
        TownRule.Bailiff => "a lord's bailiff",
        _ => "a lord you name",
    };

    /// <summary>A shop by the word of the file.</summary>
    public static string Shop(string word) => word == "merchant" ? "goods merchant" : word;

    /// <summary>What the player gets from a building or a shop of a town, by the word of the file: what the game's cards do there.</summary>
    public static string WhatFor(string word) => word switch
    {
        "market" => "The merchants, and the pawnshop if there is one.",
        "church" => "Mass, and a priest to talk to.",
        "inn" => "A bed, news, work by the day, and a place to wait.",
        "square" => "Notices and gossip, the prison, and the way into the town hall.",
        "townHall" => "The lord of the town receives the party here, and gives it errands.",
        "fortress" => "In a town without a town hall the lord sits here: he receives the party and gives it errands. With a town hall it is only seen from outside.",
        "cathedral" => "Mass, a priest to talk to, and a place to give a relic.",
        "monastery" => "The monks pray for the party and tend its wounds, find it teachers, and have a library with the lives of saints.",
        "university" => "The party finds teachers here, learns of saints and formulas, and buys rare materials.",
        "pawnshop" => "A shop at the market that deals in goods of nearly every kind, none of them very good.",
        "barracks" => "One more kind of work for a party that stays in town to earn money. The game leads nobody inside.",
        "slum" => "Rumours, and a cheap room for the night, not without danger.",
        "mint" => "The game itself does nothing with it. A card of yours can ask whether a town has one, with hasBuilding(Mint) in its \"if\".",
        "blacksmith" => "Arms and armour of nearly every kind, in the smiths' quarter.",
        "swordsmith" => "Arms and armour in their own quarter, and hand weapons in the street of the crafts.",
        "armourer" => "Arms and armour in their own quarter, and metal armour and shields in the street of the crafts.",
        "bowyer" => "Bows, crossbows and handguns, and what they shoot.",
        "merchant" => "Lights, tools and other goods at the market.",
        "artificer" => "Fine metalwork, maces, flails and polearms.",
        "clothmaker" => "Armour of cloth and leather. By day he is open with the Restored rules only.",
        _ => "",
    };

    /// <summary>Why a building of a town stays, when the town cannot do without it (<see cref="TownSet.WhyNot"/>).</summary>
    public static string Needed(CityContents building) => building switch
    {
        CityContents.TownHall => "It stays while the town has no fortress: its lord needs one of the two.",
        CityContents.Fortress => "It stays while the town has no town hall: its lord needs one of the two.",
        _ => "",
    };

    /// <summary>How good a shop is, in words, and the number each stands for. The game's own shops are mostly between 21 and 33.</summary>
    public static readonly IReadOnlyList<(string Words, int Quality)> Qualities =
        [("poor", 17), ("modest", 21), ("ordinary", 25), ("good", 31), ("very good", 39), ("superb", 49)];

    /// <summary>The place in <see cref="Qualities"/> of the words nearest to a number.</summary>
    public static int QualityOf(int quality) => Enumerable.Range(0, Qualities.Count).MinBy(i => Math.Abs(Qualities[i].Quality - quality));

    /// <summary>The game's own quests by the words of mod.json (<c>gameQuests</c>).</summary>
    public static string Quest(string word) => word switch
    {
        "dragons" => "dragons",
        "wildHunt" => "the Wild Hunt",
        "mines" => "trouble in the mines",
        "robberKnights" => "the robber knights",
        "errands" => "errands for merchants, lords and others",
        "sabbat" => "the main story",
        _ => word,
    };

    /// <summary>"3 towns and 210 places".</summary>
    public static string Holds(int towns, int places) => $"{Counted.Of(towns, "town")} and {Counted.Of(places, "place")}";

    /// <summary>A square as the file writes it: "[35, 30]".</summary>
    public static string Square((int Column, int Row) at) => string.Create(CultureInfo.InvariantCulture, $"[{at.Column}, {at.Row}]");

    /// <summary>The date of a day of the year, 1 to 365, in no year.</summary>
    public static GameDate DateOf(int dayOfYear) => new GameDate(0, 1, 0, 0).AddHours((dayOfYear - 1) * GameDate.HoursPerDay);

    /// <summary>A day of the year: "24 May".</summary>
    public static string Day(int dayOfYear)
    {
        var date = DateOf(dayOfYear);
        return $"{date.Day} {CardEditor.EventWords.Month(date.Month + 1)}";
    }

    /// <summary>Words one after another: "a, b and c".</summary>
    public static string List(IReadOnlyList<string> words) => words.Count switch
    {
        0 => "",
        1 => words[0],
        _ => string.Join(", ", words.Take(words.Count - 1)) + " and " + words[^1],
    };
}
