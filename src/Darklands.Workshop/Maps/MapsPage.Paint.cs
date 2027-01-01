using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Darklands.Content.Maps;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Maps;

/// <content>
/// Painting the land (docs/workshop/14-maps.md "Painting the land"): while it is on, the brushes stand in the place of the row of kinds, the
/// panel is put away, and the map takes strokes (<see cref="LandStroke"/>). Each stroke, line or fill is one step of the undo.
/// </content>
// Not in the original: the Workshop's page of maps.
internal sealed partial class MapsPage
{
    private readonly BrushInHand _hand = new();

    // the bar and the tiles its pictures were made of
    private (BrushBar Bar, string Map, string Tiles)? _brushes;

    /// <summary>The land is being painted.</summary>
    public bool Painting { get; private set; }

    /// <summary>The brushes, while the land is being painted.</summary>
    public BrushBar? BrushBar => Painting ? _brushes?.Bar : null;

    /// <summary>Begins to paint the land of the map shown, or ends it.</summary>
    public void Paint(bool on)
    {
        if (on && WhyNoChange is { } why)
        {
            _say(why);
            return;
        }
        if (on == Painting || View is not { } view)
        {
            Painting &= on;
            return;
        }
        if (on)
        {
            view.LetGo();
        }
        (Painting, _cut) = (on, null);
        KeepRoom();
        ShowRoom(view, on ? _drawn : null);
        view.Paint(on ? _hand : null, on ? new LandKeep(_drawn!, _project.MapStory) : null);
        ShowTop();
        ShowPanel();
        view.Focus();
    }

    // the brush in hand on a map just begun: on an empty sea it paints land, and broadly
    private void PaintNew()
    {
        if (_drawn is { } map && !MapSteps.HasLand(map))
        {
            (_hand.Brush, _hand.Tool, _hand.Size) = (LandBrush.Of(FirstLand)!, PaintTool.Brush, BrushInHand.MostSize);
        }
        Paint(true);
    }

    // the plain's letter
    private const char FirstLand = '_';

    // the button among the tools
    private Button PaintButton()
    {
        var words = WorkshopTheme.IconText("brush", Painting ? "Done painting" : "Paint the land", 13);
        var button = Painting ? WorkshopTheme.Primary(words) : WorkshopTheme.Outline(words);
        button.Padding = new Avalonia.Thickness(10, 4);
        button.Click += (_, _) => Paint(!Painting);
        AutomationProperties.SetName(button, Painting ? "Done painting" : "Paint the land");
        return Tips.Set(button, Painting ? "Lays the brush down. (Esc)" : "Paints the sea, woods, hills, rivers and roads of the map with a brush. (P)");
    }

    // the brushes in the place of the kinds
    private void PlaceBrushes(Panel rows)
    {
        _kinds.IsVisible = !Painting;
        if (!Painting || _drawn is not { } map)
        {
            return;
        }
        if (_brushes is not var (_, of, tiles) || of != map.Id || tiles != MapTiles.Signature(map.Tiles))
        {
            var look = TileLook.Of(_project.Game.Files, $"{_project.Id}:{map.Id}", map.Tiles, "", small: true);
            var bar = new BrushBar(_hand, look, () => View?.BrushChanged());
            bar.Chosen += () =>
            {
                if (Painting)
                {
                    View?.Focus();
                }
            };
            _brushes = (bar, map.Id, MapTiles.Signature(map.Tiles));
        }
        Free(_brushes.Value.Bar);
        rows.Children.Add(_brushes.Value.Bar);
        Free(_room);
        rows.Children.Add(_room);
    }

    // over the map, before one begins to paint: what its rows can take. Nothing is said of a map on which every row can take anything
    private readonly TextBlock _room = Words("", 12.5, WorkshopTheme.Muted);

    /// <summary>What there is to know of the room in the map's rows, or "".</summary>
    public string RoomWords => Painting && _room.IsVisible ? _room.Text ?? "" : "";

