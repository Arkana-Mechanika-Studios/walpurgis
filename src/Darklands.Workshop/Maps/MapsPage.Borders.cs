using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Darklands.Content.Maps;
using Darklands.Simulation;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Overland;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Maps;

/// <content>
/// The borders with other lands, which the party crosses on foot: put down, dragged and taken out on the map like a town, with the other
/// square picked on the other land's map (<see cref="BorderOtherSide"/>). A border is in the file of one map and shown on both.
/// </content>
// Not in the original: the Workshop's page of maps.
internal sealed partial class MapsPage
{
    /// <summary>The form that asks where a border leads, while it is open.</summary>
    public BorderOtherSide? AskingWhere { get; private set; }

    /// <summary>The border chosen, or null.</summary>
    public OwnBorder? ChosenBorder => View?.ChosenBorder;

    /// <summary>The borders of the map shown, those another map's file has too.</summary>
    public IReadOnlyList<OwnBorder> BordersHere => _drawn is { } map ? OwnBorder.On(_project.Maps, map.Id, _project.Id) : [];

    /// <summary>What the page calls a land: the game's own, a map by its name, another mod's as the file names it.</summary>
    public string LandName(string land) => land == PlaceLand.Home ? "the game's lands" : land.Length == 0 ? "a land without a name" : _project.Maps.FirstOrDefault(m => m.Id == land)?.Name ?? land;

    /// <summary>The border, by its file and place there, whose mark is to be a picture of the author's, none being chosen yet.</summary>
    internal (string File, int Index)? OwnMarkAsked { get; set; }

    /// <summary>The card of the way back is unfolded in the panel of a border: it stays so when the panel is made anew.</summary>
    internal bool WayBackOpen { get; set; }

    private CardPreview? _cardPreview;
    private (PlacePreview? Preview, bool Read) _placePreview;

    /// <summary>Draws the card at a border as the player sees it.</summary>
    internal CardPreview CardPreview => _cardPreview ??= new CardPreview(_project.Game.Files.Root);

    /// <summary>Draws a piece of the travel map as the player sees it; null when the player's files cannot be read.</summary>
    internal PlacePreview? PlacePreview
    {
        get
        {
            if (!_placePreview.Read)
            {
                _placePreview = (MapPicker.PlacePreview.From(_project.Game.Files), true);
            }
            return _placePreview.Preview;
        }
    }

    /// <summary>The panel is made anew, as something in it opened or closed.</summary>
    internal void ShowAgain() => ShowPanel();

    /// <summary>The name the player reads on the card at a border for a land.</summary>
    public string LandAsRead(string land) => land == PlaceLand.Home ? CardPreview.Say("id:rw.lands.home") : LandName(land);

    // the borders on the view; the one chosen is known again by its place in the file and one of its squares
    private void ShowBorders()
    {
        if (View is not { } view)
        {
            return;
        }
        var here = BordersHere;
        view.Borders = [.. here.Select(b => (b, LandName(b.Beyond)))];
        if (view.ChosenBorder is { } was)
        {
            view.ChosenBorder = here.FirstOrDefault(b => (b.File, b.Index, b.Back) == (was.File, was.Index, was.Back) && (b.At == was.At || b.BeyondAt == was.BeyondAt))
                ?? here.FirstOrDefault(b => b.At == was.At);
        }
        ShowComesOut();
    }

    // where a party comes out that crosses to the chosen border
    private void ShowComesOut()
    {
        if (View is { } view)
        {
            view.ComesOut = view.ChosenBorder is { } border ? ComesOutAt(_drawn!.Id, border.At) : null;
        }
    }

    /// <summary>
    /// The square a party comes out on that crosses to the border on a square of a land; null: none, or the land is not known here.
    /// </summary>
    internal (int Column, int Row)? ComesOutAt(string land, (int Column, int Row) at)
    {
        var borders = OwnBorder.SquaresOn(_project.Maps, land, _project.Id);
        return _project.GroundOf(land) is { } ground && BorderSquare.WhyNot(ground.Squares, at.Column, at.Row, borders) is null
            ? LandBorders.ComesOut(ground.Squares, at, borders) : null;
    }

