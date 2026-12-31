using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardEditor.CardEditorView;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>What a <see cref="PlaceChoice"/> asks of the page it stands on.</summary>
/// <param name="Ground">The land to pick on, by its code (<see cref="PlaceLand.Home"/>: the game's); null while it cannot be read.</param>
/// <param name="NumberOf">The number of the place a value names in its land, or null: it is none that can be shown on the map.</param>
internal sealed record PlaceMaps(Func<string, MapGround?> Ground, Func<string, MapGround, int?> NumberOf)
{
    /// <summary>The land looked at last on this page: the next question starts with it.</summary>
    public string? LastLand { get; set; }
}

/// <summary>
/// The one way to pick a place in a mod with a map of its own: a button that says the place and its land. It opens a panel with the lands as
/// chips, the names of the chosen land's places with a search, and "On the map…", which shows that land's map to click the place on.
/// </summary>
// Not in the original: the Workshop's card editor.
internal sealed class PlaceChoice : Button
{
    private readonly PhraseSpot _spot;
    private readonly PlaceMaps _maps;
    private readonly Action<string> _picked;
    private readonly TextBlock _words = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly Flyout _flyout = new() { Placement = PlacementMode.BottomEdgeAlignedLeft };
    private readonly StackPanel _panel = new() { Spacing = 6 };

    // the map's width, and the whole panel's with it
    private const double MapWidth = 414, PanelWidth = MapWidth + 24;

    // the open panel goes to its other place: it is not opened anew
    private bool _moving;

    /// <summary>The button for <paramref name="spot"/>; <paramref name="picked"/> gets the value of the place the modder picks.</summary>
    public PlaceChoice(PhraseSpot spot, PlaceMaps maps, Action<string> picked)
    {
        (_spot, _maps, _picked) = (spot, maps, picked);
        Selected = PlaceLand.Shortened(PlaceLand.Of(spot.Maps, spot.Selected), spot.Selected);
        _words.Text = Said(spot);
        _words.Foreground = B(Selected.Length == 0 && spot.Needed ? WorkshopTheme.Warn : WorkshopTheme.Text);
        SearchPick.MakeButton(this, _words);
        ToolTip.SetTip(this, "Opens the list of places: choose the land, then type part of a name, or pick the place on the map.");
        Lands = [.. (spot.Home.Count > 0 ? new[] { (PlaceLand.Home, PlaceLand.HomeName) } : []).Concat(spot.Maps.Select(m => (m.Id, m.Name)))];
        var last = Lands.Any(l => l.Id == maps.LastLand) ? maps.LastLand : null;
        // (none when the mod's last map was taken out and a story names a place on it still)
        Land = PlaceLand.Of(spot.Maps, spot.Selected)?.Id ?? (IsAtHome(Selected) || last is null ? Lands.Select(l => l.Id).FirstOrDefault(PlaceLand.Home) : last);
        _flyout.Content = _panel;
        _flyout.Opening += (_, _) =>
        {
            // opened again, it starts with the names
            if (!_moving)
            {
                if (Map is not null)
                {
                    Fill();
                }
                Place();
            }
        };
        Flyout = _flyout;
        Fill();
    }

    /// <summary>
    /// The lands whose places may be picked, by code and name; none when the mod has no map any more and no place at home may be named.
    /// </summary>
    public IReadOnlyList<(string Id, string Name)> Lands { get; }

    /// <summary>The land whose places are listed now.</summary>
    public string Land { get; private set; }

    /// <summary>The value picked now ("" when none is).</summary>
    public string Selected { get; private set; }

    /// <summary>What the button says: the place and its land, or the prompt while none is picked.</summary>
    public string Shown => _words.Text ?? "";

    /// <summary>The names listed now.</summary>
    public NameList? Names { get; private set; }

    /// <summary>The map while it is shown in place of the list.</summary>
    public WorldMapPicker? Map { get; private set; }

    // a place of the game's lands or a new one there, not one of the words that are no place, nor a map's
    private bool IsAtHome(string value) => value.Contains(':', StringComparison.Ordinal) && PlaceLand.Of(_spot.Maps, value) is null;

