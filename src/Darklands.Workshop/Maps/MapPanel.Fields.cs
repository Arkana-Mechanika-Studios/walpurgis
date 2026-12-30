using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;
using Location = Darklands.Core.World.Location;

namespace Darklands.Workshop.Maps;

/// <summary>
/// The fields of the panel beside a map, each in a sentence or under a plain word: what a town or place is called and is like, where its
/// ships sail, where a new game begins. Every one is a change of the page (<see cref="MapsPage.Edit"/>), refused in the game's own words
/// where the game would refuse it.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed partial class MapPanel
{
    private bool CanChange => map.Draft.Fixed is null && !_project.MapsChangedElsewhere.Contains(map.Id);

    // the times the map's files had been read when the panel was made: what it knows by a number is that map's
    private readonly int _reads = page.Project.MapReads(map.Id);

    // a change to a town or place of the panel
    private string? Edit(OwnSpot spot, Func<OwnMap, MapEdit> edit) => page.Edit(edit, about: spot, reads: _reads);

    // ---- pieces ----

    // a word over its field
    private static StackPanel Field(string label, Control field, string? tip = null)
    {
        var words = Words(label, 12.5, WorkshopTheme.Muted);
        return new StackPanel { Spacing = 2, Children = { tip is null ? words : Tips.Set(words, tip), field } };
    }

    // a line of text: kept on Enter or on leaving it. The game's own reader says when it is too long, or has a letter it cannot show
    private TextBox Box(string name, string value, string? watermark, Action<string> keep, string tip)
    {
        var box = new TextBox { Text = value, Watermark = watermark, Padding = new Thickness(6, 3), FontSize = 13, IsEnabled = CanChange };
        Avalonia.Automation.AutomationProperties.SetName(box, name);
        MapsPage.OnKept(box, () => value, keep);
        return Tips.Set(box, tip + " Press Enter to keep it.");
    }

    private Button Small(string words, string icon, Action click, string tip)
    {
        var button = WorkshopTheme.Outline(WorkshopTheme.IconText(icon, words, 13));
        button.Padding = new Thickness(8, 3);
        button.IsEnabled = CanChange;
        button.Click += (_, _) => click();
        return Tips.Set(button, tip);
    }

    // ---- a town or place ----

    private Control NameField(OwnSpot spot)
    {
        var name = Box("Name", CardPhrases.Str(spot.Json["name"]) ?? "", spot.IsTown ? "the town's name" : "the place's name",
            text => Edit(spot, m => MapEdits.Rename(m, spot.Number, text,
            id => _project.IsSavedOnMap(m.Id, id), _project.UsedOnMap(m.Id), id => _project.NamesOnMap(m.Id, id).Count > 0, _project.Story)),
            $"What the player reads on the map and at the gate; {N(ModMapBuilder.MostName)} letters at most.");
        name.MaxLength = ModMapBuilder.MostName;
        return Field("Name", name);
    }

    // the code beside what it is, and the way to change it: rarely wanted, so it is small
    private Control CodeLine(OwnSpot spot)
    {
        var line = new WrapPanel();
        line.Children.Add(Words(spot.Id is { } id ? $"Your stories and saved games know it as {id}."
            : "It has no code, so your stories cannot name it, and saved games know it by its kind and its square.",
            12.5, WorkshopTheme.Helper));
        var link = ShellUi.Link(spot.Id is null ? "Give it a code…" : "Change the code…", () => { }, "The code is what stories and saved games know it by.");
        link.IsEnabled = CanChange;
        var box = new TextBox { Text = spot.Id ?? MapEdits.IdFrom(map, spot.Name, _project.UsedOnMap(map.Id)), Width = 220, HorizontalAlignment = HorizontalAlignment.Left };
        Avalonia.Automation.AutomationProperties.SetName(box, "Code");
        var why = Words("", 12.5, WorkshopTheme.Bad);
        why.IsVisible = false;
        var change = WorkshopTheme.Primary(new TextBlock { Text = spot.Id is null ? "Give it" : "Change it" });
        var again = false;
        var asked = MapEdits.AskWhich(map, spot.Number, spot.Id is { } mine ? _project.NamesOnMap(map.Id, mine) : [], _project.Story);
        var which = asked is { } other ? new ComboBox
        {
            ItemsSource = new[] { $"{spot.Name}: they follow it to the new code", $"{other.Other.Name}: they stay as they are" }, FontSize = 13, MinWidth = 260, PlaceholderText = "Choose…",
        } : null;
        if (which is not null)
        {
            Avalonia.Automation.AutomationProperties.SetName(which, "Which is meant");
        }
        change.Click += (_, _) =>
        {
            var code = (box.Text ?? "").Trim();
            // a code given up is taken again only by one who means the very same town
            if (!again && code != spot.Id && _project.UsedOnMap(map.Id).Contains(code) && map.Spots.All(s => s.Id != code))
            {
                again = true;
                (why.Text, why.IsVisible) = ($"A version of the mod saved before had a {code}, and saved games may know it: what was left there will be here. Press again if this is what you want.", true);
                return;
            }
            if (Edit(spot, m => MapEdits.ChangeId(m, spot.Number, code, spot.Id is { } old ? _project.NamesOnMap(m.Id, old) : [], _project.Story,
                which?.SelectedIndex switch { 0 => true, 1 => false, _ => null })) is { } refused)
            {
                (why.Text, why.IsVisible) = (refused, true);
                return;
            }
            link.Flyout?.Hide();
        };
        box.TextChanged += (_, _) => again = false;
        var form = new StackPanel { Spacing = 8, Width = 320, Margin = new Thickness(4) };
        form.Children.Add(Words(spot.Id is { } now
            ? $"Saved games know {spot.Name} as {now}. In games begun with a version players have, it will be a new {(spot.IsTown ? "town: its opinion of the party" : "place: what was done")}, and what was left there, are gone."
            : $"With a code your stories can name {spot.Name}. Saved games know it by where it stands: in games begun with a version players have, it will be a new place.", 13));
        form.Children.Add(box);
        if (asked is { } two)
        {
            // two have the same code: only this one gets another, and what names the code means one of them
            form.Children.Add(Field($"{two.Other.Name} has the code {spot.Id} too, and {MapWords.List(two.Names)} {(two.Names.Count > 1 ? "name" : "names")} it. Meant is", which!));
        }
        form.Children.Add(why);
        form.Children.Add(change);
        link.Flyout = new Flyout { Content = form, Placement = PlacementMode.BottomEdgeAlignedLeft };
        line.Children.Add(link);
        return line;
    }

    private Control TownFields(OwnSpot town)
    {
        var fields = new StackPanel { Spacing = 10 };
        var json = town.Json;
        fields.Children.Add(NameField(town));

        // like which town of the game
        var like = CardPhrases.Int(json["like"]);
        var names = HomeTowns();
        var pick = new SearchPick([.. names.Select(c => new HelpOption(N(c.Number), Has(c.Number) is { Length: > 0 } has ? $"{c.Name}: {has}" : c.Name))],
            like is int number ? N(number) : "", "Choose a town…",
            value => Set(town, "like", JsonValue.Create(I(value)), "Shops and buildings")) { IsEnabled = CanChange };
        fields.Children.Add(Field("Its shops, buildings and prices are those of",
            Tips.Set(pick, "One of the game's own towns. Type part of a name, or \"harbour\" or \"university\", to find one.")));

        var likeName = like is int city ? page.HomeName(city) : "that town";
        var sizes = Enumerable.Range(ModMapReader.SmallestCity, ModMapReader.LargestSize - ModMapReader.SmallestCity + 1).ToList();
        var size = CardPhrases.Int(json["size"]);
        fields.Children.Add(Field("How large it is", Choice([$"as large as {likeName}", .. sizes.Select(MapWords.Size)], size is int s ? sizes.IndexOf(s) + 1 : 0,
            at => Set(town, "size", at == 0 ? null : JsonValue.Create(sizes[at - 1]), "Size"),
            "How large the game takes it to be: its prices, its guards, and what a merchant has.")));

        fields.Children.Add(Ships(town));

        fields.Children.Add(Field("Read at its gate", Box("Read at its gate", CardPhrases.Str(json["description"]) ?? "", "nothing of its own",
            text => Set(town, "description", Written(text), "Words at the gate"),
            $"A line of your own the player reads on coming to the gate; {N(ModMapBuilder.MostDescription)} letters at most.")));

        if (town.Exit is { } exit)
        {
            var gate = new WrapPanel { ItemSpacing = 6, LineSpacing = 4 };
            gate.Children.Add(Small("Show the gate", "eye", () =>
            {
                page.View?.LookAt(exit);
                page.View?.Centre(exit.Column, exit.Row, 1.5);
            }, "Brings the gate into the middle of the map, close up. There you can drag it."));
            gate.Children.Add(Small("Move the gate", "pin", () => page.Hold(MapHoldKind.Gate),
                "Takes the gate in hand: click its new square, or go there with the arrows and press Enter. (G)"));
            fields.Children.Add(Field("The party comes out below its gate: close up, the small gateway under the town.", gate));
        }
        fields.Children.Add(BuildingNames(town));
        return fields;
    }

    // the game's own towns by name
    private IEnumerable<(string Name, int Number)> HomeTowns() => Enumerable.Range(0, Location.CityCount).Select(c => (Name: page.HomeName(c), Number: c))
        .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase);

    // what a town of the game has that not all have, for the choice of one
    private string Has(int city)
    {
        var contents = (CityContents)(CityFile.Read(_project.Game.World, city, null)?.Contents ?? 0);
        return string.Join(", ", new[] { (CityContents.Docks, "harbour"), (CityContents.University, "university"), (CityContents.Cathedral, "cathedral"),
            (CityContents.Mint, "mint") }
            .Where(c => contents.HasFlag(c.Item1)).Select(c => c.Item2));
    }

    private ComboBox Choice(IReadOnlyList<string> words, int chosen, Action<int> choose, string tip)
    {
        var box = new ComboBox { ItemsSource = words, SelectedIndex = chosen, FontSize = 13, MinWidth = 220, IsEnabled = CanChange };
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex >= 0 && box.SelectedIndex != chosen)
            {
                // after the list has closed: the panel is made anew
                var now = box.SelectedIndex;
                MapsPage.Later(() => choose(now));
            }
        };
        return Tips.Set(box, tip);
    }

    // the names of its lords and buildings, and whether another lord may take it, whose texts need two of them
    private Expander BuildingNames(OwnSpot town)
    {
        var given = town.Json["names"] as JsonObject;
        var all = CityNames.All.Where(n => n.Word is not null).ToList();
        var count = all.Count(n => CardPhrases.Str(given?[n.Word!]) is { Length: > 0 });
        var list = new StackPanel { Spacing = 6 };
        if (CardPhrases.Str(town.Json["name"]) is { } name)
        {
            list.Children.Add(Field("Its long name", Box("Its long name", CardPhrases.Str(town.Json["fullName"]) ?? "", name,
                text => Set(town, "fullName", Written(text), "Long name"), "The name some texts write out; empty: its name.")));
        }
        foreach (var building in all)
        {
            var word = building.Word!;
            list.Children.Add(Field(char.ToUpperInvariant(building.Plain[0]) + building.Plain[1..], Box(building.Plain, CardPhrases.Str(given?[word]) ?? "", building.Plain,
                text => Edit(town, m => MapEdits.Building(m, town.Number, word, text)), $"The name the game's texts write; empty: they say \"{building.Plain}\".")));
        }
        var hands = new CheckBox { Content = Words("Another lord may take it in a story", 13), IsChecked = town.Json["changesHands"]?.ToString() == "true", IsEnabled = CanChange };
        hands.IsCheckedChanged += (_, _) => Set(town, "changesHands", hands.IsChecked == true ? JsonValue.Create(true) : null, "Whether another lord may take it:");
        list.Children.Add(Tips.Set(hands, "The cards of your stories may then give the town another lord and another ruler."));
        var fold = new Expander
        {
            Header = new TextBlock { Text = $"Names of its buildings: {N(count)} of {N(all.Count)}", FontSize = 13 }, Content = list,
            HorizontalAlignment = HorizontalAlignment.Stretch, IsExpanded = page.NamesOpen,
        };
        fold.PropertyChanged += (_, e) =>
        {
            if (e.Property == Expander.IsExpandedProperty)
            {
                page.NamesOpen = fold.IsExpanded;
            }
        };
        return fold;
    }

    // where a town's ships sail: on the map, both ways or one, and to the game's lands
    private Control Ships(OwnSpot town)
    {
        var lines = new StackPanel { Spacing = 4 };
        if (town.Id is null)
        {
            return lines;
        }
        foreach (var other in map.Spots.Where(s => s.IsTown && s != town && MapsPage.Sailing(map, town.Number, s.Number) is not (false, false)))
        {
            var (there, back) = MapsPage.Sailing(map, town.Number, other.Number);
            var ways = Choice(["and back", "none back", "only from there"], (there, back) switch { (true, true) => 0, (true, false) => 1, _ => 2 },
                at => Edit(town, m => MapEdits.Ships(m, town.Number, other.Number, there: at != 2, back: at != 1)),
                $"Whether ships sail both ways between {town.Name} and {other.Name}.");
            ways.MinWidth = 0;
            lines.Children.Add(ShipLine(ShellUi.Link($"Ships to {other.Name}", () => page.Choose(other.Number, centre: true), $"Goes to {other.Name} on the map."), ways,
                () => Edit(town, m => MapEdits.Ships(m, town.Number, other.Number, there: false, back: false)), $"No ships between {town.Name} and {other.Name} any more."));
        }
        foreach (var (_, home) in MapEdits.CrossingsOf(map).Where(c => c.Town == town.Id && c.Home is not null).ToList())
        {
            lines.Children.Add(ShipLine(Words($"Ships to {page.HomeName(home!.Value)}, in the game's own lands, and back", 13), null,
                () => Edit(town, m => MapEdits.HomeShips(m, town.Number, home.Value, page.HomeName(home.Value), sail: false)),
                $"No ships between {town.Name} and {page.HomeName(home.Value)} any more."));
        }
        if (lines.Children.Count == 0)
        {
            lines.Children.Add(Words("No ship sails from here.", 13));
        }
        var more = new WrapPanel { ItemSpacing = 6, LineSpacing = 4 };
        if (MapEdits.ShipsFrom(map, town) < ModMapReader.MostPorts)
        {
            var towns = map.Spots.Where(s => s is { IsTown: true, Id: not null } && s != town && MapsPage.Sailing(map, town.Number, s.Number) == (false, false)).ToList();
            var there = new SearchPick([.. towns.Select(t => new HelpOption(N(t.Number), t.Name))], "", "+ Ships to…",
                value => Edit(town, m => MapEdits.Ships(m, town.Number, I(value), there: true, back: true)), optional: true) { MinWidth = 0, IsEnabled = CanChange };
            more.Children.Add(Tips.Set(there, "Another town of this map ships sail to, and back. On the map: drag from the anchor beside the town to the other one. (S)"));
            var harbours = HomeTowns().Where(c => IsHarbour(c.Number) && !MapEdits.CrossingsOf(map).Contains((town.Id, c.Number)));
            var homewards = new SearchPick([.. harbours.Select(c => new HelpOption(N(c.Number), c.Name))], "", "+ Ships to the game's lands…",
                value => Edit(town, m => MapEdits.HomeShips(m, town.Number, I(value), page.HomeName(I(value)), sail: true)), optional: true)
            { MinWidth = 0, IsEnabled = CanChange };
            more.Children.Add(Tips.Set(homewards, "A harbour of the game's own lands from which ships sail here, and back: the way the party comes to this map."));
        }
        else
        {
            more.Children.Add(Words(MapEdits.MostShips + ".", 12.5, WorkshopTheme.Muted));
        }
        lines.Children.Add(more);
        return Field("Ships", lines);
    }

    private bool IsHarbour(int city) => ((CityContents)(CityFile.Read(_project.Game.World, city, null)?.Contents ?? 0)).HasFlag(CityContents.Docks);

    private DockPanel ShipLine(Control words, Control? ways, Action stop, string tip)
    {
        var line = new DockPanel();
        var x = WorkshopTheme.Ghost(WorkshopIcons.Make("x", 12), tip);
        x.IsEnabled = CanChange;
        x.Click += (_, _) => stop();
        DockPanel.SetDock(x, Dock.Right);
        line.Children.Add(x);
        if (ways is not null)
        {
            DockPanel.SetDock(ways, Dock.Right);
            line.Children.Add(ways);
        }
        words.VerticalAlignment = VerticalAlignment.Center;
        line.Children.Add(words);
        return line;
    }

    private Control PlaceFields(OwnSpot place)
    {
        var fields = new StackPanel { Spacing = 10 };
        fields.Children.Add(NameField(place));
        var kinds = MapWords.Groups.Skip(1).SelectMany(g => g.Kinds).ToList();
        fields.Children.Add(Field("What it is", Choice([.. kinds.Select(k => k.Words)], kinds.FindIndex(k => k.Kind == place.Kind),
            at => Set(place, "kind", JsonValue.Create(kinds[at].Kind), "Kind"), "A place does what the game's own places of its kind do.")));
        return fields;
    }

    // moving it, and taking it out
    private Control Hands(OwnSpot spot)
    {
        var row = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        row.Children.Add(Small("Move it", "pin", () => page.Hold(MapHoldKind.Spot),
            "Takes it in hand: click its new square, or go there with the arrows and press Enter. You can also drag its mark. (M)"));
        row.Children.Add(Small("Take it out", "x", () => page.TakeOut(spot),
            $"Takes {spot.Name} out of the map{(spot.IsTown ? ", with the ships that sail to it" : "")}. Ctrl+Z puts it back. (Delete)"));
        return row;
    }

    // its own words in the file, to be written by hand
    private Expander FileText(OwnSpot spot)
    {
        var written = Undented(spot.Text);
        var box = new TextBox { Text = written, FontFamily = Mono, FontSize = 12, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, IsReadOnly = !CanChange };
        Avalonia.Automation.AutomationProperties.SetName(box, "As the file has it");
        var why = Words("", 12.5, WorkshopTheme.Bad);
        why.IsVisible = false;
        var use = Small("Use this text", "check", () =>
        {
            // with the lines as far right as they stood
            var last = spot.Text.Split('\n')[^1];
            var indent = last[..(last.Length - last.TrimStart().Length)];
            var ends = spot.Text.Contains("\r\n", StringComparison.Ordinal) || map.Draft.World!.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            var text = (box.Text ?? "").Trim().ReplaceLineEndings("\n").Replace("\n", ends + (spot.Text.Contains('\n', StringComparison.Ordinal) ? indent : "    "),
                StringComparison.Ordinal);
            // (refused, the panel stays as it is, with what was typed)
            var (refused, _) = _project.EditMap(map.Id, page.About(spot, _reads, m => MapEdits.Text(m, spot.Number, text)));
            (why.Text, why.IsVisible) = (refused, refused is not null);
            if (refused is null)
            {
                page.Changes();
            }
        }, "Writes it into the file as it stands here, with comments and words of your own.");
        use.IsVisible = false;
        use.HorizontalAlignment = HorizontalAlignment.Left;
        box.TextChanged += (_, _) => use.IsVisible = box.Text != written;
        return new Expander
        {
            Header = new TextBlock { Text = "As the file has it", FontSize = 13 }, Content = new StackPanel { Spacing = 6, Children = { box, why, use } },
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
    }

    // ---- the map ----

    private Control MapFields()
    {
        var fields = new StackPanel { Spacing = 10 };
        if (map.Json is not null)
        {
            fields.Children.Add(Field("Name",
                Box("Name", CardPhrases.Str(map.Json["name"]) ?? "", "the map's name", text => page.Edit(m => MapEdits.NameOfMap(m, text)),
                "What the player reads as the name of the land.")));
        }
        return fields;
    }

    // where a new game may begin
    private Control NewGame()
    {
        var start = _project.MapEntry(map.Id)?["newGame"];
        var towns = map.Spots.Where(s => s is { IsTown: true, Id: not null }).ToList();
        var chosen = start?.ToString() == "true" ? 1 : CardPhrases.Str(start) is { } id ? towns.FindIndex(t => t.Id == id) + 2 : 0;
        return Field("A new game begins here", Choice(["never", "in any of its towns", .. towns.Select(t => "in " + t.Name)], chosen,
            at => page.SetNewGame(at switch { 0 => "", 1 => "*", _ => towns[at - 2].Id! }), "Whether the player may begin a new game on this map, and where."));
    }

    private static string N(int number) => number.ToString(CultureInfo.InvariantCulture);

    private static int I(string number) => int.Parse(number, CultureInfo.InvariantCulture);

    // one word of a town or place set to a value, or taken out (null)
    private void Set(OwnSpot spot, string word, JsonNode? value, string label) => Edit(spot, m => MapEdits.Set(m, spot.Number, word, value, label));

    // an empty line is no line
    private static JsonNode? Written(string text) => text.Length == 0 ? null : JsonValue.Create(text);
}
