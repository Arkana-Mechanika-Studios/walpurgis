using System.Globalization;
using System.Text.Json.Nodes;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.CardEditor;

/// <summary>What a page of a mod's card is (docs/MODS.md "Pages"): it shows text, or only chooses where to go.</summary>
internal enum PageKind
{
    /// <summary>Text the player reads, then the card goes on (<c>next</c>).</summary>
    Text,

    /// <summary>Text with option lines; each option leads somewhere.</summary>
    Options,

    /// <summary>No text: <c>next</c> with a chance in 100, else <c>otherwise</c>.</summary>
    Chance,

    /// <summary>No text: <c>next</c> when the card shown before is one of a list, else <c>otherwise</c>.</summary>
    PreviousCard,

    /// <summary>No text: <c>next</c> when its <c>if</c> holds, else <c>otherwise</c>.</summary>
    Condition,

    /// <summary>No text: a skill or attribute test, <c>next</c> when it passes, else <c>otherwise</c>.</summary>
    Test,

    /// <summary>A fight, then the page of its result (<c>won</c>, <c>fled</c>, <c>beaten</c>, <c>surrendered</c>).</summary>
    Battle,

    /// <summary>A castle or a mine of several floors, then the page of how the party came out (the same four results as a battle).</summary>
    Dungeon,
}

/// <summary>What a page or an option leads to (docs/MODS.md "Where a page leads").</summary>
internal enum TargetKind
{
    /// <summary>A page of the same card, by its id.</summary>
    Page,

    /// <summary>A card by its number: one of the game's (the map 12 among them) or one of a mod's.</summary>
    Card,

    /// <summary>Another mod's new card, <c>"other-mod:366"</c> or <c>"other-mod:$Shrin00"</c>: the target's Page holds it as written.</summary>
    OtherModsCard,

    /// <summary><c>"previous"</c>: the card shown before this one.</summary>
    Previous,

    /// <summary><c>"arrival"</c>: the card the place itself shows on arriving, without the mods' arrivals.</summary>
    Arrival,

    /// <summary><c>"original"</c>: the game's own card this card overrides.</summary>
    Original,

    /// <summary>Nothing written, or a value the game does not read.</summary>
    Missing,
}

