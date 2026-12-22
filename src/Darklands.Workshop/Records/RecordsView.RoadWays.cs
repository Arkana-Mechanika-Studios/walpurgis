using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// What the "On the road, at gates" page tells a newcomer about adding a way to a card (trip 4 of the guide's writer): where it is
/// done in the Workshop (the card's settings, "Where the player finds it"), where the format is described, and an "Add a line…" /
/// "Meet a card on the road…" button that opens the settings of the card the modder chooses. The page only lists; the card editor
/// edits.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsView
{
    /// <summary>Raised when a card's settings are to be opened at "Where the player finds it" (the shell shows the card editor there).</summary>
    internal event Action<int>? OpenCardSettings;

    /// <summary>The words of an empty encounters list: how to make a card met on the road, in the Workshop.</summary>
    internal const string NoEncountersWords = "The mod has no encounters. To make a card met on the road, open the card (Story › Cards), then Card settings › "
        + "Where the player finds it › + Met on the road.";

    /// <summary>The words of an empty list of lines on the game's menus: how to add one, in the Workshop.</summary>
    internal const string NoLinesWords = "The mod adds no line to the game's menus (the city gate, the city square, the main street, the inn, the church, a "
        + "village's square). To add one, open the card it leads to (Story › Cards), then Card settings › Where the player finds it › A line on a menu.";

    /// <summary>Opens the settings of card <paramref name="number"/> at "Where the player finds it" (the buttons here and the tests).</summary>
    internal void OpenWhereSettings(int number) => OpenCardSettings?.Invoke(number);

    // "Add a line…" or "Meet a card on the road…": a list of the mod's cards; the one chosen has its settings opened where the way is added
    private Control AddWayButton(string words, string tip)
    {
        var cards = Project?.ModCardList.Where(c => c.Number >= Darklands.Workshop.CardEditor.CardWords.FirstNewCard).ToList() ?? [];
        var button = WorkshopTheme.Outline(new TextBlock { Text = words });
        if (cards.Count == 0)
        {
            button.IsEnabled = false;
            Tips.Set(button, "The mod has no card of its own yet: make one under Story › Cards, then come back.");
            return button;
        }
        var menu = new MenuFlyout();
        foreach (var card in cards)
        {
            var number = card.Number;
            var item = new MenuItem { Header = $"{card.Display(40)} (card {number})" };
            item.Click += (_, _) => OpenWhereSettings(number);
            menu.Items.Add(item);
        }
        button.Flyout = menu;
        return Tips.Set(button, tip + " Choose the card; its settings open at \"Where the player finds it\".");
    }

    // a button that opens a part of the format's reference in the web browser
    private Button ReferenceLink(string words, string address)
    {
        var link = WorkshopTheme.Ghost(new TextBlock { Text = words, FontSize = 12.5 });
        link.Click += (_, _) => _ = TopLevel.GetTopLevel(this)?.Launcher.LaunchUriAsync(new Uri(address));
        return Tips.Set(link, "Opens the format's reference in your web browser: " + address);
    }

    // the references of the format
    private Control GuideLinks()
    {
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(0, 4, 0, 8),
            Children = { Words("The format, in the reference:", 12, WorkshopTheme.Muted), ReferenceLink("Encounters", WorkshopLinks.EncountersReference), ReferenceLink("Spots on the map", WorkshopLinks.MapEventsReference), ReferenceLink("Events on a date", WorkshopLinks.EventsReference), ReferenceLink("Lines on the game's menus", WorkshopLinks.LinesReference) },
        };
    }
}