    private void ShowRoom(MapView view, OwnMap? map)
    {
        view.Room = map is { Draft.Land: { } land, Land: { } size } ? LandRoom.Of(land, size.Columns, size.Rows, view.Room) : null;
        _room.Text = view.Room?.Words ?? "";
        _room.IsVisible = _room.Text.Length > 0;
        _room.Foreground = B(view.Room is { Full: > 0 } ? WorkshopTheme.Warn : WorkshopTheme.Muted);
    }

    private void ListenToBrush(MapView view)
    {
        view.Painted += TakeStroke;
        view.CannotFill += _say;
        view.PaintChanged += SayLooked;
        view.PaintLeft += () => Paint(false);
        view.PickedUp += PickUp;
        KeepBrush();
    }

    // the brush in hand over the map as it is now
    private void KeepBrush()
    {
        if (!Painting || View is not { } view || _drawn is not { } map)
        {
            return;
        }
        var keep = new LandKeep(map, _project.MapStory);
        ShowRoom(view, map);
        if (view.Hand is null)
        {
            view.Paint(_hand, keep);
        }
        else
        {
            view.Keep(keep);
        }
    }

    // the land under the pointer goes on the brush, the very letter where its sort has several
    private void PickUp(char letter)
    {
        if (LandBrush.Of(letter) is { } brush && BrushBar is { } bar)
        {
            bar.Take(letter);
            _say($"{brush.Words} is on the brush"
                + (brush.Letters.Length > 1 ? $", always the kind you took up ({LandBrush.LetterWords(letter)}). The small arrow on its picture lets it go on with others." : "."));
        }
    }

    // a stroke is being taken over: the map changes by it, and by nothing else
    private bool _taking;

    // a land of so many squares is checked before one looks up from the brush (about 50 ms for 300,000); a larger one takes half a second
    private const int CheckedAtOnce = 400_000;
    private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(400);

    // what the finished check said, and of which map: another stroke or an Undo makes it another map, of which nothing is known yet
    private (OwnMap Map, IReadOnlyList<MapFinding> Findings)? _known;

    // the last stroke, while it is not judged yet: the check of the map right before it, what lies dry by it, and what was said of it. When a
    // stroke before it was not judged either, Earlier is the check from before that one
    private Stroked? _judged;

    private sealed record Stroked(Task<IReadOnlyList<MapFinding>> Before, Task<IReadOnlyList<MapFinding>>? Earlier, IReadOnlyList<MapFinding> Dried, string Said);

    // the check of the map as it stands, which goes on beside the page
    private Task<IReadOnlyList<MapFinding>> CheckOf(OwnMap map)
    {
        return _known is { } known && ReferenceEquals(known.Map, map) ? Task.FromResult(known.Findings) : Wait(_project.MapFindingsNow(), map.Id);

        static async Task<IReadOnlyList<MapFinding>> Wait(Task<IReadOnlyList<(string Map, MapFinding Finding)>> check, string id) =>
            [.. (await check.ConfigureAwait(false)).Where(f => f.Map == id).Select(f => f.Finding)];
    }

    // what the check finds, if it is done in a moment, as it is on all but the largest lands; else null
    private static IReadOnlyList<MapFinding>? InAMoment(Task<IReadOnlyList<MapFinding>> check, OwnMap map)
    {
        try
        {
            return check.IsCompletedSuccessfully || map.Land is { } land && land.Columns * land.Rows <= CheckedAtOnce && check.Wait(Moment) ? check.Result : null;
        }
        catch (AggregateException)
        {
            // (why is told by the one who waits for the check to the end: Walked)
            return null;
        }
    }

