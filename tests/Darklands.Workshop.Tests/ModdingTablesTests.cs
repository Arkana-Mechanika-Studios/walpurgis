using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Darklands.Cards;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Cards;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The modders' tables of card and picture numbers (docs/modding/CARD-NUMBERS.md and PICTURE-NUMBERS.md, the tutorial review
/// VIDEO-130-F3: "how do modders know 12 is the travel map?") are written from the code, so they can never drift from it: the
/// game's card table and scripts (CardTable.cs, CardRegistry), the ways in (WayIn), the card editor's own words and pickers
/// (CardWords) and the picture names (PictureNames.cs). The test fails when a file differs from what the code gives; with
/// DARKLANDS_WRITE_MODDING_TABLES set, it writes the files instead (then commit them).
/// </summary>
/// <remarks>
/// The tables hold only our own names (a card's class name in words, the card editor's words) and numbers, never the game's
/// text in any language: a picture is named by the card that shows it, plus the file name a mod may give as <c>"picture"</c>.
/// </remarks>
public sealed partial class ModdingTablesTests
{
    private const string WriteVariable = "DARKLANDS_WRITE_MODDING_TABLES";

    [Fact]
    public void TheCardNumbersTableIsWhatTheCodeSays() => Compare("CARD-NUMBERS.md", CardNumbers());

    [Fact]
    public void ThePictureNumbersTableIsWhatTheCodeSays() => Compare("PICTURE-NUMBERS.md", PictureNumbers());

