using Avalonia.Controls;
using Darklands.Simulation.Mods;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The card editor's storyboard as a place to build in: what a click on a box, a handle dragged onto a box or onto the empty board,
/// a page dragged from the bar at the foot, a box moved, do to the card. Each is one step of the undo history; the boxes' places are
/// kept beside the mod (EditorLayout).
/// </summary>
internal sealed partial class CardEditorView : IBoardActions
{
    // the next board brings the page open into view (a page opened from outside the board: a problem, a new page)
    private bool _reveal;

    // the storyboard of the card, each page's worst problem marked, the boxes where the modder put them
    private Control Board(ModCard card)
    {
        var marks = new Dictionary<string, MessageLevel>();
        foreach (var problem in _problems.Where(p => p.Card == card.Number && p.Page is not null))
        {
            marks[StoryBoard.PageKey(problem.Page!)] = MessageLevel.Mistake;
        }
        foreach (var page in card.Pages.Where(p => Warnings(card, p).Count > 0))
        {
            marks.TryAdd(StoryBoard.PageKey(page.Id), MessageLevel.Warning);
        }
        if (!_views.TryGetValue(card.Number, out var view))
        {
            view = new BoardViewState();
            _views[card.Number] = view;
        }
        var reveal = _reveal;
        _reveal = false;
        return new StoryBoardView(BoardOf(card), _settings || _picker || _page is null ? null : StoryBoard.PageKey(_page), marks, this, view, reveal, PictureTile(card));
    }

    /// <summary>The storyboard of <paramref name="card"/> as the board draws it now (the boxes where the modder put them).</summary>
    internal StoryBoardLayout BoardOf(ModCard card) =>
        StoryBoard.Of(card, OwnCards(), CardTitle, EditorLayout.Positions(_project.Layout, card.Number), _project.NameOf, ArrivalOf(card), _names.Quests);

    // the mod's card numbers
    private List<int> OwnCards() => [.. _project.ModCardList.Select(c => c.Number)];

    // what the Workshop calls one of the mod's cards (its title, else its first words), or null for a card not the mod's
    private string? CardTitle(int number) => _project.ModCardOf(number)?.Display(40);

    /// <summary>
    /// Where the card is reached from, for the Start marker and the "back" pills: the place of its first line on a menu, or the map
    /// for an encounter or a spot; null when none of them leads to it (the party then comes from another card, or nowhere yet).
    /// </summary>
    internal Arrival? ArrivalOf(ModCard card)
    {
        var line = StoryWays.Lines(_project.Story, card.Number).FirstOrDefault();
        if (line.Line is not null && CardPhrases.Str(line.Line["at"]) is { } at && WayIn.All.Any(w => w.Name == at))
        {
            var place = CardWords.WayWords(at);
            return new Arrival("from " + place, place);
        }
        return StoryWays.Encounters(_project.Story, card.Number).Count > 0 ? new Arrival("met on the road", "the map")
            : StoryWays.Arrivals(_project.Story, card.Number).Count > 0 ? new Arrival("on coming to a place of a map", "the map")
            : StoryWays.MapEvents(_project.Story, card.Number).Count > 0 ? new Arrival("at a spot on the map", "the map")
            : StoryWays.Events(_project.Story, card.Number) is [var (_, e), ..] ? new Arrival(EventInWords(e), "where the party was") : null;
    }

    // ---- what the board does ----

    /// <inheritdoc/>
    public void Open(string page) => ShowPage(page);

    /// <inheritdoc/>
    public void Deselect() => CloseDrawer();

    /// <inheritdoc/>
    public string? Link(BoardRow row, string page) => Link(row, new PageTarget(TargetKind.Page, page));

    /// <summary>Makes a way out (a row of a box) lead to <paramref name="target"/>; returns why it was refused, or null.</summary>
    internal string? Link(BoardRow row, PageTarget target) => Edit(c => CardEdits.SetTarget(c, row.Page, row.Option, row.Field, Now(target)));

    /// <inheritdoc/>
    public string? LinkToNewPage(BoardRow row, double x, double y) => LeadToNewPage(row.Page, row.Option, row.Field, x, y);

    /// <summary>
    /// Makes a new page of text and has a way of a page (or of its choice) lead to it, in one step of the history, then opens it: at
    /// (x, y) on the board when given, else where the editor lays it out. Returns why it was refused, or null.
    /// </summary>
    internal string? LeadToNewPage(int page, int? option, string field, double? x = null, double? y = null)
    {
        Picking = null;
        string? id = null;
        var refused = Edit(c =>
        {
            var added = CardEdits.AddPageOf(c, "text");
            if (added.Card is not { } withPage)
            {
                return added;
            }
            id = ModCard.Of(withPage).Pages[^1].Id;
            var linked = CardEdits.SetTarget(withPage, page, option, field, new PageTarget(TargetKind.Page, Page: id));
            return linked.Card is null ? linked : linked with { Label = $"Added page “{id}”, led to from page “{ModCard.Of(c).Pages[page].Id}”" };
        }, place: c => id is not null && x is double px && y is double py ? Nudged(c, StoryBoard.PageKey(id), px, py) : null);
        if (refused is null && id is not null)
        {
            ShowPage(id);
        }
        return refused;
    }

    // a page dropped at (x, y) put where it covers no other box, in the board of the card as the edit leaves it
    private (string Box, double X, double Y) Nudged(System.Text.Json.Nodes.JsonObject card, string box, double x, double y)
    {
        var model = ModCard.Of(card);
        var board = StoryBoard.Of(model, OwnCards(), CardTitle, EditorLayout.Positions(_project.Layout, model.Number), quests: _names.Quests);
        var (fx, fy) = StoryBoard.FreeSpot(board, box, x, y);
        return (box, Math.Round(fx), Math.Round(fy));
    }

    /// <inheritdoc/>
    public void MoveBox(string key, double x, double y)
    {
        if (_card is not int number)
        {
            return;
        }
        // (the box of a page whose title is kept only now)
        OpenBoxes.HandIn(this);
        const string page = "page:";
        key = key.StartsWith(page, StringComparison.Ordinal) ? StoryBoard.PageKey(NameNow(key[page.Length..])) : key;
        _project.MoveBox(number, key, Math.Round(x), Math.Round(y));
        Changed?.Invoke();
        Refresh();
    }

    /// <summary>Adds a page of a kind (<see cref="CardEdits.PageKinds"/>) where the modder dropped it, or in the middle of what is in view.</summary>
    public string? AddPage(string kind, double x, double y) => AddPageOfKind(kind, x, y);

    /// <summary>Adds a page of a kind, at (x, y) on the board when given (else where the editor lays it out) and opens it.</summary>
    internal string? AddPageOfKind(string kind, double? x, double? y)
    {
        var firstEnemy = _names.Enemies.FirstOrDefault()?.Value;
        string? id = null;
        var refused = Edit(c =>
        {
            var added = CardEdits.AddPageOf(c, kind, firstEnemy);
            id = added.Card is { } withPage ? ModCard.Of(withPage).Pages[^1].Id : null;
            return added;
        }, place: c => id is not null && x is double px && y is double py ? Nudged(c, StoryBoard.PageKey(id), px, py) : null);
        if (refused is null && id is not null)
        {
            ShowPage(id);
        }
        return refused;
    }
}
