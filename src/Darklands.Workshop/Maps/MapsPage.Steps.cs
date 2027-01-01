using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Maps;

/// <content>
/// The line above a map that is not finished: the one thing that comes next (<see cref="MapSteps"/>), with the button that does it. It goes
/// by itself once the map can be tried.
/// </content>
// Not in the original: the Workshop's page of maps.
internal sealed partial class MapsPage
{
    private readonly ContentControl _step = new();

    // on a lower page than this the map needs the room: the line has no frame then
    private const double Low = 520;

    /// <summary>What the map shown still lacks before it can be tried, in words, or null: nothing, or there is no map.</summary>
    public string? NextStep => _drawn is { } map ? MapSteps.Next(_project, map) : null;

    // the words, whether the land is being painted and whether the page is low, when the line was last made: it is made anew only for others
    private (string? Words, bool Painting, bool Low) _stepShown;

    private void ShowStep()
    {
        var next = NextStep;
        _step.IsVisible = next is not null;
        var low = Bounds.Height is > 0 and < Low;
        if ((next, Painting, low) == _stepShown)
        {
            return;
        }
        _stepShown = (next, Painting, low);
        _step.Margin = low ? new Thickness(12, 3) : new Thickness(12, 8);
        _step.Content = next is null ? null : low ? StepRow(next) : Notice(StepRow(next));
    }

    private WrapPanel StepRow(string next)
    {
        var words = Words(next, 13.5);
        words.VerticalAlignment = VerticalAlignment.Center;
        var row = new WrapPanel { ItemSpacing = 12, LineSpacing = 6, Children = { words } };
        // (with the brush in hand there is nothing to press for the land)
        if (next != MapSteps.Land || !Painting)
        {
            row.Children.Add(next switch
            {
                MapSteps.Land => StepButton("brush", "Paint the land", PaintNew, "Takes the brush in hand. (P)"),
                MapSteps.Way => StepButton("eye", "Show me where", ShowAboutMap, "Shows what the map's own panel asks: ships from the game's lands, borders, and new games."),
                _ => StepButton("plus", "Put down a town", () => Begin(OwnSpot.Town), "Takes a new town in hand: click the square of the map where it is to stand."),
            });
        }
        return row;
    }

    private static Button StepButton(string icon, string words, Action click, string tip)
    {
        var button = WorkshopTheme.Primary(WorkshopTheme.IconText(icon, words, 13));
        button.Padding = new Thickness(10, 4);
        button.Click += (_, _) => click();
        return Tips.Set(button, tip);
    }

    // the panel of the map as a whole
    private void ShowAboutMap()
    {
        Paint(false);
        Choose(null, centre: false);
        _panelOpen = true;
        ShowPanel();
    }
}
