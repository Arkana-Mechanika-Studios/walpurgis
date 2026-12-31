using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Simulation.Mods;
using Darklands.Workshop.Maps;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The card's head beyond its name (CARDS-2 and step 4): its editor-only title, and where the game shows it, changed from the card
/// itself: each line it has on a menu of the game (the place, by day or night, its words) and each encounter on the road (the
/// terrains as chips, the time, the weight, the days before it is met again), each spot on the map (CardEditorView.MapEvents.cs), each with its own Try; the cards of the mod that lead to
/// it are said. Each change is one step of the undo history and is written into mod.json's "attachments", "encounters" and "mapEvents" by Save.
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
        OpenBoxes.Keeps(box, Keep);
        return box;
    }

    // where the player finds the card, in a sentence with "Change…" to open the editor of its lines on the game's menus and its encounters
    //   on the road (each with its own Try); the cards that lead to it are said; Add a line ▾, Met on the road
    private StackPanel WhereShown(ModCard card)
    {
        var story = _project.Story;
        var lines = StoryWays.Lines(story, card.Number);
        var encounters = StoryWays.Encounters(story, card.Number);
        var spots = StoryWays.MapEvents(story, card.Number);
        var dates = StoryWays.Events(story, card.Number);
        var arrivals = StoryWays.Arrivals(story, card.Number);
        var others = ModCards.WhereShown(_project.Manifest(), _project.ModCardList, card.Number)
            .Where(s => s.StartsWith("Card ", StringComparison.Ordinal) || s.StartsWith("It replaces", StringComparison.Ordinal)).ToList();
        var count = lines.Count + encounters.Count + spots.Count + dates.Count + arrivals.Count + others.Count;
        // a card nothing leads to: open, to offer the ways
        var open = _whereOpen || count == 0;
        var toggle = Small(open ? "Done" : "Change…", open ? "Folds the lines, encounters, spots on the map and dates away." : "Shows the card's lines on the game's menus, its encounters on the road, its spots on the map and its dates, to change them, add more or try them.", () =>
        {
            _whereOpen = !open;
            Refresh();
        }, count > 0);
        toggle.BorderBrush = B(WorkshopTheme.Line2);
        toggle.BorderThickness = new Thickness(1);
        toggle.HorizontalAlignment = HorizontalAlignment.Left;
        var body = new StackPanel { Spacing = 4 };
        var all = new StackPanel { Spacing = 8, Children = { Words(CardWords.FoundSentence(_project.Manifest(), _project.ModCardList, card.Number, _project.PlaceOnMaps), 12.5, count == 0 ? WorkshopTheme.Warn : WorkshopTheme.Muted), toggle } };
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
        foreach (var (index, spot) in spots)
        {
            body.Children.Add(MapEventPhrase(card, index, spot));
        }
        foreach (var (index, date) in dates)
        {
            body.Children.Add(EventPhrase(index, date));
        }
        foreach (var (index, arrival) in arrivals)
        {
            body.Children.Add(ArrivalPhrase(index, arrival));
        }
        foreach (var sentence in others)
        {
            body.Children.Add(Words("• " + sentence, 13));
        }
        if (lines.Count + encounters.Count + spots.Count + dates.Count + arrivals.Count > 0)
        {
            // what the ▶ Trys start with: the choices of "Try from this page" (rough spot S1 of the 1.3 tutorial)
            body.Children.Add(Words(TryChoicesWords(), 12.5, WorkshopTheme.Helper));
        }
        if (card.Number >= CardWords.FirstNewCard)
        {
            var addLine = PlacePick.Opens(DropButton("A line on a menu", "plus"), "Adds a line to one of the game's menus (the city gate, the market, a castle …) that leads to this card: pick the place.",
                null, at => AddLine(card.Number, at));
            var addEncounter = Small("+ Met on the road", "Makes the party meet this card on the travel map (on roads by day, weight 1, to change).",
                () => EditStory(s => StoryWays.AddEncounter(s, card.Number)));
            var adds = new WrapPanel { Orientation = Orientation.Horizontal, Children = { Spaced(addLine), Spaced(addEncounter), Spaced(AddMapEventButton(card.Number)), Spaced(AddEventButton(card.Number)) } };
            if (_names.Maps.Count > 0)
            {
                adds.Children.Add(Spaced(AddArrivalButton(card.Number)));
            }
            body.Children.Add(adds);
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
        var words = HandedIn();
        var refused = _project.EditStory(edit, Current?.Number);
        _refused = refused ?? words;
        Changed?.Invoke();
        Refresh();
        return refused;
    }

    // a button with words between an icon and the arrow of a list that opens under it
    private static Button DropButton(string words, string? icon = null)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        if (icon is not null)
        {
            content.Children.Add(WorkshopIcons.Make(icon, 13));
        }
        content.Children.Add(new TextBlock { Text = words, VerticalAlignment = VerticalAlignment.Center });
        content.Children.Add(WorkshopIcons.Make("chevron-down", 12));
        var button = WorkshopTheme.Outline(content);
        button.Padding = new Thickness(10, 3);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        return button;
    }

    // the lines whose menu is folded away or shown by hand (by their place in the list); a card's only line shows its menu at once
    private readonly Dictionary<int, bool> _menuShown = [];

    /// <summary>Shows or folds the picture of the menu of line <paramref name="index"/> (its button, and the tests).</summary>
    internal void ShowMenuOf(int index, bool shown)
    {
        _menuShown[index] = shown;
        Refresh();
    }

    // the menu the line is on, as the player sees it with the line at its end, under a button that shows or folds it
    private StackPanel MenuPreview(int index, MenuPlace place, string when, string text, bool shown)
    {
        var night = when == "night";
        var panel = new StackPanel { Spacing = 4, Margin = new Thickness(18, 0, 0, 2) };
        var toggle = Small(shown ? "Hide the menu" : "Show the menu", shown ? "Folds the picture of the menu away." : "Draws the game's menu there as the player sees it, with your line at the end.",
            () => ShowMenuOf(index, !shown));
        toggle.HorizontalAlignment = HorizontalAlignment.Left;
        panel.Children.Add(toggle);
        if (shown)
        {
            var (image, words) = _preview.DrawMenu(night ? place.Night : place.Day, text, _names.Quests);
            if (image is not null)
            {
                panel.Children.Add(new Image { Source = Bitmap(image), Width = image.Width * 1.4, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left });
            }
            panel.Children.Add(Words(words, 12, WorkshopTheme.Helper));
        }
        return panel;
    }

    // "A line on the menu of [the city gate ▾] [by day ▾]: [words]"  ▶ ✕, what to know about the place, the menu drawn, "Only if…"
    private Control LinePhrase(ModCard card, int index, JsonObject line)
    {
        var at = CardPhrases.Str(line["at"]) ?? "cityGate";
        var place = MenuPlaces.Of(at);
        var times = MenuPlaces.Times(WayIn.Named(at));
        var when = CardPhrases.Str(line["when"]) ?? "any";
        // "any" at a place with one time only means that time
        when = times.Any(t => t.When == when) ? when : times[0].When;
        TextBox? words = null;
        List<HelpPiece> pieces =
        [
            new HelpWords("A line on the menu of"),
            new PhrasePlace("at", at),
            new HelpChoice("when", [.. times.Select(t => new HelpOption(t.When, t.Words))], when),
            new HelpWords(":"),
            new PhraseText("text", CardPhrases.Str(line["text"]) ?? "", "The line as the player reads it on the menu: one line of plain letters, digits and signs, at most 120. Press Enter.", 360, box => words = box),
        ];
        var phrase = Phrase(pieces, (field, value) => EditStory(s => StoryWays.SetLine(s, index, field, CardPhrases.Str(value) ?? "")),
            PhraseTools(("▶", "Try: saves, checks and starts the game at this place, where the line shows with the game's own, with the values, quests and items picked in Try from this page.", () => TryLine(at, when == "night")),
                ("✕", "Takes the line out of the menu. Ctrl+Z puts it back.", () => EditStory(s => StoryWays.RemoveLine(s, index)))));
        var whole = new StackPanel { Spacing = 4, Children = { phrase } };
        if (words is not null)
        {
            whole.Children.Add(WordsUsed(words, null));
            // the box keeps the keyboard and is kept when it is left, as when its words are typed
            if (FoldedQuestWords(words, atOnce: false) is { } offered)
            {
                whole.Children.Add(offered);
            }
        }
        if (place is not null)
        {
            if (MenuPlaces.NoteOf(place, when) is { } note)
            {
                var said = Words(note, 12, WorkshopTheme.Helper);
                said.Margin = new Thickness(18, 0, 0, 0);
                whole.Children.Add(said);
            }
            var shown = _menuShown.TryGetValue(index, out var chosen) ? chosen : StoryWays.Lines(_project.Story, card.Number).Count == 1;
            whole.Children.Add(MenuPreview(index, place, when, CardPhrases.Str(line["text"]) ?? "", shown));
        }
        whole.Children.Add(StoryCondition("attachments", index, line["if"]));
        return whole;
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

    /// <summary>
    /// The condition of the mod's new place <paramref name="key"/> (its <c>if</c>) as the same phrases, for the Places page
    /// (RecordsView.NewPlaces); <paramref name="after"/> is called after a change, with why it was refused or null.
    /// </summary>
    internal Control PlaceCondition(string key, Action<string?> after)
    {
        _names = _project.PhraseNames();
        JsonNode? Now() => ((_project.Story["places"] as JsonObject)?[key] as JsonObject)?["if"];
        var holder = new ConditionHolder(Now, (value, _) =>
        {
            var refused = SetPlaceCondition(key, value);
            after(refused);
            return refused;
        }, false, "Adds a condition: the place is on the map only while every one holds.");
        return Now() is null ? AddConditionButton(holder, "Only if…") : ConditionEditor(holder);
    }

    /// <summary>
    /// A condition of the page of maps as the same phrases: when its ships sail, when a card is shown on coming to a place of it.
    /// </summary>
    internal Control ConditionOf(ConditionAsked asked)
    {
        _names = _project.PhraseNames();
        var holder = new ConditionHolder(asked.Now, (value, _) =>
        {
            var refused = asked.Write(value);
            // the card open here may show the same condition
            Refresh();
            return refused;
        }, false, asked.Tip)
        {
            Refuse = asked.Say,
        };
        return asked.Now() is null ? AddConditionButton(holder, asked.Add) : ConditionEditor(holder);
    }

    /// <summary>
    /// Sets the condition of the mod's new place <paramref name="key"/> (its phrases on the Places page, and the tests). The card open in this
    /// editor has nothing to do with it: where its saved games wake is left as it is.
    /// </summary>
    internal string? SetPlaceCondition(string key, JsonNode? value)
    {
        var refused = _project.EditStory(s => PlaceEdits.Set(s, key, "if", value));
        Changed?.Invoke();
        Refresh();
        return refused;
    }

    // the condition of a line, an encounter … as the mod holds it now
    private JsonNode? StoryConditionNow(string key, int index) => ((_project.Story[key] as JsonArray)?.ElementAtOrDefault(index) as JsonObject)?["if"];

    // a line's or an encounter's own condition as phrases (CARDS-5), the page's condition editor reused; without one, "Only if…". In a mod
    // with a map the lands it counts in stand above as chips, and are left out of the phrases
    private Control StoryCondition(string key, int index, JsonNode? condition)
    {
        if (LandChips(key, index, condition) is not { } chips)
        {
            return StoryPhrases(key, index, condition, value => EditStory(s => StoryWays.SetCondition(s, key, index, value)));
        }
        var (lands, rest) = StoryWays.LandsOf(condition, _names.Maps);
        if (lands.Count == 0)
        {
            return new StackPanel { Spacing = 2, Children = { chips, StoryPhrases(key, index, condition, value => EditStory(s => StoryWays.SetCondition(s, key, index, value))) } };
        }
        string? Write(JsonNode? value) => StoryWays.WithLands(value, lands) is var whole && whole.Refused is { } why ? why : EditStory(s => StoryWays.SetCondition(s, key, index, whole.Value));
        var whole = new StackPanel { Spacing = 2, Children = { chips, StoryPhrases(key, index, rest, Write, landsApart: true) } };
        foreach (var (place, land) in StoryWays.LandsMissing(rest, lands, _names.Maps))
        {
            whole.Children.Add(LandToAdd(key, index, place, land));
        }
        return whole;
    }

    // "Isleham is in The Northland, where this does not count: it could never come up there." with a button that adds the land
    private Control LandToAdd(string key, int index, string place, string land)
    {
        var name = land == PlaceLand.Home ? PlaceLand.HomeName : _names.Maps.First(m => m.Id == land).Name;
        var row = new WrapPanel { Margin = new Thickness(18, 0, 0, 4) };
        row.Children.Add(new TextBlock
        {
            Text = $"{ShortPlace(place)} is in {name}, where this does not count yet, so it never comes up there. ", FontSize = 12.5, Foreground = B(WorkshopTheme.Warn),
            TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
        });
        row.Children.Add(Small($"+ Count in {name} too", "Adds this land to those it counts in, above. Ctrl+Z takes it back.", () => SwitchLand(key, index, land)));
        return row;
    }

    // a place's name without its kind: "Isleham"
    private string ShortPlace(string place) => _project.SpotNamed(place) is var (_, spot) ? spot.Name
        : _names.StatePlaces.FirstOrDefault(p => p.Value == place)?.Words ?? place;

    private Control StoryPhrases(string key, int index, JsonNode? condition, Func<JsonNode?, string?> write, bool landsApart = false)
    {
        var holder = new ConditionHolder(
            // (the lands stand beside the phrases, not among them)
            () => StoryConditionNow(key, index) is var now && landsApart ? StoryWays.LandsOf(now, _names.Maps).Rest : now,
            (value, _) => write(value), false,
            key switch
            {
                "encounters" => "Adds a condition: the party meets the card on the road only while every one holds.",
                "mapEvents" => "Adds a condition: the card comes up at the spot, and its mark is shown, only while every one holds.",
                "arrivals" => "Adds a condition: the card is shown on coming to the place only while every one holds; else the next card of the place, or the place itself.",
                "events" => "Adds a condition: the card starts on its date only while every one holds; else it waits, as long as it may still come.",
                _ => "Adds a condition: the line shows on the menu only while every one holds.",
            })
        {
            LandsApart = landsApart,
        };
        var indent = new Thickness(18, 0, 0, 4);
        if (condition is null)
        {
            var add = AddConditionButton(holder, "Only if…");
            add.Margin = indent;
            return add;
        }
        return new StackPanel { Spacing = 2, Margin = indent, Children = { Label(key switch { "encounters" => "Met only", "mapEvents" => "Comes up only", "events" => "Starts only", _ => "Shown only" }), ConditionEditor(holder) } };
    }

    // a line's Try: the game's card of the place, in the Try's city or the nearest place that has it, by day or night (the Records page's way-in Try)
    internal void TryLine(string at, bool night)
    {
        if (Tryer is not { } start || WayIn.All.FirstOrDefault(w => w.Name == at) is not { } way)
        {
            _refused = "The game cannot be started from here.";
            Refresh();
            return;
        }
        var card = night && way.NightCard is { } n ? n : way.DayCard;
        // a line only one place shows is tried there
        var line = _card is { } shown ? StoryWays.Lines(_project.Story, shown).Select(l => l.Line).FirstOrDefault(l => CardPhrases.Str(l["at"]) == at) : null;
        _refused = Said(start(() =>
        {
            var there = _project.StartFor(line?["if"], TryStarts, _tryCity, MenuPlaces.Of(at));
            return WithTryChoices(RecordsTry.On(there, _project, RecordsTry.WayIn(card, there.Place, night, _project.Id)), there.Place, _card);
        }));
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
        // an encounter only one city's country has is tried there, one that counts on a map there
        var there = _project.StartForOne([.. StoryWays.Encounters(_project.Story, card).Select(e => e.Encounter["if"])], TryStarts, _tryCity);
        _refused = Said(start(() => WithTryChoices(RecordsTry.On(there, _project, RecordsTry.Encounter(card, there.Place, night, _project.Id)), there.Place, card)));
        Changed?.Invoke();
        Refresh();
    }

    // what a Try said, kept over the form only when it did not start
    private static string? Said(string said) => said.StartsWith("The game starts", StringComparison.Ordinal) ? null : said;
}
