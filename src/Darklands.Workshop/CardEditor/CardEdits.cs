using System.Globalization;
using System.Text.Json.Nodes;
using Darklands.Cards;
using Darklands.Simulation.Mods;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// What one edit of the card editor did: the card's new JSON, or why the edit was refused (in a sentence for the page), and what
/// it is called in the undo history ("Text of page “shrine”").
/// </summary>
internal sealed record CardEdit(JsonObject? Card, string? Refused, string Label, (string From, string To)? Renamed = null)
{
    /// <summary>The edit was refused (<see cref="Refused"/> says why); nothing changed.</summary>
    public bool IsRefused => Card is null;

    public static CardEdit No(string why) => new(null, why, "");
}

/// <summary>
/// The edits of WORKSHOP-1 on a mod's card (docs/MODS.md "A card", "Pages", "Options"): its name, its editor-only title, picture and
/// the card saved games record in its place; a page's text and id; where a page or an option leads; options and pages added (of each
/// kind, from the graph's palette), removed and moved; a page's or an option's <c>if</c>, <c>do</c> and test as the phrases write them
/// (CardPhrases); a page written by hand (developer mode); a new card. Each edit takes the card's JSON and returns a new one (the old
/// is never changed, so the undo history can keep it), or refuses with the reason, so the card stays one the game reads.
/// </summary>
// Not in the original: the Workshop's card editor.
internal static class CardEdits
{
    /// <summary>The words a new page or option starts with, until the modder writes theirs (the editor marks a text still this).</summary>
    public const string PlaceholderText = "Write what the party sees here.";

    /// <summary>The words a new option starts with.</summary>
    public const string PlaceholderOption = "...write the choice here.";

    /// <summary>The words a new choice started with before the Workshop said "choice" everywhere: still a placeholder wherever a mod holds it.</summary>
    public const string OlderPlaceholderOption = "...write the option here.";

    /// <summary>The most options a page may have (the game reads 1 to 20).</summary>
    public const int MostOptions = 20;

    // ---- the card ----

    /// <summary>
    /// A new card: number <paramref name="number"/>, saved as <paramref name="savesAs"/>, its name <c>$Mod&lt;number&gt;</c> (the game's
    /// default, written out), and one page of text that leads back where the party came from.
    /// </summary>
    public static JsonObject NewCard(int number, int savesAs) => new()
    {
        ["number"] = number,
        ["name"] = "$Mod" + number.ToString(CultureInfo.InvariantCulture),
        ["savesAs"] = savesAs,
        ["pages"] = new JsonArray(new JsonObject { ["id"] = "start", ["text"] = PlaceholderText, ["next"] = "previous" }),
    };

    /// <summary>The card's text name (1 to 12 printable characters without spaces, none of the game's cards' names).</summary>
    public static CardEdit SetName(JsonObject card, string name)
    {
        name = name.Trim();
        if (name.Length is 0 or > 12 || name.Any(ch => ch is < '!' or > '~'))
        {
            return CardEdit.No("A card's name is 1 to 12 letters, digits or signs, without spaces (as $Shrin00).");
        }
        if (CardTable.All.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            return CardEdit.No($"{name} is the name of one of the game's cards: give the card a name of its own.");
        }
        return Changed(card, $"Name of card {Number(card)}", c => c["name"] = name);
    }

    /// <summary>
    /// The card's picture: one of the game's by its number, a picture of the mod (<c>mod:&lt;id&gt;/pictures/&lt;file&gt;.png</c>), or none
    /// (null). A game picture takes away what goes only with a mod's picture (its fallback, small picture and light text).
    /// </summary>
    public static CardEdit SetPicture(JsonObject card, JsonNode? picture)
    {
        return Changed(card, $"Picture of card {Number(card)}", c =>
        {
            if (picture is null)
            {
                c.Remove("picture");
            }
            else
            {
                c["picture"] = picture.DeepClone();
            }
            if (picture is not JsonValue v || !v.TryGetValue<string>(out var name) || !name.StartsWith("mod:", StringComparison.Ordinal))
            {
                c.Remove("pictureFallback");
                c.Remove("smallPicture");
                c.Remove("lightText");
            }
        });
    }

    /// <summary>
    /// The card's music (<c>music</c>): a sound file of the mod (<c>mod:&lt;id&gt;/sound/&lt;file&gt;</c>) that plays while the card is shown, in
    /// place of the game's piece; null takes it away (the game's own music plays). The game reads only the mod's own files here.
    /// </summary>
    public static CardEdit SetMusic(JsonObject card, string? music)
    {
        return Changed(card, $"Music of card {Number(card)}", c =>
        {
            if (string.IsNullOrEmpty(music))
            {
                c.Remove("music");
            }
            else
            {
                c["music"] = music;
            }
        });
    }

