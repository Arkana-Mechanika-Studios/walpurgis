using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Darklands.Workshop;

/// <summary>
/// Knows whether a mouse button is held down on a page that draws itself again after every change. A click is a press and a release on the same
/// button. What is typed in a box is kept as soon as the box is left, at the press; were the page drawn again then, the button would be another
/// one, or stand elsewhere, at the release, and the click be lost. So the page asks <see cref="Waits"/> before it draws itself, and draws what
/// waited when the click is done.
/// </summary>
// Not in the original: the Workshop.
internal sealed class ClickWatch
{
    private readonly Action _draw;
    private bool _pressed;
    private bool _waiting;

    /// <summary>Watches <paramref name="page"/>; <paramref name="draw"/> draws what waited for the end of a click.</summary>
    public ClickWatch(Control page, Action draw)
    {
        _draw = draw;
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
        _waiting = _pressed;
        return _pressed;
    }

    private void Released()
    {
        _pressed = false;
        if (_waiting)
        {
            // after the click itself, unless that has drawn the page
            Dispatcher.UIThread.Post(() =>
            {
                if (_waiting && !_pressed)
                {
                    _waiting = false;
                    _draw();
                }
            }, DispatcherPriority.Background);
        }
    }
}