/// <summary>Where a page or an option leads: its kind, and the page's id or the card's number.</summary>
internal readonly record struct PageTarget(TargetKind Kind, string Page = "", int Card = 0)
{
    /// <summary>The card shown before this one (<c>"previous"</c>).</summary>
    public static readonly PageTarget Previous = new(TargetKind.Previous);

    /// <summary>Reads a <c>next</c>, <c>otherwise</c> … value as the game does: a number is a card, a word a page, but for
    /// <c>"previous"</c>, <c>"original"</c> and another mod's card. (The mod's own cards are numbers here, however written: CardNames.)</summary>
    /// <param name="value">The value.</param>
    /// <param name="titles">The titles of the card's pages: a page called as another mod's card would be is meant first, as in the game.</param>
    public static PageTarget Of(JsonNode? value, IReadOnlySet<string>? titles = null)
    {
        if (value is not JsonValue v)
        {
            return new PageTarget(TargetKind.Missing);
        }
        if (v.TryGetValue<int>(out var number))
        {
            return new PageTarget(TargetKind.Card, Card: number);
        }
        if (v.TryGetValue<string>(out var word))
        {
            return word switch
            {
                "previous" => Previous,
                "original" => new PageTarget(TargetKind.Original),
                "arrival" when titles?.Contains(word) != true => new PageTarget(TargetKind.Arrival),
                _ when titles?.Contains(word) != true && IsOtherModsCard(word) => new PageTarget(TargetKind.OtherModsCard, Page: word),
                _ => new PageTarget(TargetKind.Page, Page: word),
            };
        }
        return new PageTarget(TargetKind.Missing);
    }

    /// <summary>The value written in mod.json for this target.</summary>
    public JsonNode? ToJson() => Kind switch
    {
        TargetKind.Page or TargetKind.OtherModsCard => JsonValue.Create(Page),
        TargetKind.Card => JsonValue.Create(Card),
        TargetKind.Previous => JsonValue.Create("previous"),
        TargetKind.Original => JsonValue.Create("original"),
        TargetKind.Arrival => JsonValue.Create("arrival"),
        _ => null,
    };

    // "other-mod:366" or "other-mod:$Shrin00", as the game reads it (docs/MODS.md "Where a page leads")
    private static bool IsOtherModsCard(string word) =>
        word.Split(':') is [var mod, var card] && ModInfo.IsValidId(mod)
        && (int.TryParse(card, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number is >= CardWords.FirstNewCard and <= CardWords.LastCardNumber
            : card.Length is > 0 and <= 12 && card.All(ch => ch is >= '!' and <= '~'));

    /// <summary>The target as a key for a list ("page:shrine", "card:12", "previous").</summary>
    public string Key => Kind switch
    {
        TargetKind.Page => "page:" + Page,
        TargetKind.OtherModsCard => "other:" + Page,
        TargetKind.Card => "card:" + Card.ToString(CultureInfo.InvariantCulture),
        TargetKind.Previous => "previous",
        TargetKind.Original => "original",
        TargetKind.Arrival => "arrival",
        _ => "missing",
    };
}

/// <summary>
/// One way out of a page or an option: the key it is written under (<c>next</c>, <c>otherwise</c>, <c>won</c> …), the option it
/// belongs to (null: the page's own), and where it leads.
/// </summary>
internal sealed record PageExit(string Field, int? Option, PageTarget Target);

/// <summary>An option of a page: its line, its place in the page (from 0), its JSON and its ways out.</summary>
internal sealed record ModOption(int Index, string Text, JsonObject Json, IReadOnlyList<PageExit> Exits)
{
    /// <summary>The option has an <c>if</c> (what the party must have, or a condition).</summary>
    public bool HasCondition => Json.ContainsKey("if");

    /// <summary>The option has a <c>do</c> (what choosing it does).</summary>
    public bool HasEffects => Json.ContainsKey("do");

    /// <summary>The option makes a test when it is chosen (<c>next</c> when it passes, <c>otherwise</c> when it fails).</summary>
    public bool HasTest => Json.ContainsKey("test");
}

/// <summary>
/// One page of a mod's card as the editor reads it: its place in the card (from 0), its id (the game's default <c>page1</c>,
/// <c>page2</c> … when it has none), its kind, its text and options, and every way out of it.
/// </summary>
internal sealed record ModPage(int Index, string Id, PageKind Kind, JsonObject Json, string? Text, IReadOnlyList<ModOption> Options, IReadOnlyList<PageExit> Exits)
{
    /// <summary>The page shows text (a text page or a page with options).</summary>
    public bool ShowsText => Kind is PageKind.Text or PageKind.Options;

    /// <summary>Every way out: the page's own, then each option's.</summary>
    public IEnumerable<PageExit> AllExits => Exits.Concat(Options.SelectMany(o => o.Exits));

    /// <summary>The page's own <c>do</c>, or null.</summary>
    public JsonNode? Effects => Json["do"];
}

/// <summary>
/// A mod's card as the editor reads it from its JSON (docs/MODS.md "A card"): number, name, the card a saved game records in its
/// place, picture, and pages. Read only: the edits (<see cref="CardEdits"/>) make a new card's JSON.
/// </summary>
internal sealed class ModCard
{
    /// <summary>The keys under which a page leads somewhere, in the order the editor lists them.</summary>
    public static readonly IReadOnlyList<string> PageExitFields = ["next", "otherwise", "won", "fled", "beaten", "surrendered", "ifNoRoom"];

    /// <summary>The keys under which an option leads somewhere.</summary>
    public static readonly IReadOnlyList<string> OptionExitFields = ["next", "otherwise", "ifNoRoom"];

    private ModCard(JsonObject json, int number, IReadOnlyList<ModPage> pages)
    {
        Json = json;
        Number = number;
        Pages = pages;
    }

    /// <summary>The card's JSON as it stands in the mod (never changed: an edit makes a new one).</summary>
    public JsonObject Json { get; }

    /// <summary>The card's number (366 and up for a new card; 0 when it has none yet).</summary>
    public int Number { get; }

    /// <summary>The card's pages in order: the first is where the card starts.</summary>
    public IReadOnlyList<ModPage> Pages { get; }

    /// <summary>The card replaces the game's card of its number (<c>"overrides": true</c>).</summary>
    public bool Overrides => Json["overrides"] is JsonValue v && v.TryGetValue<bool>(out var o) && o;

    /// <summary>The card's text name, as written (<c>$Shrin00</c>), or the game's default <c>$Mod&lt;number&gt;</c>.</summary>
    public string Name => Json["name"] is JsonValue v && v.TryGetValue<string>(out var n) ? n : "$Mod" + Number.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The card's title in the Workshop (CARDS-2): a few words of the modder's own that the card list and the graph show, null when it
    /// has none. Editor-only: the game and the mod check ignore <c>"title"</c> (docs/MODS.md "A card").
    /// </summary>
    public string? Title => Json["title"] is JsonValue v && v.TryGetValue<string>(out var t) && t.Trim().Length > 0 ? t.Trim() : null;

    /// <summary>What the Workshop calls the card: its title, else its first words (cut at <paramref name="length"/>).</summary>
    public string Display(int length = 60) => Title is { } t ? (t.Length <= length ? t : t[..(length - 1)].TrimEnd() + "…") : FirstWords(length);

    /// <summary>The name is written in the card (not the default).</summary>
    public bool NameWritten => Json.ContainsKey("name");

    /// <summary>
    /// The game's card a saved game names in this card's place: its <c>savesAs</c>, or, for a new card written without one, the travel
    /// map, as the game takes it. Null for a card that replaces one of the game's (a saved game names that one).
    /// </summary>
    public int? SavesAs => Json["savesAs"] is JsonValue v && v.TryGetValue<int>(out var n) ? n : Number >= CardWords.FirstNewCard ? CardWords.TravelMap : null;

    /// <summary>The picture as written: a game picture's number or name, a picture of the mod (<c>mod:…</c>), or null for none.</summary>
    public JsonNode? Picture => Json["picture"];

    /// <summary>The page with id <paramref name="id"/>, or null.</summary>
    public ModPage? Page(string id) => Pages.FirstOrDefault(p => p.Id == id);

    /// <summary>The first words of the card's first page with text (the list's line under the card's number), or "".</summary>
    public string FirstWords(int length = 60)
    {
        var text = Pages.FirstOrDefault(p => p.Text is { Length: > 0 })?.Text ?? "";
        text = text.Replace('\n', ' ');
        return text.Length <= length ? text : text[..(length - 1)].TrimEnd() + "…";
    }

    /// <summary>The pages no other page of the card leads to (the first excepted): the player can never see them.</summary>
    public IReadOnlyList<ModPage> Unreached()
    {
        var reached = Pages.SelectMany(p => p.AllExits).Where(e => e.Target.Kind == TargetKind.Page).Select(e => e.Target.Page).ToHashSet(StringComparer.Ordinal);
        return [.. Pages.Skip(1).Where(p => !reached.Contains(p.Id))];
    }

    /// <summary>The pages that lead to page <paramref name="id"/>, each once.</summary>
    public IReadOnlyList<ModPage> LeadingTo(string id) =>
        [.. Pages.Where(p => p.AllExits.Any(e => e.Target.Kind == TargetKind.Page && e.Target.Page == id))];

    /// <summary>Reads a card's JSON (an object; anything else reads as a card with no pages).</summary>
    public static ModCard Of(JsonObject json)
    {
        var number = json["number"] is JsonValue n && n.TryGetValue<int>(out var read) ? read : 0;
        var pages = new List<ModPage>();
        if (json["pages"] is JsonArray list)
        {
            var titles = list.Select((p, i) => TitleOf(i, p as JsonObject)).ToHashSet(StringComparer.Ordinal);
            for (var i = 0; i < list.Count; i++)
            {
                pages.Add(ReadPage(i, list[i] as JsonObject ?? [], titles));
            }
        }
        return new ModCard(json, number, pages);
    }

    // a page: its id (the game's default page<n>), its kind by the keys it has (in the order the game tries them), its text,
    //   options and ways out
    private static ModPage ReadPage(int index, JsonObject json, IReadOnlySet<string> titles)
    {
        var id = TitleOf(index, json);
        var kind = json.ContainsKey("ifPreviousCard") ? PageKind.PreviousCard
            : json.ContainsKey("if") ? PageKind.Condition
            : json.ContainsKey("test") ? PageKind.Test
            : json.ContainsKey("battle") ? PageKind.Battle
            : json.ContainsKey("dungeon") ? PageKind.Dungeon
            : json.ContainsKey("chance") ? PageKind.Chance
            : json.ContainsKey("options") ? PageKind.Options
            : PageKind.Text;
        var text = json["text"] is JsonValue t && t.TryGetValue<string>(out var words) ? words : null;
        var options = new List<ModOption>();
        if (json["options"] is JsonArray list)
        {
            for (var i = 0; i < list.Count; i++)
            {
                var option = list[i] as JsonObject ?? [];
                var line = option["text"] is JsonValue o && o.TryGetValue<string>(out var said) ? said : "";
                options.Add(new ModOption(i, line, option, Exits(option, OptionExitFields, i, titles)));
            }
        }
        return new ModPage(index, id, kind, json, text, options, Exits(json, PageExitFields, null, titles));
    }

    // a page's id, or the game's default for one without
    private static string TitleOf(int index, JsonObject? page) =>
        page?["id"] is JsonValue v && v.TryGetValue<string>(out var written) ? written : "page" + (index + 1).ToString(CultureInfo.InvariantCulture);

    private static List<PageExit> Exits(JsonObject json, IReadOnlyList<string> fields, int? option, IReadOnlySet<string> titles) =>
        [.. fields.Where(json.ContainsKey).Select(f => new PageExit(f, option, PageTarget.Of(json[f], titles)))];
}
