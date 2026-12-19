using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Content.Records;
using Darklands.Core.Rules;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The mod's new saints (release 1.3 R5b; decisions SAINTS-1, SAINTS-Q6, SAINTS-Q7; the review's mock-up 04), under New in this mod ›
/// Saints. A new saint prays as a game saint, its base (what a prayer to the base does, under the base's conditions), or has help of
/// its own: a list of the game saints' building blocks, each a form that reads as a sentence with its numbers and names in boxes
/// (SaintHelpForm), conditions as frames with what they give "Otherwise", moved up and down, removed, added by kind, or the whole list
/// started from a game saint's help written out; the base is then only where it started from, and may go (the five numbers its own).
/// The page has four tabs: The saint (name, words, picture, base), Help, Who can reach it (the five numbers, the no-base switch) and
/// All fields (the record as the file writes it, with the file's names: WSUI-4). Every change goes through the mod check, is one step
/// of the undo history (WSUI-6), and a refusal is said beside the field; Check's findings and notes are marked on the block or the
/// help they concern and listed in the problems panel (WSUI-1). The mod's cards teach the saint ("teachSaint" with its id) and test
/// it ("knows"); Pray to it starts the game at a city's church.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsView
{
    // the texts of a new saint typed in a box, with their plain labels and the most letters each holds
    private static readonly IReadOnlyList<(string Field, string Label, int Length)> NewSaintTexts =
    [
        (NewSaints.NameField, "Name", NewSaints.NameLength),
        (NewSaints.ShortNameField, "Short name", NewSaints.ShortNameLength),
        (NewSaints.DescriptionField, "Description", NewSaints.DescriptionLength),
    ];

    // the five numbers that decide who can reach a saint (SAINTS-Q6), with their plain labels (the review's table, as a game saint's)
    private static readonly IReadOnlyList<(string Field, string Label)> NewSaintNumbers =
    [
        (NewSaints.FeastDayField, "Feast day"),
        (NewSaints.MinFavorField, "Divine Favor needed"),
        (NewSaints.MaxFavorField, "Divine Favor for the best chance"),
        (NewSaints.MinVirtueField, "Virtue needed"),
        (NewSaints.BaseChanceField, "Chance"),
    ];

    // the tabs of a new saint's page
    private const string SaintTab = "saint", HelpTab = "help", ReachTab = "reach";

    /// <summary>
    /// The tab of a new thing's page a field is on, for the problems panel (a new saint's help and numbers, SAINTS-1), or null when the
    /// page has no tab of its own for it.
    /// </summary>
    internal static string? NewTabOf(string field) =>
        field.StartsWith(NewSaints.HelpField, StringComparison.Ordinal) ? HelpTab
        : NewSaintNumbers.Any(n => n.Field == field) ? ReachTab
        : field is NewSaints.NameField or NewSaints.ShortNameField or NewSaints.DescriptionField or NewSaints.BackgroundField or NewSaints.BaseField ? SaintTab
        : null;

    // ---- the changes (the controls and the tests) ----

    /// <summary>
    /// Adds a new saint to the mod, named <paramref name="name"/>, on game saint <paramref name="baseSaint"/>, and shows it (the tests and
    /// Add). Returns why it was refused (the check's words), or null.
    /// </summary>
    internal string? AddNewSaint(string name, int baseSaint)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        var (saint, refused) = project.AddNewSaint(name, baseSaint);
        Say([refused is null ? ($"Added the new saint {saint!.Id}, praying as saint:{baseSaint.ToString(CultureInfo.InvariantCulture)}.", WorkshopTheme.Ok)
            : ("Not added: " + refused, WorkshopTheme.Bad)]);
        ModHasChanged();
        if (refused is null)
        {
            ShowSelected();
        }
        return refused;
    }

    /// <summary>Sets a text of a new saint (name, short name, description; empty: the default). Returns why it was refused, or null (the tests and the boxes).</summary>
    internal string? SetNewSaintText(string id, string field, string text) =>
        Project is not { } project ? "no mod is open" : SaintChanged(project.SetNewSaintText(id, field, text), redraw: false);

    /// <summary>Sets a number of a new saint to the text typed (empty: the base's). Returns why it was refused, or null (the tests and the boxes).</summary>
    internal string? SetNewSaintNumber(string id, string field, string text)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        int? value = null;
        if (text.Trim().Length > 0)
        {
            if (!int.TryParse(text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
            {
                return "type a whole number";
            }
            value = number;
        }
        return SaintChanged(project.SetNewSaintNumber(id, field, value), redraw: false);
    }

    /// <summary>Makes new saint <paramref name="id"/> a saint on game saint <paramref name="baseSaint"/> (The saint's base list). Returns why it was refused, or null.</summary>
    internal string? SetNewSaintBase(string id, int baseSaint) => SaintChanged(Project!.SetNewSaintBase(id, baseSaint));

    /// <summary>Gives new saint <paramref name="id"/> help of its own (its base's written out) or, <paramref name="own"/> false, makes it pray as its base again (the tests and the Help tab's switch). Returns why it was refused, or null.</summary>
    internal string? SetNewSaintOwnHelp(string id, bool own)
    {
        var saint = Project!.AddedSaints.First(s => s.Id == id);
        return SaintChanged(own ? Project.SetNewSaintHelp(id, saint.Help ?? GameSaintHelp.Of(saint.Base)) : Project.SetNewSaintHelp(id, null));
    }

    /// <summary>Takes new saint <paramref name="id"/>'s base away, or gives it back as game saint <paramref name="baseSaint"/> (the tests and the "No base" box). Returns why it was refused, or null.</summary>
    internal string? SetNewSaintNoBase(string id, bool noBase, int baseSaint) =>
        SaintChanged(noBase ? Project!.RemoveNewSaintBase(id) : Project!.SetNewSaintBase(id, baseSaint));

    /// <summary>Fills new saint <paramref name="id"/>'s help with game saint <paramref name="gameSaint"/>'s written out (the tests and "Start from"). Returns why it was refused, or null.</summary>
    internal string? StartNewSaintHelpFrom(string id, int gameSaint) => SaintChanged(Project!.StartNewSaintHelpFrom(id, gameSaint));

    /// <summary>Adds a block of kind <paramref name="key"/> (with typical numbers) at the end of new saint <paramref name="id"/>'s help (the tests). Returns why it was refused, or null.</summary>
    internal string? AddNewSaintBlock(string id, string key) => AddNewSaintBlock(id, HelpList.Top, key);

    /// <summary>
    /// Adds a block of kind <paramref name="key"/> (one of <see cref="SaintHelpText.Keys"/>, with typical numbers) at the end of list
    /// <paramref name="list"/> of new saint <paramref name="id"/>'s help (the tests and "Add help ▾"). Returns why it was refused, or null.
    /// </summary>
    internal string? AddNewSaintBlock(string id, HelpList list, string key)
    {
        var block = SaintHelpText.Example(key);
        return EditHelp(id, $"added {SaintHelpText.Words(block)}", help => SaintHelpEdits.Add(help, list, block));
    }

    /// <summary>Sets block <paramref name="index"/> of new saint <paramref name="id"/>'s help to the block written as the file writes it (the tests). Returns why it was refused, or null.</summary>
    internal string? SetNewSaintBlock(string id, int index, string text)
    {
        var project = Project!;
        if (SaintHelpText.ReadOne(text, project.Id, out var problem) is not { } block)
        {
            return problem;
        }
        return EditHelp(id, SaintHelpText.Words(block), help => SaintHelpEdits.Set(help, HelpPath.At(index), block));
    }

    /// <summary>
    /// Sets field <paramref name="field"/> of the block at <paramref name="path"/> of new saint <paramref name="id"/>'s help to
    /// <paramref name="value"/> (a number, a [least, most] pair, a word as the file writes it; SaintHelpForm's fields), through the mod
    /// check (the tests and the block's boxes). Returns why it was refused (the check's words), or null.
    /// </summary>
    internal string? SetNewSaintBlockField(string id, HelpPath path, string field, JsonNode? value)
    {
        var project = Project!;
        var saint = project.AddedSaints.First(s => s.Id == id);
        var changed = SaintHelpForm.Change(SaintHelpForm.Json(SaintHelpEdits.Get(saint.Help ?? GameSaintHelp.Of(saint.Base), path)), field, value);
        if (SaintHelpForm.Read(changed, project.Id, out var problem) is not { } block)
        {
            return problem;
        }
        return EditHelp(id, SaintHelpText.Words(block), help => SaintHelpEdits.Set(help, path, block));
    }

    /// <summary>Moves block <paramref name="index"/> of new saint <paramref name="id"/>'s own list by <paramref name="by"/> (−1 up, 1 down), or removes it (0) (the tests). Returns why it was refused, or null.</summary>
    internal string? MoveNewSaintBlock(string id, int index, int by) =>
        by == 0 ? RemoveNewSaintBlock(id, HelpPath.At(index)) : MoveNewSaintBlock(id, HelpPath.At(index), by);

    /// <summary>Moves the block at <paramref name="path"/> by <paramref name="by"/> places in its list (−1 up, 1 down) (the tests and ↑ ↓). Returns why it was refused, or null.</summary>
    internal string? MoveNewSaintBlock(string id, HelpPath path, int by) =>
        EditHelp(id, by < 0 ? "block moved up" : "block moved down", help => SaintHelpEdits.Move(help, path, by));

    /// <summary>Takes the block at <paramref name="path"/> out of new saint <paramref name="id"/>'s help (the tests and ✕). Returns why it was refused, or null.</summary>
    internal string? RemoveNewSaintBlock(string id, HelpPath path) =>
        EditHelp(id, "block removed", help => SaintHelpEdits.Remove(help, path));

    /// <summary>Puts block <paramref name="index"/> of the saint's own list inside a new condition (the tests and "If…"). Returns why it was refused, or null.</summary>
    internal string? WrapNewSaintBlock(string id, int index, HelpCondition condition) =>
        EditHelp(id, "block put in a condition", help => SaintHelpEdits.Wrap(help, index, condition));

    /// <summary>Makes the condition at <paramref name="index"/> ask <paramref name="condition"/> (the tests and the condition's list). Returns why it was refused, or null.</summary>
    internal string? SetNewSaintCondition(string id, int index, HelpCondition condition) =>
        EditHelp(id, "if " + SaintHelpForm.Conditions.First(c => c.Condition == condition).Words, help => SaintHelpEdits.SetCondition(help, index, condition));

    // a change of a saint's help, one step of the undo history, and the page drawn again when it was taken
    private string? EditHelp(string id, string label, Func<IReadOnlyList<SaintHelpBlock>, IReadOnlyList<SaintHelpBlock>> change) =>
        SaintChanged(Project!.EditNewSaintHelp(id, label, change));

    // after a change of a new saint: the shell told (its header, the undo's tip), and the page drawn again when it was taken and its
    //   words or blocks changed (a box keeps its own state on a text or a number)
    private string? SaintChanged(string? refused, bool redraw = true)
    {
        if (refused is null && Project?.UndoLabel is { } done)
        {
            Say([($"{done} (not saved)", WorkshopTheme.Muted)]);
        }
        ModHasChanged();
        if (refused is null && redraw)
        {
            ShowSelected();
        }
        return refused;
    }

    /// <summary>Saves the mod, checks it, and starts the game praying to a new saint at a city's church (the tests and Try). Returns what happened.</summary>
    internal string TryNewSaint(string id, int city, bool onFeastDay)
    {
        var project = Project!;
        var number = project.Layered.NewRecordCode("saint", id);
        return Try(() => RecordsTry.Prayer(id, city, onFeastDay && number is { } n ? project.Layered.Saints[n].FeastDay : null, project.Id));
    }

    // ---- the add form ----

    // the form that adds a new saint: what one is, in a line; a name; the game saint it starts on (the saint last shown)
    private Control NewSaintsPanel(int shown)
    {
        var project = Project!;
        var name = new TextBox { Watermark = "Name, like St. Wayfarer", Width = 220, Padding = new Thickness(6, 3) };
        Tips.Set(name, $"The new saint's name, {NewSaints.NameLength.ToString(CultureInfo.InvariantCulture)} letters at most. Its id is made from it.");
        var baseSaint = SaintBaseList(shown);
        var add = WorkshopTheme.Outline(new TextBlock { Text = "Add a new saint" });
        var why = Words("", 12.5, WorkshopTheme.Bad);
        add.Click += (_, _) =>
        {
            if (AddNewSaint(name.Text ?? "", baseSaint.SelectedIndex) is { } refused)
            {
                why.Text = refused;
            }
        };
        var body = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                ShellUi.Explained("A new saint starts on one of the game's saints, its base: it prays as the base until you give it help of its own.",
                    "Its Help tab writes the base's help out in blocks to change (raise a skill for a day, heal, standing, protections, gifts …), "
                    + "with conditions around any part; with help of its own the base may go, and the saint gives its five numbers itself. The "
                    + "game numbers new saints from 136 on, in load order, 24 in all. The game's monasteries and cards never teach them: the "
                    + "mod's cards do (\"teachSaint\" with the saint's id) and test them (\"knows\")."),
                Row(name, Words("starting on", 13), baseSaint, add),
                why,
            },
        };
        return Panel("New saints", body,
            $"{project.AddedSaints.Count.ToString(CultureInfo.InvariantCulture)} of the mod, of {NewSaints.MaxCount.ToString(CultureInfo.InvariantCulture)} the played mods may add");
    }

    // ---- a new saint's page ----

    // the page of one new saint: its heading (name, id, what it prays as, Pray to it, Remove) and its four tabs
    private Control NewSaintPage(NewSaint saint)
    {
        var project = Project!;
        var tabs = new PageTabs(key => _tab = key);
        tabs.Add(SaintTab, "The saint", SaintFields(saint));
        tabs.Add(HelpTab, "Help", SaintHelp(saint));
        tabs.Add(ReachTab, "Who can reach it", SaintReach(saint));
        tabs.Add("all", "All fields", SaintAllFields(saint));
        tabs.Show(_tab);
        _shownTabs = tabs;

        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        title.Children.Add(new TextBlock { Text = saint.Name, FontSize = 24, FontWeight = FontWeight.SemiBold });
        var id = new TextBlock { Text = saint.Id, FontFamily = Mono, FontSize = 12.5, Foreground = B(WorkshopTheme.Helper), VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(id, "The saint's id: the mod's cards teach and test it by this");
        title.Children.Add(id);
        title.Children.Add(ShellUi.Pill(saint.Help is null ? "prays as " + SaintName(saint.Base) : saint.HasBase ? "help of its own" : "help of its own, no base",
            saint.Help is null ? WorkshopTheme.Muted : WorkshopTheme.Accent));
        var pray = WorkshopTheme.Outline(WorkshopTheme.IconText("play", "Pray to it", 13));
        pray.Flyout = new Flyout { Content = NewSaintTryPanel(saint.Id), Placement = PlacementMode.BottomEdgeAlignedRight };
        var remove = WorkshopTheme.Ghost(new TextBlock { Text = "Remove", FontSize = 13 }, "Takes the saint out of the mod; its cards then name a saint no mod adds. Ctrl+Z puts it back.");
        remove.Click += (_, _) =>
        {
            project.RemoveNewSaint(saint.Id);
            Say([($"Removed the new saint {saint.Id}.", WorkshopTheme.Muted)]);
            ModHasChanged();
            ShowSelected();
        };
        var heading = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        heading.Children.Add(Right(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { remove, pray } }));
        heading.Children.Add(title);
        return new StackPanel { Children = { heading, tabs } };
    }

    // The saint: its name, short name, description, picture and base, each under its plain label with its help on hover
    private Control SaintFields(NewSaint saint)
    {
        var grid = SaintGrid();
        foreach (var (field, label, length) in NewSaintTexts)
        {
            var description = field == NewSaints.DescriptionField;
            var box = new TextBox
            {
                Text = field switch { NewSaints.NameField => saint.Name, NewSaints.ShortNameField => saint.ShortName, _ => saint.Description } ?? "",
                Width = 420,
                Padding = new Thickness(8, 5),
                TextWrapping = description ? TextWrapping.Wrap : TextWrapping.NoWrap,
                AcceptsReturn = false,
                Height = description ? 96 : double.NaN,
                Watermark = field switch { NewSaints.ShortNameField => saint.ShownShortName, NewSaints.DescriptionField => "none", _ => "" },
            };
            var limit = $"{length.ToString(CultureInfo.InvariantCulture)} letters at most";
            Tips.Set(box, $"{limit}; press Enter or leave the box to keep it.");
            var help = field switch
            {
                NewSaints.NameField => "The saint's name on the Saints scroll and the prayer screen.",
                NewSaints.ShortNameField => "The name on the prayer pop-up's line. Empty: the name's first letters.",
                _ => "What the prayer screen says of the saint. Say what its help does: the game says nothing else of it.",
            };
            SaintRow(grid, label, help, field, Applied(box, t => SetNewSaintText(saint.Id, field, t)), limit, saint.Id);
        }
        var picture = new TextBox { Text = saint.Numbers.TryGetValue(NewSaints.BackgroundField, out var set) ? Text(set) : "", Width = 80, Padding = new Thickness(8, 5),
            Watermark = Text(SaintBaseNumber(saint, NewSaints.BackgroundField)) };
        Tips.Set(picture, Tips.SaintNumber("The prayer screen's picture", "0 to 13", saint.HasBase));
        SaintRow(grid, "Prayer screen picture", "One of the prayer screen's fourteen pictures, as the game's saints have them.", NewSaints.BackgroundField,
            Applied(picture, t => SetNewSaintNumber(saint.Id, NewSaints.BackgroundField, t)), "0 to 13; empty: the base's", saint.Id);

        // the base: a game saint by name (the number in its tip); without one, "none" until one is picked
        var baseList = SaintBaseList(saint.Base);
        if (!saint.HasBase)
        {
            baseList.SelectedIndex = -1;
            baseList.PlaceholderText = "none: its own help and numbers";
        }
        Tips.Set(baseList, Tips.SaintBase);
        var baseWhy = Words("", 12.5, WorkshopTheme.Bad);
        baseList.SelectionChanged += (_, _) =>
        {
            if (baseList.SelectedIndex >= 0 && (baseList.SelectedIndex != saint.Base || !saint.HasBase))
            {
                baseWhy.Text = SetNewSaintBase(saint.Id, baseList.SelectedIndex) ?? "";
            }
        };
        var baseSays = saint.Help is null ? $"A prayer to it does what a prayer to {SaintName(saint.Base)} does."
            : saint.HasBase ? "Its help is its own: the base is where it started from, and the saint a saved game records."
            : "No base: a saved game records it as St. Januarius (74), whose prayer does nothing.";
        SaintRow(grid, "Base", Tips.SaintBase, NewSaints.BaseField, new StackPanel { Spacing = 2, Children = { baseList, baseWhy } }, baseSays, saint.Id);

        var body = new StackPanel { Spacing = 6, Children = { grid } };
        if (saint.Help is null)
        {
            foreach (var note in NewSaints.BaseNotes(saint.Base))
            {
                body.Children.Add(NoteLine("Note: " + note + "."));
            }
        }
        return Panel("The saint", body);
    }

    // Who can reach it: the no-base switch and the five numbers (SAINTS-Q6), each with the base's value or "its own", and the game's
    //   saints' range
    private Control SaintReach(NewSaint saint)
    {
        var project = Project!;
        var body = new StackPanel { Spacing = 10 };
        body.Children.Add(ShellUi.Explained("A prayer reaches the saint with enough Divine Favor and Virtue; the chance rises with both.",
            "The chance is (Virtue − Virtue needed) / 2 + Chance + the Divine Favor offered − Divine Favor needed, as for a game saint. On the feast "
            + "day a prayer in the Restored rules gives back half the favor offered."));
        var noBase = Tips.Set(new CheckBox { Content = "No base: the saint gives its own five numbers", IsChecked = !saint.HasBase, IsEnabled = saint.Help is not null || !saint.HasBase }, Tips.SaintNoBase);
        var why = Words("", 12.5, WorkshopTheme.Bad);
        noBase.IsCheckedChanged += (_, _) =>
        {
            if ((noBase.IsChecked == true) != !saint.HasBase)
            {
                why.Text = SetNewSaintNoBase(saint.Id, noBase.IsChecked == true, saint.HasBase ? saint.Base : _lastShown.GetValueOrDefault("saint", 0)) ?? "";
            }
        };
        body.Children.Add(noBase);
        if (saint.Help is null)
        {
            body.Children.Add(Words("Only a saint with help of its own may go without a base (its Help tab).", 12.5, WorkshopTheme.Helper));
        }
        body.Children.Add(why);
        var grid = SaintGrid();
        var kind = RecordCatalogue.Kind("saint")!;
        foreach (var (field, label) in NewSaintNumbers)
        {
            var range = kind.Field(field)?.Range ?? "";
            var all = Enumerable.Range(0, NewSaints.FirstNumber).Select(s => RecordsProject.SaintNumber(project.Game.Saints[s], field)).ToList();
            var box = new TextBox
            {
                Text = saint.Numbers.TryGetValue(field, out var own) ? Text(own) : "",
                Width = 100,
                Padding = new Thickness(8, 5),
                Watermark = saint.HasBase ? Text(SaintBaseNumber(saint, field)) : "",
            };
            Tips.Set(box, Tips.SaintNumber(label, range, saint.HasBase));
            var beside = (saint.HasBase ? $"the base's: {Text(SaintBaseNumber(saint, field))}" : "its own (no base)")
                + $" · the game's saints: {Text(all.Min())} to {Text(all.Max())}";
            var (help, _) = FieldLabels.Help(kind, kind.Field(field)!);
            SaintRow(grid, label, help, field, Applied(box, t => SetNewSaintNumber(saint.Id, field, t)), beside, saint.Id);
        }
        body.Children.Add(grid);
        return Panel("Who can reach it", body, saint.HasBase ? "empty boxes: the base's" : "all five its own");
    }

    // All fields: the record as records/saints.json writes it (WSUI-4: the file's names here), read only
    private Control SaintAllFields(NewSaint saint)
    {
        var record = new SelectableTextBlock
        {
            Text = "{\n  " + NewSaints.Text(saint).Replace("\n", "\n  ", StringComparison.Ordinal) + "\n}",
            FontFamily = Mono,
            FontSize = 13,
            Foreground = B(WorkshopTheme.Text),
            TextWrapping = TextWrapping.Wrap,
        };
        return Panel("All fields", new StackPanel
        {
            Spacing = 8,
            Children =
            {
                ShellUi.Explained("The saint as the mod's records/saints.json holds it, read only: change it on the other tabs.",
                    "base, name, shortName, description, feastDay, background, minFavor, maxFavor, minVirtue, baseChance and help are the file's names; "
                    + "docs/MODS.md \"New saints\" and docs/modding/SAINT-HELP.md say what each holds."),
                record,
            },
        }, "as the file writes it");
    }

    // ---- the Help tab ----

    // Help: as its base or its own; its own as a list of block forms with Add help, Start from, the count; beside it, in words, and the notes
    private Control SaintHelp(NewSaint saint)
    {
        var why = Words("", 12.5, WorkshopTheme.Bad);
        var mode = Segmented([("base", "Prays as its base"), ("own", "Help of its own")], saint.Help is null ? "base" : "own", key =>
        {
            if ((key == "own") != (saint.Help is not null))
            {
                why.Text = SetNewSaintOwnHelp(saint.Id, key == "own") ?? "";
            }
        }, out _);
        mode.HorizontalAlignment = HorizontalAlignment.Left;
        var main = new StackPanel { Spacing = 8, Children = { mode, why } };
        var help = saint.Help ?? GameSaintHelp.Of(saint.Base);
        if (saint.Help is null)
        {
            main.Children.Add(Words($"A prayer to it does what a prayer to {SaintName(saint.Base)} does, under its own conditions:", 13.5));
            foreach (var line in InWords(help))
            {
                main.Children.Add(Words("·  " + line, 13.5, WorkshopTheme.Muted));
            }
            main.Children.Add(Words("Help of its own writes this out in blocks, to change.", 12.5, WorkshopTheme.Helper));
        }
        else
        {
            for (var i = 0; i < help.Count; i++)
            {
                main.Children.Add(help[i] is SaintHelpBlock.Condition condition ? ConditionCard(saint, i, condition) : BlockCard(saint, HelpPath.At(i), help[i]));
            }
            if (help.Count == 0)
            {
                main.Children.Add(Words("No blocks: a prayer that is heard does nothing.", 13, WorkshopTheme.Helper));
            }
            // Add help and Start from on one line (wrapping when the page is narrow), the count of blocks under them
            var tools = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            foreach (var tool in new[] { AddHelpButton(saint, HelpList.Top), StartFromHelp(saint) })
            {
                tool.Margin = new Thickness(0, 2, 10, 2);
                tools.Children.Add(tool);
            }
            main.Children.Add(tools);
            main.Children.Add(Words($"{Text(SaintHelpText.Count(help))} of {Text(SaintHelpText.MaxBlocks)} blocks", 12.5, WorkshopTheme.Helper));
        }

        var title = saint.Help is null ? $"What a prayer to {saint.Name} gives" : $"What a prayer to {saint.Name} gives, in this order";
        var mark = ProblemAt(null, saint.Id, NewSaints.HelpField) is { } problem ? ProblemMark(problem) : null;
        var left = Panel(title, main, "to the member prayed for", mark);
        var right = new StackPanel { Children = { Panel("Read as a player would", ReadAsAPlayer(saint, help)) } };
        if (NewSaints.Notes(saint) is { Count: > 0 } notes)
        {
            var noteList = new StackPanel { Spacing = 6 };
            foreach (var note in notes)
            {
                noteList.Children.Add(NoteLine(char.ToUpperInvariant(note[0]) + note[1..] + "."));
            }
            right.Children.Add(Panel("Notes", noteList, "the check says these too"));
        }
        var columns = new Grid { ColumnDefinitions = new ColumnDefinitions("*,340"), ColumnSpacing = 16 };
        Grid.SetColumn(right, 1);
        columns.Children.Add(left);
        columns.Children.Add(right);
        return columns;
    }

    // a block of the help as a form: its sentence with its boxes, ↑ ↓ (If… on the saint's own list) ✕, a refusal or a check's mark under it
    private Border BlockCard(NewSaint saint, HelpPath path, SaintHelpBlock block)
    {
        var json = SaintHelpForm.Json(block);
        var why = Words("", 12.5, WorkshopTheme.Bad);
        why.IsVisible = false;
        void Refused(string? refused)
        {
            why.Text = refused ?? "";
            why.IsVisible = refused is not null;
        }
        var sentence = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var first = true;
        foreach (var piece in SaintHelpForm.Pieces(json, Names()))
        {
            foreach (var control in PieceControls(saint, path, piece, Refused))
            {
                control.Margin = new Thickness(0, 3, 7, 3);
                control.VerticalAlignment = VerticalAlignment.Center;
                if (first && control is TextBlock lead)
                {
                    lead.FontWeight = FontWeight.SemiBold;
                }
                first = false;
                sentence.Children.Add(control);
            }
        }
        var body = new StackPanel { Spacing = 2, Children = { sentence, why } };
        if (ProblemAt(null, saint.Id, path.ToString()) is { } problem)
        {
            body.Children.Add(ProblemLine(problem));
        }
        if (_showFileNames)
        {
            // the block as the file writes it, with its field names (WSUI-4: on demand)
            body.Children.Add(Code(SaintHelpText.Write(block, ""), 12));
        }
        var row = new DockPanel();
        row.Children.Add(Right(BlockActions(saint, path, wrap: path.List.Condition is null)));
        row.Children.Add(body);
        return Card(row, WorkshopTheme.Raised, WorkshopTheme.Line);
    }

    // a condition of the help (SAINTS-Q7): "If [the member prayed for is a woman]", its blocks, "Otherwise", its blocks, each list with its
    //   own Add help
    private Border ConditionCard(NewSaint saint, int index, SaintHelpBlock.Condition condition)
    {
        var why = Words("", 12.5, WorkshopTheme.Bad);
        var asks = new ComboBox
        {
            ItemsSource = SaintHelpForm.Conditions.Select(c => c.Words).ToList(),
            SelectedIndex = SaintHelpForm.Conditions.ToList().FindIndex(c => c.Condition == condition.If),
            MinWidth = 260,
        };
        Tips.Set(asks, Tips.HelpCondition);
        asks.SelectionChanged += (_, _) =>
        {
            if (asks.SelectedIndex >= 0 && SaintHelpForm.Conditions[asks.SelectedIndex].Condition != condition.If)
            {
                why.Text = SetNewSaintCondition(saint.Id, index, SaintHelpForm.Conditions[asks.SelectedIndex].Condition) ?? "";
            }
        };
        var head = new DockPanel();
        head.Children.Add(Right(BlockActions(saint, HelpPath.At(index), wrap: false)));
        head.Children.Add(Row(new TextBlock { Text = "If", FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = B(WorkshopTheme.Info) }, asks));
        var body = new StackPanel { Spacing = 6, Children = { head, why } };
        if (ProblemAt(null, saint.Id, HelpPath.At(index).ToString()) is { } problem)
        {
            body.Children.Add(ProblemLine(problem));
        }
        foreach (var branch in new[] { HelpBranch.Then, HelpBranch.Else })
        {
            var blocks = branch == HelpBranch.Else ? condition.Else : condition.Help;
            if (branch == HelpBranch.Else)
            {
                body.Children.Add(new TextBlock { Text = "Otherwise", FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = B(WorkshopTheme.Info), Margin = new Thickness(0, 4, 0, 0) });
            }
            var inner = new StackPanel { Spacing = 6, Margin = new Thickness(22, 0, 0, 0) };
            for (var i = 0; i < blocks.Count; i++)
            {
                inner.Children.Add(BlockCard(saint, HelpPath.Inside(index, branch, i), blocks[i]));
            }
            if (blocks.Count == 0)
            {
                inner.Children.Add(Words(branch == HelpBranch.Else ? "Nothing otherwise." : "Nothing yet.", 13, WorkshopTheme.Helper));
            }
            inner.Children.Add(AddHelpButton(saint, new HelpList(index, branch)));
            body.Children.Add(inner);
        }
        return Card(body, Color.FromArgb(0x14, WorkshopTheme.Info.R, WorkshopTheme.Info.G, WorkshopTheme.Info.B),
            Color.FromArgb(0x70, WorkshopTheme.Info.R, WorkshopTheme.Info.G, WorkshopTheme.Info.B));
    }

    // a block's actions: up, down, (on the saint's own list) put it in a condition, remove
    private StackPanel BlockActions(NewSaint saint, HelpPath path, bool wrap)
    {
        Button Small(string words, string tip, Func<string?> act)
        {
            var button = WorkshopTheme.Ghost(new TextBlock { Text = words, FontSize = 14 }, tip);
            button.Padding = new Thickness(7, 2);
            button.Click += (_, _) => act();
            return button;
        }
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 0, VerticalAlignment = VerticalAlignment.Top };
        actions.Children.Add(Small("↑", Tips.HelpUp, () => MoveNewSaintBlock(saint.Id, path, -1)));
        actions.Children.Add(Small("↓", Tips.HelpDown, () => MoveNewSaintBlock(saint.Id, path, 1)));
        if (wrap)
        {
            actions.Children.Add(Small("If…", Tips.HelpWrap, () => WrapNewSaintBlock(saint.Id, path.Index, HelpCondition.Woman)));
        }
        var remove = WorkshopTheme.Ghost(WorkshopIcons.Make("x", 14), Tips.HelpRemove);
        remove.Padding = new Thickness(7, 2);
        remove.Click += (_, _) => RemoveNewSaintBlock(saint.Id, path);
        actions.Children.Add(remove);
        return actions;
    }

    // the controls of one piece of a block's sentence; a change goes through the check, a refusal is said under the block
    private IEnumerable<Control> PieceControls(NewSaint saint, HelpPath path, HelpPiece piece, Action<string?> refused)
    {
        string? Set(string field, JsonNode? value)
        {
            var problem = SetNewSaintBlockField(saint.Id, path, field, value);
            refused(problem);
            return problem;
        }
        switch (piece)
        {
            case HelpWords words:
                yield return new TextBlock { Text = words.Text, FontSize = 14 };
                break;
            case HelpChoice choice:
                var list = new ComboBox { ItemsSource = choice.Options.Select(o => o.Words).ToList(), MaxDropDownHeight = 420, MinWidth = 90, FontSize = 13.5 };
                list.SelectedIndex = choice.Options.ToList().FindIndex(o => o.Value == choice.Selected);
                Tips.Set(list, Tips.HelpChoiceTip);
                list.SelectionChanged += (_, _) =>
                {
                    if (list.SelectedIndex >= 0 && choice.Options[list.SelectedIndex].Value != choice.Selected)
                    {
                        Set(choice.Field, JsonValue.Create(choice.Options[list.SelectedIndex].Value));
                    }
                };
                yield return list;
                break;
            case HelpNumber number:
                yield return NumberBox(Text(number.Value), Tips.HelpNumber(number.Limit, range: false), text =>
                    int.TryParse(text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? Set(number.Field, JsonValue.Create(n)) : Said("type a whole number"));
                if (number.Limit is { } limit)
                {
                    yield return Words($"({Text(limit.Least)} to {Text(limit.Most)})", 12, WorkshopTheme.Helper);
                }
                break;
            case HelpRange range:
                TextBox? least = null, most = null;
                string? Apply(string _)
                {
                    if (!int.TryParse((least!.Text ?? "").Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var a)
                        || !int.TryParse((most!.Text ?? "").Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var b))
                    {
                        return Said("type a whole number in each box");
                    }
                    return Set(range.Field, new JsonArray(a, b));
                }
                var tip = Tips.HelpNumber(range.Limit, range: true);
                least = NumberBox(Text(range.Least), tip, Apply);
                most = NumberBox(Text(range.Most), tip, Apply);
                yield return least;
                yield return new TextBlock { Text = "to", FontSize = 14 };
                yield return most;
                if (range.Limit is { } limits)
                {
                    yield return Words($"({Text(limits.Least)} to {Text(limits.Most)})", 12, WorkshopTheme.Helper);
                }
                break;
            case HelpCities cities:
                var names = Names().Cities;
                var box = NumberBox(string.Join(", ", cities.Cities.Select(Text)), Tips.HelpCities, text =>
                {
                    var numbers = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    var parsed = numbers.Select(t => int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var c) ? (int?)c : null).ToList();
                    return parsed.Count == 0 || parsed.Any(c => c is null) ? Said("type the cities' numbers, as 3, 12")
                        : Set(cities.Field, new JsonArray(parsed.Select(c => (JsonNode?)JsonValue.Create($"city:{Text(c!.Value)}")).ToArray()));
                });
                box.Width = 120;
                yield return box;
                yield return Words(string.Join(", ", cities.Cities.Select(c => c < names.Count ? names[c] : Text(c))), 12.5, WorkshopTheme.Helper);
                break;
        }

        // a refusal of the form's own (a box that holds no number), said under the block as the check's are
        string? Said(string problem)
        {
            refused(problem);
            return problem;
        }
    }

    // a small box for a number of a block: applied on Enter or on leaving it, red while what it holds was refused
    private static TextBox NumberBox(string text, string tip, Func<string, string?> apply)
    {
        var box = new TextBox { Text = text, Width = 60, Padding = new Thickness(6, 3), FontSize = 13.5, HorizontalContentAlignment = HorizontalAlignment.Center };
        Tips.Set(box, tip);
        var last = text;
        void Apply()
        {
            if (box.Text == last)
            {
                return;
            }
            if (apply(box.Text ?? "") is not null)
            {
                box.BorderBrush = B(WorkshopTheme.Bad);
                return;
            }
            last = box.Text;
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

    // "Add help ▾": the kinds of block in words (a condition only on the saint's own list), each added at the end of the list
    private Button AddHelpButton(NewSaint saint, HelpList list)
    {
        var menu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        foreach (var (key, words) in SaintHelpForm.Kinds.Where(k => list.Condition is null || k.Key != "if"))
        {
            var item = Tips.Set(new MenuItem { Header = words }, Tips.HelpKind(words));
            item.Click += (_, _) => AddNewSaintBlock(saint.Id, list, key);
            menu.Items.Add(item);
        }
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children =
            {
                WorkshopIcons.Make("plus", 13),
                new TextBlock { Text = list.Condition is null ? "Add help" : list.Branch == HelpBranch.Else ? "Add to otherwise" : "Add to if", VerticalAlignment = VerticalAlignment.Center },
                WorkshopIcons.Make("chevron-down", 12),
            },
        };
        var button = Tips.Set(WorkshopTheme.Outline(content), Tips.HelpAdd(list.Branch));
        button.Padding = new Thickness(10, 4);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.Flyout = menu;
        return button;
    }

    // "Start from [a game saint]'s help": the list of the game's saints (the saint's base chosen first) and the button that names it
    private Control StartFromHelp(NewSaint saint)
    {
        var from = SaintBaseList(saint.HasBase ? saint.Base : 0);
        from.MinWidth = 200;
        Tips.Set(from, Tips.HelpStartFromList);
        var words = new TextBlock();
        var start = WorkshopTheme.Outline(words);
        start.Padding = new Thickness(10, 4);
        void Named()
        {
            var name = SaintName(Math.Max(0, from.SelectedIndex));
            words.Text = $"Start from {name}'s help";
            Tips.Set(start, Tips.HelpStartFrom(name));
        }
        Named();
        from.SelectionChanged += (_, _) => Named();
        start.Click += (_, _) => StartNewSaintHelpFrom(saint.Id, Math.Max(0, from.SelectedIndex));
        return Row(Words("or", 13, WorkshopTheme.Helper), from, start);
    }

    // "Read as a player would": the help in sentences, the conditions with what they give otherwise
    private static Control ReadAsAPlayer(NewSaint saint, IReadOnlyList<SaintHelpBlock> help)
    {
        var lines = new StackPanel { Spacing = 6 };
        foreach (var line in InWords(help))
        {
            lines.Children.Add(Words(line, 13.5));
        }
        if (help.Count == 0)
        {
            lines.Children.Add(Words("Nothing: a prayer that is heard gives nothing.", 13.5, WorkshopTheme.Helper));
        }
        lines.Children.Add(Words(saint.Description is { Length: > 0 } ? "The description players read is on The saint." : "Tell players what it does in its description, on The saint.",
            12.5, WorkshopTheme.Helper));
        return lines;
    }

    // the help as sentences: one a block, a condition in one with what it gives otherwise
    private static IEnumerable<string> InWords(IReadOnlyList<SaintHelpBlock> help)
    {
        static string Joined(IReadOnlyList<SaintHelpBlock> blocks) => blocks.Count == 0 ? "nothing" : string.Join("; ", blocks.Select(SaintHelpText.Words));
        foreach (var block in help)
        {
            var words = block is SaintHelpBlock.Condition c
                ? $"if {SaintHelpForm.Conditions.First(x => x.Condition == c.If).Words}: {Joined(c.Help)}" + (c.Else.Count > 0 ? $"; otherwise: {Joined(c.Else)}" : "")
                : SaintHelpText.Words(block);
            yield return char.ToUpperInvariant(words[0]) + words[1..] + ".";
        }
    }

    // ---- small parts ----

    // the names the block forms show, from the player's files and the mod
    private HelpNames Names()
    {
        var project = Project!;
        return new HelpNames(
            [.. project.Game.Original.World.Items.Items.Select(i => i.Name)],
            [.. project.Game.World.Items.Saints.Take(NewSaints.FirstNumber).Select(s => s.FullName)],
            [.. RecordCatalogue.Kind("city")!.Rows(_data).Select(c => c.Title)],
            [.. project.AddedSaints.Select(s => (s.Id, s.Name))]);
    }

    // a game saint's name, from the player's files
    private string SaintName(int saint) => Project!.Game.World.Items.Saints is var names && saint < names.Count && names[saint].FullName.Length > 0
        ? names[saint].FullName : $"saint {Text(saint)}";

    // a number of the saint's base as the game has it (St. Januarius's without a base: the saint gives them all)
    private int SaintBaseNumber(NewSaint saint, string field) => Project!.BaseNumber(saint.Base, field);

    // the Try of a new saint (its page's "Pray to it" and the toolbar's Try in the game): a city's church, on its feast day if asked
    private Control NewSaintTryPanel(string id)
    {
        var cities = RecordCatalogue.Kind("city")!.Rows(_data);
        var city = new ComboBox { ItemsSource = cities.Select(c => c.Title.Length > 0 ? c.Title : $"city {Text(c.Index)}").ToList(), SelectedIndex = 0, MinWidth = 170 };
        Tips.Set(city, "The city whose church the Try starts at.");
        var feast = Tips.Give(new CheckBox { Content = "on its feast day", IsChecked = true });
        var pray = WorkshopTheme.Outline(new TextBlock { Text = "Pray at the church" });
        pray.Click += (_, _) => TryNewSaint(id, city.SelectedIndex, feast.IsChecked == true);
        return Panel("Try in the game", new StackPanel
        {
            Spacing = 6,
            Children =
            {
                ShellUi.Explained("Starts the game with the mod (saved first) at a city's church, the first member knowing the saint and praying to it.",
                    "On the saint's feast day as the mod leaves it, if asked. The Try's saved games go to the Workshop's own folder."),
                Row(Words("at", 13), city, feast, pray),
            },
        });
    }

    // the game's saints a new saint may be on, by name (the number in the tip), from the player's files
    private ComboBox SaintBaseList(int selected)
    {
        var names = Project!.Game.World.Items.Saints;
        var list = new ComboBox { MinWidth = 260, MaxDropDownHeight = 420 };
        for (var s = 0; s < NewSaints.FirstNumber; s++)
        {
            list.Items.Add(Tips.Set(new ComboBoxItem { Content = s < names.Count && names[s].FullName.Length > 0 ? names[s].FullName : $"saint {Text(s)}" }, $"saint:{Text(s)}"));
        }
        list.SelectedIndex = Math.Clamp(selected, 0, NewSaints.FirstNumber - 1);
        Tips.Set(list, Tips.SaintBase);
        return list;
    }

    // the grid of a saint's fields: label (with its "?"), the box, a quiet line beside it
    private static Grid SaintGrid() => new() { ColumnDefinitions = new ColumnDefinitions("250,Auto,*"), RowSpacing = 8 };

    // a row of the saint's fields: its plain label and "?" (the file name under it with Show file names), its box, a quiet line beside
    //   it, and a problem the check found there
    private void SaintRow(Grid grid, string label, string help, string field, Control box, string beside, string saintId)
    {
        var line = grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        labels.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { new TextBlock { Text = label, FontSize = 14, VerticalAlignment = VerticalAlignment.Center }, ShellUi.HelpMark(help, Tips.FileNames || _showFileNames ? field : "") },
        });
        if (_showFileNames)
        {
            labels.Children.Add(Code(field));
        }
        var side = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        side.Children.Add(Words(beside, 12.5, WorkshopTheme.Helper));
        if (ProblemAt(null, saintId, field) is { } problem)
        {
            side.Children.Add(ProblemMark(problem));
            side.Children.Add(Words(Short(problem.Text), 12.5, ShellMessage.ColourOf(problem.Level)));
        }
        foreach (var (c, column) in new (Control, int)[] { (labels, 0), (box, 1), (side, 2) })
        {
            Grid.SetColumn(c, column);
            Grid.SetRow(c, line);
            c.Margin = new Thickness(0, 0, 14, 0);
            grid.Children.Add(c);
        }
    }

    // a text box applied on Enter or on leaving it, the refusal said under it and its edge red; empty refusals clear
    private static Control Applied(TextBox box, Func<string, string?> apply)
    {
        var why = Words("", 12.5, WorkshopTheme.Bad);
        why.IsVisible = false;
        var last = box.Text;
        void Apply()
        {
            if (box.Text == last)
            {
                return;
            }
            if (apply(box.Text ?? "") is { } refused)
            {
                why.Text = refused;
                why.IsVisible = true;
                box.BorderBrush = B(WorkshopTheme.Bad);
                return;
            }
            last = box.Text;
            why.IsVisible = false;
            box.BorderBrush = B(WorkshopTheme.Accent);
        }
        box.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter && !box.AcceptsReturn)
            {
                Apply();
                e.Handled = true;
            }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        box.LostFocus += (_, _) => Apply();
        box.HorizontalAlignment = HorizontalAlignment.Left;
        return new StackPanel { Spacing = 2, Children = { box, why } };
    }

    // a problem's mark, its words on hover
    private static Control ProblemMark(ShellMessage problem)
    {
        var mark = ShellUi.LevelMark(problem.Level);
        ToolTip.SetTip(mark, problem.Text);
        return mark;
    }

    // a problem of the check under what it concerns: its mark and its words
    private static Control ProblemLine(ShellMessage problem) => new StackPanel
    {
        Orientation = Orientation.Horizontal,
        Spacing = 6,
        Children = { ProblemMark(problem), Words(Short(problem.Text), 12.5, ShellMessage.ColourOf(problem.Level)) },
    };

    // a note of the check, said on the page with the note's mark (blue i)
    private static Control NoteLine(string text)
    {
        var words = Words(text, 13, WorkshopTheme.Muted);
        words.Margin = new Thickness(8, 0, 0, 0);
        var row = new DockPanel { Children = { Left(ShellUi.LevelMark(MessageLevel.Note, 15)), words } };
        return row;
    }

    // a card of the help: a block or a condition's frame
    private static Border Card(Control content, Color background, Color edge) => new()
    {
        Background = B(background),
        BorderBrush = B(edge),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(8),
        Padding = new Thickness(12, 8),
        Child = content,
    };

    private static string Text(int n) => n.ToString(CultureInfo.InvariantCulture);
}
