using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Shell;

/// <summary>
/// A small panel over the shell's page (a title, some lines, buttons) on a dimmed backdrop: what "Pack to share…" says before it packs
/// while texts are still placeholders, and after it packed (the zip's path and "Show in folder"), and "Save the changes?" when a mod is left. It is a layer of the shell, not a
/// window, so it needs no screen of its own and the tests read it.
/// </summary>
// Not in the original: the Workshop's shell.
internal static class ShellDialog
{
    /// <summary>Makes the dialog: a dimmed backdrop over the whole shell and, in the middle, the panel with <paramref name="body"/> and <paramref name="buttons"/>.</summary>
    /// <param name="title">The heading.</param>
    /// <param name="body">What it says.</param>
    /// <param name="buttons">The buttons, the first one the main action.</param>
    public static Control Make(string title, Control body, params Button[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
        row.Children.AddRange(buttons);
        var panel = new Border
        {
            Background = B(WorkshopTheme.Raised),
            BorderBrush = B(WorkshopTheme.Line2),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(22, 18),
            MaxWidth = 620,
            MinWidth = 420,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new StackPanel
            {
                Spacing = 10,
                Children = { new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap }, body, row },
            },
        };
        // Tab stays among the dialog's buttons: the page under it waits
        KeyboardNavigation.SetTabNavigation(panel, KeyboardNavigationMode.Cycle);
        return new Grid { Background = B(Color.FromArgb(0xA0, 0, 0, 0)), Children = { panel } };
    }

    /// <summary>The texts the dialog shows (the tests): every text block and button in it, in order.</summary>
    public static IReadOnlyList<string> Texts(Control dialog) =>
        [.. dialog.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text ?? "")
            .Concat(dialog.GetLogicalDescendants().OfType<TextBox>().Select(t => t.Text ?? ""))];
}
