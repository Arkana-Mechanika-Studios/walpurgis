using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The card editor's phrases (CARDS-1): a page's or an option's conditions, effects, test, chance and battle as sentences with their
/// names in lists and their numbers in boxes, as the saints' help is edited ("If [the party's money] [is at least] [50]
/// [groschen]"; "Add an effect ▾" by kind). Each change is one step of the undo history and goes through the game's check, which
/// marks the page when the card would be refused; a change the phrase itself cannot write is said under it.
/// </summary>
internal sealed partial class CardEditorView
{
    // the names the phrases choose from, read again at each refresh (the mod's new things, state and quests may have changed)
    private PhraseNames _names = PhraseNames.None;

    // the inline "a new value…" or "a new quest…" form, open under the phrases of this holder ("page:3", "option:3:1"), or null
    private (string Holder, string What)? _declaring;

    /// <summary>The names the phrases show (the tests).</summary>
    internal PhraseNames Names => _names;

    // ---- the pieces of a sentence ----

    // a sentence: its words, lists and boxes in a row that wraps; a change goes through set, its refusal is said under the row
    private Control Phrase(IReadOnlyList<HelpPiece> pieces, Func<string, JsonNode?, string?> set, Control? tools = null)
    {
        var why = Words("", 12.5, WorkshopTheme.Bad);
        why.IsVisible = false;
        string? Set(string field, JsonNode? value)
        {
            var refused = set(field, value);
            // a refusal stays on the row; an edit made draws the form again
            why.Text = refused ?? "";
            why.IsVisible = refused is not null;
            return refused;
        }
        var sentence = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var piece in pieces)
        {
            foreach (var control in PieceControls(piece, Set))
            {
                control.Margin = new Thickness(0, 2, 6, 2);
                control.VerticalAlignment = VerticalAlignment.Center;
                sentence.Children.Add(control);
            }
        }
        var row = new DockPanel();
        if (tools is not null)
        {
            DockPanel.SetDock(tools, Dock.Right);
            row.Children.Add(tools);
        }
        row.Children.Add(sentence);
        return new StackPanel { Spacing = 1, Children = { row, why } };
    }

    // what the "Open" link beside a list goes by: a companion is named by an id that says of itself nothing of what it is
    private static string LinkWord(HelpChoice choice) => choice.Field is "joinParty" or "leaveParty" ? CompanionWord + choice.Selected : choice.Selected;

    // the controls of one piece: words, a list, a number box, two boxes for a range, a box of words
    private IEnumerable<Control> PieceControls(HelpPiece piece, Func<string, JsonNode?, string?> set)
    {
        switch (piece)
        {
            case HelpWords words:
                yield return new TextBlock { Text = words.Text, FontSize = 13.5 };
                break;
            case HelpChoice { Options.Count: > LongList } longChoice:
                // a long list (the game's items, saints, enemy types): searchable, the mod's own first, nothing chosen for the modder
                //   (one more place of a city state, "and also …", says that instead: nothing need be picked)
                var none = longChoice.Field.StartsWith(CardPhrases.PlaceField, StringComparison.Ordinal) ? longChoice.Options.FirstOrDefault(o => o.Value.Length == 0) : null;
                yield return WithOpenLink(new SearchPick(longChoice.Options, longChoice.Selected, none?.Words ?? PromptFor(longChoice.Field),
                    value => Dispatch(() => set(longChoice.Field, JsonValue.Create(value))), optional: none is not null), LinkWord(longChoice));
                break;
            case HelpChoice choice:
                var list = new ComboBox { ItemsSource = choice.Options.Select(o => o.Words).ToList(), MaxDropDownHeight = 420, MinWidth = 70, FontSize = 13, Padding = new Thickness(8, 2) };
                list.SelectedIndex = choice.Options.ToList().FindIndex(o => o.Value == choice.Selected);
                ToolTip.SetTip(list, "Pick from the list: the change is kept at once (Ctrl+Z takes it back).");
                list.SelectionChanged += (_, _) =>
                {
                    if (list.SelectedIndex >= 0 && choice.Options[list.SelectedIndex].Value != choice.Selected)
                    {
                        var value = choice.Options[list.SelectedIndex].Value;
                        // (a voyage's town that has no code gets one, and is named by the code alone)
                        Dispatch(() => _ = PlaceLand.CodelessOf(value) is null ? set(choice.Field, JsonValue.Create(value))
                            : _project.WithCode(value, town => set(choice.Field, JsonValue.Create(town.Split(':')[^1]))));
                    }
                };
                yield return WithOpenLink(list, LinkWord(choice));
                break;
            case PhraseSpot spot:
                yield return WithOpenLink(new PlaceChoice(spot, Places,
                    value => Dispatch(() => _project.WithCode(value, place => set(spot.Field, JsonValue.Create(place))))), spot.Selected);
                break;
            case HelpNumber number:
                yield return NumberBox(number.Value, number.Limit, n => set(number.Field, JsonValue.Create(n)));
                break;
            case HelpRange range:
                TextBox? least = null, most = null;
                string? Apply(int _)
                {
                    if (!TryInt(least!.Text, out var a) || !TryInt(most!.Text, out var b))
                    {
                        return "Type a whole number in each box.";
                    }
                    return set(range.Field, new JsonArray(a, b));
                }
                least = NumberBox(range.Least, range.Limit, Apply);
                most = NumberBox(range.Most, range.Limit, Apply);
                yield return least;
                yield return new TextBlock { Text = "to", FontSize = 13.5 };
                yield return most;
                break;
            case PhrasePlace place:
                yield return PlacePick.Opens(DropButton(CardWords.WayWords(place.Way)), "The place whose menu the line is on: click to pick another.", place.Way,
                    way => Dispatch(() => set(place.Field, JsonValue.Create(way))));
                break;
            case PhraseText text:
                var box = new TextBox { Text = text.Value, Width = text.Width, FontFamily = Mono, FontSize = 12.5, Padding = new Thickness(6, 3) };
                ToolTip.SetTip(box, text.Tip);
                var last = text.Value;
                void Keep()
                {
                    if (box.Text is { } now && now != last)
                    {
                        last = now;
                        set(text.Field, JsonValue.Create(now.Trim()));
                    }
                }
                OpenBoxes.Keeps(box, Keep);
                text.Made?.Invoke(box);
                yield return box;
                break;
        }
    }

    // the lands a place of a phrase is picked on
    private PlaceMaps? _places;

    /// <summary>The lands as the page's places are picked on them: the game's with the mod's own places on it, and the mod's maps.</summary>
    internal PlaceMaps Places => _places ??= new PlaceMaps(land => land == PlaceLand.Home
        ? MapGround.Of(SpotGame(), name => OwnMapPicture.FileOf(_project.Folder, _project.Id, name))
        : _project.GroundOf(land), _project.NumberOf);

    /// <summary>A list longer than this many names is picked from in a searchable panel (<see cref="SearchPick"/>), not a plain drop-down.</summary>
    internal const int LongList = 30;

    // what a long list's button says while nothing is picked, by the field it fills ("giveItem" → "Choose an item…")
    private static string PromptFor(string field) =>
        field.Contains("item", StringComparison.OrdinalIgnoreCase) ? "Choose an item…"
        : field.Contains("saint", StringComparison.OrdinalIgnoreCase) || field == "feast" ? "Choose a saint…"
        : field.Contains("formula", StringComparison.OrdinalIgnoreCase) ? "Choose a formula…"
        : field.Contains("enemy", StringComparison.OrdinalIgnoreCase) ? "Choose an enemy type…"
        : "Choose…";

    // a box for a whole number, its limits in its tip: kept on Enter or on leaving it, red while what it holds was refused
    private static TextBox NumberBox(int value, (int Least, int Most)? limit, Func<int, string?> apply)
    {
        var box = new TextBox { Text = Num(value), Width = 58, Padding = new Thickness(6, 3), FontSize = 13.5, HorizontalContentAlignment = HorizontalAlignment.Center };
        ToolTip.SetTip(box, limit is { } l ? $"A whole number, {Num(l.Least)} to {Num(l.Most)}. Press Enter." : "A whole number. Press Enter.");
        var last = box.Text;
        var cue = EnterCue.Attach(box, () => last);
        void Apply()
        {
            if (box.Text == last)
            {
                return;
            }
            if (!TryInt(box.Text, out var n) || limit is { } lim && (n < lim.Least || n > lim.Most) || apply(n) is not null)
            {
                box.BorderBrush = B(WorkshopTheme.Bad);
                return;
            }
            last = box.Text;
            cue();
        }
        OpenBoxes.Keeps(box, Apply);
        return box;
    }

    private static bool TryInt(string? text, out int n) => int.TryParse((text ?? "").Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n);

    // ↑ ↓ ✕ beside a phrase (each with its tip; greyed with the same tip when it cannot be used)
    private static StackPanel PhraseTools(params (string Words, string Tip, Action? Click)[] tools)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
        foreach (var (words, tip, click) in tools)
        {
            row.Children.Add(Small(words, tip, () => click?.Invoke(), click is not null));
        }
        return row;
    }

    // ---- where a phrase is: a page, or an option of it ----

    // the words of a holder for the history's labels: "page “shrine”", "choice 2 of page “shrine”"
    private static string HolderWords(ModPage page, int? option) =>
        option is int o ? $"choice {Num(o + 1)} of page “{page.Id}”" : $"page “{page.Id}”";

    // the JSON of a page's key, or of one of its options', as the page was when the drawer was drawn: what a phrase shows
    private static JsonNode? PartOf(ModPage page, int? option, string key) => option is int o ? page.Options.ElementAtOrDefault(o)?.Json[key] : page.Json[key];

    // the same as the card holds it now: what a click changes. A number typed is kept as its box is left, by the press of the click, while
    // the drawer that hears the click is still the one drawn before
    private JsonNode? PartNow(ModPage page, int? option, string key) =>
        Current?.Pages.ElementAtOrDefault(page.Index) is { } now ? PartOf(now, option, key) : null;

    // a key of the page, or of the option, set: one step of the history
    private string? SetPart(ModPage page, int? option, string key, JsonNode? value, string label)
    {
        var index = page.Index;
        return Edit(c => CardEdits.SetPart(c, index, option, key, value, label));
    }

    // ---- conditions ----

    /// <summary>
    /// Where a condition is kept and how it is written back: what it is at the moment, a writer of the new <c>if</c> (null takes it out;
    /// returns why it was refused, or null), whether it must keep a clause (an if page's question), and the words of its "Add" button's tip.
    /// </summary>
    private sealed record ConditionHolder(Func<JsonNode?> Now, Func<JsonNode?, string, string?> Write, bool Required, string AddTip)
    {
        // the lands are chosen beside it, so no condition on the land is offered
        public bool LandsApart { get; init; }

        // says why a clause cannot be begun, on a page other than this editor's; null: this editor says it over the card
        public Action<string>? Refuse { get; init; }
    }

    // a page's or an option's "if"
    private ConditionHolder HolderOf(ModPage page, int? option) => new(
        () => PartNow(page, option, "if"),
        (value, label) => value is null && option is null
            ? "An if page asks at least one thing."
            : SetPart(page, option, "if", value, label + HolderWords(page, option)),
        option is null,
        option is null
            ? "Adds a condition: the page goes one way when every one holds, else the other."
            : "Adds a condition: the choice is shown only while every one holds.");

    /// <summary>
    /// The phrases of a condition (an option's "Shown only if", an if page's question): each clause a sentence with ✕, then "Add a
    /// condition ▾". An if page keeps at least one clause.
    /// </summary>
    private Control ConditionEditor(ModPage page, int? option) => ConditionEditor(HolderOf(page, option));

    /// <summary>The phrases of any condition (a page's, an option's, a menu line's, an encounter's: CARDS-5), as above.</summary>
    private Control ConditionEditor(ConditionHolder holder)
    {
        var condition = holder.Now();
        var clauses = CardPhrases.Clauses(condition);
        var list = new StackPanel { Spacing = 4 };
        var shown = clauses.Where(c => CardPhrases.Str(c["kind"]) != "comment").ToList();
        var last = holder.Required && shown.Count == 1;
        for (var i = 0; i < clauses.Count; i++)
        {
            if (CardPhrases.Str(clauses[i]["kind"]) == "comment")
            {
                continue;
            }
            var at = i;
            var first = shown.IndexOf(clauses[i]) == 0;
            var remove = last ? null : new Action(() => WriteClauses(holder, now => [.. now.Where((_, k) => k != at)], "Condition taken out of "));
            list.Children.Add(Phrase(CardPhrases.ClausePieces(clauses[i], first, _names),
                (field, value) => WriteClauses(holder, now => CardPhrases.ChangeClause(now, at, field, value), "Condition of "),
                PhraseTools(("✕", last
                    ? "An if page asks at least one thing: to ask nothing, make the pages that lead here lead on instead, and remove it."
                    : "Takes this condition out. Ctrl+Z puts it back.", remove))));
        }
        if (condition is JsonValue v && v.TryGetValue<string>(out _) && clauses.Any(c => CardPhrases.Str(c["kind"]) == "money"))
        {
            list.Children.Add(Words("Written as a formula: a choice the party cannot pay for is left out, not shown greyed.", 12, WorkshopTheme.Helper));
        }
        list.Children.Add(AddConditionButton(holder, shown.Count == 0 ? "Add a condition" : "And…"));
        return list;
    }

    // "Add a condition ▾" of a page or an option
    private Button AddConditionButton(ModPage page, int? option, string words) => AddConditionButton(HolderOf(page, option), words);

    // "Add a condition ▾": the kinds of clause; one picked is added after the others
    private Button AddConditionButton(ConditionHolder holder, string words) => AddMenuButton(words, holder.AddTip,
        CardPhrases.KindsFor(_names).Where(k => !holder.LandsApart || k.Kind != CardPhrases.LandClause).Select(k => (Group: "", k.Kind, k.Words)).ToList(), kind =>
        {
            if (CardPhrases.NewClause(kind, _names, out var refused) is not { } clause)
            {
                if (holder.Refuse is { } say)
                {
                    say(refused ?? "");
                    return;
                }
                _refused = refused;
                Refresh();
                return;
            }
            WriteClauses(holder, now => [.. now, clause], "Condition added to ");
        });

    // the clauses as they are now, changed and written back as the holder's "if"
    private static string? WriteClauses(ConditionHolder holder, Func<List<JsonObject>, List<JsonObject>> change, string label)
    {
        var written = CardPhrases.WriteCondition(change(CardPhrases.Clauses(holder.Now())));
        return written.Refused ?? holder.Write(written.Value, label);
    }

    // ---- effects ----

    /// <summary>The phrases of a "do" (a page's "When it shows", an option's "When chosen"): each effect with ↑ ↓ ✕, then "Add an effect ▾".</summary>
    private Control EffectsEditor(ModPage page, int? option)
    {
        var effects = PartOf(page, option, "do");
        var rows = CardPhrases.Rows(effects);
        var list = new StackPanel { Spacing = 4 };
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var at = i;
            // (the effects may say another number by the time of a click; each stands where it stood)
            string? Write(Func<JsonNode?, EffectRow, PhraseChange> change, string label) =>
                WriteEffects(page, option, now => CardPhrases.Rows(now).ElementAtOrDefault(at) is { } mine ? change(now, mine) : new(now, null), label);
            list.Children.Add(Phrase(CardPhrases.EffectPieces(effects, row, _names),
                (field, value) => Write((now, mine) => CardPhrases.ChangeEffect(now, mine, field, value, _names), "Effect of "),
                PhraseTools(
                    ("↑", "Moves this effect up: the game does them in order.", at > 0 ? () => Write((now, mine) => CardPhrases.MoveEffect(now, mine, at - 1), "Effects moved, ") : null),
                    ("↓", "Moves this effect down: the game does them in order.", at < rows.Count - 1 ? () => Write((now, mine) => CardPhrases.MoveEffect(now, mine, at + 1), "Effects moved, ") : null),
                    ("✕", "Takes this effect out. Ctrl+Z puts it back.", () => Write(CardPhrases.RemoveEffect, "Effect taken out of ")))));
            if (row.Key == "joinParty" && CardPhrases.Objects(effects)[row.Object] is var joins && CardPhrases.Str(joins["joinParty"]) is { Length: > 0 } name
                && _names.Companions.All(c => c.Value != name))
            {
                list.Children.Add(DescribeCompanion(name, () =>
                    CardPhrases.Objects(PartNow(page, option, "do")).ElementAtOrDefault(row.Object) is { } now && CardPhrases.Str(now["joinParty"]) is { Length: > 0 } named
                        ? (named, CardPhrases.Str(now["shortName"])) : null));
            }
        }
        if (rows.Count == 0)
        {
            list.Children.Add(Words(option is null ? "Nothing happens besides what the page shows." : "Nothing happens besides where it leads.", 13, WorkshopTheme.Helper));
        }
        if (NoRoomWay(page, option) is { } noRoom)
        {
            list.Children.Add(noRoom);
        }
        list.Children.Add(AddEffectButton(page, option));
        if (Declaring(page, option) is { } form)
        {
            list.Children.Add(form);
        }
        return list;
    }

    // under somebody who joins by a name alone, a man as able as the game's own: the button that makes a companion of the mod of him or her,
    // with a form for all the rest. The cards that name him go by the companion from then on, all in one step
    private Button DescribeCompanion(string shown, Func<(string Name, string? ShortName)?> now)
    {
        var button = Small("Say more: woman or man, age, looks, skills…",
            "Makes this one a companion of the mod, whom every card can name, and opens the form that says who he or she is (Story › Quests and state).", () =>
            {
                // (a name typed just before the click is the one that counts)
                var (name, shortName) = now() ?? (shown, null);
                var id = "";
                List<Func<string?>> changes = [() => _project.EditStory(s => CompanionEdits.Add(s, name, shortName, out id))];
                changes.AddRange(_project.ModCardList.Select(c => c.Number).ToList().Select(number => (Func<string?>)(() =>
                    _project.EditCard(number, card => new CardEdit(CompanionEdits.NamedById(card, name, id), null, "")))));
                _refused = _project.Together($"Companion “{name}”", changes);
                Changed?.Invoke();
                Refresh();
                if (_refused is null)
                {
                    OpenPlace?.Invoke(new ProblemPlace(ShellPart.StateKey, Field: CompanionWord + id));
                }
            });
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.Foreground = B(WorkshopTheme.Accent);
        return button;
    }

    // the holder's key for "a new value…" (a page, or an option of it)
    private static string HolderKey(ModPage page, int? option) => option is int o ? $"option:{Num(page.Index)}:{Num(o)}" : $"page:{Num(page.Index)}";

    // the form of "a new value…" or "a new quest…" when it is open under this holder, or null
    private Control? Declaring(ModPage page, int? option) =>
        _declaring is not { } declaring || declaring.Holder != HolderKey(page, option) ? null : declaring.What == "~newLater" ? LaterForm(page, option) : DeclareForm(declaring.What);

    // "Add an effect ▾": the kinds of effect by group, with "a new value…" and "a new quest…" to declare one first
    private Button AddEffectButton(ModPage page, int? option)
    {
        // (a voyage ends the card: only a choice without a test, or a page that only leads on, can order one)
        var maySail = option is int o ? page.Options.ElementAtOrDefault(o) is { HasTest: false } : page.Kind == PageKind.Text;
        var kinds = CardPhrases.EffectKinds.Where(k => maySail || k.Key != "sail").ToList();
        kinds.Add(("The mod's state", "~newValue", "A new value of the mod's state…"));
        kinds.Add(("Quests", "~newQuest", "A new quest of the mod…"));
        kinds.Add((CardPhrases.LaterGroup, "~newLater", "Another card comes some days later…"));
        return AddMenuButton("Add an effect", "Adds something the page or choice does: money, time, items, the members, saints, standing, the mod's state, quests, a card that comes later, a sound.", kinds, key =>
        {
            // the first card to come later is chosen in the form, as is one more
            if (key is "~newValue" or "~newQuest" or "~newLater")
            {
                _declaring = (HolderKey(page, option), key);
                Refresh();
                return;
            }
            WriteEffects(page, option, now => CardPhrases.AddEffect(now, key, _names), "Effect added to ");
        });
    }

    // the "do" as it is now, changed and written back (a refusal said over the form)
    private string? WriteEffects(ModPage page, int? option, Func<JsonNode?, PhraseChange> changed, string label)
    {
        var change = changed(PartNow(page, option, "do"));
        if (change.Refused is { } refused)
        {
            _refused = refused;
            Refresh();
            return refused;
        }
        var index = page.Index;
        return Edit(c => CardEdits.SetEffects(c, index, option, change.Value, _names.Quests, label + HolderWords(page, option)));
    }

    // "A new value…" / "A new quest…": its name (and a value's kind), made in the mod's declarations at once (one step of the history)
    private Control DeclareForm(string what)
    {
        var name = new TextBox { Width = 160, Watermark = what == "~newValue" ? "visits" : "pilgrimage", FontFamily = Mono };
        ToolTip.SetTip(name, "A letter, then letters and digits (at most 32): the name mod.json and the expressions use.");
        var kind = new ComboBox { ItemsSource = new[] { "yes or no (a flag)", "a number (a counter)", "a day (a date)" }, SelectedIndex = 0, IsVisible = what == "~newValue" };
        ToolTip.SetTip(kind, "A flag is yes or no; a counter a whole number; a date a day, as today gives it.");
        var place = Tips.Give(new CheckBox { Content = "one for each place", IsVisible = what == "~newValue" });
        ToolTip.SetTip(place, "Kept for each city or place (a shrine visited here), not once for the whole game.");
        var make = WorkshopTheme.Outline(new TextBlock { Text = what == "~newValue" ? "Make the value" : "Make the quest" });
        make.Click += (_, _) =>
        {
            var refused = what == "~newValue"
                ? _project.EditStory(s => StoryWays.NewStateValue(s, name.Text ?? "", kind.SelectedIndex switch { 1 => "counter", 2 => "date", _ => "flag" }, place.IsChecked == true))
                : _project.EditStory(s => StoryWays.NewQuest(s, name.Text ?? ""));
            _refused = refused;
            if (refused is null)
            {
                _declaring = null;
            }
            Changed?.Invoke();
            Refresh();
        };
        Tips.Set(make, what == "~newValue"
            ? "Declares the value in mod.json's \"state\": the phrases can then set it and ask it."
            : "Declares the quest in mod.json's \"quests\" with a title and a journal entry to write (Story › Quests and state shows them).");
        var cancel = Small("Cancel", "Closes this without making anything.", () =>
        {
            _declaring = null;
            Refresh();
        });
        return DeclareBox(Words(what == "~newValue" ? "New value" : "New quest", 13), name, kind, place, make, cancel);
    }

    // the frame of a small form that opens under the phrases
    private static Border DeclareBox(params Control[] parts)
    {
        var row = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var part in parts)
        {
            part.Margin = new Thickness(0, 0, 8, 0);
            part.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(part);
        }
        return new Border
        {
            Background = B(WorkshopTheme.Raised),
            BorderBrush = B(WorkshopTheme.Line2),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8),
            Child = row,
        };
    }

    // ---- a test, a chance, a battle, the card before ----

    // a test's sentence (a test page's, or an option's)
    private Control TestEditor(ModPage page, int? option)
    {
        var test = PartOf(page, option, "test");
        return Phrase(CardPhrases.TestPieces(test), (field, value) =>
            SetPart(page, option, "test", CardPhrases.ChangeTest(PartNow(page, option, "test"), field, value), "Test of " + HolderWords(page, option)));
    }

    // a chance page's "[50] in 100"
    private Control ChanceEditor(ModPage page)
    {
        if (page.Json["chance"] is JsonValue v && v.TryGetValue<string>(out var formula))
        {
            return Phrase([new HelpWords("Goes on"), new PhraseText("chance", formula, "An expression that gives the chance in 100. Press Enter."), new HelpWords("in 100")],
                (_, value) => SetPart(page, null, "chance", value, $"Chance of page “{page.Id}”"));
        }
        return Phrase([new HelpWords("Goes on by chance"), new HelpNumber("chance", CardPhrases.Int(page.Json["chance"]) ?? 50, (1, 99)), new HelpWords("in 100, else the other way")],
            (_, value) => SetPart(page, null, "chance", value, $"Chance of page “{page.Id}”"));
    }

    // the card before a "where from" page: its numbers
    private Control PreviousCardEditor(ModPage page)
    {
        var numbers = page.Json["ifPreviousCard"] switch
        {
            JsonArray a => string.Join(", ", a.Select(CardPhrases.Str)),
            var one => CardPhrases.Str(one) ?? "",
        };
        return Phrase([new HelpWords("Goes on if the card before was one of"),
            new PhraseText("ifPreviousCard", numbers, "The cards' numbers, as 2, 3 (the city gate by day and by night). Press Enter.", 140)],
            (_, value) =>
            {
                var parts = (CardPhrases.Str(value) ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                var read = parts.Select(p => int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? (int?)n : null).ToList();
                if (read.Count == 0 || read.Any(n => n is null))
                {
                    return "Type the cards' numbers, as 2, 3.";
                }
                JsonNode list = read.Count == 1 ? JsonValue.Create(read[0]!.Value) : new JsonArray([.. read.Select(n => (JsonNode)JsonValue.Create(n!.Value))]);
                return SetPart(page, null, "ifPreviousCard", list, $"Cards before page “{page.Id}”");
            });
    }

    // a battle: its field, its groups of foes (each with ✕), "Add foes"
    private Control BattleEditor(ModPage page)
    {
        var battle = page.Json["battle"] as JsonObject ?? [];
        var list = new StackPanel { Spacing = 4 };
        string? SetBattle(Action<JsonObject> change, string label)
        {
            var changed = PartNow(page, null, "battle")?.DeepClone() as JsonObject ?? [];
            change(changed);
            return SetPart(page, null, "battle", changed, $"{label} of page “{page.Id}”");
        }
        list.Children.Add(Phrase(CardPhrases.BattleFieldPieces(battle), (_, value) => SetBattle(changed =>
        {
            var word = CardPhrases.Str(value) ?? "road";
            changed["field"] = int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : word;
            if (word == "road")
            {
                changed.Remove("field");
            }
        }, "Field of the battle")));
        var foes = battle["foes"] as JsonArray ?? [];
        for (var i = 0; i < foes.Count; i++)
        {
            if (foes[i] is not JsonObject foe)
            {
                continue;
            }
            var at = i;
            list.Children.Add(Phrase(CardPhrases.FoePieces(foe, _names), (field, value) => SetBattle(changed =>
            {
                var groups = (JsonArray)changed["foes"]!;
                groups[at] = CardPhrases.ChangeFoe((JsonObject)groups[at]!, field, value);
            }, "Foes"), PhraseTools(("✕", foes.Count > 1 ? "Takes this group of foes out." : "A battle has at least one group of foes.", foes.Count > 1
                ? () => SetBattle(changed => ((JsonArray)changed["foes"]!).RemoveAt(at), "Foes taken out") : null))));
        }
        var add = Small("+ Add foes", foes.Count < 3 ? "Adds a group of foes (at most three; eight foes in all)." : "A battle has at most three groups of foes.", () =>
            SetBattle(changed => ((JsonArray)(changed["foes"] ??= new JsonArray()))
                .Add(new JsonObject { ["enemy"] = _names.Enemies.FirstOrDefault()?.Value ?? "enemy:0", ["count"] = 2 }), "Foes added"), foes.Count < 3);
        add.HorizontalAlignment = HorizontalAlignment.Left;
        list.Children.Add(add);
        return list;
    }

    // ---- "Add … ▾" ----

    // a button that opens a menu of kinds (in groups, each a sub-menu when there are groups); a kind picked is added
    private static Button AddMenuButton(string words, string tip, IReadOnlyList<(string Group, string Key, string Words)> kinds, Action<string> add)
    {
        var menu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        MenuItem Item((string Group, string Key, string Words) kind)
        {
            var item = Tips.Set(new MenuItem { Header = kind.Words }, $"Adds: {kind.Words.TrimEnd('…').ToLowerInvariant()}.");
            item.Click += (_, _) => add(kind.Key);
            return item;
        }
        foreach (var group in kinds.GroupBy(k => k.Group))
        {
            if (group.Key.Length == 0)
            {
                foreach (var kind in group)
                {
                    menu.Items.Add(Item(kind));
                }
                continue;
            }
            var sub = Tips.Set(new MenuItem { Header = group.Key }, $"The effects of the kind: {group.Key.ToLowerInvariant()}.");
            foreach (var kind in group)
            {
                sub.Items.Add(Item(kind));
            }
            menu.Items.Add(sub);
        }
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children =
            {
                WorkshopIcons.Make("plus", 13),
                new TextBlock { Text = words, VerticalAlignment = VerticalAlignment.Center },
                WorkshopIcons.Make("chevron-down", 12),
            },
        };
        var button = Tips.Set(WorkshopTheme.Outline(content), tip);
        button.Padding = new Thickness(10, 3);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.Flyout = menu;
        return button;
    }
}