    /// <summary>
    /// The game's picture shown when the mod's own picture cannot be read (<c>pictureFallback</c>), by its number; null takes it away.
    /// Only a card with a picture of the mod's own has one.
    /// </summary>
    public static CardEdit SetPictureFallback(JsonObject card, int? fallback)
    {
        if (card["picture"] is not JsonValue v || !v.TryGetValue<string>(out var name) || !name.StartsWith("mod:", StringComparison.Ordinal))
        {
            return CardEdit.No("Only a picture of the mod's own has a picture to show when it is missing.");
        }
        if (fallback is int n && (n < 0 || n >= Darklands.Cards.PictureNames.All.Length))
        {
            return CardEdit.No($"The game has no picture {n}: they are numbered 0 to {Darklands.Cards.PictureNames.All.Length - 1}.");
        }
        return Changed(card, $"Missing-picture fallback of card {Number(card)}", c =>
        {
            if (fallback is int number)
            {
                c["pictureFallback"] = number;
            }
            else
            {
                c.Remove("pictureFallback");
            }
        });
    }

    /// <summary>The game's card a saved game names in this card's place (0 to 365, not the end of the game).</summary>
    public static CardEdit SetSavesAs(JsonObject card, int savesAs)
    {
        if (savesAs is < 0 or >= CardWords.FirstNewCard || savesAs == CardWords.EndOfGame)
        {
            return CardEdit.No("A saved game can only name one of the game's cards, 0 to 365 (not 98, the end of the game).");
        }
        // the game's registry refuses a number its scripts define no card for (the mod would not be played): said here, before Save
        if (!CardWords.IsGameCardForSaves(savesAs))
        {
            return CardEdit.No($"The game has no card {savesAs.ToString(CultureInfo.InvariantCulture)}: a saved game can only name one the game has "
                + "(docs/modding/CARD-NUMBERS.md lists them).");
        }
        return Changed(card, $"Card {Number(card)} saved as card {savesAs.ToString(CultureInfo.InvariantCulture)}", c => c["savesAs"] = savesAs);
    }

    /// <summary>The most characters of a card's title.</summary>
    public const int LongestTitle = 80;

    /// <summary>
    /// The card's title in the Workshop (CARDS-2): words of the modder's own the card list and the graph show; empty takes it out.
    /// It is written in mod.json as <c>"title"</c>, which the game and the mod check ignore (docs/MODS.md "A card").
    /// </summary>
    public static CardEdit SetTitle(JsonObject card, string title)
    {
        title = title.Trim().Replace('\n', ' ');
        if (title.Length > LongestTitle)
        {
            return CardEdit.No($"A title is at most {LongestTitle.ToString(CultureInfo.InvariantCulture)} characters: it names the card in the Workshop only.");
        }
        return Changed(card, $"Title of card {Number(card)}", c =>
        {
            if (title.Length == 0)
            {
                c.Remove("title");
            }
            else if (!c.ContainsKey("title"))
            {
                // next to the number, where a reader of mod.json looks first
                c.Insert(Math.Min(1, c.Count), "title", title);
            }
            else
            {
                c["title"] = title;
            }
        });
    }

    // ---- a page ----

    /// <summary>
    /// One key of a page, or of one of its options (<c>if</c>, <c>do</c>, <c>test</c>, <c>chance</c>, <c>battle</c> …), set to
    /// <paramref name="value"/> (null takes it out) under the history's <paramref name="label"/>: the phrases' edit (CARDS-1). The
    /// game's check judges the result as the card changes.
    /// </summary>
    public static CardEdit SetPart(JsonObject card, int page, int? option, string key, JsonNode? value, string label)
    {
        if (PageOf(card, page) is null || option is int o && OptionOf(card, page, o) is null)
        {
            return CardEdit.No("The card has no such page or choice.");
        }
        return Changed(card, label, c =>
        {
            var holder = option is int i ? (JsonObject)((JsonArray)PagesOf(c)[page]!["options"]!)[i]! : (JsonObject)PagesOf(c)[page]!;
            if (value is null)
            {
                holder.Remove(key);
            }
            else
            {
                holder[key] = value.DeepClone();
            }
        });
    }

