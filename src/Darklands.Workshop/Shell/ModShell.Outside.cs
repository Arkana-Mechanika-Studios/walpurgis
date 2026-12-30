using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Darklands.Workshop.RecordsPage;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Shell;

/// <summary>
/// The mod's files changed in another program while the mod is open (a text editor beside the Workshop): when the modder comes back to the
/// window they are read again and the page follows; what was changed there and here too is asked about in a bar above the page
/// (<see cref="RecordsProject.TakeFromDisk"/>).
/// </summary>
// Not in the original: the Workshop.
internal sealed partial class ModShell
{
    // the bar above the page with the choice, empty while there is nothing to ask
    private readonly ContentControl _asks = new();

    // looks at the files whenever the window is come back to
    private void WatchFiles()
    {
        AttachedToVisualTree += (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is Window window)
            {
                window.Activated += CameBack;
            }
        };
        DetachedFromVisualTree += (_, e) =>
        {
            if (e.Root is Window window)
            {
                window.Activated -= CameBack;
            }
        };
    }

    private void CameBack(object? sender, EventArgs e) => LookOutside();

    /// <summary>Reads again what another program changed in the mod's files, if anything (the window come back to; the tests).</summary>
    internal void LookOutside()
    {
        if (Project is not { FilesChanged: true })
        {
            return;
        }
        // the words being typed come first: they are a change made here. (Some boxes keep them only once the keyboard has left)
        KeepTyped();
        Dispatcher.UIThread.Post(() =>
        {
            if (Project is not { } project)
            {
                return;
            }
            var (taken, asked) = project.TakeFromDisk();
            if (taken.Count > 0)
            {
                Heard(new ShellReport([new ShellMessage(ReadAgain(taken), MessageLevel.Quiet)]));
            }
            // (what is typed into the form of the mod's own words is not kept anywhere yet: it stays, and the form looks at the file itself)
            if (Current != ShellPart.OverviewKey || !Records.AboutTyped)
            {
                RefreshPage();
            }
            else if (taken.Count + asked.Count > 0)
            {
                Refresh();
            }
        });
    }

    /// <summary>What the status bar says of things read again.</summary>
    internal static string ReadAgain(IReadOnlyList<string> taken) => $"Another program changed the mod's files. Read again: {RecordsProject.InWords(taken)}.";

    /// <summary>What was changed in the files and here too, as the bar above the page asks about it, or "" (the tests).</summary>
    internal string AskedWords { get; private set; } = "";

    // the bar as the mod stands
    private void Asks()
    {
        var asked = Project?.AskedAbout ?? [];
        var words = asked.Count == 0 ? "" : $"Another program changed the mod's files, and you changed the same here: {RecordsProject.InWords(asked)}. Nothing is saved until you choose.";
        if (words == AskedWords)
        {
            return;
        }
        AskedWords = words;
        _asks.Content = words.Length == 0 ? null : AskBar(words, asked, Settle);
    }

    /// <summary>The things named, the first three and the number of the others.</summary>
    internal static string InWords(IReadOnlyList<string> things) => RecordsProject.InWords(things);

    /// <summary>The bar that asks which to keep of what was changed in the files and here too: a mod's, or a language pack's.</summary>
    internal static Border AskBar(string said, IReadOnlyList<string> asked, Action<bool> settle)
    {
        var words = Words(said, 13);
        words.TextWrapping = TextWrapping.Wrap;
        words.VerticalAlignment = VerticalAlignment.Center;
        if (asked.Count > 3)
        {
            // (the words name three)
            ToolTip.SetTip(words, string.Join('\n', asked));
        }
        var row = new StackPanel { Spacing = 8, Children = { words } };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(buttons);
        void Choice(string text, string tip, bool mine)
        {
            var button = WorkshopTheme.Outline(new TextBlock { Text = text, FontSize = 13 });
            button.Padding = new Thickness(10, 4);
            button.Click += (_, _) => settle(mine);
            buttons.Children.Add(Tips.Set(button, tip));
        }
        Choice("Keep mine", "Keeps these as they are in the Workshop. Save then writes them over what the other program wrote; its other changes stay.", mine: true);
        Choice("Take the files'", "Takes these as the other program wrote them. What you changed on them here since the last Save is gone; your other changes stay.", mine: false);
        return new Border
        {
            Background = B(Color.FromArgb(0x26, WorkshopTheme.Warn.R, WorkshopTheme.Warn.G, WorkshopTheme.Warn.B)),
            BorderBrush = B(WorkshopTheme.Warn),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Margin = new Thickness(20, 12, 20, 0),
            Padding = new Thickness(12, 8),
            Child = row,
        };
    }

    /// <summary>The choice between what is here and what the files say (the bar's buttons).</summary>
    internal void Settle(bool mine)
    {
        if (Project is not { } project)
        {
            return;
        }
        KeepTyped();
        project.Settle(mine);
        Heard(new ShellReport([new ShellMessage(mine ? "Kept as they are here: Save writes them over the files." : "Taken as the files have them.", MessageLevel.Quiet)]));
        RefreshPage();
    }
}