    /// <summary>The words for the place picked, with its land when that is a map.</summary>
    internal static string Said(PhraseSpot spot)
    {
        if (spot.Selected.Length == 0)
        {
            return spot.Prompt;
        }
        var land = PlaceLand.Of(spot.Maps, spot.Selected);
        var value = PlaceLand.Shortened(land, spot.Selected);
        return land is null ? spot.Home.FirstOrDefault(o => o.Value == value)?.Words ?? (spot.Maps.Count == 0 ? value + " (its map is not in the mod)" : value)
            : $"{land.Places.FirstOrDefault(o => o.Value == value)?.Words ?? value.Split(':')[^1] + " (not on the map)"}, {land.Name}";
    }

    /// <summary>Lists the places of another land (a click on its chip, and the tests).</summary>
    public void ShowLand(string id)
    {
        var onMap = Map is not null;
        Land = _maps.LastLand = id;
        Fill();
        if (onMap)
        {
            ShowMap();
        }
    }

    /// <summary>
    /// Picks the place of <paramref name="value"/> and closes the panel (a click on its name or on the map, and the tests).
    /// </summary>
    public void Choose(string value)
    {
        _flyout.Hide();
        _maps.LastLand = Land;
        if (value != Selected)
        {
            Selected = value;
            _picked(value);
        }
    }

    // the chips of the lands, the land's names under them, and the way to its map
    private void Fill()
    {
        Map = null;
        _panel.Children.Clear();
        AddLands();
        if (Lands.Count == 0)
        {
            Names = null;
            var none = Words("There is no place to pick: the mod has no map of its own now. Put the map back (New in this mod › Maps, or Undo), or take this out.", 12,
                WorkshopTheme.Helper);
            none.MaxWidth = MapWidth;
            none.HorizontalAlignment = HorizontalAlignment.Left;
            _panel.Children.Add(none);
            return;
        }
        Names = new NameList(GroupsOf(Land), Choose, InOtherLands);
        _panel.Children.Add(Names);
        var toMap = Small("On the map…", "Shows this land's map, to click the place on.", ShowMap);
        toMap.HorizontalAlignment = HorizontalAlignment.Left;
        _panel.Children.Add(toMap);
        AddNote();
    }

    // For each other land with places of the name typed, a line that says so and goes there. A few names are written out, more are counted.
    private IEnumerable<(string Words, Action Go)> InOtherLands(string typed)
    {
        foreach (var (id, name) in Lands.Where(l => l.Id != Land))
        {
            var options = id == PlaceLand.Home ? _spot.Home.Where(o => o.Value.Contains(':', StringComparison.Ordinal)) : _spot.Maps.First(m => m.Id == id).Places;
            var found = options.Where(o => o.Words.Contains(typed, StringComparison.OrdinalIgnoreCase))
                .Select(o => o.Words.Replace(SearchPick.ThisModSuffix, "", StringComparison.Ordinal)).ToList();
            if (found.Count > 0)
            {
                var what = found.Count <= 2 ? string.Join(" and ", found) : $"{found.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)} places of that name";
                yield return ($"In {name}: {what} ›", () => Dispatch(() =>
                {
                    ShowLand(id);
                    Names?.Search(typed);
                }));
            }
        }
    }

    private void AddLands()
    {
        if (Lands.Count < 2)
        {
            return;
        }
        var chips = new WrapPanel { Orientation = Orientation.Horizontal, MaxWidth = MapWidth };
        foreach (var (id, name) in Lands)
        {
            var on = id == Land;
            var chip = new ToggleButton
            {
                Content = name, IsChecked = on, Tag = id, Padding = new Thickness(9, 3), Margin = new Thickness(0, 0, 4, 0), CornerRadius = new CornerRadius(10), FontSize = 12.5,
                Background = on ? B(WorkshopTheme.AccentSoft) : Brushes.Transparent,
            };
            chip.Click += (_, _) => ShowLand(id);
            chips.Children.Add(Tips.Set(chip, id == PlaceLand.Home ? "Lists the cities and places of the game's own lands." : $"Lists the towns and places of {name}, a map of this mod."));
        }
        _panel.Children.Add(chips);
    }