    /// <summary>
    /// What a page or an option does (its <c>do</c>), set or taken out (null). Where nothing is given any more, the way for a party
    /// with no room (<c>ifNoRoom</c>) goes too: the game refuses one without an item to give or somebody to join. Where the party now sails
    /// to another land, its card ends there (<see cref="Sailing"/>).
    /// </summary>
    public static CardEdit SetEffects(JsonObject card, int page, int? option, JsonNode? value, IReadOnlyList<QuestName> quests, string label)
    {
        var edit = SetPart(card, page, option, "do", value, label);
        if (edit.Card is not { } changed || PageOf(changed, page) is not { } to)
        {
            return edit;
        }
        var holder = option is int o ? OptionOf(changed, page, o)! : to;
        var before = option is int was ? OptionOf(card, page, was)?["do"] : PageOf(card, page)?["do"];
        if (CardPhrases.Sails(before) != CardPhrases.Sails(value))
        {
            Sailing(holder, CardPhrases.Sails(value));
        }
        // an option may have the way for what its page gives, as the game reads it
        var pageGives = CardPhrases.NeedsRoom(to["do"], quests);
        if (!pageGives)
        {
            to.Remove("ifNoRoom");
            foreach (var choice in (to["options"] as JsonArray ?? []).OfType<JsonObject>().Where(o => !CardPhrases.NeedsRoom(o["do"], quests)))
            {
                choice.Remove("ifNoRoom");
            }
        }
        return edit;
    }

    // The way on of a page or a choice that now sails, or no longer does. The card belongs to the land that is left, so no page of it can
    // follow: the way it had is for when no ship sails, and in the land it comes to the party stands at the wharf until a card is picked
    private static void Sailing(JsonObject holder, bool on)
    {
        if (on && CardPhrases.Str(holder["next"]) is { } next && !int.TryParse(next, out _) && next != "arrival" && !next.Contains(':', StringComparison.Ordinal))
        {
            holder.Remove("next");
            holder["otherwise"] ??= next;
        }
        else if (!on && holder["otherwise"] is { } otherwise)
        {
            holder.Remove("otherwise");
            holder["next"] ??= otherwise.DeepClone();
        }
        if (!on)
        {
            holder["next"] ??= "previous";
        }
    }

    /// <summary>
    /// A test added to an option (<c>"test"</c>, its <c>otherwise</c> back where the party came from), or taken out with its
    /// <c>otherwise</c>: an option with a test goes on to <c>next</c> when it passes and to <c>otherwise</c> when it fails.
    /// </summary>
    public static CardEdit SetOptionTest(JsonObject card, int page, int option, bool on)
    {
        if (OptionOf(card, page, option) is null)
        {
            return CardEdit.No("The page has no such choice.");
        }
        var label = $"{(on ? "Test added to" : "Test taken out of")} choice {(option + 1).ToString(CultureInfo.InvariantCulture)} of page “{IdOf(card, page)}”";
        return Changed(card, label, c =>
        {
            var o = (JsonObject)((JsonArray)PagesOf(c)[page]!["options"]!)[option]!;
            if (on)
            {
                o["test"] = new JsonObject { ["skill"] = "Religion" };
                o["otherwise"] ??= "previous";
            }
            else
            {
                o.Remove("test");
                o.Remove("otherwise");
            }
        });
    }

    /// <summary>
    /// The whole page as written (developer mode's "As written" of a page): refused when it is not a JSON object. The game's check
    /// judges the rest.
    /// </summary>
    public static CardEdit ReplacePage(JsonObject card, int page, string json)
    {
        JsonObject written;
        try
        {
            if (KeptJson.Parse(json) is not JsonObject o)
            {
                return CardEdit.No("A page is written as a JSON object: { … }.");
            }
            written = o;
        }
        catch (System.Text.Json.JsonException e)
        {
            return CardEdit.No($"The page's text {e.Message}.");
        }
        if (PageOf(card, page) is null)
        {
            return CardEdit.No("The card has no such page.");
        }
        return Changed(card, $"Page “{IdOf(card, page)}” written by hand", c => PagesOf(c)[page] = written);
    }

    /// <summary>The kinds of page the graph's palette adds, in words (<see cref="AddPageOf"/>).</summary>
    public static readonly IReadOnlyList<(string Kind, string Words, string Tip)> PageKinds =
    [
        ("text", "Text", "A page of text: the player reads it, then the card goes on."),
        ("options", "Choices", "A page of text with choices to pick from."),
        ("if", "If…", "A page that asks a condition, no text: one way if it holds, else the other."),
        ("chance", "Chance", "A roll of the dice, no text: one way by chance, else the other."),
        ("test", "Test", "A skill or attribute test, no text: one way if it passes, else the other."),
        ("battle", "Battle", "A fight, then the page of its result: won, beaten (fled and gave up go to beaten unless set)."),
        ("dungeon", "Dungeon", "A castle or a mine of several floors, with your foes, treasure and an object to find, then the page of how the party came out."),
    ];