    /// <summary>Chooses a border, and brings it into the middle when <paramref name="centre"/> says so.</summary>
    public void ChooseBorder(OwnBorder border, bool centre)
    {
        if (View is not { } view)
        {
            return;
        }
        KeepTyped();
        view.ChosenSpot = null;
        view.ChosenBorder = view.Borders.Select(b => b.Border).FirstOrDefault(b => (b.File, b.Index, b.Back) == (border.File, border.Index, border.Back));
        _panelOpen = view.ChosenBorder is not null;
        ShowComesOut();
        CoverMap();
        if (view.ChosenBorder is { At: var (column, row) })
        {
            if (centre)
            {
                view.LookAt((column, row));
            }
            WhenLaidOut(() =>
            {
                var free = new Rect(0, 0, view.Bounds.Width - view.Covered, view.Bounds.Height);
                if (centre || !free.Deflate(24).Contains(view.PointOf(column, row)))
                {
                    view.Centre(column, row, centre ? WorldMapView.Near : 0);
                }
            });
        }
        ShowPanel();
    }

    /// <summary>Goes to the other side of a border, which is on another map of the mod.</summary>
    internal void GoBeyond(OwnBorder border)
    {
        if (border.BeyondAt is not { } there)
        {
            return;
        }
        GoTo(border.Beyond, null, there);
        if (BordersHere.FirstOrDefault(b => (b.File, b.Index, b.Back) == (border.File, border.Index, !border.Back)) is { } other)
        {
            ChooseBorder(other, centre: true);
        }
    }

    // ---- put down, dragged, taken out ----

    private Control NewBorder()
    {
        var button = WorkshopTheme.Outline(WorkshopTheme.IconText("plus", "Border", 13));
        button.Padding = new Thickness(10, 4);
        button.Click += (_, _) => BeginBorder();
        return Tips.Set(button, "Takes a border with another land in hand: click the square of the map where the party can cross, then the square on the other side.");
    }

    /// <summary>Takes a new border in hand; it is put down with a click on the map or with Enter.</summary>
    internal void BeginBorder()
    {
        if (WhyNoChange is { } why)
        {
            _say(why);
            return;
        }
        if (_drawn is { } map && !MapSteps.HasLand(map))
        {
            _say("There is no land to put it on yet: paint some first.");
            return;
        }
        Paint(false);
        Choose(null, centre: false);
        if (View is { } view)
        {
            view.Held = new MapHold(MapHoldKind.Border, "", null);
            view.Focus();
        }
    }

    // why what is held of a border cannot be on a square of the map shown, or null
    private string? WhyNoBorder((int Column, int Row) at) => _project.GroundOf(_drawn!.Id) is not { } ground ? "the land of this map cannot be read"
        : BorderOtherSide.Check(ground, at.Column, at.Row, OwnBorder.SquaresOn(_project.Maps, _drawn.Id, _project.Id, but: ChosenBorder)).Problem;

    // the border in hand put on a square: the chosen one moves there; of a new one the other side is asked
    private bool PutBorder((int Column, int Row) at)
    {
        if (WhyNoBorder(at) is { } why)
        {
            _say($"A border cannot be there: {why}.");
            return false;
        }
        if (ChosenBorder is { } border)
        {
            return MoveBorder(border, at) is null;
        }
        // (once the click is done with)
        Later(() => AskWhere(at, null));
        return true;
    }

    /// <summary>A border's square on the map shown put elsewhere. Returns why not, or null.</summary>
    internal string? MoveBorder(OwnBorder border, (int Column, int Row) at) => EditBorder(border, json =>
    {
        if (border.Back)
        {
            json["to"] = OwnBorder.To(_drawn!.Id, at);
        }
        else
        {
            json["at"] = new System.Text.Json.Nodes.JsonArray(at.Column, at.Row);
        }
    }, $"Moved the border with {LandName(border.Beyond)}", $"Moved the border with {LandName(border.Beyond)}.");

    /// <summary>
    /// Asks for the other square of a border at <paramref name="at"/>, or of <paramref name="border"/>, which then leads elsewhere.
    /// </summary>
    internal void AskWhere((int Column, int Row) at, OwnBorder? border)
    {
        if (_drawn is not { } map || _project.GroundOf(map.Id) is not { } ground)
        {
            return;
        }
        KeepTyped();
        border = border is null ? null : AsItIsNow(border);
        var words = ground.Words(at.Column, at.Row);
        AskingWhere = new BorderOtherSide(_project, map.Id, char.ToLowerInvariant(words[0]) + words[1..], border, done: (land, there) =>
        {
            CloseAskingWhere();
            if (border is null)
            {
                PutBorder(at, land, there);
            }
            else
            {
                LeadTo(border, land, there);
            }
        }, cancel: () =>
        {
            CloseAskingWhere();
            View?.Focus();
        });
        Content = AskingWhere;
    }

