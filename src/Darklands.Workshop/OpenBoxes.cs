using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Darklands.Workshop;

/// <summary>
/// The boxes a modder types in, on pages that draw themselves again after a change. What is typed is kept when the box is left or Enter is
/// pressed; but much can happen to the mod while the keyboard stays in the box: a choice dragged by its grip, an Undo, a Save, a page dropped
/// on the board. Three rules keep the words where they belong:
/// <list type="number">
/// <item>A box hands in its words before anything of the mod changes (<see cref="HandIn"/>, which a page calls when the project says
/// <c>Changing</c>), and before the page shows something else.</item>
/// <item>A box in which nothing was typed since keeps nothing: what it shows may have been changed elsewhere meanwhile.</item>
/// <item>When a page is drawn again its old boxes are closed (<see cref="Redraw"/>): what they knew of the mod (the second choice, say) may be
/// another's now, so they keep nothing any more as they leave the window.</item>
/// </list>
/// </summary>
// Not in the original: the Workshop.
internal static class OpenBoxes
{
    // what is known of a box: how it keeps its words, the words kept last, whether it may still, and the box drawn in its place
    private sealed class Held(TextBox box, Action keep)
    {
        private string _kept = box.Text ?? "";
        private bool _keeping;

        public bool Closed { get; set; }

        public TextBox? Next { get; set; }

        // Enter is what keeps it now: the keyboard then goes to the window (Ctrl+Z takes the change back), not to the box drawn anew
        public bool Entered { get; private set; }

        public void HandIn(bool entered = false)
        {
            // (keeping changes the mod, which asks every open box to hand in: this one is doing so)
            if (Closed || _keeping || !entered && (box.Text ?? "") == _kept)
            {
                return;
            }
            (_keeping, Entered) = (true, entered);
            try
            {
                _kept = box.Text ?? "";
                keep();
                // (words refused may have been set back)
                _kept = box.Text ?? "";
            }
            finally
            {
                (_keeping, Entered) = (false, false);
            }
        }
    }

    private static readonly ConditionalWeakTable<TextBox, Held> Boxes = [];

    /// <summary>
    /// Has <paramref name="box"/> keep its words with <paramref name="keep"/> when it is left, on Enter (in a box of one line), and whenever the
    /// mod is about to change. <paramref name="keep"/> does nothing when the words are the ones the mod holds.
    /// </summary>
    public static void Keeps(TextBox box, Action keep)
    {
        var held = new Held(box, keep);
        Boxes.Add(box, held);
        box.LostFocus += (_, _) => held.HandIn();
        box.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Enter && !box.AcceptsReturn)
            {
                held.HandIn(entered: true);
                e.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
    }

    /// <summary>Keeps the words of <paramref name="box"/> now, when anything was typed in it.</summary>
    public static void KeepNow(TextBox box)
    {
        if (Boxes.TryGetValue(box, out var held))
        {
            held.HandIn();
        }
    }

    /// <summary>Has the box of <paramref name="page"/> that has the keyboard hand in what is typed in it (<paramref name="but"/> excepted).</summary>
    public static void HandIn(Visual page, TextBox? but = null)
    {
        if (TopLevel.GetTopLevel(page)?.FocusManager?.GetFocusedElement() is TextBox box && box != but && page.IsVisualAncestorOf(box))
        {
            KeepNow(box);
        }
    }

    /// <summary>The box that stands now where <paramref name="box"/> stood, or itself while it is still shown.</summary>
    public static TextBox Now(TextBox box)
    {
        while (Boxes.TryGetValue(box, out var held) && held is { Closed: true, Next: { } next })
        {
            box = next;
        }
        return box;
    }

    /// <summary>
    /// Draws <paramref name="place"/> again with <paramref name="draw"/>, which puts new content in it: the boxes there now are closed. A box the
    /// modder has just gone to (which had the one before keep its words, and so the page drawn again) has the keyboard still.
    /// </summary>
    public static void Redraw(Control place, Action draw)
    {
        var before = In(place);
        var typed = before.FirstOrDefault(b => b.IsFocused && !(Boxes.TryGetValue(b, out var held) && held.Entered));
        var (caret, from, to) = typed is null ? default : (typed.CaretIndex, typed.SelectionStart, typed.SelectionEnd);
        Close(place);
        draw();
        var after = In(place);
        for (var i = 0; i < before.Count; i++)
        {
            if (Boxes.TryGetValue(before[i], out var held))
            {
                held.Next = Same(before[i], i, after);
            }
        }
        if (typed is not null && TopLevel.GetTopLevel(place) is not null && Same(typed, before.IndexOf(typed), after) is { } next)
        {
            // (a control takes the keyboard only once it is laid out)
            place.UpdateLayout();
            next.Focus();
            next.CaretIndex = caret;
            (next.SelectionStart, next.SelectionEnd) = (from, to);
        }
    }

    /// <summary>Closes the boxes of <paramref name="place"/>, which are taken off the page: they keep nothing any more.</summary>
    public static void Close(Control place)
    {
        foreach (var box in In(place))
        {
            if (Boxes.TryGetValue(box, out var held))
            {
                held.Closed = true;
            }
        }
    }

    // the box drawn in another's place: the one in its turn, else the first, that says the same
    private static TextBox? Same(TextBox box, int turn, List<TextBox> after)
    {
        bool Says(TextBox other) => (other.Text ?? "") == (box.Text ?? "") && other.AcceptsReturn == box.AcceptsReturn;
        return after.ElementAtOrDefault(turn) is { } same && Says(same) ? same : after.FirstOrDefault(Says);
    }

    // the boxes of a page in their order
    private static List<TextBox> In(Control place) => [.. place.GetLogicalDescendants().OfType<TextBox>()];
}
