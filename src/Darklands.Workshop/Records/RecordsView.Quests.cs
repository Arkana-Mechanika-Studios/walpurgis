using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Content.Records;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's "State and quests" (release 1.3 V6): what the mod remembers in a saved game. Its declared values and quests
/// (each quest's title and journal entries, what its cards do with it, the check's notes); the quests and values of the games played
/// with Try, read from their companion files; and a Try that starts the game on one of the mod's cards with a quest already where
/// the modder chooses (active with days left, past its deadline, done or failed), its destination drawn or chosen. The player reads the
/// quests on the game's quest screen (Alt-J, docs/QUESTS.md). Each quest's form is in RecordsView.QuestForm.cs.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsView
{
    /// <summary>Whether the page shows the mod's state and quests rather than a record (the tests).</summary>
    internal bool StateShown { get; private set; }

    /// <summary>The saves folder "State and quests" reads (the Try folder's; the tests set their own).</summary>
    internal string SavesFolder { get; set; } = Path.Combine(RecordsTry.Folder, "saves");

    /// <summary>Shows the mod's state and quests in place of a record (the tests and the sidebar's Quests and state).</summary>
    internal void ShowModState()
    {
        if (Project is not { } project)
        {
            return;
        }
        StateShown = true;
        _redraw = ShowModState;
        _listColumn.IsVisible = false;
        var (state, quests, cards) = project.Declared();
        var page = new StackPanel();
        page.Children.Add(new TextBlock { Text = "Quests and state", FontSize = 24, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
        page.Children.Add(Words("What the mod remembers in a saved game, kept in the save's companion file (never in the .SAV): its declared values "
            + "and its quests. The player reads the quests on the game's quest screen (Alt-J).", 12, WorkshopTheme.Muted));
        page.Children.Add(Rule());
        var uses = project.CardUses();
        var notes = project.CardNotes();
        page.Children.Add(QuestsPanel(project, quests, uses, notes));
        page.Children.Add(CompanionsPanel(project, uses));
        page.Children.Add(ValuesPanel(state, uses, notes));
        page.Children.Add(EncountersPanel(project.Encounters()));
        page.Children.Add(MapEventsPanel(project));
        page.Children.Add(EventsPanel(project));
        page.Children.Add(AttachmentsPanel(project.Attachments()));
        page.Children.Add(SavedPanel(project, quests));
        if (cards.Count > 0)
        {
            page.Children.Add(QuestTryPanel(state, quests, cards));
        }
        _detail.Content = page;
    }

    /// <summary>
    /// Shows what the mod's cards do on the road and at the gates (the sidebar's "On the road and at gates"): the encounters it
    /// adds to the map and the cards it attaches to the game's places, as State and quests lists them too.
    /// </summary>
    internal void ShowRoad()
    {
        if (Project is not { } project)
        {
            return;
        }
        StateShown = true;
        _redraw = ShowRoad;
        _listColumn.IsVisible = false;
        _detail.Content = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = Shell.ShellPart.RoadTitle, FontSize = 24, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 4) },
                Shell.ShellUi.Explained("Where the mod's cards come up: met on the road, at spots on the map, on a date, and at the gates of the game's places.",
                    "This page lists them as the game reads them. You add one in the card editor: open the card, then Card settings › Where the player finds it."),
                GuideLinks(),
                EncountersPanel(project.Encounters()),
                MapEventsPanel(project),
                EventsPanel(project),
                AttachmentsPanel(project.Attachments()),
            },
        };
    }

    // what the state or road page being shown draws it again with (after an undo or a redo changed what it shows)
    private Action? _redraw;

    private readonly ClickWatch _clicks;

    /// <summary>Draws the Quests and state page, or the road page, again as the mod stands (after an undo or a redo).</summary>
    internal void Redraw()
    {
        // (while a mouse button is held down the page waits until the click is done)
        if (StateShown && !_clicks.Waits())
        {
            _redraw?.Invoke();
        }
    }

    // each quest: its form as the mod holds it (edited here: one step of the history a change; one form open, the others folded),
    //   the card lines that start, move or end it as saved, and the check's notes
    private Control QuestsPanel(RecordsProject project, IReadOnlyList<QuestDeclaration> saved, IReadOnlyList<string> uses, IReadOnlyList<RecordFinding> notes)
    {
        var body = new StackPanel { Spacing = 12 };
        var quests = StoryWays.QuestDetails(project.Story);
        var why = new TextBlock { FontSize = 12, Foreground = B(WorkshopTheme.Bad), TextWrapping = TextWrapping.Wrap, IsVisible = false };
        if (quests.Count == 0)
        {
            body.Children.Add(None("The mod has no quests. Make one in the card editor: add an effect “Move a quest's journal on”, then “A new quest…”. Its title and journal are written here."));
        }
        // one form is open at a time: the quest clicked last, at first the first one
        var open = _openQuest ?? quests.FirstOrDefault()?.Id;
        var declared = project.StoryQuests();
        foreach (var quest in quests)
        {
            var one = QuestForm(project, quest, quest.Id == open, why, declared);
            var marker = $"quest \"{quest.Id}\"";
            foreach (var line in uses.Where(u => u.Contains(marker, StringComparison.Ordinal) && !u.StartsWith("quest:", StringComparison.Ordinal)))
            {
                one.Children.Add(Words(line, 11.5, WorkshopTheme.Muted));
            }
            foreach (var note in notes.Where(n => n.Where.StartsWith(marker, StringComparison.Ordinal)))
            {
                one.Children.Add(Words("Note: " + (note.Where.Length > marker.Length ? note.Where[(marker.Length + 2)..] + " " : "") + note.Message, 11.5, WorkshopTheme.Warn));
            }
            body.Children.Add(one);
        }
        body.Children.Add(why);
        return Panel("Quests", body, Counted.Of(quests.Count, "quest"));
    }

    // a box for a quest's title or a journal entry: applied on Enter or leaving it; a refusal is said under the quests in red
    private TextBox QuestBox(string text, string tip, double width, TextBlock why, Func<string, string?> apply, string kept)
    {
        var box = new TextBox { Text = text, Width = width, Padding = new Thickness(6, 3), TextWrapping = TextWrapping.Wrap, AcceptsReturn = false };
        ToolTip.SetTip(box, tip);
        // a placeholder is shown as one: amber, until the maker writes the words
        box.Foreground = B(StoryWays.IsPlaceholderQuestText(text) ? WorkshopTheme.Warn : WorkshopTheme.Text);
        box.VerticalContentAlignment = VerticalAlignment.Center;
        EnterCue.Attach(box, () => kept);
        var last = kept;
        void Apply()
        {
            // once for each text: Enter draws the page again, which takes the keyboard from this box and would keep the same text twice
            if (box.Text == last)
            {
                return;
            }
            last = box.Text ?? "";
            Change(apply(last), why);
        }
        box.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                Apply();
                e.Handled = true;
            }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        box.LostFocus += (_, _) => Apply();
        return box;
    }

    // after an edit on a story page: a refusal is said in red; a change tells the shell (the undo, the dirty mark) and draws the page again
    private void Change(string? refused, TextBlock why)
    {
        why.Text = refused ?? "";
        why.IsVisible = refused is not null;
        if (refused is null)
        {
            ModHasChanged();
            Redraw();
        }
    }

    // each declared value: its name, kind and scope, and the check's notes on it
    private static Control ValuesPanel(IReadOnlyList<StateValue> state, IReadOnlyList<string> uses, IReadOnlyList<RecordFinding> notes)
    {
        var body = new StackPanel { Spacing = 3 };
        if (state.Count == 0)
        {
            body.Children.Add(None("The mod declares no values (mod.json's \"state\")."));
        }
        foreach (var value in state)
        {
            var count = uses.Count(u => u.Contains($"state.{value.Name}", StringComparison.Ordinal));
            body.Children.Add(Field(value.Name, Words($"a {value.KindWord}{(value.PerPlace ? " per place" : " for the whole game")}; {Counted.Of(count, "card line sets or reads it", "card lines set or read it")}", 12)));
            foreach (var note in notes.Where(n => n.Where == $"state \"{value.Name}\""))
            {
                body.Children.Add(Words("Note: " + note.Message, 11.5, WorkshopTheme.Warn));
            }
        }
        return Panel("Values", body, Counted.Of(state.Count, "value"));
    }

    // the games played with Try: for each save that holds some of the mod's state, its quests (status, dates, journal) and values
    private Control SavedPanel(RecordsProject project, IReadOnlyList<QuestDeclaration> quests)
    {
        var body = new StackPanel { Spacing = 10 };
        var saved = SavedModState.Read(SavesFolder, project.Id);
        body.Children.Add(Words($"From the saved games of Try ({SavesFolder}). Save a game while trying the mod, then press State and quests again.", 11.5, WorkshopTheme.Muted));
        if (saved.Count == 0)
        {
            body.Children.Add(None("No saved game there holds anything of the mod yet."));
        }
        foreach (var save in saved)
        {
            var one = new StackPanel { Spacing = 3 };
            one.Children.Add(Row(Words(save.Save, 13), Words(save.Comment, 12, WorkshopTheme.Muted), Words(SavedModState.Words(save.Date), 12, WorkshopTheme.Faint)));
            foreach (var line in SavedOnMaps(project, save.Maps))
            {
                one.Children.Add(line);
            }
            foreach (var quest in save.Quests)
            {
                var declared = quests.FirstOrDefault(q => q.Id == quest.Id);
                var lines = new StackPanel { Spacing = 2 };
                var now = Core.ModStates.HourNumber(save.Date);
                var when = $"started {SavedModState.FromSave(quest.StartHour, now)}"
                    + (quest.DeadlineHour is { } d ? $", deadline {SavedModState.FromSave(d, now)}" : ", no deadline")
                    + (quest.DaysLeft is { } left ? $" ({Counted.Of(left, "day")} left)" : "");
                lines.Children.Add(Words($"{declared?.Title ?? quest.Id}: {quest.Status}", 12.5, StatusColour(quest.Status)));
                lines.Children.Add(Words(when, 11.5, WorkshopTheme.Muted));
                for (var i = quest.Entries.Count - 1; i >= 0; i--)
                {
                    var text = declared?.Entry(quest.Entries[i])?.Text ?? "(an entry the mod no longer has)";
                    lines.Children.Add(Field(i == quest.Entries.Count - 1 ? $"now: {quest.Entries[i]}" : quest.Entries[i], Words(text, 12, i == quest.Entries.Count - 1 ? null : WorkshopTheme.Faint)));
                }
                one.Children.Add(lines);
            }
            if (save.Values.Count > 0)
            {
                one.Children.Add(Words("Values: " + string.Join(", ", save.Values.Select(v => v.Place is { } p ? $"{v.Name} at place {p} = {v.Value}" : $"{v.Name} = {v.Value}")), 11.5, WorkshopTheme.Muted));
            }
            body.Children.Add(one);
        }
        return Panel("In the saved games of Try", body, Counted.Of(saved.Count, "save"));
    }

    private static Color StatusColour(string status) => status switch
    {
        "active" => WorkshopTheme.Accent,
        "done" => WorkshopTheme.Ok,
        "failed" or "expired" => WorkshopTheme.Bad,
        _ => WorkshopTheme.Text,
    };

    /// <summary>The choices of the quest Try's status box, in order, with the scenario's status word (null: not started).</summary>
    internal static readonly IReadOnlyList<(string Words, string? Status)> TryStatuses =
    [
        ("not started", null),
        ("active", "active"),
        ("past its deadline", "expired"),
        ("done", "done"),
        ("failed", "failed"),
    ];

    // Try: one of the mod's cards at a city, the quest where the modder chooses, and the mod's whole-game values
    private Control QuestTryPanel(IReadOnlyList<StateValue> state, IReadOnlyList<QuestDeclaration> quests, IReadOnlyList<int> cards)
    {
        var cities = RecordCatalogue.Kind("city")!.Rows(_data);
        var card = new ComboBox { ItemsSource = cards.Select(n => $"card {n}").ToList(), SelectedIndex = 0, MinWidth = 120 };
        // in a mod with a map of its own a town or place of its maps too
        List<PlaceLand> lands = [.. Project!.Lands().Select(l => l.NoCodesGiven)];
        var city = CityChoice(cities);
        var start = TryStart.AtHome(city.City);
        PlaceChoice? where = lands.Count == 0 ? null : new PlaceChoice(
            new PhraseSpot("tryAt", [.. city.Listed.Select(c => new HelpOption($"city:{Text(c.Number)}", c.Name))], lands, $"city:{Text(city.City)}"), QuestLands(Project), value =>
                start = Project.StartOf(value) ?? start);
        var quest = new ComboBox { ItemsSource = quests.Select(q => q.Id).ToList(), SelectedIndex = quests.Count > 0 ? 0 : -1, MinWidth = 140, IsEnabled = quests.Count > 0 };
        var status = new ComboBox { ItemsSource = TryStatuses.Select(s => s.Words).ToList(), SelectedIndex = quests.Count > 0 ? 1 : 0, MinWidth = 140, IsEnabled = quests.Count > 0 };
        var days = new TextBox { Width = 60, Watermark = "none" };
        ToolTip.SetTip(days, "Days left before the deadline of an active quest (empty: no deadline)");
        var entry = new ComboBox { MinWidth = 140 };
        void Entries()
        {
            entry.ItemsSource = quest.SelectedIndex >= 0 ? quests[quest.SelectedIndex].Entries.Select(e => e.Name).ToList() : [];
            entry.SelectedIndex = quest.SelectedIndex >= 0 ? 0 : -1;
            // the days left begin at the quest's own deadline
            days.Text = quest.SelectedIndex >= 0 && QuestEdits.DeadlineDays(Project!.Story, Project.ModCardList, quests[quest.SelectedIndex].Id) is { } own ? Text(own) : "";
        }
        Entries();
        // where the quest leads, for one that leads somewhere
        string? destination = null;
        var leads = Row();
        void Leads()
        {
            // another quest: its own choices, a place's or a spot's, drawn first
            destination = null;
            leads.Children.Clear();
            leads.IsVisible = quest.SelectedIndex >= 0 && quests[quest.SelectedIndex].Destination is not null;
            if (leads.IsVisible)
            {
                leads.Children.Add(Words("the quest leads to", 12.5));
                leads.Children.Add(new TryDestination(Project, () => QuestLands(Project), null, place => destination = place, quests[quest.SelectedIndex].Destination!.IsSpot));
            }
        }
        Leads();
        quest.SelectionChanged += (_, _) =>
        {
            Entries();
            Leads();
        };
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(Words("Starts the game with the mod (saved first) on one of its cards, by day, with the quest already where you choose and the values "
            + "below, as if earlier cards had set them. Its saved games go to the Workshop's own folder, and show above.", 11.5, WorkshopTheme.Muted));
        body.Children.Add(Row(Words("the quest", 12.5), quest, status, Words("days left", 12.5), days, Words("journal at", 12.5), entry));
        body.Children.Add(leads);
        var boxes = new List<(StateValue Value, TextBox Box)>();
        foreach (var value in state.Where(v => !v.PerPlace))
        {
            var box = new TextBox { Text = "0", Width = 70 };
            boxes.Add((value, box));
            body.Children.Add(Row(Words(value.Name, 12.5), box, Words(value.Kind == StateKind.Flag ? "1 yes, 0 no" : value.Kind == StateKind.Date ? "a day number, 0 never" : "a whole number", 11.5, WorkshopTheme.Faint)));
        }
        var play = WorkshopTheme.Outline(new TextBlock { Text = "Play the card" });
        play.Click += (_, _) =>
        {
            int? left = int.TryParse(days.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var d) ? d : null;
            var values = boxes.Select(b => (b.Value.Name, int.TryParse(b.Box.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0))
                .Where(v => v.Item2 != 0).ToList();
            TryQuest(cards[card.SelectedIndex], where is null ? TryStart.AtHome(city.City) : start, quest.SelectedIndex >= 0 ? quests[quest.SelectedIndex].Id : null,
                status.SelectedIndex, left, entry.SelectedItem as string, values, leads.IsVisible ? destination : null);
        };
        body.Children.Add(Row(card, Words("at", 12.5), where is null ? city : where, play));
        return Panel("Try a quest", body);
    }

    /// <summary>
    /// Saves the mod, checks it, and starts the game on one of its cards at a city with quest <paramref name="quest"/> as
    /// <see cref="TryStatuses"/>[<paramref name="status"/>] says (<paramref name="daysLeft"/> for an active one, the journal at
    /// <paramref name="entry"/>) and the mod's whole-game values set (the tests and Try a quest). <paramref name="destination"/>: the place
    /// the quest leads to (<c>city:12</c>, <c>northland:isle</c>), or <see cref="TryDestination.Here"/>, where the party starts (null:
    /// drawn). Returns what happened.
    /// </summary>
    internal string TryQuest(int card, int city, string? quest, int status, int? daysLeft, string? entry, IReadOnlyList<(string Name, int Value)> values,
        string? destination = null) => TryQuest(card, TryStart.AtHome(city), quest, status, daysLeft, entry, values, destination);

    /// <summary>The same in any land of the mod.</summary>
    internal string TryQuest(int card, TryStart at, string? quest, int status, int? daysLeft, string? entry, IReadOnlyList<(string Name, int Value)> values,
        string? destination)
    {
        if (Project is not { } project)
        {
            return "";
        }
        var atSpot = destination == TryDestination.Here && project.StoryQuests().FirstOrDefault(q => q.Id == quest)?.Destination is { IsSpot: true };
        var word = TryStatuses[Math.Clamp(status, 0, TryStatuses.Count - 1)].Status;
        var set = quest is null || word is null ? null : new ScenarioQuest
        {
            Mod = project.Id,
            Id = quest,
            Status = word,
            DaysLeft = word == "active" ? daysLeft : null,
            Entries = entry is null ? [] : [entry],
        };
        return Try(() =>
        {
            var start = RecordsTry.On(at, project,
                RecordsTry.Quest(card, at.Place, project.Id, set, [.. values.Select(v => new ScenarioValue { Mod = project.Id, Name = v.Name, Value = v.Value })]));
            return atSpot ? TryDestination.AtTheSpot(start, quest!, RecordsTry.PlacesOf(start, project)[at.Place])
                : set is null ? start : start with { ModQuests = [TryDestination.Leading(set, destination, start, project)] };
        });
    }
}