    [Fact]
    public void EveryCardTheCardEditorOffersIsInTheShortTable()
    {
        // the pickers: the savesAs list and the "Out of the card" targets (KnownGameCards), the end of the game, the graph's boxes
        var shortTable = CardNumbers().Split("## Every card number")[0];
        foreach (var (card, _) in CardWords.KnownGameCards.Append((CardWords.EndOfGame, "")))
        {
            Assert.Contains($"| {N(card)} |", shortTable, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheTablesHoldNoTextOfTheGame()
    {
        // the cards' texts are never read here; what could slip in is a card's text name ("$CityG01") or a script's summary
        foreach (var table in new[] { CardNumbers(), PictureNumbers() })
        {
            Assert.DoesNotContain("$", table.Replace("`$`", "", StringComparison.Ordinal), StringComparison.Ordinal);
        }
    }

    // ---- the card numbers ----

    /// <summary>The game's cards by number (CardRegistry over the game's scripts), each with its class's name.</summary>
    private static readonly Lazy<IReadOnlyDictionary<int, string>> Classes = new(() =>
        new CardRegistry(typeof(CardTable).Assembly).Original.ToDictionary(c => c.Key, c => c.Value.GetType().Name));

    /// <summary>A card's own name in words: the card editor's for the map, the end and the places, else its class in words.</summary>
    private static string OurName(int number)
    {
        var words = CardWords.GameCard(number);
        if (!words.StartsWith("the game's card", StringComparison.Ordinal))
        {
            return words;
        }
        return Classes.Value.TryGetValue(number, out var name) ? CardGraph.Words(name) : "(no card)";
    }

    /// <summary>
    /// Whether a mod's new card may name the number as its <c>savesAs</c> (CardRegistry.Register: the map, or one of the game's
    /// cards, never the end of the game), and whether the card editor's list offers it.
    /// </summary>
    private static string SavesAs(int number) =>
        number == CardWords.EndOfGame ? "no (the end of the game)"
        : CardWords.IsGameCardForSaves(number) ? "yes"
        : "no (the game has no card there)";

    /// <summary>Whether a page or an option may lead there (ModSet: the map, the end, or a card a script defines).</summary>
    private static string LeadsTo(int number) =>
        CardWords.IsGameCardToLeadTo(number) ? Darklands.Cards.CardsThatNeedAPlace.Contains(number) ? "from a place" : "yes" : "no (the game has no card there)";

    /// <summary>Whether a mod may replace the game's card ("overrides": true; CardRegistry: only a card the game runs).</summary>
    private static string Overrides(int number) =>
        number == CardWords.TravelMap || number == CardWords.EndOfGame ? "no (not a card the game runs)"
        : Classes.Value.ContainsKey(number) ? "yes"
        : "no (the game has no card there)";

    internal static string CardNumbers()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# The game's card numbers, for modders");
        sb.AppendLine();
        sb.AppendLine("<!-- Written by tests/Darklands.Workshop.Tests/ModdingTablesTests.cs from the code; do not edit by hand. To write it again:");
        sb.AppendLine($"     set {WriteVariable}=1 and run that test. -->");
        sb.AppendLine();
        sb.AppendLine("A card of a mod names the game's cards by number: where a page or an option leads (`next`, `otherwise`, `won` ...),");
        sb.AppendLine("the card a saved game records in a new card's place (`savesAs`), and the game card an override replaces. The game's");
        sb.AppendLine("cards are numbered 0 to 365; a mod's new cards take 366 and up ([MODS.md](../MODS.md#how-cards-are-found)). The names");
        sb.AppendLine("below are our own: the card editor's words, or the name the program gives the card's script, in words. They are");
        sb.AppendLine("not the game's text; the Workshop's *Story › Cards* page (and its *Copy from the game's cards…*) shows each card's");
        sb.AppendLine("texts as your own game has them.");
        sb.AppendLine();
        sb.AppendLine("**savesAs.** Saved games keep the 1992 game's format, so a game saved on a card of a mod still loads in the 1992");
        sb.AppendLine("game and without the mod: the save names one of the game's own cards in the new card's place. Pick the card the");
        sb.AppendLine("party was at before: the travel map (12) for a card met on the road, the place's card for a card reached from a");
        sb.AppendLine("line on its menu. The card editor offers the cards of the first table in its list, and any card marked *yes* by");
        sb.AppendLine("number.");
        sb.AppendLine();
        sb.AppendLine("## The cards a mod names most");
        sb.AppendLine();
        sb.AppendLine("The card editor offers these in its lists (*Saved games record it as*, *Out of the card*) and as boxes above the");
        sb.AppendLine("graph a way out is dropped on. The places are the ways in, where a mod's line may be added to the game's menu");
        sb.AppendLine("(`\"at\"` of an attachment). *Lead to* says *from a place* where the card needs the party to be in a city, a village or");
        sb.AppendLine("another place: in the open country the game goes back to the map instead ([MODS.md](../MODS.md#encounters)).");
        sb.AppendLine();
        sb.AppendLine("| Card | Our name | What it is | Lead to | savesAs |");
        sb.AppendLine("|---|---|---|---|---|");
        sb.AppendLine($"| {N(CardWords.TravelMap)} | {CardWords.GameCard(CardWords.TravelMap)} | not a card: the map the game goes back to between cards; the party goes on its way | yes | {SavesAs(CardWords.TravelMap)}: a card met on the road; loaded without the mod, the party stands on the map where it was |");
        sb.AppendLine($"| {N(CardWords.EndOfGame)} | {CardWords.GameCard(CardWords.EndOfGame)} | not a card: the game ends | yes | {SavesAs(CardWords.EndOfGame)} |");
        foreach (var way in WayIn.All)
        {
            var place = CardWords.WayWords(way.Name);
            var at = $"a way in (`\"at\": \"{way.Name}\"`)";
            sb.AppendLine($"| {N(way.DayCard)} | {CardWords.GameCard(way.DayCard)} | the game's menu of {place}{(way.NightCard is not null || way.Hours == WayHours.DayOnly ? " by day" : ", by day and by night")}; {at} | {LeadsTo(way.DayCard)} | {SavesAs(way.DayCard)}: a card reached from its menu{(way.NightCard is null ? "" : " by day")} |");
            if (way.NightCard is { } night)
            {
                sb.AppendLine($"| {N(night)} | {CardWords.GameCard(night)} | the game's menu of {place} by night; {at} | {LeadsTo(night)} | {SavesAs(night)}: a card reached from its menu by night |");
            }
        }
        sb.AppendLine();
        sb.AppendLine("A page may also lead `\"previous\"` (back where the party came from) and, in an override, `\"original\"` (the game's own");
        sb.AppendLine("card under it); a battle's results lead on by `won`, `fled`, `beaten` and `surrendered` ([MODS.md](../MODS.md#battles)).");
        sb.AppendLine();
        sb.AppendLine("## Every card number");
        sb.AppendLine();
        sb.AppendLine("*Lead to*: a page or an option may lead there (*from a place*: as above). *savesAs*: a new card may name it for saved games. *Override*: a mod");
        sb.AppendLine("may replace it (`\"overrides\": true`). A number the game has no card for is refused for all three (the mod check");
        sb.AppendLine("says so, and the mod is not played).");
        sb.AppendLine();
        sb.AppendLine("| Card | Hex | Our name | Lead to | savesAs | Override |");
        sb.AppendLine("|---|---|---|---|---|---|");
        for (var n = 0; n <= CardRegistry.LastOriginalCard; n++)
        {
            sb.AppendLine($"| {N(n)} | 0x{n.ToString("X2", CultureInfo.InvariantCulture)} | {OurName(n)} | {LeadsTo(n)} | {SavesAs(n)} | {Overrides(n)} |");
        }
        return sb.ToString();
    }

    // ---- the picture numbers ----

    [GeneratedRegex(@"\b(?:ShowPicture|Show)\(\s*c\s*,\s*(0x[0-9A-Fa-f]+|\d+)\s*\)")]
    private static partial Regex PictureCall();

    [GeneratedRegex(@"const int \w*Picture\w*\s*=\s*(0x[0-9A-Fa-f]+|\d+)\s*;")]
    private static partial Regex PictureConstant();

    /// <summary>
    /// The cards that show each picture: the card table's main picture of a card first, then the pictures its script shows by
    /// number (the same reading as the Workshop's card database, CardDatabaseBuilder.Pictures).
    /// </summary>
    private static Dictionary<int, List<int>> ShownBy()
    {
        var shown = new Dictionary<int, List<int>>();
        void Add(int picture, int card)
        {
            if (picture < 0 || picture >= PictureNames.All.Length)
            {
                return;
            }
            var list = shown.TryGetValue(picture, out var l) ? l : shown[picture] = [];
            if (!list.Contains(card))
            {
                list.Add(card);
            }
        }
        foreach (var info in CardTable.All.Where(i => i.Name.Length > 0))
        {
            Add(info.Picture, info.Number);
        }
        var scripts = Path.Combine(Root(), "src", "Darklands.Cards", "Scripts");
        foreach (var (number, name) in Classes.Value.OrderBy(c => c.Key))
        {
            foreach (var file in Directory.EnumerateFiles(scripts, name + ".cs", SearchOption.AllDirectories))
            {
                var code = File.ReadAllText(file);
                foreach (Match m in PictureCall().Matches(code).Concat(PictureConstant().Matches(code)))
                {
                    var text = m.Groups[1].Value;
                    Add(text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? int.Parse(text.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture)
                        : int.Parse(text, CultureInfo.InvariantCulture), number);
                }
            }
        }
        return shown;
    }

    internal static string PictureNumbers()
    {
        var shown = ShownBy();
        var sb = new StringBuilder();
        sb.AppendLine("# The game's card pictures, for modders");
        sb.AppendLine();
        sb.AppendLine("<!-- Written by tests/Darklands.Workshop.Tests/ModdingTablesTests.cs from the code; do not edit by hand. To write it again:");
        sb.AppendLine($"     set {WriteVariable}=1 and run that test. -->");
        sb.AppendLine();
        sb.AppendLine("A card of a mod may show one of the game's card pictures: `\"picture\"` (or `\"pictureFallback\"`, under a picture of");
        sb.AppendLine("the mod's own) gives its number or its file name ([MODS.md](../MODS.md#a-card)). The card editor's picture list takes");
        sb.AppendLine("the number. Each picture is named here by the cards that show it (our names for them, as in");
        sb.AppendLine("[CARD-NUMBERS.md](CARD-NUMBERS.md)): the first is the card that opens on it, or the first card that shows it. The");
        sb.AppendLine("Workshop's *Story › Cards* page draws any of them from your own game folder.");
        sb.AppendLine();
        sb.AppendLine("Some file names appear twice: both numbers show the same picture. A picture no card shows is still there and may be");
        sb.AppendLine("used.");
        sb.AppendLine();
        sb.AppendLine("| Picture | File | Shown by | Our name |");
        sb.AppendLine("|---|---|---|---|");
        for (var p = 0; p < PictureNames.All.Length; p++)
        {
            var cards = shown.TryGetValue(p, out var list) ? list : [];
            var by = cards.Count == 0 ? "no card" : string.Join(", ", cards.Take(6).Select(N)) + (cards.Count > 6 ? $" and {N(cards.Count - 6)} more" : "");
            var name = cards.Count == 0 ? "" : OurName(cards[0]);
            sb.AppendLine($"| {N(p)} | `{PictureNames.All[p]}` | {by} | {name} |");
        }
        return sb.ToString();
    }

    // ---- the files ----

    private static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Darklands.slnx")))
        {
            folder = folder.Parent;
        }
        return folder?.FullName ?? throw new DirectoryNotFoundException("the sources (Darklands.slnx) are not above the test's folder");
    }

    private static void Compare(string name, string expected)
    {
        var path = Path.Combine(Root(), "docs", "modding", name);
        expected = expected.ReplaceLineEndings("\n");
        if (Environment.GetEnvironmentVariable(WriteVariable) is { Length: > 0 })
        {
            File.WriteAllText(path, expected);
        }
        var written = File.Exists(path) ? File.ReadAllText(path).ReplaceLineEndings("\n") : "";
        Assert.True(written == expected, $"docs/modding/{name} is not what the code says: set {WriteVariable}=1 and run {nameof(ModdingTablesTests)} to write it again, then commit it.");
    }

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
}
