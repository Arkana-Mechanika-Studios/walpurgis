using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Shell;

/// <summary>
/// The small "↵ Enter" shown inside a number box while what is typed differs from what the mod holds (trip 9 of the guide's writer:
/// a number box applies only on Enter or on leaving it, and nothing but the box's edge said so). The numbers are not applied on
/// each key because one number is one step of the undo history, and drawing the page again on every key would take the focus out of
/// the box; the cue says what is waiting instead, and goes when the number is kept.
/// </summary>
// Not in the original: the Workshop's shell.
internal static class EnterCue
{
    /// <summary>The words of the cue's tip.</summary>
    public const string Tip = "Not kept yet: press Enter, or click somewhere else, to apply the number. It is one step you can take back with Undo.";

    /// <summary>
    /// Puts the cue inside <paramref name="box"/>, shown while its text differs from <paramref name="kept"/> (what the mod holds).
    /// Returns the call that draws it again: call it after the box applied or refused its text.
    /// </summary>
    /// <param name="box">The number box.</param>
    /// <param name="kept">The text the mod holds now, read each time the box changes.</param>
    public static Action Attach(TextBox box, Func<string?> kept)
    {
        var cue = new TextBlock
        {
            Text = "↵ Enter",
            FontSize = 11,
            Foreground = B(WorkshopTheme.Accent),
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
        };
        ToolTip.SetTip(cue, Tip);
        box.InnerRightContent = cue;
        void Draw() => cue.IsVisible = (box.Text ?? "") != (kept() ?? "");
        box.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty)
            {
                Draw();
            }
        };
        return Draw;
    }

    /// <summary>Whether the cue of <paramref name="box"/> is shown (the tests).</summary>
    public static bool IsShown(TextBox box) => box.InnerRightContent is TextBlock { Text: "↵ Enter", IsVisible: true };
}
