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
/// codes and numbers. The author's own words are always one click away ("As the file has it", "Open the file"). It only tells; it changes
/// nothing.
/// </summary>
/// <param name="page">The page it stands on.</param>
/// <param name="map">The map shown.</param>
/// <param name="findings">What the check says of it.</param>
// Not in the original: the Workshop's page of maps.
internal sealed class MapPanel(MapsPage page, OwnMap map, IReadOnlyList<MapFinding> findings)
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
        if (spot.IsTown)
        {
            OfTown(body, spot);
        }
        else
        {
            OfPlace(body, spot);
        }
        body.Children.Add(Rule());
        body.Children.Add(Try(spot));
        body.Children.Add(Rule());
        body.Children.Add(new Expander
        {
            Header = new TextBlock { Text = "As the file has it", FontSize = 13 },
            Content = new TextBox { Text = Undented(spot.Text), IsReadOnly = true, FontFamily = Mono, FontSize = 12, TextWrapping = TextWrapping.Wrap },
            HorizontalAlignment = HorizontalAlignment.Stretch,
        });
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

    private void OfTown(StackPanel body, OwnSpot town)
    {
        var json = town.Json;
        if (CardPhrases.Str(json["fullName"]) is { Length: > 0 } full && full != town.Name)
        {
            body.Children.Add(Line($"Its long name is {full}."));
        }
        var like = CardPhrases.Int(json["like"]) is int number && _project.Game.World.Cities.Find(number) is { } city ? city.ShortName : null;
        if (like is not null)
        {
            body.Children.Add(Line($"Its shops, buildings and prices are those of {like}."));
        }
        body.Children.Add(Line(CardPhrases.Int(json["size"]) is int size ? $"It is {MapWords.Size(size)}." : like is null ? "" : $"It is as large as {like}."));
        body.Children.Add(Ships(town));
        if (CardPhrases.Str(json["description"]) is { Length: > 0 } told)
        {
            body.Children.Add(Line($"At its gate the player reads: \"{told}\""));
        }
        if (json["changesHands"]?.ToString() == "true")
        {
            body.Children.Add(Line("Another lord may take it in a story."));
        }
        if (town.Exit is { } exit)
        {
            var gate = new WrapPanel();
            gate.Children.Add(Words("The party comes out below its gate: close up, the yellow square on the map.", 13));
            gate.Children.Add(ShellUi.Link("Show the gate", () => page.View?.Centre(exit.Column, exit.Row, 1.5), "Brings the gate into the middle of the map, close up."));
            body.Children.Add(gate);
        }
        var names = (json["names"] as JsonObject)?.Where(n => CardPhrases.Str(n.Value) is { Length: > 0 }).ToList() ?? [];
        var all = CityNames.All.Count(n => n.Word is not null);
        var list = new StackPanel { Spacing = 3 };
        foreach (var (word, value) in names)
        {
            list.Children.Add(Words($"{MapWords.Building(word)}: {value}", 12.5));
        }
        list.Children.Add(Words(names.Count == all ? "Every one has its name." : "For the others the game's texts say a plain word, such as \"market\".", 12.5, WorkshopTheme.Muted));
        body.Children.Add(new Expander
        {
            Header = new TextBlock { Text = $"Names of its buildings: {names.Count.ToString(CultureInfo.InvariantCulture)} of {all.ToString(CultureInfo.InvariantCulture)}", FontSize = 13 },
            Content = list, HorizontalAlignment = HorizontalAlignment.Stretch,
        });
    }

    // where a town's ships sail: on the map, both ways or one, and to the game's lands
    private Control Ships(OwnSpot town)
    {
        var lines = new StackPanel { Spacing = 3 };
        var docks = Docks(town);
        foreach (var other in map.Spots.Where(s => s.IsTown && s.Id is not null && docks.Contains(s.Id)))
        {
            var back = Docks(other).Contains(town.Id);
            lines.Children.Add(ShellUi.Link($"Ships to {other.Name}" + (back ? "" : ", but none back"), () => page.Choose(other.Number, centre: true), $"Goes to {other.Name} on the map."));
        }
        foreach (var from in map.Spots.Where(s => s.IsTown && s != town && Docks(s).Contains(town.Id) && !docks.Contains(s.Id)))
        {
            lines.Children.Add(ShellUi.Link($"Ships come from {from.Name}, but none sail there", () => page.Choose(from.Number, centre: true), $"Goes to {from.Name} on the map."));
        }
        foreach (var (_, home) in Crossings().Where(c => c.Town == town.Id))
        {
            lines.Children.Add(Words($"Ships to {home}, in the game's own lands, and back", 13));
        }
        return lines.Children.Count > 0 ? lines : Line("It has no docks: no ship sails from here.");
    }

    private static HashSet<string?> Docks(OwnSpot town) => [.. (town.Json["docks"] as JsonArray ?? []).Select(CardPhrases.Str)];

    // the passages to the game's lands: a town's code, and the harbour at home by its name
    private IEnumerable<(string? Town, string Home)> Crossings() => (map.Json?["crossings"] as JsonArray ?? []).OfType<JsonObject>()
        .Select(c => (CardPhrases.Str(c["city"]), CardPhrases.Int(c["homeCity"]) is int home ? RecordsTry.CityName(_project.Game, home) : "a harbour that is not known"));

    private void OfPlace(StackPanel body, OwnSpot place)
    {
        if (MapWords.HiddenUntil(place.Kind) is { } hidden)
        {
            body.Children.Add(Line(hidden));
        }
        body.Children.Add(Line(place.Id is null
            ? "It has no code, so your stories cannot name it, and saved games know it by its kind and its square: keep both once players have the map."
            : MapPlaceKind.Of(place.Kind) is null ? "Until its kind is one the game knows, the map cannot be played." : "It does what the game's own places of this kind do."));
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
        Findings(body, findings.Where(f => f is { Place: null, IsProblem: true }));
        var marked = findings.Where(f => f.Place is not null).Select(f => f.Place!.Value).Distinct().Count();
        if (marked > 0)
        {
            body.Children.Add(Line($"The check has something to say about {Counted.Of(marked, "town or place", "towns and places")}: red or yellow on the map."));
        }

        body.Children.Add(Title("Who can come here"));
        WhoComes(body);

        body.Children.Add(Title("The game's quests here"));
        Quests(body);

        if (findings.Any(f => f is { Place: null, IsProblem: false }))
        {
            body.Children.Add(Title("Good to know"));
            Findings(body, findings.Where(f => f is { Place: null, IsProblem: false }));
        }

        if (map.Land is not null)
        {
            body.Children.Add(Title("The small map (F6)"));
            SmallMap(body);
        }

        body.Children.Add(Title("Its files"));
        body.Children.Add(Words("The Workshop shows the map; it is changed in its two files. Save them, and come back to this window: they are read again.", 12.5, WorkshopTheme.Muted));
        body.Children.Add(FileLink(map.File));
        if (map.LandFile is { } file)
        {
            body.Children.Add(FileLink(file));
        }
        return body;
    }

    private void WhoComes(StackPanel body)
    {
        var ways = 0;
        foreach (var group in Crossings().GroupBy(c => c.Town))
        {
            ways++;
            var town = map.Spots.FirstOrDefault(s => s.IsTown && s.Id == group.Key);
            body.Children.Add(Line($"Ships sail from {MapWords.List([.. group.Select(c => c.Home)])} to {town?.Name ?? $"\"{group.Key}\", a town the map does not have"} and back."));
        }
        var story = _project.MapStory;
        var full = $"{_project.Id}:{map.Id}";
        if (story.Passages.Any(p => p.To == full))
        {
            body.Children.Add(Line("These ships wait for your story: they sail only once a passage in mod.json opens."));
        }
        if (story.Voyages.Any(v => v.Map == full))
        {
            ways++;
            body.Children.Add(Line("A card of the mod takes the party here."));
        }
        var start = _project.MapEntry(map.Id)?["newGame"];
        var where = start?.ToString() == "true" ? "in any of its towns" : CardPhrases.Str(start) is { } id ? $"in {map.Spots.FirstOrDefault(s => s.IsTown && s.Id == id)?.Name ?? id}" : null;
        ways += where is null ? 0 : 1;
        body.Children.Add(Line(where is null ? "No new game begins here." : $"A new game may begin {where}."));
        if (ways == 0)
        {
            body.Children.Add(Line("So nobody can come here yet. In the files: give world.json a crossing (\"crossings\"), or mod.json a \"newGame\" for the map."));
        }
    }

    private void Quests(StackPanel body)
    {
        var off = (_project.MapEntry(map.Id)?["gameQuests"] as JsonObject)?.Where(q => q.Value?.ToString() == "false").Select(q => MapWords.Quest(q.Key)).ToList() ?? [];
        body.Children.Add(Line(off.Count == 0 ? "They run wherever they find their kind of place." : $"Switched off here: {MapWords.List(off)}."));
        // (which of them find no place here, the check says itself)
        body.Children.Add(Line(map.Sound is { HasMainStory: true } ? "The game's main story runs here, one of the map's own." : ""));
    }

    private void SmallMap(StackPanel body)
    {
        Bitmap? own = null;
        if (map.Sound?.SmallMap is { } picture)
        {
            try
            {
                own = new Bitmap(picture);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
            {
                // the check says what is wrong with it; the program then draws the land itself, as below
            }
        }
        var shown = new Image { Source = own ?? MapThumb.Of(map), MaxHeight = 200, MaxWidth = 300, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
        RenderOptions.SetBitmapInterpolationMode(shown, BitmapInterpolationMode.HighQuality);
        body.Children.Add(shown);
        body.Children.Add(Words(own is null ? "The game draws it from your land, with a dot for each town." : "Your own picture; the game puts the towns' dots on it.", 12.5, WorkshopTheme.Muted));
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
                }
            }
            else
            {
                Start("Try beside it", $"Saves and checks the mod, then starts the game with the party on the map a few steps from {spot.Name}. (T)", docks: false, main: true);
            }
            body.Children.Add(buttons);
        }
        else
        {
            body.Children.Add(Words("Click a town or place on the map and try it from its panel, or click any square with the right button to start the game there.", 13));
        }
        body.Children.Add(Segmented([("day", "By day"), ("night", "At night")], page.Time.Night ? "night" : "day", key => page.Time = page.Time with { Night = key == "night" }, out _));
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
        var date = new GameDate(0, 1, 0, 0).AddHours(((chosen ?? RecordsTry.FirstDayOfYear) - 1) * GameDate.HoursPerDay);
        var fold = new Expander
        {
            Header = new TextBlock { Text = chosen is null ? "On another day of the year" : $"On {date.Day} {EventWords.Month(date.Month + 1)}", FontSize = 13 },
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
            var close = WorkshopTheme.Ghost(WorkshopIcons.Make("x", 14), page.Chosen is null ? "Closes this panel. (Esc)" : "Lets go of it. (Esc)");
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
