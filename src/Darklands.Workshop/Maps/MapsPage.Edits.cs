using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Darklands.Content.Maps;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Maps;

/// <summary>
/// Changing a map on its page: towns and places put down, dragged and taken out, ships drawn from town to town, and what the panel's fields
/// set. Each is a step of the undo (<see cref="RecordsProject.EditMap"/>) and is said in the status bar; the view stays where it is and only
/// the squares changed are drawn anew. Nothing is written before Save.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed partial class MapsPage
{
    // who ruled each town before another lord could take it, by the codes of its map and the town, for as long as the page is open
    private readonly Dictionary<(string Map, string? Town), string> _rulesBefore = [];

    /// <summary>
    /// Who ruled a town before another lord could take it, in the file's word; null: nothing was there, or it is not known.
    /// </summary>
    internal string? RuleBefore(OwnSpot town) => _rulesBefore.GetValueOrDefault((_shown ?? "", town.Id));

    /// <summary>
    /// Keeps who rules a town, before the word goes because another lord may take it (<see cref="MapEdits.ChangesHands"/>).
    /// </summary>
    internal void KeepRule(OwnSpot town)
    {
        ForgetRule(town);
        if (MapEdits.RuleWithoutUse(town) is { } rule)
        {
            _rulesBefore[(_shown ?? "", town.Id)] = rule;
        }
    }

    /// <summary>Forgets it: the town has been made like another since.</summary>
    internal void ForgetRule(OwnSpot town) => _rulesBefore.Remove((_shown ?? "", town.Id));

    /// <summary>How long after a change the game's walk over the map begins: a row of changes asks for one walk.</summary>
    private static readonly TimeSpan CheckAfter = TimeSpan.FromMilliseconds(400);

    // how long the next walk waits: only a change on this page is likely to be followed by another at once
    private TimeSpan _walkAfter;

    // the questions asked at every square of what is held, kept while the same is held over the same map
    private (OwnMap Map, MapHold Held, MapStand Stand)? _stand;

    /// <summary>
    /// Puts a change of the map shown in place and says what came of it. Returns why it was refused, or null; <paramref name="chosen"/> is
    /// the town or place chosen after it (null: the one before, if it is still there).
    /// </summary>
    /// <param name="edit">The change.</param>
    /// <param name="chosen">What is chosen after it.</param>
    /// <param name="about">
    /// The town or place it is about, as it was when the map had been read <paramref name="reads"/> times. A file changed in another program
    /// in this very moment may have given its number to another: then nothing is changed.
    /// </param>
    /// <param name="reads">Null: the map as it is shown.</param>
    internal string? Edit(Func<OwnMap, MapEdit> edit, Func<int?>? chosen = null, OwnSpot? about = null, int? reads = null)
    {
        if (_drawn is not { } map)
        {
            return "There is no map.";
        }
        _walkAfter = CheckAfter;
        var (refused, said) = _project.EditMap(map.Id, about is null ? edit : About(about, reads ?? _reads, edit));
        if (refused is not null)
        {
            _say(refused);
            if (_project.MapReads(map.Id) != _reads)
            {
                Refresh();
            }
            // (what was typed goes back to what the file has)
            ShowPanel();
            return refused;
        }
        var unfinished = NextStep is not null;
        if (said.Length > 0)
        {
            _say(said + (said.Contains("Took out", StringComparison.Ordinal) ? " Ctrl+Z puts it back." : ""));
        }
        if (chosen is not null && View is { } view)
        {
            view.ChosenSpot = null;
            Refresh();
            Choose(chosen(), centre: false);
        }
        else
        {
            Refresh();
        }
        if (unfinished && said.Length > 0 && NextStep is null)
        {
            _say($"{said} The map can be tried now.");
        }
        Changed?.Invoke();
        return null;
    }

    // the times the map shown had been read from its files when it was drawn
    private int _reads;

    /// <summary>
    /// A change to a town or place known since the map had been read <paramref name="reads"/> times: refused when its number is another's
    /// now.
    /// </summary>
    internal Func<OwnMap, MapEdit> About(OwnSpot about, int reads, Func<OwnMap, MapEdit> edit) => map =>
        _project.MapReads(map.Id) == reads || SameSpot(map.Spot(about.Number), about) ? edit(map)
            : MapEdit.No($"The map's files were changed in another program, and {about.Name} is not where it was in them. Look at the map again, and make the change once more.");

    private static bool SameSpot(OwnSpot? now, OwnSpot was) => now is not null && now.IsTown == was.IsTown && (was.Id is not null ? now.Id == was.Id : now.Text == was.Text);

    /// <summary>The map was changed by the panel itself: shown again, and the mod told.</summary>
    internal void Changes()
    {
        Refresh();
        Changed?.Invoke();
    }

    // a change of mod.json's words on the map
    private void EditStory(string? refused)
    {
        if (refused is not null)
        {
            _say(refused);
        }
        Changes();
    }

    /// <summary>Where a new game may begin: "" (nowhere), "*" (any town) or a town's code.</summary>
    internal void SetNewGame(string where) => EditStory(_project.SetNewGame(_drawn!.Id, where.Length == 0 ? null
        : where == "*" ? System.Text.Json.Nodes.JsonValue.Create(true) : System.Text.Json.Nodes.JsonValue.Create(where)));

    // the same map after a change, or read again: the view stays, with its place, and draws only what is another. False: it needs a new view
    private bool Follow(OwnMap map)
    {
        // what is held is known by its number, which may be another's now, or nobody's
        View?.LetGo();
        if (_drawn is not { } before || before.Id != map.Id || View is not { } view || !view.Show(map))
        {
            return false;
        }
        _reads = _project.MapReads(map.Id);
        // what the walk found is of the map before; it stays in sight until the next walk is done, but not on other numbers
        var same = before.Spots.Count == map.Spots.Count && before.Spots.Zip(map.Spots).All(p => p.First.Number == p.Second.Number);
        var kept = same ? _findings.Except(before.Findings).ToList() : [];
        (_drawn, _squares, _stand) = (map, null, null);
        (_walked, _notWalked, _tryWaits) = (false, null, null);
        _findings = [.. map.Findings, .. kept];
        view.ChosenSpot = view.ChosenSpot is { } chosen ? map.Spot(chosen)?.Number : null;
        if (Painting && WhyNoChange is not null)
        {
            Paint(false);
        }
        ShowChanged();
        ShowTop();
        (_cut, _judged, view.LeftOut) = (null, null, []);
        KeepBrush();
        ShowTrouble();
        SayLooked();
        ShowPanel();
        Tiles?.Show(map, _findings);
        _ = Walked(map, _walkAfter);
        _walkAfter = TimeSpan.Zero;
        return true;
    }

    // what the view needs of the mod to be changed and to draw the ships
    private void ShowChanged()
    {
        if (View is not { } view || _drawn is not { } map)
        {
            return;
        }
        view.CanChange = WhyNoChange is null;
        view.ShipsHome = [.. MapEdits.CrossingsOf(map).Select(c => (Town: map.Spots.FirstOrDefault(s => s.IsTown && s.Id == c.Town), c.Home)).Where(c =>
            c is { Town: not null, Home: not null })
            .Select(c => (c.Town!.Number, HomeName(c.Home!.Value)))];
        ShowBorders();
    }

    /// <summary>Why nothing on the map can be changed here, or null.</summary>
    public string? WhyNoChange => _drawn is not { } map ? "There is no map."
        : _project.MapsChangedElsewhere.Contains(map.Id) ? "The map's files were changed in another program too: choose above which to keep."
        : map.Draft.Fixed ?? (map.Land is null ? "The land of this map cannot be read yet, so nothing can be moved on it." : null);

    /// <summary>A town of the game's own lands by its name.</summary>
    public string HomeName(int city) => RecordsTry.CityName(_project.Game, city);

    // ---- with the mouse and the keys ----

    private void Listen(MapView view)
    {
        view.WhyNot = WhyNot;
        view.PutDown = Put;
        view.HeldChanged += () =>
        {
            ShowOrHidePanel();
            SayLooked();
        };
        view.TakeOutAsked += () =>
        {
            if (Chosen is { } spot)
            {
                TakeOut(spot);
            }
            else if (ChosenBorder is { } border)
            {
                TakeOutBorder(border);
            }
        };
        view.BorderChosen += border => ChooseBorder(border, centre: false);
    }

    private string? WhyNot(MapHold held, (int Column, int Row) at)
    {
        if (_drawn is not { } map || map.Draft.Land is not { } land)
        {
            return "there is no land";
        }
        if (held.What == MapHoldKind.Border)
        {
            return WhyNoBorder(at);
        }
        if (held.What == MapHoldKind.Ships)
        {
            return View?.TownAt(at) is not { } to || to == held.Number ? "ships sail to another town: let go on one" : null;
        }
        if (_stand is not { } kept || kept.Map != map || kept.Held != held)
        {
            _stand = kept = (map, held, held.Number is { } number ? new MapStand(map, land, map.Spot(number)!) : new MapStand(map, land, held.Kind));
        }
        return held.What == MapHoldKind.Gate ? kept.Stand.WhyNoGate(at) : kept.Stand.WhyNot(at);
    }

    private bool Put(MapHold held, (int Column, int Row) at)
    {
        switch (held.What)
        {
            case MapHoldKind.New:
                var number = 0;
                if (Edit(m => MapEdits.PutDown(m, held.Kind, at, _project.UsedOnMap(m.Id), out number), () => number) is not null)
                {
                    return false;
                }
                // its name is what it lacks first
                Dispatcher.UIThread.Post(FocusName, DispatcherPriority.Background);
                return true;
            case MapHoldKind.Ships:
                return View?.TownAt(at) is not { } to || to == held.Number ? Say("Ships sail to another town: let go of the line on its mark.")
                    : Edit(about: _drawn?.Spot(held.Number!.Value), edit: m => Sailing(m, held.Number!.Value, to) is (true, true)
                        ? MapEdit.No($"Ships sail between {m.Spot(held.Number.Value)!.Name} and {m.Spot(to)!.Name} already.")
                        : MapEdits.Ships(m, held.Number.Value, to, there: true, back: true)) is null;
            case MapHoldKind.Border:
                return PutBorder(at);
            case MapHoldKind.Gate:
                return Edit(m => MapEdits.Gate(m, held.Number!.Value, at), about: _drawn?.Spot(held.Number!.Value)) is null;
            default:
                return Edit(m => MapEdits.Move(m, held.Number!.Value, at), about: _drawn?.Spot(held.Number!.Value)) is null;
        }
        bool Say(string words)
        {
            _say(words);
            return false;
        }
    }

    /// <summary>Whether ships sail from one town to another, and back.</summary>
    internal static (bool There, bool Back) Sailing(OwnMap map, int from, int to) => map.Spot(from) is { Id: { } here } one && map.Spot(to) is { Id: { } far } other
        ? (MapEdits.DocksOf(one).Contains(far), MapEdits.DocksOf(other).Contains(here)) : (false, false);

    /// <summary>Takes hold of something new of a kind; it is put down with a click on the map or with Enter.</summary>
    internal void Begin(string kind)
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
            view.Held = new MapHold(MapHoldKind.New, kind, null);
            view.Focus();
        }
    }

    /// <summary>Takes a town or place out of the map, unless a story names it. Returns why not, or null.</summary>
    internal string? TakeOut(OwnSpot spot)
    {
        var named = spot.Id is { } id ? _project.NamesOnMap(_drawn!.Id, id) : [];
        var refused = Edit(m => MapEdits.TakeOut(m, spot.Number, named, _project.Story), () => null, about: spot);
        View?.Focus();
        return refused;
    }

    /// <summary>The map whose panel asks whether it is to be taken out, by its code; it still asks when the panel is made anew.</summary>
    internal string? AsksToTakeOut { get; set; }

    /// <summary>The map is not taken out.</summary>
    internal void LeaveMap()
    {
        AsksToTakeOut = null;
        ShowPanel();
    }

    /// <summary>Takes the map shown out of the mod (its panel asked before).</summary>
    internal void TakeOutMap()
    {
        AsksToTakeOut = null;
        var name = _drawn!.Name;
        _say(_project.TakeOutMap(_drawn.Id) ?? $"Took out the map {name}. Undo (Ctrl+Z) brings it back; Save moves its files to the put-aside folder.");
        Changes();
    }

    // what the line under the map says of what is held
    private string HeldWords(MapHold held, MapView view)
    {
        if (held.What == MapHoldKind.Border)
        {
            return HeldBorderWords(view);
        }
        var name = held.Number is { } number ? _drawn!.Spot(number)?.Name ?? "" : held.Kind == OwnSpot.Town ? "The new town" : $"The new {MapWords.Kind(held.Kind)}";
        const string Keys = "Click or Enter puts it down, Esc lets go of it.";
        if (view.Looked is not var (column, row))
        {
            return held.What == MapHoldKind.Ships ? $"Ships of {name}: go to the town they sail to." : $"{name}: go to its square. {Keys}";
        }
        if (view.CannotStand is { } why)
        {
            return held.What switch
            {
                MapHoldKind.Ships => $"Ships of {name}: {why}.",
                MapHoldKind.Gate => $"The gate of {name} cannot be here: {why}.",
                _ => $"{name} cannot stand here: {why}.",
            };
        }
        return held.What == MapHoldKind.Ships
            ? $"Ships between {name} and {_drawn!.Spot(view.TownAt((column, row)) ?? held.Number!.Value)?.Name}. A click or Enter makes them sail, Esc lets go."
            : $"{(held.What == MapHoldKind.Gate ? $"The gate of {name}" : name)}: {SpotWords.Of(_drawn!.Ground!, _drawn.Places, column, row)} {MapWords.Square((column, row))}. "
                + (held.What is MapHoldKind.Spot or MapHoldKind.New && _stand?.Stand.LiesOn((column, row)) is { Length: > 0 } lies ? $"It would lie on {lies}. " : "") + Keys;
    }

    // ---- the tools ----

    private Control NewTown()
    {
        var button = WorkshopTheme.Outline(WorkshopTheme.IconText("plus", "Town", 13));
        button.Padding = new Thickness(10, 4);
        button.Click += (_, _) => Begin(OwnSpot.Town);
        return Tips.Set(button, "Takes a new town in hand: click the square of the map where it is to stand.");
    }

    private Control NewPlace()
    {
        var button = WorkshopTheme.Outline(WorkshopTheme.IconText("plus", "Place…", 13));
        button.Padding = new Thickness(10, 4);
        button.Flyout = PlaceMenu(Begin);
        return Tips.Set(button, "Takes a new village, castle, monastery, mine… in hand: click the square of the map where it is to stand.");
    }

    // every kind of place with its mark, in the groups of the row Show
    private static MenuFlyout PlaceMenu(Action<string> chosen)
    {
        var menu = new MenuFlyout();
        foreach (var item in KindItems(chosen))
        {
            menu.Items.Add(item);
        }
        return menu;
    }

    private static IEnumerable<object> KindItems(Action<string> chosen)
    {
        foreach (var group in MapWords.Groups.Skip(1))
        {
            if (group != MapWords.Groups[1])
            {
                yield return new Separator();
            }
            foreach (var kind in group.Kinds)
            {
                var item = new MenuItem { Header = char.ToUpperInvariant(kind.Words[0]) + kind.Words[1..], Icon = Sign(kind.Kind) };
                item.Click += (_, _) => chosen(kind.Kind);
                yield return item;
            }
        }
    }

    // on the menu of a square: what can be put there, or done with what stands there
    private void AddChanges(MenuFlyout menu, (int Column, int Row) at)
    {
        if (_drawn is not { } map || WhyNoChange is not null)
        {
            return;
        }
        menu.Items.Add(new Separator());
        if (map.Spots.FirstOrDefault(s => s.At == at) is { } here)
        {
            var move = new MenuItem { Header = $"Move {here.Name}", Icon = WorkshopIcons.Make("pin", 15), InputGesture = new KeyGesture(Key.M) };
            move.Click += (_, _) =>
            {
                Choose(here.Number, centre: false);
                Hold(MapHoldKind.Spot);
            };
            var takeOut = new MenuItem { Header = $"Take {here.Name} out", Icon = WorkshopIcons.Make("x", 15), InputGesture = new KeyGesture(Key.Delete) };
            takeOut.Click += (_, _) => TakeOut(here);
            menu.Items.Add(move);
            menu.Items.Add(takeOut);
            return;
        }
        if (AddBorderChanges(menu, at))
        {
            return;
        }
        void Here(string kind) => Put(new MapHold(MapHoldKind.New, kind, null), at);
        var town = new MenuItem { Header = "Put a town here", Icon = Sign(OwnSpot.Town) };
        town.Click += (_, _) => Here(OwnSpot.Town);
        var place = new MenuItem { Header = "Put a place here", Icon = WorkshopIcons.Make("plus", 15) };
        foreach (var item in KindItems(Here))
        {
            place.Items.Add(item);
        }
        menu.Items.Add(town);
        menu.Items.Add(place);
    }

    /// <summary>Takes hold of what is chosen, its gate, or a line for its ships (the panel's buttons).</summary>
    internal void Hold(MapHoldKind what)
    {
        if (View?.Take(what) == true)
        {
            View.Focus();
        }
    }

    // a file of the map cannot be read just now: the map is shown as it was
    private Control? NotRead(OwnMap map) => !_project.MapsNotRead.TryGetValue(map.Id, out var file) ? null
        : Notice(Words($"{file} of {map.Name} cannot be read just now: another program has it open, or it was moved away. The map is shown as it was read last, "
            + "and nothing of it is lost here. Come back to this window when the file is there again.", 13));

    private static Border Notice(Control words) => new()
    {
        Background = B(Color.FromArgb(0x26, WorkshopTheme.Warn.R, WorkshopTheme.Warn.G, WorkshopTheme.Warn.B)), BorderBrush = B(WorkshopTheme.Warn),
        BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8), Child = words,
    };

    // the map's files were written by another program while the map was changed here: which to keep
    private Control? Elsewhere(OwnMap map)
    {
        if (!_project.MapsChangedElsewhere.Contains(map.Id))
        {
            return null;
        }
        var row = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 8, LineSpacing = 6 };
        var never = _project.NeverReadElsewhere(map.Id) is { } why ? $" As it is now, {why}." : "";
        var words = Words($"The files of {map.Name} were changed in another program, and here too.{never} Nothing is saved until you choose.", 13);
        words.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(words);
        void Choice(string text, string tip, bool mine)
        {
            var button = WorkshopTheme.Outline(new TextBlock { Text = text, FontSize = 13 });
            button.Padding = new Thickness(10, 4);
            button.Click += (_, _) =>
            {
                _say(_project.SettleMap(map.Id, mine));
                Refresh();
                Changed?.Invoke();
            };
            row.Children.Add(Tips.Set(button, tip));
        }
        Choice("Keep mine", "Keeps the map as it is on this page. Save then writes it over what the other program wrote.", mine: true);
        Choice("Read the files again", "Takes the map as the other program wrote it. What was changed here since the last Save is gone.", mine: false);
        return Notice(row);
    }

    // ---- the panel and the keyboard ----

    /// <summary>
    /// Keeps what is typed into a box of the panel once it is changed: on Enter, or on leaving the box. The change comes after the keyboard
    /// has gone where it goes, so that the panel, made anew, can leave it there.
    /// </summary>
    internal static void OnKept(TextBox box, Func<string> kept, Action<string> keep) => RecordsView.OnKept(box, kept, text => Later(() => keep(text)));

    // what is to be done as soon as the keyboard has gone where it goes
    private static readonly List<Action> Waiting = [];

    /// <summary>Makes a change of the panel in a moment, or before a Save (<see cref="KeepNow"/>).</summary>
    internal static void Later(Action change)
    {
        Waiting.Add(change);
        Dispatcher.UIThread.Post(() =>
        {
            if (Waiting.Remove(change))
            {
                change();
            }
        });
    }

    /// <summary>
    /// Makes the changes that wait at once: nothing typed is missed by a Save, or by the question whether there is something to save.
    /// </summary>
    internal static void KeepNow()
    {
        while (Waiting.Count > 0)
        {
            var change = Waiting[0];
            Waiting.RemoveAt(0);
            change();
        }
    }

    // the panel is to be made again when what is done in it now is done: something is being typed in it, or a button is held down
    private bool _panelWaits;

    // the same for the row above the map
    private bool _topWaits;

    // a mouse button is down on the page. A click is a press and a release on the same button: what is typed is kept as soon as the box is
    // left, at the press, and were the page made again then, the click would be lost
    private bool _pressed;

    private void WatchClicks()
    {
        AddHandler(PointerPressedEvent, (_, _) => _pressed = true, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, (_, _) => Released(), RoutingStrategies.Bubble, handledEventsToo: true);
        // (the button went up where the page does not hear of it)
        AddHandler(PointerMovedEvent, (_, e) =>
        {
            if (_pressed && e.GetCurrentPoint(this).Properties is { IsLeftButtonPressed: false, IsRightButtonPressed: false, IsMiddleButtonPressed: false })
            {
                Released();
            }
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private void Released()
    {
        _pressed = false;
        if (_panelWaits || _topWaits)
        {
            // (after the click itself)
            Dispatcher.UIThread.Post(ShowWhatWaits, DispatcherPriority.Background);
        }
    }

    // makes the panel and the row above the map again when they wait for it; what the click has opened stays open until it is closed
    private void ShowWhatWaits()
    {
        if (_pressed || !_panelWaits && !_topWaits)
        {
            return;
        }
        if (ClickWatch.AfterClosing(this, ShowWhatWaits))
        {
            return;
        }
        if (_topWaits)
        {
            ShowTop();
        }
        if (_panelWaits)
        {
            ShowPanel();
        }
    }

    // the row above the map, with the kinds of marks
    private void ShowTop()
    {
        _topWaits = _pressed;
        if (!_pressed && _drawn is { } map)
        {
            _top.Content = Bars(_project.Maps, map);
            ShowKinds();
        }
    }

    // a text box of the panel holds words not kept yet
    private bool IsTyping => _panelScroll.GetVisualDescendants().OfType<TextBox>().Any(b => b is { IsFocused: true, IsReadOnly: false });

    private void PanelLeft(object? sender, RoutedEventArgs e)
    {
        if (_panelWaits)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!IsTyping)
                {
                    ShowWhatWaits();
                }
            }, DispatcherPriority.Background);
        }
    }

    // what the keyboard can be on in the panel, in its order
    private List<InputElement> Stops => [.. _panelScroll.GetVisualDescendants().OfType<InputElement>()
        .Where(c => c is Button or TextBox or ComboBox or CheckBox && c is { Focusable: true, IsEffectivelyVisible: true, IsEffectivelyEnabled: true }
            && c.TemplatedParent is null)];

    private void FocusName()
    {
        _panelScroll.UpdateLayout();
        if (Stops.OfType<TextBox>().FirstOrDefault() is { } name)
        {
            name.Focus();
            name.SelectAll();
        }
    }
}
