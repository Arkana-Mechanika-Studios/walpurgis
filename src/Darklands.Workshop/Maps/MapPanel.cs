using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Darklands.Content.Maps;
using Darklands.Core.Time;
using Darklands.Core.World;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;
using Location = Darklands.Core.World.Location;

namespace Darklands.Workshop.Maps;

/// <summary>
/// The panel beside a map of the mod's own: what its files say of the town or place chosen, or of the map itself, in sentences instead of
/// codes and numbers, with a field for what can be changed (MapPanel.Fields.cs). The author's own words are always one click away ("As the
/// file has it", "Open the file").
/// </summary>
/// <param name="page">The page it stands on.</param>
/// <param name="map">The map shown.</param>
/// <param name="findings">What the check says of it.</param>
// Not in the original: the Workshop's page of maps.
internal sealed partial class MapPanel(MapsPage page, OwnMap map, IReadOnlyList<MapFinding> findings)
{
    private readonly RecordsProject _project = page.Project;

    // ---- a town or a place ----

    /// <summary>What the panel says of a town or place.</summary>
    public Control OfSpot(OwnSpot spot)
    {
        var body = new StackPanel { Spacing = 10 };
        body.Children.Add(Head(spot.Name, (spot.IsTown ? "a town" : MapWords.AKind(spot.Kind)) + (spot.Id is { } id ? $", code {id}" : ""), MapsPage.Sign(spot.Kind)));
        Findings(body, findings.Where(f => f.Place == spot.Number));
        body.Children.Add(Line(Where(spot)));
        body.Children.Add(Hands(spot));
        if (!spot.IsTown && MapWords.HiddenUntil(spot.Kind) is { } hidden)
        {
            body.Children.Add(Line(hidden));
        }
        if (map.Draft.Fixed is { } why)
        {
            body.Children.Add(Words(why, 13, WorkshopTheme.Warn));
        }
        body.Children.Add(spot.IsTown ? TownFields(spot) : PlaceFields(spot));
        body.Children.Add(Arrivals(spot));
        body.Children.Add(CodeLine(spot));
        body.Children.Add(Rule());
        body.Children.Add(Try(spot));
        body.Children.Add(Rule());
        body.Children.Add(FileText(spot));
        body.Children.Add(FileLink(map.File));
        return body;
    }

    // where it stands: "A town, a short walk south of Seaham.", "Its ground is woods, about a day east of Isleham."
    private string Where(OwnSpot spot)
    {
        if (spot.At is not var (column, row) || map.Ground is not { } ground)
        {
            return "";
        }
        if (!map.Land!.Has(column, row))
        {
            return $"Its square {MapWords.Square((column, row))} is not on the map.";
        }
        // seen from the other towns: a town's nearest is itself
        var others = map.Places.Select(p => p.Index != spot.Number ? p : new Location { Index = p.Index, X = ClosedPlace.X, Icon = ClosedPlace.Icon }).ToList();
        var on = spot.IsTown ? "It lies" : $"Its ground is {SpotWords.Ground(ground.TerrainCell(column, row))}";
        var words = SpotWords.Of(ground, others, column, row, standing: on);
        return words == on ? "" : (spot.IsTown ? words.Replace("It lies, ", "It lies ", StringComparison.Ordinal) : words) + ".";
    }

    // ---- the map itself ----