    private void AddNote()
    {
        if (_spot.Note is { } note)
        {
            var said = Words(note, 12, WorkshopTheme.Helper);
            said.MaxWidth = MapWidth;
            said.HorizontalAlignment = HorizontalAlignment.Left;
            _panel.Children.Add(said);
        }
    }

    // the names of a land in groups; what is no place ("here") stands before them
    private IReadOnlyList<NameGroup> GroupsOf(string land)
    {
        if (land == PlaceLand.Home)
        {
            var options = _spot.Home.Where(o => o.Value.Length > 0).ToList();
            var words = options.Where(o => !o.Value.Contains(':', StringComparison.Ordinal)).ToList();
            return [new(null, words), .. NameList.OwnAndGame([.. options.Except(words)])];
        }
        var places = _spot.Maps.First(m => m.Id == land);
        var towns = places.Places.Take(places.TownCount).ToList();
        // the words that are no place hold on a map too, where the game's lands are not to be named
        return [new(null, _spot.Home.Count > 0 ? [.. _spot.Home.Where(o => o.Value.Length > 0 && !o.Value.Contains(':', StringComparison.Ordinal))] : []),
            new("Towns", towns), new("Places", [.. places.Places.Skip(places.TownCount)])];
    }

    // Where the panel stands: the names drop down from the button, as every list does. The map is larger and would cover the sentence it is
    //   picked for: it stands to the left of the form (the page scrolled round the button), where there is room for it.
    private void Place()
    {
        var beside = Map is not null && TopLevel.GetTopLevel(this) is { } window && this.FindAncestorOfType<ScrollViewer>() is { } form
            && this.TranslatePoint(default, window) is { } at && form.TranslatePoint(default, window) is { } edge
            && edge.X >= PanelWidth && at.X - edge.X < PanelWidth / 2 ? at.X - edge.X : (double?)null;
        _flyout.Placement = beside is null ? PlacementMode.BottomEdgeAlignedLeft : PlacementMode.LeftEdgeAlignedTop;
        _flyout.HorizontalOffset = -(beside ?? 0);
    }

    // the open panel at the place for what it shows now
    private void Move()
    {
        if (!_flyout.IsOpen)
        {
            return;
        }
        _moving = true;
        _flyout.Hide();
        Place();
        _flyout.ShowAt(this);
        _moving = false;
    }

    /// <summary>Shows the land's map in place of the names (its button, and the tests).</summary>
    public void ShowMap()
    {
        if (_maps.Ground(Land) is not { } ground)
        {
            return;
        }
        var options = Land == PlaceLand.Home ? _spot.Home : _spot.Maps.First(m => m.Id == Land).Places;
        var values = new Dictionary<int, string>();
        foreach (var option in options)
        {
            if (_maps.NumberOf(option.Value, ground) is int number)
            {
                values.TryAdd(number, option.Value);
            }
        }
        var now = values.Where(v => v.Value == Selected).Select(v => (int?)v.Key).FirstOrDefault();
        var picked = now is int n ? (ground.Places[n].X, ground.Places[n].Y) : ((int, int)?)null;
        Map = new WorldMapPicker(ground, new MapPick
        {
            Picked = picked,
            Standing = now is int at ? ground.Places[at].Name : null,
            Check = (column, row) => ground.PlaceCheck(column, row, values.Keys, "no place that can be picked here is there: click on one"),
            Shaded = false,
            OnPicked = (column, row) =>
            {
                // after the click is done with: the panel closes and the form is drawn anew
                if (ground.PlaceAt(column, row, values.Keys) is { } place)
                {
                    Dispatch(() => Choose(values[place.Index]));
                }
            },
            Hint = "Click the town or place. Drag the map to move it, turn the wheel to zoom.",
            NonePicked = Selected.Length == 0 ? "No town or place is picked yet." : $"Picked now: {Said(_spot)}. It is not on this map.",
            Height = 300,
        })
        {
            Width = MapWidth,
        };
        _panel.Children.Clear();
        AddLands();
        _panel.Children.Add(Map);
        var toList = Small("The list", "Shows the names again.", () =>
        {
            Fill();
            Move();
        });
        toList.HorizontalAlignment = HorizontalAlignment.Left;
        _panel.Children.Add(toList);
        AddNote();
        Move();
    }
}
