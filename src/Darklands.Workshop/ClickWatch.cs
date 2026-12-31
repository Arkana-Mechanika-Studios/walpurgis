using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Darklands.Workshop;

/// <summary>
/// Knows whether a click is still going on, on a page that draws itself again after every change. A click is a press and a release on the
/// same button. What is typed in a box is kept as soon as the box is left, at the press; were the page drawn again then, the button would be
/// another one, or stand elsewhere, at the release, and the click be lost. Were it drawn again right after the click, a menu or a list the
/// click has opened would go with its button. So the page asks <see cref="Waits"/> before it draws itself, and draws what waited once the
/// button is let go and what it opened is closed.
/// </summary>
// Not in the original: the Workshop.
internal sealed class ClickWatch
{
    private readonly Control _page;
    private readonly Action _draw;
    private bool _pressed;
    private bool _waiting;

    /// <summary>Watches <paramref name="page"/>; <paramref name="draw"/> draws what waited for the end of a click.</summary>
    public ClickWatch(Control page, Action draw)
    {
        (_page, _draw) = (page, draw);
        page.AddHandler(InputElement.PointerPressedEvent, (_, _) => _pressed = true, RoutingStrategies.Tunnel, handledEventsToo: true);
        // (before what is under the pointer hears of it: what the click itself does may draw the page at once)
        page.AddHandler(InputElement.PointerReleasedEvent, (_, _) => Released(), RoutingStrategies.Tunnel, handledEventsToo: true);
        // (the button went up where the page does not hear of it)
        page.AddHandler(InputElement.PointerMovedEvent, (_, e) =>
        {
            if (_pressed && e.GetCurrentPoint(page).Properties is { IsLeftButtonPressed: false, IsRightButtonPressed: false, IsMiddleButtonPressed: false })
            {
                Released();
            }
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    /// <summary>Whether the page must not draw itself now; it is then drawn once the click is done.</summary>
    public bool Waits()
    {
        // (something waits already: for the end of the click, or for a menu to close. A page nothing waits for draws itself under its open
        // menu)
        _waiting = _pressed || _waiting && Opened(_page) is not null;
        return _waiting;
    }

    /// <summary>The page has been drawn: nothing waits any more.</summary>
    public void Drawn() => _waiting = false;

    private void Released()
    {
        _pressed = false;
        if (_waiting)
        {
            Dispatcher.UIThread.Post(DrawWhatWaits, DispatcherPriority.Background);
        }
    }

    // after the click itself, unless that has drawn the page; when a menu or a list is open, after that is closed
    private void DrawWhatWaits()
    {
        if (_waiting && !_pressed && !AfterClosing(_page, DrawWhatWaits))
        {
            _waiting = false;
            _draw();
        }
    }

    /// <summary>
    /// When a menu or a list opened from <paramref name="page"/> is open, does <paramref name="then"/> once it is closed (and what was chosen
    /// in it is done), and returns true.
    /// </summary>
    internal static bool AfterClosing(Control page, Action then)
    {
        void Later() => Dispatcher.UIThread.Post(then, DispatcherPriority.Background);
        switch (Opened(page))
        {
            case Button { Flyout: { } flyout }:
                void Closed(object? sender, EventArgs e)
                {
                    flyout.Closed -= Closed;
                    Later();
                }
                flyout.Closed += Closed;
                return true;
            case ComboBox list:
                void Folded(object? sender, EventArgs e)
                {
                    list.DropDownClosed -= Folded;
                    Later();
                }
                list.DropDownClosed += Folded;
                return true;
            default:
                return false;
        }
    }

    // the button or the list of the page whose menu is open
    private static Control? Opened(Control page) => page.GetVisualDescendants()
        .FirstOrDefault(c => c is Button { Flyout.IsOpen: true } or ComboBox { IsDropDownOpen: true }) as Control;
}
