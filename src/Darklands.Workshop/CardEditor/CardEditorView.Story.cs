using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Simulation.Mods;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The card's head beyond its name (CARDS-2 and step 4): its editor-only title, and where the game shows it, changed from the card
/// itself: each line it has on a menu of the game (the place, by day or night, its words) and each encounter on the road (the
/// terrains as chips, the time, the weight, the days before it is met again), each with its own Try; the cards of the mod that lead to
/// it are said. Each change is one step of the undo history and is written into mod.json's "attachments" and "encounters" by Save.
/// </summary>
internal sealed partial class CardEditorView
{
    // "Where the game shows it" is open (closed, as it starts, the head says it in a line: the graph keeps its room)
    private bool _whereOpen;

    /// <summary>Opens or folds "Where the game shows it" (the tests; the head's Change… and Done).</summary>
    internal void ShowWhere(bool open)
    {
        _whereOpen = open;
        Refresh();
    }

    // the title: the Workshop's own name for the card, never read by the game (mod.json's "title")
    private Control TitleField(ModCard card)
    {
        var box = new TextBox
        {
            Text = card.Title ?? "",
            Watermark = "A title, for you only: " + card.FirstWords(40),
            MaxLength = CardEdits.LongestTitle,
            FontSize = 15,
            MinWidth = 320,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        ToolTip.SetTip(box, "The card's title in the Workshop: the list, the graph and the copy-from view show it. The game never reads it (mod.json's \"title\"); empty, the card's first words are shown. Press Enter.");
        var last = box.Text;
        void Keep()
        {
            if ((box.Text ?? "").Trim() != last)
            {
                last = (box.Text ?? "").Trim();
                var text = last;
                Edit(c => CardEdits.SetTitle(c, text), quiet: true);
            }
        }
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                Keep();
            }
        };
        box.LostFocus += (_, _) => Keep();
        return box;
    }

    // where the player finds the card, in a sentence with "Change…" to open the editor of its lines on the game's menus and its encounters
    //   on the road (each with its own Try); the cards that lead to it are said; Add a line ▾, Met on the road
    private Control WhereShown(ModCard card)
    {
        var story = _project.Story;
        var lines = StoryWays.Lines(story, card.Number);
        var encounters = StoryWays.Encounters(story, card.Number);
        var others = ModCards.WhereShown(_project.Manifest(), _project.ModCardList, card.Number)
            .Where(s => s.StartsWith("Card ", StringComparison.Ordinal) || s.StartsWith("It replaces", StringComparison.Ordinal)).ToList();
        var count = lines.Count + encounters.Count + others.Count;
        // a card nothing leads to: open, to offer the ways
        var open = _whereOpen || count == 0;
        var toggle = Small(open ? "Done" : "Change…", open ? "Folds the lines and encounters away." : "Shows the card's lines on the game's menus and its encounters on the road, to change them, add more or try them.", () =>
        {
            _whereOpen = !open;
            Refresh();
        }, count > 0);
        toggle.BorderBrush = B(WorkshopTheme.Line2);
        toggle.BorderThickness = new Thickness(1);
        toggle.HorizontalAlignment = HorizontalAlignment.Left;
        var body = new StackPanel { Spacing = 4 };
        var all = new StackPanel { Spacing = 8, Children = { Words(CardWords.FoundSentence(_project.Manifest(), _project.ModCardList, card.Number), 12.5, count == 0 ? WorkshopTheme.Warn : WorkshopTheme.Muted), toggle } };
        if (!open)
        {
            return all;
        }
        all.Children.Add(body);
        foreach (var (index, line) in lines)
        {
            body.Children.Add(LinePhrase(card, index, line));
        }
        foreach (var (index, encounter) in encounters)
        {
            body.Children.Add(EncounterPhrase(card, index, encounter));
        }
        foreach (var sentence in others)
        {
            body.Children.Add(Words("• " + sentence, 13));
        }
        if (lines.Count + encounters.Count > 0)
        {
            // what the ▶ Trys start with: the choices of "Try from this page" (rough spot S1 of the 1.3 tutorial)
            body.Children.Add(Words(TryChoicesWords(), 12.5, WorkshopTheme.Helper));
        }
        if (card.Number >= CardWords.FirstNewCard)
        {
            var places = WayIn.All.Select(w => (Group: "", Key: w.Name, Words: Capital(CardWords.WayWords(w.Name)))).ToList();
            var addLine = AddMenuButton("A line on a menu", "Adds a line to one of the game's menus (the city gate, the inn …) that leads to this card.", places,
                at => AddLine(card.Number, at));
            var addEncounter = Small("+ Met on the road", "Makes the party meet this card on the travel map (on roads by day, weight 1, to change).",
                () => EditStory(s => StoryWays.AddEncounter(s, card.Number)));
            body.Children.Add(new WrapPanel { Orientation = Orientation.Horizontal, Children = { Spaced(addLine), Spaced(addEncounter) } });
        }
        return all;
    }

    // an edit of the mod's lines, encounters, state or quests: one step of the history
    /// <summary>Adds a line on the game's menu <paramref name="at"/> that leads to card <paramref name="card"/>: the button's own path, so the card's saved-game place follows it.</summary>
    private string? AddLine(int card, string at) => EditStory(s => StoryWays.AddLine(s, card, at));

    /// <summary>What the "A line on a menu" button does for the open card (the tests).</summary>
    internal string? AddLineForTests(string at) => AddLine(Current!.Number, at);

    private string? EditStory(Func<JsonObject, StoryEdit> edit)
    {
        _refused = _project.EditStory(edit, Current?.Number);
        Changed?.Invoke();
        Refresh();
        return _refused;
    }

    // "A line on the menu of [the city gate ▾] [by day ▾]: [words]"  ▶ ✕
    private Control LinePhrase(ModCard card, int index, JsonObject line)
    {
        var at = CardPhrases.Str(line["at"]) ?? "cityGate";
        var way = WayIn.All.FirstOrDefault(w => w.Name == at);
        var when = CardPhrases.Str(line["when"]) ?? "any";
        List<HelpPiece> pieces =
        [
            new HelpWords("A line on the menu of"),
            new HelpChoice("at", [.. WayIn.All.Select(w => new HelpOption(w.Name, CardWords.WayWords(w.Name)))], at),
            new HelpChoice("when", way?.NightCard is null ? [new HelpOption("day", "by day and night")] : [new("day", "by day"), new("night", "by night"), new("any", "at any time")], when),
            new HelpWords(":"),
            new PhraseText("text", CardPhrases.Str(line["text"]) ?? "", "The line as the player reads it on the menu: one line of plain letters, digits and signs, at most 120. Press Enter.", 420),
        ];
        var phrase = Phrase(pieces, (field, value) => EditStory(s => StoryWays.SetLine(s, index, field, CardPhrases.Str(value) ?? "")),
            PhraseTools(("▶", "Try: saves, checks and starts the game at this place, where the line shows with the game's own, with the values, quests and items picked in Try from this page.", () => TryLine(at, when == "night")),
                ("✕", "Takes the line out of the menu. Ctrl+Z puts it back.", () => EditStory(s => StoryWays.RemoveLine(s, index)))));
        return new StackPanel { Spacing = 2, Children = { phrase, StoryCondition("attachments", index, line["if"]) } };
    }

    // "Met on the road on [road] [forest] … [by day ▾], weight [1], not again for [0] days"  ▶ ✕
    private Control EncounterPhrase(ModCard card, int index, JsonObject encounter)
    {
        var terrains = (encounter["terrain"] as JsonArray ?? []).Select(CardPhrases.Str).ToList();
        var chips = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var (word, words) in StoryWays.Terrains)
        {
            var on = terrains.Contains(word);
            var chip = new Avalonia.Controls.Primitives.ToggleButton
            {
                Content = words,
                IsChecked = on,
                Padding = new Thickness(8, 2),
                Margin = new Thickness(0, 0, 3, 3),
                CornerRadius = new CornerRadius(10),
                FontSize = 12.5,
                Background = on ? B(WorkshopTheme.AccentSoft) : Brushes.Transparent,
            };
            var chosen = word;
            chip.Click += (_, _) => Dispatch(() => EditStory(s => StoryWays.SetEncounter(s, index, "~terrain", JsonValue.Create(chosen))));
            chips.Children.Add(Tips.Set(chip, on ? $"Met on {words}: click to leave it out (at least one terrain stays)." : $"Not met on {words}: click to meet it there too."));
        }
        var when = CardPhrases.Str(encounter["when"]) ?? "any";
        List<HelpPiece> pieces =
        [
            new HelpChoice("when", [new("day", "by day"), new("night", "by night"), new("any", "at any time")], when),
            new HelpWords(", weight"),
            new HelpNumber("weight", CardPhrases.Int(encounter["weight"]) ?? 1, (1, 30)),
            new HelpWords("; once met, not again for"),
            new HelpNumber("notAgainDays", CardPhrases.Int(encounter["notAgainDays"]) ?? 0, (0, 365)),
            new HelpWords("days"),
        ];
        var phrase = Phrase(pieces, (field, value) => EditStory(s => StoryWays.SetEncounter(s, index, field, value)),
            PhraseTools(("▶", "Try: saves, checks and starts the game on this card as if just met on the road, by the encounter's time, with the values, quests and items picked in Try from this page.", () => TryEncounter(card.Number, when == "night")),
                ("✕", "Takes the encounter out. Ctrl+Z puts it back.", () => EditStory(s => StoryWays.RemoveEncounter(s, index)))));
        return new StackPanel { Spacing = 2, Children = { Words("Met on the travel map on", 13.5), chips, phrase, StoryCondition("encounters", index, encounter["if"]) } };
    }

    // a line's or an encounter's own condition as phrases (CARDS-5), the page's condition editor reused; without one, "Only if…"
    private Control StoryCondition(string key, int index, JsonNode? condition)
    {
        var holder = new ConditionHolder(condition, (value, _) => EditStory(s => StoryWays.SetCondition(s, key, index, value)), false,
            key == "encounters"
                ? "Adds a condition: the party meets the card on the road only while every one holds."
                : "Adds a condition: the line shows on the menu only while every one holds.");
        var indent = new Thickness(18, 0, 0, 4);
        if (condition is null)
        {
            var add = AddConditionButton(holder, "Only if…");
            add.Margin = indent;
            return add;
        }
        return new StackPanel { Spacing = 2, Margin = indent, Children = { Label(key == "encounters" ? "Met only" : "Shown only"), ConditionEditor(holder) } };
    }

    // a line's Try:the game's card of the place, in the Try's city, by day or night (the Records page's way-in Try)
    internal void TryLine(string at, bool night)
    {
        if (Tryer is not { } start || WayIn.All.FirstOrDefault(w => w.Name == at) is not { } way)
        {
            _refused = "The game cannot be started from here.";
            Refresh();
            return;
        }
        var card = night && way.NightCard is { } n ? n : way.DayCard;
        _refused = Said(start(() => WithTryChoices(RecordsTry.WayIn(card, _tryCity, night, _project.Id))));
        Changed?.Invoke();
        Refresh();
    }

    // an encounter's Try: the card as just met on the road near the Try's city
    internal void TryEncounter(int card, bool night)
    {
        if (Tryer is not { } start)
        {
            _refused = "The game cannot be started from here.";
            Refresh();
            return;
        }
        _refused = Said(start(() => WithTryChoices(RecordsTry.Encounter(card, _tryCity, night, _project.Id))));
        Changed?.Invoke();
        Refresh();
    }

    // what a Try said, kept over the form only when it did not start
    private static string? Said(string said) => said.StartsWith("The game starts", StringComparison.Ordinal) ? null : said;
}