    // the border with the words kept since the page read it
    private OwnBorder AsItIsNow(OwnBorder border) =>
        _project.Maps.FirstOrDefault(m => m.Id == border.File) is { } map && MapEdits.InFile(map, border) is { } now ? border with { Json = now } : border;

    // back to the map
    private void CloseAskingWhere()
    {
        if (AskingWhere is not null)
        {
            AskingWhere = null;
            Content = _mapPage;
        }
    }

    /// <summary>A new border from a square of the map shown to a square of another land. Returns why it was refused, or null.</summary>
    internal string? PutBorder((int Column, int Row) at, string land, (int Column, int Row) there)
    {
        var refused = EditOf(_drawn!.Id, m => MapEdits.PutBorder(m, at, land, there, LandName(land)));
        if (refused is null && BordersHere.FirstOrDefault(b => b.At == at) is { } made)
        {
            ChooseBorder(made, centre: false);
        }
        return refused;
    }

    /// <summary>A border made to lead to another square, or another land. Returns why it was refused, or null.</summary>
    internal string? LeadTo(OwnBorder border, string land, (int Column, int Row) there)
    {
        var (label, said) = ($"Led the border to {LandName(land)}", $"The border leads to {LandName(land)} now.");
        KeepTyped();
        border = AsItIsNow(border);
        // one that the other map's file has, and that is to lead elsewhere, is this map's from now on
        if (border.Back && land != border.Beyond)
        {
            var (here, at) = (_drawn!.Id, border.At);
            var refused = _project.Together(label, () => _project.EditMap(border.File, m => MapEdits.TakeOutBorder(m, border, LandName(here))).Refused,
                () => _project.EditMap(here, m => MapEdits.PutBorder(m, at, land, there, LandName(land), from: border)).Refused);
            Told(refused, said);
            if (refused is null && BordersHere.FirstOrDefault(b => b.At == at) is { } made)
            {
                ChooseBorder(made, centre: false);
            }
            return refused;
        }
        return EditBorder(border, json =>
        {
            if (border.Back)
            {
                json["at"] = new System.Text.Json.Nodes.JsonArray(there.Column, there.Row);
            }
            else
            {
                json["to"] = OwnBorder.To(land, there);
            }
        }, label, said);
    }

    /// <summary>Takes a border out, on both sides. Returns why not, or null.</summary>
    internal string? TakeOutBorder(OwnBorder border)
    {
        var refused = EditOf(border.File, m => MapEdits.TakeOutBorder(m, border, LandName(border.Beyond)));
        View?.Focus();
        return refused;
    }

    /// <summary>One change of a border, in the file that has it. Returns why it was refused, or null.</summary>
    /// <param name="border">The border as the page knows it.</param>
    /// <param name="change">Changes its object.</param>
    /// <param name="label">What the Undo says of it.</param>
    /// <param name="said">What the status bar says.</param>
    internal string? EditBorder(OwnBorder border, Action<System.Text.Json.Nodes.JsonObject> change, string label, string said = "") =>
        EditOf(border.File, m => MapEdits.Border(m, border, change, label, said));

    // one change of a map's file, be it the one shown or the one beyond
    private string? EditOf(string file, Func<OwnMap, MapEdit> edit)
    {
        _walkAfter = CheckAfter;
        var (refused, said) = _project.EditMap(file, edit);
        Told(refused, said);
        return refused;
    }

    // what came of it, and the page after it
    private void Told(string? refused, string said)
    {
        if (refused is not null)
        {
            _say(refused);
            Refresh();
            ShowPanel();
            return;
        }
        if (said.Length > 0)
        {
            _say(said + (said.Contains("Took out", StringComparison.Ordinal) ? " Ctrl+Z puts it back." : ""));
        }
        Refresh();
        Changed?.Invoke();
    }

    // what the line under the map says of a border in hand
    private string HeldBorderWords(MapView view)
    {
        const string Keys = "Click or Enter puts it down, Esc lets go of it.";
        var name = ChosenBorder is { } border ? $"The border with {LandName(border.Beyond)}" : "The new border";
        return view.Looked is not var (column, row) ? $"{name}: go to the square where the party is to cross. {Keys}"
            : view.CannotStand is { } why ? $"{name} cannot be here: {why}."
            : $"{name}: {SpotWords.Of(_drawn!.Ground!, _drawn.Places, column, row)} {MapWords.Square((column, row))}. {Keys}"
                + (ChosenBorder is null ? " Then the map of the other land asks for the square there." : "");
    }