    /// <summary>What the panel says of the map while nothing on it is chosen.</summary>
    public Control OfMap()
    {
        var body = new StackPanel { Spacing = 10 };
        var size = map.Land is { } land ? string.Create(CultureInfo.InvariantCulture, $"{land.Columns} by {land.Rows} squares") : "its land cannot be read";
        body.Children.Add(Head(map.Name, $"a map, code {map.Id}; {size}", null));
        body.Children.Add(Line($"It has {MapWords.Holds(map.Spots.Count(s => s.IsTown), map.Spots.Count(s => !s.IsTown))}."));
        // what stops the mod comes first; what is only good to know, after the rest
        // (what an unfinished map lacks stands above the map)
        Findings(body, findings.Where(f => f is { Place: null, IsProblem: true } && !MapSteps.IsUnfinished(f)));
        var marked = findings.Where(f => f.Place is not null).Select(f => f.Place!.Value).Distinct().Count();
        if (marked > 0)
        {
            body.Children.Add(Line($"The check has something to say about {Counted.Of(marked, "town or place", "towns and places")}: red or yellow on the map."));
        }

        if (map.Draft.Fixed is { } why)
        {
            body.Children.Add(Words(why, 13, WorkshopTheme.Warn));
        }
        body.Children.Add(MapFields());

        body.Children.Add(Title("Who can come here"));
        WhoComes(body);

        body.Children.Add(Title("The game's quests here"));
        Quests(body);

        // what is known of the quests and of the small map is said in their own parts
        var known = findings.Where(f => f is { Place: null, IsProblem: false, Topic: MapTopic.None }).ToList();
        if (known.Count > 0)
        {
            body.Children.Add(Title("Good to know"));
            Findings(body, known);
        }

        if (map.Land is not null)
        {
            body.Children.Add(Title("The small map (F6)"));
            SmallMap(body);
        }

        if (map.Land is not null)
        {
            body.Children.Add(Title("The tiles"));
            Tiles(body);
        }

        body.Children.Add(Title("Its files"));
        body.Children.Add(Words("The land is drawn in a text editor, one letter for each square. Save it there, and come back to this window: it is read again.",
            12.5, WorkshopTheme.Muted));
        body.Children.Add(FileLink(map.File));
        if (map.LandFile is { } file)
        {
            body.Children.Add(FileLink(file));
        }
        body.Children.Add(TakingOut());
        return body;
    }

    // whose tiles the land is drawn with, and the way to them
    private void Tiles(StackPanel body)
    {
        var said = findings.Count(f => f.Topic == MapTopic.Tiles);
        body.Children.Add(Line(map.Tiles is not { } own ? "The land is drawn with the game's own tiles. You can give this map some of yours."
            : $"The map has tiles of its own for {Counted.Of(own.All.Select(p => p.Code).Distinct().Count(), "kind")} of land."
                + (said > 0 ? $" The check has something to say about them." : "")));
        var open = Small("Tiles…", "image", page.OpenTiles, "Shows every kind of land with its pictures, and how they look together: drop your own in there.");
        open.HorizontalAlignment = HorizontalAlignment.Left;
        open.IsEnabled = true;
        body.Children.Add(open);
    }

    // the way to take the whole map out: it asks here first, with what the mod's stories name in it
    private Control TakingOut()
    {
        var place = new StackPanel { Spacing = 8 };
        if (page.AsksToTakeOut == map.Id)
        {
            place.Children.AddRange(TakingOutAsked());
            return place;
        }
        var ask = Small("Take this map out…", "x", () => { }, "Takes the whole map out of the mod. It asks first; Ctrl+Z brings it back, also after a Save.");
        ask.HorizontalAlignment = HorizontalAlignment.Left;
        ask.IsEnabled = true;
        ask.Click += (_, _) =>
        {
            page.AsksToTakeOut = map.Id;
            place.Children.Clear();
            place.Children.AddRange(TakingOutAsked());
        };
        place.Children.Add(ask);
        return place;
    }

    // the question, and what is so without the map
    private IEnumerable<Control> TakingOutAsked()
    {
        var named = _project.NamesOfMap(map.Id);
        yield return Words($"Take {map.Name} out of the mod?", 13.5);
        yield return named.Count == 0 ? Words("None of the mod's stories names anything on it.", 13, WorkshopTheme.Muted)
            : Words($"The mod's stories name it, or something on it: {MapWords.List(named)}. They stay as they are, and Check tells of each until you change it.", 13,
                WorkshopTheme.Warn);
        yield return Words("Games saved with the mod keep what they know of the map asleep, and a party on it stands in the harbour it sailed from. Both wake when the mod "
            + $"has a map with the code {map.Id} again.", 13, WorkshopTheme.Muted);
        yield return Words("The map's files go to the Workshop's put-aside folder with the next Save: nothing is deleted.", 13, WorkshopTheme.Muted);
        var yes = WorkshopTheme.Outline(new TextBlock { Text = "Take it out", FontSize = 13 });
        yes.Click += (_, _) => page.TakeOutMap();
        var no = WorkshopTheme.Outline(new TextBlock { Text = "Leave it", FontSize = 13 });
        no.Click += (_, _) => page.LeaveMap();
        yield return new WrapPanel { ItemSpacing = 6, LineSpacing = 6, Children = { yes, no } };
    }