    /// <summary>
    /// Adds a page of kind <paramref name="kind"/> (<see cref="PageKinds"/>) at the end of the card, every way out leading back where
    /// the party came from, made so the game reads it (an "if" asks for night, a test Religion, a battle one group of the first
    /// enemy type, a dungeon a small castle of them). Returns the edit; its new page's id is the card's last.
    /// </summary>
    public static CardEdit AddPageOf(JsonObject card, string kind, string? firstEnemy = null)
    {
        var id = FreeId(card, kind is "text" or "options" ? "page" : kind);
        var page = kind switch
        {
            "options" => new JsonObject { ["id"] = id, ["text"] = PlaceholderText, ["options"] = new JsonArray(new JsonObject { ["text"] = PlaceholderOption, ["next"] = "previous" }) },
            "if" => new JsonObject { ["id"] = id, ["if"] = "night", ["next"] = "previous", ["otherwise"] = "previous" },
            "chance" => new JsonObject { ["id"] = id, ["chance"] = 50, ["next"] = "previous", ["otherwise"] = "previous" },
            "test" => new JsonObject { ["id"] = id, ["test"] = new JsonObject { ["skill"] = "Religion" }, ["next"] = "previous", ["otherwise"] = "previous" },
            "battle" => new JsonObject
            {
                ["id"] = id,
                ["battle"] = new JsonObject { ["foes"] = new JsonArray(new JsonObject { ["enemy"] = firstEnemy ?? "enemy:0", ["count"] = new JsonObject { ["from"] = 2, ["to"] = 3 } }) },
                ["won"] = "previous",
                ["beaten"] = "previous",
            },
            "dungeon" => new JsonObject
            {
                ["id"] = id,
                ["dungeon"] = DungeonForm.New(firstEnemy ?? "enemy:0"),
                ["won"] = "previous",
                ["fled"] = "previous",
                ["beaten"] = "previous",
            },
            _ => new JsonObject { ["id"] = id, ["text"] = PlaceholderText, ["next"] = "previous" },
        };
        return Changed(card, $"Added page “{id}”", c => PagesOf(c).Add(page));
    }

    /// <summary>Moves an option to place <paramref name="to"/> of the page's options (dragged in the form).</summary>
    public static CardEdit MoveOptionTo(JsonObject card, int page, int option, int to)
    {
        var count = (PageOf(card, page)?["options"] as JsonArray)?.Count ?? 0;
        if (option < 0 || option >= count || to < 0 || to >= count || to == option)
        {
            return CardEdit.No("The choice is already there.");
        }
        return Changed(card, $"Moved choice {(option + 1).ToString(CultureInfo.InvariantCulture)} of page “{IdOf(card, page)}” to place {(to + 1).ToString(CultureInfo.InvariantCulture)}",
            c => Move((JsonArray)PagesOf(c)[page]!["options"]!, option, to));
    }

    /// <summary>A page's text (a page of text or with options). Printable letters and line breaks only, as the game shows them.</summary>
    public static CardEdit SetText(JsonObject card, int page, string text)
    {
        text = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        if (TextProblem(text) is { } problem)
        {
            return CardEdit.No(problem);
        }
        if (PageOf(card, page) is not { } p || !(p.ContainsKey("text") || !Asks(p)))
        {
            return CardEdit.No("Only a page of text or with choices has a text.");
        }
        return Changed(card, $"Text of page “{IdOf(card, page)}”", c => PagesOf(c)[page]!["text"] = text);
    }

    /// <summary>Why a text cannot be shown by the game (letters outside printable ASCII, a lone $ at the end), or null.</summary>
    public static string? TextProblem(string text)
    {
        if (text.FirstOrDefault(ch => ch != '\n' && ch is < ' ' or > '~') is var bad && bad != default)
        {
            return $"The game shows only plain letters, digits and signs (printable ASCII) and line breaks; “{bad}” cannot be shown. "
                + "A translation may use its own letters.";
        }
        return null;
    }

    /// <summary>
    /// A page's id (letters, digits, - and _; unique in the card). The ways that led to the old id lead to the new one, so the card
    /// stays whole; a translation's keys follow the id (docs/MODS.md "Translating a mod").
    /// </summary>
    public static CardEdit RenamePage(JsonObject card, int page, string id)
    {
        id = id.Trim();
        if (!ValidId(id))
        {
            return CardEdit.No("A page's id is letters, digits, - and _ (as badge-seen), so it can be translated.");
        }
        var old = IdOf(card, page);
        if (old == id)
        {
            return CardEdit.No("The page already has that id.");
        }
        if (ModCard.Of(card).Page(id) is not null || id is "previous" or "original")
        {
            return CardEdit.No($"The card already has a page called “{id}”{(id is "previous" or "original" ? " (a word the game keeps for itself)" : "")}.");
        }
        return Changed(card, $"Page “{old}” renamed “{id}”", (old, id), c =>
        {
            PagesOf(c)[page]!["id"] = id;
            foreach (var holder in Holders(c))
            {
                foreach (var field in ModCard.PageExitFields)
                {
                    if (holder[field] is JsonValue v && v.TryGetValue<string>(out var to) && to == old)
                    {
                        holder[field] = id;
                    }
                }
            }
        });
    }

