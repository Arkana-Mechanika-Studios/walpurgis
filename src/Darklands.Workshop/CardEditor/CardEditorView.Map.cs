using Avalonia.Controls;
using Darklands.Simulation.Mods;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The story map as the card editor's landing page (CARDS-10): every card of the mod on one board, with the ways in and the arrows
/// between cards (<see cref="StoryMap"/>), drawn by the storyboard's own view. A card opens as its storyboard by its Open button or a
/// double click; the "Story map" tab at the left of the tabs brings the map back. Boxes the modder moves are kept in
/// workshop-layout.json with the others (under the layout's card 0).
/// </summary>
internal sealed partial class CardEditorView
{
    // the map is shown, not a card's storyboard: the editor starts on it, a card shown (a tab, a problem, a new card) leaves it
    private bool _map
    {
        get;
        set => Showing(ref field, value);
    } = true;

    // the zoom and place of the map, kept between redraws (like each card's)
    private readonly BoardViewState _mapView = new();

    /// <summary>The story map is shown (the tests), not a card's storyboard.</summary>
    internal bool MapShown => _map;

    /// <summary>The first-time guide of the story map is shown over it (the tests).</summary>
    internal bool MapGuideShown => _store is { StoryMapGuideDismissed: false };

    /// <summary>Shows the story map (the tab; "back to the map").</summary>
    internal void ShowMap()
    {
        _map = true;
        _page = null;
        _settings = false;
        _picker = false;
        _pickerFromSettings = false;
        Picking = null;
        _refused = null;
        Refresh();
    }

    /// <summary>The story map as the board draws it now (the boxes where the modder put them).</summary>
    internal StoryBoardLayout MapOf() =>
        StoryMap.Of(_project.ModCardList, _project.Story, CardTitle, EditorLayout.Positions(_project.Layout, StoryMap.LayoutCard), ArrivalOf, MapPicture,
            SpotOnItsLand, EventInWords, _project.PlaceOnMaps, LandOfSpot);

    // the board of the map, a card with a problem marked
    private Control MapBoard()
    {
        var marks = new Dictionary<string, MessageLevel>();
        foreach (var problem in _problems)
        {
            marks[StoryMap.CardKey(problem.Card)] = MessageLevel.Mistake;
        }
        return new StoryBoardView(MapOf(), null, marks, new MapActions(this), _mapView, map: true);
    }

    // a card's small picture for its box on the map, or null when the editor can draw none
    private object? MapPicture(ModCard card) => PictureImage(card, StoryMap.PictureWidth);

    // what the board does on the map: open a card, keep a box where it was dropped; no page is added and no way made
    private sealed class MapActions(CardEditorView editor) : IBoardActions
    {
        private const string Refusal = "Open the card to change where its pages lead.";

        public void Open(string page)
        {
            if (int.TryParse(page, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number))
            {
                editor.Show(number);
            }
        }

        public void Deselect()
        {
        }

        public string? Link(BoardRow row, string page) => Refusal;

        public string? LinkToNewPage(BoardRow row, double x, double y) => Refusal;

        public void MoveBox(string key, double x, double y)
        {
            editor._project.MoveBox(StoryMap.LayoutCard, key, Math.Round(x), Math.Round(y));
            editor.Changed?.Invoke();
            editor.Refresh();
        }

        public string? AddPage(string kind, double x, double y) => Refusal;
    }

    // the map's guide: what the boxes and arrows are, and how to open a card
    private static Avalonia.Controls.Documents.Inline[] MapGuideWords() =>
    [
        new Avalonia.Controls.Documents.Run("The story map shows the whole mod.") { FontWeight = Avalonia.Media.FontWeight.SemiBold },
        new Avalonia.Controls.Documents.Run(" Green boxes are the ways in (a line on a menu, the road, a spot on the map, a date); each other box is a card. An arrow shows where a way leads. Press "),
        new Avalonia.Controls.Documents.Run("Open") { FontWeight = Avalonia.Media.FontWeight.SemiBold },
        new Avalonia.Controls.Documents.Run(" on a card, or double-click it, to build its pages; the "),
        new Avalonia.Controls.Documents.Run("Story map") { FontWeight = Avalonia.Media.FontWeight.SemiBold },
        new Avalonia.Controls.Documents.Run(" tab brings you back."),
    ];
}
