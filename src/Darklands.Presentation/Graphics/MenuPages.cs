using Darklands.Cards;

namespace Darklands.Presentation.Graphics;

/// <summary>One page of choices: the number its first option line has in the whole menu, how many it holds, and their codes.</summary>
public sealed record MenuPage(int First, int Count, int[] Codes);

/// <summary>
/// The option lines of a menu that the mods made longer than the card's window, in pages of choices (MENU-LINES-1: every line whose
/// condition holds is shown). Each page ends with one more line that turns to the next page, the last page's to the first, so every
/// line is reached by the same keys and clicks as any choice. The lines keep their order and their numbers.
/// </summary>
// Not in the original: only a menu with mods' lines is ever cut so (CardScreen.DrawWithAttached); the game's own always fit.
public static class MenuPages
{
    /// <summary>
    /// The pages of <paramref name="lines"/> (the option lines of a text whose passages are resolved, from its first option marker on),
    /// or null when they fit on one page. <paramref name="turn"/> is the line that turns the page, marker included;
    /// <paramref name="fits"/> tells whether some lines, given with the number of the first, fit the window. A line too tall for a page
    /// with the turning line still gets a page of its own.
    /// </summary>
    public static IReadOnlyList<MenuPage>? Of(int[] lines, int[] turn, Func<int[], int, bool> fits)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(turn);
        ArgumentNullException.ThrowIfNull(fits);
        if (lines.Length == 0 || fits(lines, 0))
        {
            return null;
        }
        // each line from its marker up to the next one's
        var starts = Enumerable.Range(0, lines.Length).Where(i => CardTextLayout.IsOptionMarker(lines[i])).Append(lines.Length).ToList();
        var pages = new List<MenuPage>();
        var first = 0;
        for (var next = 1; next < starts.Count; next++)
        {
            // does the page still hold its lines when line `next` joins them?
            var last = next == starts.Count - 1;
            if (last || !fits(WithTurn(lines[starts[first]..starts[next + 1]], turn), first))
            {
                pages.Add(new MenuPage(first, next - first, WithTurn(lines[starts[first]..starts[next]], turn)));
                first = next;
            }
        }
        return pages;
    }

    // the lines, on a line of its own the one that turns the page
    private static int[] WithTurn(int[] lines, int[] turn) => lines[^1] == '\n' ? [.. lines, .. turn] : [.. lines, '\n', .. turn];
}
