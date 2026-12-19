using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Darklands.Simulation.Mods;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The card editor's graph as a place to build in (CARDS-3): what a dot dragged to a page or a box, a page dragged from the palette,
/// a box moved, do to the card. Each is one step of the undo history; the boxes' places are kept beside the mod (EditorLayout).
/// </summary>
internal sealed partial class CardEditorView : IGraphActions
{
    // the graph of the card's pages, each page's worst problem marked, the boxes where the modder put them
    private Control Graph(ModCard card)
    {
        var marks = new Dictionary<string, MessageLevel>();
        foreach (var problem in _problems.Where(p => p.Card == card.Number && p.Page is not null))
        {
            marks[PageGraph.PageKey(problem.Page!)] = MessageLevel.Mistake;
        }
        foreach (var page in card.Pages.Where(p => Warnings(card, p).Count > 0))
        {
            marks.TryAdd(PageGraph.PageKey(page.Id), MessageLevel.Warning);
        }
        var placed = EditorLayout.Positions(_project.Layout, card.Number);
        var layout = PageGraph.Of(card, OwnCards(), CardTitle, placed);
        var view = new PageGraphView(layout, _page is null ? null : PageGraph.PageKey(_page), marks, this, EdgeTargets(card));
        var again = Small("Lay out again", placed.Count > 0
            ? "Puts every box of this card's graph back where the editor lays it out (the places you dragged them to are forgotten). Ctrl+Z takes it back."
            : "The boxes are where the editor lays them out: drag one to put it elsewhere, its place is kept.", () =>
            {
                _project.ClearLayout(card.Number);
                Changed?.Invoke();
                Refresh();
            }, placed.Count > 0);
        again.HorizontalAlignment = HorizontalAlignment.Right;
        var dock = new DockPanel();
        DockPanel.SetDock(again, Dock.Bottom);
        dock.Children.Add(again);
        dock.Children.Add(view);
        return dock;
    }

    // the mod's card numbers
    private List<int> OwnCards() => [.. _project.ModCardList.Select(c => c.Number)];

    // what the Workshop calls one of the mod's cards (its title, else its first words), or null for a card not the mod's
    private string? CardTitle(int number) => _project.ModCardOf(number)?.Display(40);

    /// <summary>The boxes above the graph a way out can be dropped on: back, the map, the six places, the mod's other cards, a game card.</summary>
    internal IReadOnlyList<EdgeTarget> EdgeTargets(ModCard card)
    {
        var edges = new List<EdgeTarget>
        {
            new("↩ back", PageTarget.Previous, "Back where the party came from: the place, the map, or the card before (\"previous\")."),
            new("the map", new PageTarget(TargetKind.Card, Card: CardWords.TravelMap), "The travel map (card 12): the party goes on its way."),
        };
        foreach (var way in WayIn.All)
        {
            var words = CardWords.WayWords(way.Name);
            edges.Add(new(words[4..], new PageTarget(TargetKind.Card, Card: way.DayCard),
                $"{Capital(words)} (card {Num(way.DayCard)}): the game's own menu there{(way.NightCard is null ? "" : ", by day")}."));
        }
        if (card.Overrides)
        {
            edges.Add(new("the game's card under it", new PageTarget(TargetKind.Original), "Goes on as the game's own card this card replaces would (\"original\")."));
        }
        foreach (var other in _project.ModCardList.Where(c => c.Number != card.Number))
        {
            edges.Add(new($"card {Num(other.Number)}" + (other.Title is not null ? " · " + other.Display(18) : ""), new PageTarget(TargetKind.Card, Card: other.Number), $"Card {Num(other.Number)} of this mod: {other.Display(80)}."));
        }
        edges.Add(new("game card #…", null, "Another of the game's cards: drop here, then type its number."));
        return edges;
    }

    private static string Capital(string words) => words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];

    /// <inheritdoc/>
    public void Open(string page) => ShowPage(page);

    /// <inheritdoc/>
    public string? Link(GraphDot dot, PageTarget target) => Edit(c => CardEdits.SetTarget(c, dot.Page, dot.Option, dot.Field, target));

    /// <inheritdoc/>
    public string? LinkToNewPage(GraphDot dot, double x, double y)
    {
        string? id = null;
        var refused = Edit(c =>
        {
            var added = CardEdits.AddPageOf(c, "text");
            if (added.Card is not { } withPage)
            {
                return added;
            }
            id = ModCard.Of(withPage).Pages[^1].Id;
            var linked = CardEdits.SetTarget(withPage, dot.Page, dot.Option, dot.Field, new PageTarget(TargetKind.Page, Page: id));
            return linked.Card is null ? linked : linked with { Label = $"Added page “{id}”, led to from the graph" };
        }, place: c => id is null ? null : Nudged(c, PageGraph.PageKey(id), x, y));
        if (refused is null && id is not null)
        {
            ShowPage(id);
        }
        return refused;
    }

    // a page dropped at (x, y) put where it covers no other box (CARDS-5), in the graph of the card as the edit leaves it
    private (string Box, double X, double Y) Nudged(System.Text.Json.Nodes.JsonObject card, string box, double x, double y)
    {
        var model = ModCard.Of(card);
        var graph = PageGraph.Of(model, OwnCards(), CardTitle, EditorLayout.Positions(_project.Layout, model.Number));
        var (fx, fy) = PageGraph.FreeSpot(graph, box, x, y);
        return (box, Math.Round(fx), Math.Round(fy));
    }

    /// <inheritdoc/>
    public void AskCardNumber(GraphDot dot, Control near)
    {
        var box = new NumericUpDown { Minimum = 0, Maximum = CardWords.LastCardNumber, Increment = 1, FormatString = "0", Width = 110, ShowButtonSpinner = false, Watermark = "number" };
        ToolTip.SetTip(box, "The card's number: the game's are 0 to 365 (12 is the map); a mod's new cards are 366 and up.");
        var flyout = new Flyout { Placement = PlacementMode.Bottom };
        var go = Small("Lead there", "Makes the way lead to the card of this number.", () =>
        {
            if (box.Value is decimal d)
            {
                flyout.Hide();
                Link(dot, new PageTarget(TargetKind.Card, Card: (int)d));
            }
        });
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter && box.Value is decimal d)
            {
                flyout.Hide();
                Link(dot, new PageTarget(TargetKind.Card, Card: (int)d));
            }
        };
        flyout.Content = new StackPanel
        {
            Spacing = 6,
            Margin = new Thickness(4),
            Children = { Words($"{Capital(dot.Words)} leads to the game's card number:", 13), new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { box, go } } },
        };
        flyout.ShowAt(near);
    }

    /// <inheritdoc/>
    public void MoveBox(string key, double x, double y)
    {
        if (_card is not int number)
        {
            return;
        }
        _project.MoveBox(number, key, Math.Round(x), Math.Round(y));
        Changed?.Invoke();
        Refresh();
    }

    /// <inheritdoc/>
    public string? AddPage(string kind, double? x, double? y)
    {
        var firstEnemy = _names.Enemies.FirstOrDefault()?.Value;
        string? id = null;
        var refused = Edit(c =>
        {
            var added = CardEdits.AddPageOf(c, kind, firstEnemy);
            id = added.Card is { } withPage ? ModCard.Of(withPage).Pages[^1].Id : null;
            return added;
        }, place: c => id is not null && x is double px && y is double py ? Nudged(c, PageGraph.PageKey(id), px, py) : null);
        if (refused is null && id is not null)
        {
            ShowPage(id);
        }
        return refused;
    }

}
