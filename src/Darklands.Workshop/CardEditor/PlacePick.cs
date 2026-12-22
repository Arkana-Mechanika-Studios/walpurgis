using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The places whose menus take a mod's line, as chips in two groups: "In a city" and "In the country". A click on a chip picks the
/// place; the chosen one is lit. Shown in the panel that opens under a button.
/// </summary>
// Not in the original: the Workshop's card editor.
internal static class PlacePick
{
    /// <summary>The panel of chips over <see cref="MenuPlaces.All"/>, <paramref name="selected"/> lit (null: none).</summary>
    public static Control Chips(string? selected, Action<string> picked)
    {
        var panel = new StackPanel { Spacing = 6, MaxWidth = 430 };
        foreach (var (heading, country) in new[] { ("In a city", false), ("In the country", true) })
        {
            panel.Children.Add(Words(heading, 12, WorkshopTheme.Helper));
            var chips = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var place in MenuPlaces.All.Where(p => p.Country == country))
            {
                var on = place.Way == selected;
                var chip = new ToggleButton
                {
                    Content = place.Chip,
                    IsChecked = on,
                    Tag = place.Way,
                    Padding = new Thickness(9, 3),
                    Margin = new Thickness(0, 0, 4, 4),
                    CornerRadius = new CornerRadius(10),
                    FontSize = 12.5,
                    Background = on ? B(WorkshopTheme.AccentSoft) : Brushes.Transparent,
                };
                chip.Click += (_, _) => picked(place.Way);
                chips.Children.Add(Tips.Set(chip, $"The menu of {place.Words}." + (MenuPlaces.NoteOf(place, "any") is { } note ? " " + note : "")));
            }
            panel.Children.Add(chips);
        }
        return panel;
    }

    /// <summary>Makes <paramref name="button"/> open the chips under it, with <paramref name="tip"/> as its tip.</summary>
    public static Button Opens(Button button, string tip, string? selected, Action<string> picked)
    {
        var flyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        flyout.Content = Chips(selected, way =>
        {
            flyout.Hide();
            picked(way);
        });
        button.Flyout = flyout;
        return Tips.Set(button, tip);
    }
}