    /// <summary>
    /// The nearest id a page title can have so it can be translated: each run of signs a key cannot hold (a space, an apostrophe …)
    /// becomes one -, lower case, at most 40 characters, and one the card does not have yet (-2, -3 … added when it does).
    /// </summary>
    /// <param name="card">The card the page is in.</param>
    /// <param name="title">The title as typed (“No room”).</param>
    public static string SafeId(JsonObject card, string title)
    {
        var made = new System.Text.StringBuilder();
        foreach (var ch in title.Replace("'", "").Replace("’", ""))
        {
            made.Append(char.IsAsciiLetterOrDigit(ch) || ch is '_' ? char.ToLowerInvariant(ch) : '-');
        }
        var id = string.Join('-', made.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));
        id = id.Length == 0 ? "page" : id.Length > 40 ? id[..40].TrimEnd('-') : id;
        var free = id;
        var pages = ModCard.Of(card);
        for (var n = 2; pages.Page(free) is not null || free is "previous" or "original"; n++)
        {
            var tail = "-" + n.ToString(CultureInfo.InvariantCulture);
            free = (id.Length + tail.Length > 40 ? id[..(40 - tail.Length)] : id) + tail;
        }
        return free;
    }

    /// <summary>A page id the game and the translations read: letters, digits, - and _.</summary>
    public static bool ValidId(string id) => id.Length is > 0 and <= 40 && id.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_');

    /// <summary>
    /// Where a page leads under <paramref name="field"/> (<c>next</c>, <c>otherwise</c>, <c>won</c> …), or one of its options when
    /// <paramref name="option"/> is given. A page of text or with options never leads to itself (the player would be stuck).
    /// </summary>
    public static CardEdit SetTarget(JsonObject card, int page, int? option, string field, PageTarget target)
    {
        if (PageOf(card, page) is not { } p)
        {
            return CardEdit.No("The card has no such page.");
        }
        var holder = option is int o ? (p["options"] as JsonArray)?.ElementAtOrDefault(o) as JsonObject : p;
        if (holder is null)
        {
            return CardEdit.No("The page has no such choice.");
        }
        if (!(option is null ? ModCard.PageExitFields : ModCard.OptionExitFields).Contains(field))
        {
            return CardEdit.No($"“{field}” is not a way out.");
        }
        if (target.Kind == TargetKind.Missing)
        {
            return CardEdit.No("Choose where it leads.");
        }
        if (target.Kind == TargetKind.Page && ModCard.Of(card).Page(target.Page) is null)
        {
            return CardEdit.No($"The card has no page “{target.Page}”.");
        }
        if (target.Kind == TargetKind.Original && !ModCard.Of(card).Overrides)
        {
            return CardEdit.No("Only a card that replaces one of the game's cards can lead to the game's own card.");
        }
        // a game card by number must be one the game runs, or the map or the end (the mod check refuses any other: ModSet)
        if (target.Kind == TargetKind.Card && target.Card < CardWords.FirstNewCard && !CardWords.IsGameCardToLeadTo(target.Card))
        {
            return CardEdit.No($"The game has no card {target.Card.ToString(CultureInfo.InvariantCulture)} to lead to (docs/modding/CARD-NUMBERS.md lists them).");
        }
        var where = option is int n ? $"choice {(n + 1).ToString(CultureInfo.InvariantCulture)} of page “{IdOf(card, page)}”" : $"page “{IdOf(card, page)}”";
        return Changed(card, $"Where {where} leads ({field})", c =>
        {
            var to = option is int i ? (JsonObject)((JsonArray)PagesOf(c)[page]!["options"]!)[i]! : (JsonObject)PagesOf(c)[page]!;
            to[field] = target.ToJson();
        });
    }

    /// <summary>
    /// Adds a page after page <paramref name="after"/> (-1: at the start): a page of text, or with one option, that leads back where
    /// the party came from, with a fresh id. The pages that led on from <paramref name="after"/> are left as they were.
    /// </summary>
    public static CardEdit AddPage(JsonObject card, int after, bool withOptions)
    {
        var id = FreeId(card, "page");
        var page = withOptions
            ? new JsonObject { ["id"] = id, ["text"] = PlaceholderText, ["options"] = new JsonArray(new JsonObject { ["text"] = PlaceholderOption, ["next"] = "previous" }) }
            : new JsonObject { ["id"] = id, ["text"] = PlaceholderText, ["next"] = "previous" };
        return Changed(card, $"Added page “{id}”", c =>
        {
            var pages = PagesOf(c);
            pages.Insert(Math.Clamp(after + 1, 0, pages.Count), page);
        });
    }

    /// <summary>
    /// Takes a page out. Refused for the card's only page, and for a page other pages lead to (they would lead nowhere): those are
    /// named, to lead elsewhere first.
    /// </summary>
    public static CardEdit RemovePage(JsonObject card, int page)
    {
        var model = ModCard.Of(card);
        if (model.Pages.Count <= 1)
        {
            return CardEdit.No("A card keeps at least one page.");
        }
        if (page < 0 || page >= model.Pages.Count)
        {
            return CardEdit.No("The card has no such page.");
        }
        var id = model.Pages[page].Id;
        var from = model.LeadingTo(id).Where(p => p.Index != page).Select(p => $"“{p.Id}”").ToList();
        if (from.Count > 0)
        {
            return CardEdit.No($"Page{(from.Count == 1 ? "" : "s")} {string.Join(", ", from)} lead{(from.Count == 1 ? "s" : "")} to “{id}”: make "
                + $"{(from.Count == 1 ? "it" : "them")} lead elsewhere first.");
        }
        return Changed(card, $"Removed page “{id}”", c => PagesOf(c).RemoveAt(page));
    }

    /// <summary>
    /// Moves a page up (-1) or down (+1). The first page is where the card starts, so moving a page to the top or away from it
    /// changes where the card starts (the editor says so).
    /// </summary>
    public static CardEdit MovePage(JsonObject card, int page, int by)
    {
        var count = PagesOf(card)?.Count ?? 0;
        var to = page + by;
        if (page < 0 || page >= count || to < 0 || to >= count)
        {
            return CardEdit.No(by < 0 ? "The page is already the first." : "The page is already the last.");
        }
        return Changed(card, $"Moved page “{IdOf(card, page)}” {(by < 0 ? "up" : "down")}", c => Move(PagesOf(c), page, to));
    }

    /// <summary>
    /// Makes a page the card's first, the one the party is shown first (the board's green Start marker moves to it). The pages before
    /// it each move one place down; no way out of any page changes.
    /// </summary>
    public static CardEdit MakeFirst(JsonObject card, int page)
    {
        var count = PagesOf(card)?.Count ?? 0;
        if (page < 0 || page >= count)
        {
            return CardEdit.No("The card has no such page.");
        }
        return page == 0
            ? CardEdit.No("The card already starts at this page.")
            : Changed(card, $"Card now starts at page “{IdOf(card, page)}”", c => Move(PagesOf(c), page, 0));
    }

    // ---- options ----

    /// <summary>
    /// Adds an option at the end of a page's options (at most 20). A page of text becomes a page with options: its one way on
    /// (<c>next</c>) becomes the first option's.
    /// </summary>
    public static CardEdit AddOption(JsonObject card, int page)
    {
        if (PageOf(card, page) is not { } p || Asks(p))
        {
            return CardEdit.No("Only a page of text or with choices has choices.");
        }
        if (p["options"] is JsonArray { Count: >= MostOptions })
        {
            return CardEdit.No($"A page has at most {MostOptions} choices.");
        }
        return Changed(card, $"Added a choice to page “{IdOf(card, page)}”", c =>
        {
            var to = (JsonObject)PagesOf(c)[page]!;
            if (to["options"] is not JsonArray options)
            {
                // a page of text: its way on goes to the first option, and it gets the text a page with options needs
                var next = to["next"]?.DeepClone() ?? JsonValue.Create("previous");
                to.Remove("next");
                if (!to.ContainsKey("text"))
                {
                    to["text"] = PlaceholderText;
                }
                options = [];
                to["options"] = options;
                options.Add(new JsonObject { ["text"] = PlaceholderOption, ["next"] = next });
                return;
            }
            options.Add(new JsonObject { ["text"] = PlaceholderOption, ["next"] = "previous" });
        });
    }

    /// <summary>An option's line (printable letters; one line).</summary>
    public static CardEdit SetOptionText(JsonObject card, int page, int option, string text)
    {
        if (text.Contains('\n', StringComparison.Ordinal))
        {
            return CardEdit.No("A choice is one line: no line breaks.");
        }
        if (TextProblem(text) is { } problem)
        {
            return CardEdit.No(problem);
        }
        if (OptionOf(card, page, option) is null)
        {
            return CardEdit.No("The page has no such choice.");
        }
        return Changed(card, $"Choice {(option + 1).ToString(CultureInfo.InvariantCulture)} of page “{IdOf(card, page)}”",
            c => ((JsonObject)((JsonArray)PagesOf(c)[page]!["options"]!)[option]!)["text"] = text);
    }

    /// <summary>
    /// Takes an option out. The page's last option leaves a page of text that goes where that option went. Refused when only options
    /// with an <c>if</c> would be left (the party could be left with nothing to choose).
    /// </summary>
    public static CardEdit RemoveOption(JsonObject card, int page, int option)
    {
        if (PageOf(card, page)?["options"] is not JsonArray options || option < 0 || option >= options.Count)
        {
            return CardEdit.No("The page has no such choice.");
        }
        var left = options.Where((_, i) => i != option).OfType<JsonObject>().ToList();
        if (left.Count > 0 && left.All(o => o.ContainsKey("if")))
        {
            return CardEdit.No("Every choice left would have an “if”: keep at least one the party can always choose.");
        }
        return Changed(card, $"Removed choice {(option + 1).ToString(CultureInfo.InvariantCulture)} of page “{IdOf(card, page)}”", c =>
        {
            var to = (JsonObject)PagesOf(c)[page]!;
            var list = (JsonArray)to["options"]!;
            var removed = (JsonObject)list[option]!;
            list.RemoveAt(option);
            if (list.Count == 0)
            {
                to.Remove("options");
                to["next"] = removed["next"]?.DeepClone() ?? JsonValue.Create("previous");
            }
        });
    }

    /// <summary>Moves an option up (-1) or down (+1): the order the player sees them in.</summary>
    public static CardEdit MoveOption(JsonObject card, int page, int option, int by)
    {
        var count = (PageOf(card, page)?["options"] as JsonArray)?.Count ?? 0;
        var to = option + by;
        if (option < 0 || option >= count || to < 0 || to >= count)
        {
            return CardEdit.No(by < 0 ? "The choice is already the first." : "The choice is already the last.");
        }
        return Changed(card, $"Moved choice {(option + 1).ToString(CultureInfo.InvariantCulture)} of page “{IdOf(card, page)}” {(by < 0 ? "up" : "down")}",
            c => Move((JsonArray)PagesOf(c)[page]!["options"]!, option, to));
    }

    /// <summary>
    /// Makes a way lead into the city, as a card shown on arrival does: the gate's card by day (2) or by night (3). The hour is asked by
    /// an "if" page of its own; one the card has already is used again, so several ways share it.
    /// </summary>
    public static CardEdit LeadIntoTheCity(JsonObject card, int page, int? option, string field)
    {
        var gate = WayIn.Named("cityGate")!;
        var (day, night) = (gate.DayCard, gate.NightCard!.Value);
        var id = ModCard.Of(card).Pages.FirstOrDefault(p => p.Index != page && CardPhrases.Str(p.Json["if"]) == "night"
            && CardPhrases.Int(p.Json["next"]) == night && CardPhrases.Int(p.Json["otherwise"]) == day)?.Id;
        if (id is null)
        {
            id = ModCard.Of(card).Page("gate") is null ? "gate" : FreeId(card, "gate");
            var asks = new JsonObject { ["id"] = id, ["if"] = "night", ["next"] = night, ["otherwise"] = day };
            card = Changed(card, "", c => PagesOf(c).Add(asks)).Card!;
        }
        return SetTarget(card, page, option, field, new PageTarget(TargetKind.Page, Page: id));
    }

    /// <summary>The quests a page or a choice starts itself (its <c>do</c>, one object or a list).</summary>
    public static IEnumerable<string> StartsQuests(JsonNode? effects) =>
        Effects(effects).Select(e => CardPhrases.Str(e["startQuest"])).OfType<string>();

    /// <summary>
    /// Moves the start of a quest from a page's own <c>do</c>, which runs once its text was read, into every way that leads to the page
    /// (a choice, or the page of text before), so the page's text can name the quest's details. The start keeps its deadline and
    /// journal entry, and every other effect stays where it is. Refused, with the reason, where the move would change the story: nothing
    /// in the card leads to the page, the way comes from a page that can start nothing, or it could also lead elsewhere.
    /// </summary>
    public static CardEdit StartQuestBefore(JsonObject card, int page, string quest)
    {
        var model = ModCard.Of(card);
        if (model.Pages.ElementAtOrDefault(page) is not { } to || !StartsQuests(to.Effects).Contains(quest))
        {
            return CardEdit.No($"The page does not start the quest “{quest}”.");
        }
        if (page == 0)
        {
            return CardEdit.No($"The card starts with page “{to.Id}”: no choice comes before it. Put a page before it, or name the quest only on the next page.");
        }
        var before = Effects(to.Effects).TakeWhile(e => CardPhrases.Str(e["startQuest"]) != quest);
        if (before.Any(e => CardPhrases.Str(e["endQuest"]) == quest))
        {
            return CardEdit.No($"Page “{to.Id}” ends the quest “{quest}” before it starts it again: move both by hand.");
        }
        var ways = new List<(int Page, int? Option)>();
        foreach (var from in model.Pages.Where(p => p.Index != page))
        {
            foreach (var way in from.AllExits.Where(e => LeadsTo(e, to.Id)).Select(e => e.Option).Distinct())
            {
                var where = way is int n ? $"choice {(n + 1).ToString(CultureInfo.InvariantCulture)} of page “{from.Id}”" : $"page “{from.Id}”";
                if (way is null && from.Kind != PageKind.Text)
                {
                    return CardEdit.No($"The way to “{to.Id}” comes from {where}, which only chooses where to go and cannot start a quest: start it in the choice before that page.");
                }
                if (!(way is int o ? from.Options[o].Exits : from.Exits).All(e => LeadsTo(e, to.Id)))
                {
                    return CardEdit.No($"The way to “{to.Id}” comes from {where}, which can also lead elsewhere: the quest would start there too. Put a page of text between them, or start it by hand.");
                }
                ways.Add((from.Index, way));
            }
        }
        if (ways.Count == 0)
        {
            return CardEdit.No($"Nothing in the card leads to page “{to.Id}” yet.");
        }
        return Changed(card, $"Start of quest “{quest}” moved before page “{to.Id}”", c =>
        {
            var pages = PagesOf(c);
            var start = new JsonObject();
            var own = (JsonObject)pages[page]!;
            var effect = Effects(own["do"]).First(e => CardPhrases.Str(e["startQuest"]) == quest);
            foreach (var key in new[] { "startQuest", "expires", "entry" })
            {
                if (effect[key] is { } value)
                {
                    start[key] = value.DeepClone();
                    effect.Remove(key);
                }
            }
            if (effect.Count == 0)
            {
                if (own["do"] is JsonArray { Count: > 1 } list)
                {
                    list.Remove(effect);
                }
                else
                {
                    own.Remove("do");
                }
            }
            foreach (var (from, option) in ways)
            {
                var holder = option is int o ? (JsonObject)((JsonArray)pages[from]!["options"]!)[o]! : (JsonObject)pages[from]!;
                if (StartsQuests(holder["do"]).Contains(quest))
                {
                    continue;
                }
                switch (holder["do"])
                {
                    case null:
                        holder["do"] = start.DeepClone();
                        break;
                    case JsonArray list:
                        list.Add(start.DeepClone());
                        break;
                    case var one:
                        holder["do"] = new JsonArray(one.DeepClone(), start.DeepClone());
                        break;
                }
            }
        });
        static bool LeadsTo(PageExit exit, string id) => exit.Target.Kind == TargetKind.Page && exit.Target.Page == id;
    }

    // the objects of a "do": the one it is, or those of its list
    private static IEnumerable<JsonObject> Effects(JsonNode? effects) =>
        effects is JsonArray list ? list.OfType<JsonObject>() : effects is JsonObject one ? [one] : [];

    // ---- helpers ----

    // the card copied, the change made on the copy
    private static CardEdit Changed(JsonObject card, string label, Action<JsonObject> change) => Changed(card, label, null, change);

    // the same, for a page renamed (its place in the graph follows it)
    private static CardEdit Changed(JsonObject card, string label, (string From, string To)? renamed, Action<JsonObject> change)
    {
        var copy = (JsonObject)card.DeepClone();
        change(copy);
        return new CardEdit(copy, null, label, renamed);
    }

    private static JsonArray PagesOf(JsonObject card) => card["pages"] as JsonArray ?? [];

    private static JsonObject? PageOf(JsonObject card, int page) => PagesOf(card).ElementAtOrDefault(page) as JsonObject;

    private static JsonObject? OptionOf(JsonObject card, int page, int option) => (PageOf(card, page)?["options"] as JsonArray)?.ElementAtOrDefault(option) as JsonObject;

    private static string IdOf(JsonObject card, int page) => ModCard.Of(card).Pages.ElementAtOrDefault(page)?.Id ?? "?";

    private static string Number(JsonObject card) => ModCard.Of(card).Number.ToString(CultureInfo.InvariantCulture);

    // a page that only chooses where to go (no text of its own)
    private static bool Asks(JsonObject page) =>
        page.ContainsKey("if") || page.ContainsKey("test") || page.ContainsKey("chance") || page.ContainsKey("battle") || page.ContainsKey("dungeon") || page.ContainsKey("ifPreviousCard");

    // the pages and their options: every object that may hold a way out
    private static IEnumerable<JsonObject> Holders(JsonObject card)
    {
        foreach (var page in PagesOf(card).OfType<JsonObject>())
        {
            yield return page;
            if (page["options"] is JsonArray options)
            {
                foreach (var option in options.OfType<JsonObject>())
                {
                    yield return option;
                }
            }
        }
    }

    /// <summary>The first id <paramref name="stem"/>2, <paramref name="stem"/>3 … that no page of the card has (page ids from the game's defaults on).</summary>
    public static string FreeId(JsonObject card, string stem)
    {
        var model = ModCard.Of(card);
        for (var n = model.Pages.Count + 1; ; n++)
        {
            var id = stem + n.ToString(CultureInfo.InvariantCulture);
            if (model.Page(id) is null)
            {
                return id;
            }
        }
    }

    private static void Move(JsonArray list, int from, int to)
    {
        var item = list[from];
        list.RemoveAt(from);
        list.Insert(to, item);
    }
}