    // a stroke, a line or a fill becomes a change of the map. What it cuts off the game's own check says: on all but the largest lands it is
    // done at once, and there the words come as soon as it is
    private void TakeStroke(LandStroke stroke)
    {
        if (_drawn is not { } map || View is not { } view)
        {
            return;
        }
        var done = stroke.Done(map);
        if (done.Refused is null && done.Draft == map.Draft)
        {
            view.LeftOut = stroke.LeftOut;
            if (done.Said.Length > 0)
            {
                _say(done.Said);
            }
            return;
        }
        // (begun now, while the map is as it was; a stroke not judged yet goes on with this one)
        var before = CheckOf(map);
        InAMoment(before, map);
        var waiting = _judged;
        var dried = done.Refused is null ? LandReach.Dried(map, stroke) : [];
        string? refused;
        _taking = true;
        try
        {
            refused = Edit(now => ReferenceEquals(now, map) ? done : stroke.Done(now));
        }
        finally
        {
            _taking = false;
        }
        if (refused is not null || _drawn is not { } painted)
        {
            return;
        }
        view.LeftOut = stroke.LeftOut;
        _judged = new Stroked(before, waiting?.Earlier ?? waiting?.Before, dried, done.Said);
        if (InAMoment(CheckOf(painted), painted) is { } found)
        {
            Found(painted, found);
        }
        else if (dried.Count > 0)
        {
            // (what lies dry is known at once)
            SayCut(dried, " Ctrl+Z takes the brush's stroke back.", done.Said);
        }
    }

    // says what the last stroke did to the map as a whole, now that the check of the map with it is done. The one of the map before it may
    // still be on its way, when it was painted right after another: without it nobody knows which of the two did it
    private async Task Judge(IReadOnlyList<MapFinding> found)
    {
        if (_judged is not { } stroke)
        {
            return;
        }
        IReadOnlyList<MapFinding> before, earlier;
        try
        {
            before = stroke.Before.IsCompleted ? stroke.Before.Result : await stroke.Before.ConfigureAwait(true);
            earlier = stroke.Earlier is not { } check ? before : check.IsCompleted ? check.Result : await check.ConfigureAwait(true);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // (why the check of the map as it was failed was told then: only what lies dry is this stroke's doing for certain)
            (before, earlier) = (found, found);
        }
        // another stroke or an Undo came meanwhile
        if (!ReferenceEquals(_judged, stroke))
        {
            return;
        }
        _judged = null;
        if ((IReadOnlyList<MapFinding>)[.. LandReach.New(before, found), .. stroke.Dried] is { Count: > 0 } broken)
        {
            SayCut(broken, " Ctrl+Z takes the brush's stroke back.", stroke.Said);
        }
        else if (LandReach.New(earlier, found) is { Count: > 0 } old)
        {
            SayCut(old, " That was a stroke before the last one: Ctrl+Z takes them back one by one.", stroke.Said);
        }
    }

    private void SayCut(IReadOnlyList<MapFinding> broken, string back, string said)
    {
        var more = broken.Skip(1).Count(f => f.Place is not null || f.Square is not null);
        var first = broken[0].Words;
        _cut = $"{char.ToUpperInvariant(first[0])}{first[1..]}.{(more > 0 ? $" ({Counted.Of(more, "more is", "more are")} marked on the map.)" : "")}{back}";
        _say($"{_cut} {said}");
        SayLooked();
    }

    // what the last stroke cut off, in words, until the next one or an Undo: the line under the map tells of it
    private string? _cut;

    /// <summary>
    /// Makes a stroke that is held a change of the map, as if the button were let go: before a Save, or before the mod is left.
    /// </summary>
    internal void KeepStroke() => View?.KeepStroke();

    /// <summary>Drops a stroke that is held, which is all an Undo takes back then; false: none is.</summary>
    internal bool TakeBackStroke()
    {
        if (View?.TakeBackStroke() != true)
        {
            return false;
        }
        _say("What you were painting is gone. The map is as it was before.");
        return true;
    }