    private void WhoComes(StackPanel body)
    {
        var ways = 0;
        foreach (var group in MapEdits.CrossingsOf(map).GroupBy(c => c.Town))
        {
            ways++;
            var town = map.Spots.FirstOrDefault(s => s.IsTown && s.Id == group.Key);
            body.Children.Add(Line($"Ships sail from {MapWords.List([.. group.Select(c => c.Home is int home ? page.HomeName(home) : "a harbour that is not known")])} to {town?.Name ?? $"\"{group.Key}\", a town the map does not have"} and back."));
        }
        ways += BordersIn(body);
        var story = _project.MapStory;
        var full = $"{_project.Id}:{map.Id}";
        Passages(body);
        if (story.Voyages.Any(v => v.Map == full))
        {
            ways++;
            body.Children.Add(Line("A card of the mod takes the party here."));
        }
        ways += _project.MapEntry(map.Id)?["newGame"] is null ? 0 : 1;
        if (!MapEdits.CrossingsOf(map).Any())
        {
            body.Children.Add(FirstShips());
        }
        body.Children.Add(NewGame());
        if (ways == 0 || !MapSteps.Comes(_project, map))
        {
            body.Children.Add(Line("So nobody can come here yet. Let ships sail here from the game's lands, put down a border, or let a new game begin here."));
        }
    }

    // ---- the Try ----

    /// <summary>
    /// The Try of a town or place, or without one the words on how to choose where to begin; the time of day and the day are the page's.
    /// </summary>
    public Control Try(OwnSpot? spot)
    {
        var body = new StackPanel { Spacing = 8, MaxWidth = 330, HorizontalAlignment = HorizontalAlignment.Left };
        var why = page.TryWhyNot;
        var said = Words("", 12.5, WorkshopTheme.Muted);
        said.IsVisible = false;
        void Say(string words) => (said.Text, said.IsVisible) = (words, words.Length > 0);
        if (spot is not null)
        {
            var buttons = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
            string? sails = null;
            void Start(string words, string tip, bool docks, bool main)
            {
                var button = main ? WorkshopTheme.Primary(WorkshopTheme.IconText("play", words, 14)) : WorkshopTheme.Outline(new TextBlock { Text = words, FontSize = 13 });
                button.IsEnabled = why is null;
                button.Click += (_, _) => Say(page.TrySpot(spot, docks));
                ToolTip.SetShowOnDisabled(button, true);
                buttons.Children.Add(Tips.Set(button, why ?? tip));
            }
            if (spot.IsTown)
            {
                Start("Try at its gate", $"Saves and checks the mod, then starts the game with the party before the gate of {spot.Name}. (T)", docks: false, main: true);
                if (map.Sound is { } sound && RecordsTry.HasDocks(sound, spot.Number))
                {
                    Start("At the docks", $"The same at the docks of {spot.Name}, where the ships are.", docks: true, main: false);
                    sails = page.SailingDay(() => page.ScenarioOf(spot, docks: true));
                }
            }
            else
            {
                Start("Try beside it", $"Saves and checks the mod, then starts the game with the party on the map a few steps from {spot.Name}. (T)", docks: false, main: true);
            }
            body.Children.Add(buttons);
            if (sails is not null)
            {
                body.Children.Add(Words($"At the docks it is {sails}, when a ship sails, unless you choose a day.", 12.5, WorkshopTheme.Muted));
            }
        }
        else
        {
            body.Children.Add(Words("Click a town or place on the map and try it from its panel, or click any square with the right button to start the game there.", 13));
        }
        body.Children.Add(Segmented([("day", "By day"), ("night", "At night")], page.Time.Night ? "night" : "day",
            key => page.Time = page.Time with { Night = key == "night" }, out _));
        body.Children.Add(Day());
        body.Children.Add(said);
        body.Children.Add(Words("A mod's map needs the Fixed or the Restored rules: with Original or Faithful the game has only its own lands.", 12.5, WorkshopTheme.Muted));
        if (why is not null)
        {
            Say(why);
        }
        return body;
    }

    // the day of the year, folded: few tries need one
    private Expander Day()
    {
        var chosen = page.Time.DayOfYear;
        var date = MapWords.DateOf(chosen ?? RecordsTry.FirstDayOfYear);
        var fold = new Expander
        {
            Header = new TextBlock { Text = chosen is { } its ? $"On {MapWords.Day(its)}" : "On another day of the year", FontSize = 13 },
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        fold.Content = new DayCalendar(date.Day, date.Month + 1, null, Array.Empty<(int Day, string Name)>().ToLookup(s => s.Day, s => s.Name), (day, month) =>
        {
            page.Time = page.Time with { DayOfYear = new GameDate(0, (short)day, (short)(month - 1), 0).DayOfYear };
            fold.Header = new TextBlock { Text = $"On {day} {EventWords.Month(month)}", FontSize = 13 };
            fold.IsExpanded = false;
        }, _ => { });
        return fold;
    }

    // ---- pieces ----

    // the name, what it is under it, and the way to close the panel
    private Control Head(string name, string what, Control? sign)
    {
        var head = new DockPanel();
        if (page.CanClosePanel)
        {
            var close = WorkshopTheme.Ghost(WorkshopIcons.Make("x", 14), page.Chosen is null && page.ChosenBorder is null ? "Closes this panel. (Esc)" : "Lets go of it. (Esc)");
            close.VerticalAlignment = VerticalAlignment.Top;
            close.Click += (_, _) => page.ClosePanel();
            DockPanel.SetDock(close, Dock.Right);
            head.Children.Add(close);
        }
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (sign is not null)
        {
            title.Children.Add(sign);
        }
        title.Children.Add(new TextBlock { Text = name, FontSize = 18, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, MaxWidth = 230 });
        head.Children.Add(new StackPanel { Spacing = 2, Children = { title, Words(what, 12.5, WorkshopTheme.Muted) } });
        return head;
    }

    private static TextBlock Title(string words) => new() { Text = words, FontSize = 14, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 6, 0, 0) };

    // a sentence; nothing of it when there is none to say
    private static TextBlock Line(string words)
    {
        var line = Words(words, 13);
        line.IsVisible = words.Length > 0;
        return line;
    }

    // what the check says, each with its sign; a square it is about is a click away
    private void Findings(StackPanel body, IEnumerable<MapFinding> about)
    {
        foreach (var finding in about.OrderByDescending(f => f.IsProblem))
        {
            var row = new DockPanel();
            var mark = ShellUi.LevelMark(finding.IsProblem ? MessageLevel.Mistake : finding is { Place: null, Square: null } ? MessageLevel.Note : MessageLevel.Warning, 15);
            mark.Margin = new Thickness(0, 2, 8, 0);
            mark.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(mark, Dock.Left);
            row.Children.Add(mark);
            var words = Words(char.ToUpperInvariant(finding.Words[0]) + finding.Words[1..] + ".", 13);
            if (finding.Square is var (column, line))
            {
                var show = ShellUi.Link("Show the square", () => page.View?.Centre(column, line, 1.5), "Brings the square into the middle of the map, close up.");
                show.HorizontalAlignment = HorizontalAlignment.Left;
                row.Children.Add(new StackPanel { Children = { words, show } });
            }
            else
            {
                row.Children.Add(words);
            }
            body.Children.Add(row);
        }
    }

    private Control FileLink(string file)
    {
        var name = Path.GetRelativePath(_project.Folder, file).Replace('\\', '/');
        var link = WorkshopTheme.Outline(new TextBlock { Text = $"Open {Path.GetFileName(file)}", FontSize = 13 });
        link.Click += (_, _) => _ = page.Open(file);
        link.HorizontalAlignment = HorizontalAlignment.Left;
        return Tips.Set(link, $"Opens {name} in the program your computer has for such files.");
    }

    // an object as written, its later lines as far left as its last one is
    private static string Undented(string text)
    {
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var indent = lines[^1].Length - lines[^1].TrimStart().Length;
        return string.Join('\n', lines.Select((l, i) => i == 0 ? l : l[Math.Min(indent, l.Length - l.TrimStart().Length)..]));
    }
}
