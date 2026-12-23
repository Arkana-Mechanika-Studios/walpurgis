using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Darklands.Workshop.Shell;

/// <summary>
/// Two ways a modder's click was lost, mended once for every button of the Workshop.
/// <list type="bullet">
/// <item>The tip of one button lies over the next: after a rest on "Quest words ▾" its tip covered the words it had just unfolded, and
/// took the click meant for one of them. A tip now closes as the pointer comes onto it.</item>
/// <item>A box keeps its text as it is left. Leaving it by pressing a button draws the page again under the pointer: the button
/// pressed is gone before it is let go, and the click with it. The same button, drawn again in the same place, then gets the click; when
/// the page moved (another row's "Remove" may be there now), none does.</item>
/// </list>
/// </summary>
// Not in the original: the Workshop's own window.
internal static class Clicks
{
    // the control whose tip is open
    private static WeakReference<Control>? _tipped;

    // the button pressed and not let go yet, with what is needed to know it again
    private static (Button Button, Type Kind, string Words, Point Place)? _pressed;

    private static bool _kept;

    /// <summary>Starts keeping the clicks, in every window of the program (once, as it starts).</summary>
    public static void Keep()
    {
        if (_kept)
        {
            return;
        }
        _kept = true;
        ToolTip.IsOpenProperty.Changed.AddClassHandler<Control>((control, change) =>
        {
            if (change.GetNewValue<bool>())
            {
                _tipped = new WeakReference<Control>(control);
            }
        });
        InputElement.PointerEnteredEvent.AddClassHandler<ToolTip>((_, _) =>
        {
            if (_tipped?.TryGetTarget(out var control) == true)
            {
                ToolTip.SetIsOpen(control, false);
            }
        });
        // before the press moves the keyboard, and so before a box left keeps its text
        InputElement.PointerPressedEvent.AddClassHandler<TopLevel>((root, e) => Pressed(root, e), RoutingStrategies.Tunnel, handledEventsToo: true);
        InputElement.PointerReleasedEvent.AddClassHandler<TopLevel>((root, e) => Released(root, e), RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private static void Pressed(TopLevel root, PointerPressedEventArgs e) =>
        _pressed = e.GetCurrentPoint(root).Properties.IsLeftButtonPressed && (e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true) is { } button
            ? (button, button.GetType(), WordsOf(button), PlaceOf(button, root)) : null;

    private static void Released(TopLevel root, PointerReleasedEventArgs e)
    {
        var pressed = _pressed;
        _pressed = null;
        // a button still in the window gets its click by itself
        if (pressed is not var (button, kind, words, place) || e.InitialPressMouseButton != MouseButton.Left || button.GetVisualRoot() is not null)
        {
            return;
        }
        var at = e.GetPosition(root);
        Dispatcher.UIThread.Post(() =>
        {
            root.UpdateLayout();
            if ((root.InputHitTest(at) as Visual)?.FindAncestorOfType<Button>(includeSelf: true) is { IsEffectivelyEnabled: true } now
                && now.GetType() == kind && WordsOf(now) == words && Near(PlaceOf(now, root), place))
            {
                Click(now);
            }
        });
    }

    // the click as the button makes it itself: a tick ticked, a menu opened
    private static void Click(Button button)
    {
        switch (ControlAutomationPeer.CreatePeerForElement(button))
        {
            case IInvokeProvider invoke:
                invoke.Invoke();
                break;
            case IToggleProvider toggle:
                toggle.Toggle();
                break;
        }
    }

    // where a button's corner is in its window
    private static Point PlaceOf(Button button, TopLevel root) => button.TranslatePoint(default, root) ?? default;

    private static bool Near(Point a, Point b) => Math.Abs(a.X - b.X) <= 3 && Math.Abs(a.Y - b.Y) <= 3;

    private static string WordsOf(Button button) => string.Join('\n', button.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text));
}