    // the keys that go by the character that was typed: it lies elsewhere on other keyboards, a bracket on some with AltGr, which says Ctrl
    // and Alt too, and on a French one the digits with Shift, and - on the key of the 6
    private bool TypedKey(string? typed, KeyModifiers with)
    {
        if (BrushBar is not { } bar)
        {
            return false;
        }
        switch (typed)
        {
            case "[" or "]":
                bar.Change(h => h.Size = Math.Clamp(h.Size + (typed == "]" ? 1 : -1), 1, BrushInHand.MostSize));
                return true;
            case [>= '1' and <= '9'] when (with & ~KeyModifiers.Shift) == 0:
                bar.Change(h => h.Brush = LandBrush.All[typed[0] - '1']);
                return true;
            case "+" or "-" when (with & ~KeyModifiers.Shift) == 0 && View is { } view && MapView.Nearer(typed) is { } times:
                view.ZoomBy(times);
                return true;
            default:
                return false;
        }
    }

    // the keys of the painting that are not the map's own: true when it was one
    private bool BrushKey(Key key)
    {
        if (BrushBar is not { } bar)
        {
            return false;
        }
        var at = LandBrush.All.ToList().IndexOf(_hand.Brush);
        switch (key)
        {
            case >= Key.D1 and <= Key.D9:
                Take(key - Key.D1);
                break;
            case >= Key.NumPad1 and <= Key.NumPad9:
                Take(key - Key.NumPad1);
                break;
            case Key.PageDown:
                Take((at + 1) % LandBrush.All.Count);
                break;
            case Key.PageUp:
                Take((at + LandBrush.All.Count - 1) % LandBrush.All.Count);
                break;
            case Key.R:
                bar.Change(h => h.Brush = LandBrush.All.First(b => b.Letters[0] == LandBrush.Road));
                break;
            case Key.N:
                bar.Change(h => h.Size = Math.Max(1, h.Size - 1));
                break;
            case Key.W:
                bar.Change(h => h.Size = Math.Min(BrushInHand.MostSize, h.Size + 1));
                break;
            case Key.B:
                bar.Change(h => h.Tool = PaintTool.Brush);
                break;
            case Key.L:
                bar.Change(h => h.Tool = h.Tool == PaintTool.Line ? PaintTool.Brush : PaintTool.Line);
                break;
            case Key.F:
                bar.Change(h => h.Tool = h.Tool == PaintTool.Fill ? PaintTool.Brush : PaintTool.Fill);
                break;
            case Key.P or Key.Escape:
                Paint(false);
                break;
            default:
                return false;
        }
        return true;

        void Take(int brush) => bar.Change(h => h.Brush = LandBrush.All[brush]);
    }

    // the line under the map while the land is painted: the brush, what stays, the square, and what to do
    private string BrushWords(MapView view)
    {
        if (_cut is not null && view.Stroke is null && !view.InLine)
        {
            return _cut;
        }
        var brush = _hand.Brush.Words + (_hand.Wide > 1 && _hand.Tool != PaintTool.Fill ? $", {_hand.Wide} squares wide" : "");
        if (view.Stays is { } stays)
        {
            return $"{brush}. The brush goes round {stays}: that stays as it is.";
        }
        var what = _hand.Tool switch
        {
            PaintTool.Fill => "a click fills the whole stretch of one land",
            PaintTool.Line when view.InLine => "click where the line goes next; Esc ends it",
            PaintTool.Line => "drag from one end of the line to the other, or click from bend to bend",
            _ => "drag to paint",
        };
        if (view.RoomHere is { } left && LandRoom.RowWords(left) is { Length: > 0 } room)
        {
            return $"{brush}. {room} A longer stretch of the land beside it still fits.";
        }
        var here = view.Looked is var (column, row) && _drawn is { Ground: { } ground } map
            ? $" Here: {SpotWords.Of(ground, map.Places, column, row)} {MapWords.Square((column, row))}." : "";
        return $"{brush}: {what}.{here} A right click takes up the land there, a right drag moves the map.";
    }
}
