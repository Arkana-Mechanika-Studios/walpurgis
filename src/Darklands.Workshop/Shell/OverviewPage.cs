using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Workshop.RecordsPage;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Shell;

/// <summary>
/// The mod's Overview (the review's §4.1 and §5 item 2): what the mod is (its About form), what it holds (each part with its count,
/// a click goes there), what is still to do before sharing it (the new mod's placeholders, changes not saved, the last check's
/// mistakes), and what the last check read (the spec line and every line of its cards), which the 1.3.0-beta.1 Check stacked in
/// the status strip.
/// </summary>
// Not in the original: the Workshop's shell.
internal static class OverviewPage
{
    /// <summary>
    /// The Overview of <paramref name="project"/>: <paramref name="parts"/> are the sidebar's (a click on one calls
    /// <paramref name="go"/>), <paramref name="listing"/> what the last check read, <paramref name="problems"/> its problems.
    /// </summary>
    public static Control Build(RecordsProject project, RecordsView records, IReadOnlyList<ShellPart> parts, IReadOnlyList<string> listing,
        IReadOnlyList<ShellMessage> problems, bool checkedOnce, Action<string> go, Action checkAgain)
    {
        var (name, version, _) = project.About;
        var title = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = name, FontSize = 26, FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = $"{project.Id} · {version}", FontFamily = Mono, FontSize = 13, Foreground = B(WorkshopTheme.Helper), VerticalAlignment = VerticalAlignment.Center },
            },
        };
        var page = new StackPanel { MaxWidth = 1100, HorizontalAlignment = HorizontalAlignment.Left };
        page.Children.Add(title);
        page.Children.Add(ShellUi.Explained($"The mod's folder: {project.Folder}", "Save writes the mod's record files there; Pack to share… makes <id>-<version>.zip beside it, ready to share."));

        // the two columns: what it holds and what is to do; the About form under them
        var columns = new Grid { ColumnDefinitions = new ColumnDefinitions("*,24,*") };
        var holds = Holds(parts, go);
        var todo = ToDo(project, problems, checkedOnce, go, checkAgain);
        Grid.SetColumn(todo, 2);
        columns.Children.Add(holds);
        columns.Children.Add(todo);
        page.Children.Add(columns);
        if (records.AboutForm() is { } about)
        {
            page.Children.Add(about);
        }
        page.Children.Add(Listing(listing));
        return page;
    }

    // the mod's parts with what each holds: a click goes there
    private static Control Holds(IReadOnlyList<ShellPart> parts, Action<string> go)
    {
        var list = new StackPanel { Spacing = 2 };
        string? group = null;
        foreach (var part in parts.Where(p => p.Key != ShellPart.OverviewKey))
        {
            // the sidebar's groups: "Items" is both a new thing and a change to the game
            if (part.Group != group)
            {
                group = part.Group;
                list.Children.Add(new TextBlock
                {
                    Text = group.ToUpperInvariant(),
                    FontSize = 12.5,
                    FontWeight = FontWeight.SemiBold,
                    LetterSpacing = 0.8,
                    Foreground = B(WorkshopTheme.Helper),
                    Margin = new Thickness(6, list.Children.Count == 0 ? 0 : 10, 0, 2),
                });
            }
            var row = new DockPanel
            {
                Children =
                {
                    Right(new TextBlock { Text = part.Count.Length > 0 ? part.Count : "none", FontSize = 13, Foreground = B(part.Changed ? WorkshopTheme.Accent : part.Count.Length > 0 ? WorkshopTheme.Muted : WorkshopTheme.Helper), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) }),
                    Left(WorkshopIcons.Make(part.Icon, 15, B(WorkshopTheme.Muted))),
                    new TextBlock { Text = $"{part.Words}", FontSize = 14, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center },
                },
            };
            var button = new Button
            {
                Content = row,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(6, 5),
            };
            Tips.Set(button, Tips.Part(part));
            button.Click += (_, _) => go(part.Key);
            list.Children.Add(button);
        }
        return Panel("What the mod holds", list);
    }

    // what is still to do before sharing: the About placeholders, changes not saved, the last check
    private static Control ToDo(RecordsProject project, IReadOnlyList<ShellMessage> problems, bool checkedOnce, Action<string> go, Action checkAgain)
    {
        var list = new StackPanel { Spacing = 8 };
        void Item(MessageLevel level, string words, Action? act = null, string? actWords = null)
        {
            var mark = ShellUi.LevelMark(level);
            mark.VerticalAlignment = VerticalAlignment.Top;
            mark.Margin = new Thickness(0, 2, 10, 0);
            var row = new DockPanel { Children = { Left(mark) } };
            if (act is not null)
            {
                row.Children.Add(Right(ShellUi.Link(actWords ?? "Go there", act)));
            }
            row.Children.Add(Words(words, 14));
            list.Children.Add(row);
        }
        if (ModContents.HoldsNothing(project))
        {
            Item(MessageLevel.Note, "Add something: the game plays a mod only when it has a card or changes a record. "
                + "Change a record under Changes to the game, add a new thing, or write a card.");
        }
        foreach (var note in project.AboutNotes())
        {
            Item(MessageLevel.Note, char.ToUpperInvariant(note[0]) + note[1..]);
        }
        if (project.Dirty)
        {
            Item(MessageLevel.Warning, $"{Counted.Of(project.UnsavedChanges, "change")} not saved yet (Save, Ctrl+S).");
        }
        if (!checkedOnce)
        {
            Item(MessageLevel.Note, "Not checked yet: Check runs the game's own check of the mod's saved files.");
        }
        else if (project.ChangedSinceCheck)
        {
            // WSUI-13: the problems listed are those of the mod as it was then
            Item(MessageLevel.Warning, ProblemsPanel.CheckTime(project.CheckedAt, changedSince: true) + " the problems listed may be out of date.",
                checkAgain, "Check again");
        }
        foreach (var map in project.Maps)
        {
            if (Maps.MapSteps.Next(project, map) is { } next)
            {
                Item(MessageLevel.Warning, $"The map {map.Name} is not finished. {next}", () => go(ShellPart.MapsKey), "Go there");
            }
        }
        var mistakes = problems.Count(p => p.Level == MessageLevel.Mistake);
        if (mistakes > 0)
        {
            Item(MessageLevel.Mistake, $"The last check found {Counted.Of(mistakes, "mistake")}: the game would not play the mod, and Pack refuses it.",
                () => go("problems"), "Show them");
        }
        if (list.Children.Count == 0)
        {
            list.Children.Add(Words("Nothing: the mod is ready to pack and share.", 14, WorkshopTheme.Ok));
        }
        if (project.CheckedAt is not null && !project.ChangedSinceCheck)
        {
            // WSUI-13: when the problems were found, quietly under the list
            list.Children.Add(Tips.Set(Words(ProblemsPanel.CheckTime(project.CheckedAt, changedSince: false) + ".", 12.5, WorkshopTheme.Helper), Tips.CheckRanAt));
        }
        return Panel("To do before sharing", list);
    }

    // what the last check read: the spec line, the cards' lines (the review: these were listings in the status strip)
    private static Control Listing(IReadOnlyList<string> listing)
    {
        var body = new StackPanel { Spacing = 3 };
        if (listing.Count == 0)
        {
            body.Children.Add(None("Check reads the mod as the game will and lists here what its cards do."));
        }
        foreach (var line in listing)
        {
            body.Children.Add(Code(line, 12.5));
        }
        return Panel("What the check read", body, listing.Count == 0 ? null : Counted.Of(listing.Count, "line"));
    }

    private static T Left<T>(T c) where T : Control
    {
        DockPanel.SetDock(c, Dock.Left);
        return c;
    }

    private static T Right<T>(T c) where T : Control
    {
        DockPanel.SetDock(c, Dock.Right);
        return c;
    }
}