    // on the menu of a square with a border
    private bool AddBorderChanges(MenuFlyout menu, (int Column, int Row) at)
    {
        if (BordersHere.FirstOrDefault(b => b.At == at) is not { } border)
        {
            var put = new MenuItem { Header = "Put a border here…", Icon = WorkshopIcons.Make("plus", 15) };
            put.Click += (_, _) =>
            {
                Choose(null, centre: false);
                PutBorder(at);
            };
            menu.Items.Add(put);
            return false;
        }
        var move = new MenuItem { Header = "Move the border", Icon = WorkshopIcons.Make("pin", 15), InputGesture = new KeyGesture(Key.M) };
        move.Click += (_, _) =>
        {
            ChooseBorder(border, centre: false);
            Hold(MapHoldKind.Spot);
        };
        var takeOut = new MenuItem { Header = "Take the border out", Icon = WorkshopIcons.Make("x", 15), InputGesture = new KeyGesture(Key.Delete) };
        takeOut.Click += (_, _) => TakeOutBorder(border);
        menu.Items.Add(move);
        menu.Items.Add(takeOut);
        return true;
    }

    // ---- what the check says ----

    /// <summary>
    /// What the check says of the borders another map's file has with the map shown, at their squares here: its findings are of that map.
    /// </summary>
    private IEnumerable<MapFinding> FoundBeyond(string here, IEnumerable<(string Map, MapFinding Finding)> found)
    {
        var borders = OwnBorder.On(_project.Maps, here, _project.Id).Where(b => b.Back).ToList();
        foreach (var (map, finding) in found.Where(f => f.Map != here))
        {
            foreach (var border in borders.Where(b => b.File == map && b.BeyondAt == finding.Square && finding.Words.StartsWith(BorderName(b), StringComparison.Ordinal)))
            {
                yield return new MapFinding($"in the file of {LandName(map)}, {finding.Words}", finding.IsProblem, Square: border.At);
            }
        }
    }

    // how the check names a border: by its place in the file
    private static string BorderName(OwnBorder border) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"border {border.Index + 1}:");

    /// <summary>What the check says of a border of the map shown.</summary>
    internal IEnumerable<MapFinding> FindingsOf(OwnBorder border) => _findings.Where(f => f.Place is null && f.Square == border.At);

    // ---- the Try ----

    /// <summary>
    /// Starts the game a few steps before a border, on the side shown or on the other (<paramref name="beyond"/>). Returns what happened, in
    /// words.
    /// </summary>
    internal string TryBorder(OwnBorder border, bool beyond) => OnceChecked(() =>
    {
        if (TryWhyNot is { } why)
        {
            return why;
        }
        var (scenario, said) = BorderScenario(border, beyond);
        return scenario is null ? said : $"{_tryer(() => scenario)}{said}";
    });

    /// <summary>The scenario of <see cref="TryBorder"/> (the tests read it too), and what it cannot do, in words after the rest.</summary>
    internal (GameScenario? Scenario, string Said) BorderScenario(OwnBorder border, bool beyond)
    {
        var (from, at, to) = beyond ? (border.Beyond, border.BeyondAt, _drawn!.Id) : (_drawn!.Id, border.At, border.Beyond);
        if (at is not { } square || _project.GroundOf(from) is not { } ground)
        {
            return (null, $"The game cannot start there: {LandName(from)} is not at hand here.");
        }
        // a land the story has not opened yet: what it asks for is set, as for its ships
        var (way, can) = to == PlaceLand.Home ? (null, true) : WayToOpen(to);
        var start = RecordsTry.AtBorder(_project, ground, from, LandName(from), square, LandName(to), Time);
        return (RecordsTry.Holding(start, way, _project.Id), can ? ""
            : " Your condition for this land asks for more than a yes-or-no value or a quest, which the Try cannot set: the border is open only if it holds as the game starts.");
    }

    // of several conditions that open a map the first the Try can make true, and whether it can
    private (System.Text.Json.Nodes.JsonNode? Way, bool Can) WayToOpen(string map)
    {
        var ways = StoryWays.PassagesTo(_project.Story, map, _project.Id).Select(p => p.Passage["if"]).ToList();
        var way = ways.FirstOrDefault(w => w is null || RecordsTry.CanHold(w)) ?? ways.FirstOrDefault();
        return (way, way is null || RecordsTry.CanHold(way));
    }
}
