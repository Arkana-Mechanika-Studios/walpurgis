using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Darklands.Cards;
using Darklands.Content.Records;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.CardsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <content>
/// A city state's menus: the menu of a place drawn as the game draws it, where a click on a line leaves it out and a picture dropped on it
/// goes behind it, with the words before the lines and a Try that opens the game on that menu.
/// </content>
internal sealed partial class RecordsView
{
    /// <summary>How much larger than the game's own size the menu is drawn.</summary>
    internal const double MenuScale = 1.75;

    // the menu shown: its place, the hours the change is for (day, night or any), and whether the drawing is the night's
    private (string At, string When, bool Night) _cityMenu = ("citySquare", "any", false);

    // the pictures to choose from are open under the menu
    private bool _menuPictures;

    // draws the menus; its game pictures are kept from one drawing of the page to the next
    private CardPreview? _menuPreview;

    /// <summary>Shows the menu of <paramref name="at"/> in the open state's form, for the hours <paramref name="when"/> (its lists, and the tests).</summary>
    internal void ShowCityMenu(string at, string when, bool night = false)
    {
        _cityMenu = (at, when, night || when == "night");
        ShowCityStates();
    }

    // the menus the state changes, the one shown with its lines, picture and words, and Try
    private Grid CityMenusRow(RecordsProject project, string id, JsonObject json, Action<Func<JsonObject, StoryEdit>> edit, TextBlock why)
    {
        var place = MenuPlaces.Of(_cityMenu.At)!;
        var times = MenuTimes(place);
        var when = times.Any(t => t.Key == _cityMenu.When) ? _cityMenu.When : times[0].Key;
        var night = when == "night" || (when == "any" && _cityMenu.Night && times.Count > 1);
        var menu = StoryWays.CityMenu(json, place.Way, when);

        var pick = WorkshopTheme.Outline(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { FormWords(place.Words), WorkshopIcons.Make("chevron-down", 12) } });
        PlacePick.Opens(pick, "The place whose menu you change: click to pick another.", place.Way, way => ShowCityMenu(way, "any"));
        var line = new List<Control> { FormWords("The menu of"), pick, FormChoice(times, when, key => ShowCityMenu(place.Way, key), "When the change is seen.") };
        if (when == "any" && times.Count > 1)
        {
            line.Add(FormWords("— drawn"));
            line.Add(FormChoice([("day", "by day"), ("night", "at night")], night ? "night" : "day", key => ShowCityMenu(place.Way, when, key == "night"),
                "Which of the two menus is drawn here. The change is for both."));
        }
        var rows = new List<Control>();
        if (ChangedMenus(json) is { } changed)
        {
            rows.Add(changed);
        }
        rows.Add(FormLine([.. line]));
        rows.Add(MenuDrawn(project, id, json, place, when, night, menu, edit, why));
        rows.Add(MenuPictureLine(project, id, place, when, menu, edit, why));
        if (_menuPictures)
        {
            rows.Add(MenuPictures(project, menu, picture => PutMenuPicture(id, place.Way, when, picture, why)));
        }
        rows.Add(MenuWordsBox(id, place, when, menu, edit));
        rows.Add(MenuTryLine(id, json, place, night));
        return FormRow("Menus", [.. rows]);
    }

    // the hours a menu may be changed for: both, or one of them
    private static IReadOnlyList<(string Key, string Words)> MenuTimes(MenuPlace place) =>
        WayIn.Named(place.Way)!.Hours == WayHours.DayOnly ? [("any", "by day")] : [("any", "by day and at night"), ("day", "by day only"), ("night", "at night only")];

    // "Changed so far: [the city square] [the market, at night]": a click shows that menu
    private WrapPanel? ChangedMenus(JsonObject json)
    {
        var menus = (json["menus"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        if (menus.Count == 0)
        {
            return null;
        }
        var parts = new List<Control> { FormWords("Changed so far:") };
        foreach (var menu in menus)
        {
            var (at, when) = (CardPhrases.Str(menu["at"]) ?? "", CardPhrases.Str(menu["when"]) ?? "any");
            var hidden = StoryWays.WordsOf(menu, "hide").Count;
            var what = string.Join(", ", new[]
            {
                hidden > 0 ? $"{Num(hidden)} {(hidden == 1 ? "line" : "lines")} left out" : null, menu.ContainsKey("picture") ? "another picture" : null,
                menu.ContainsKey("text") ? "other words" : null,
            }.OfType<string>());
            var chip = WorkshopTheme.Outline(new TextBlock { Text = CardWords.WayWords(at) + when switch { "day" => ", by day", "night" => ", at night", _ => "" }, FontSize = 12.5 });
            chip.Click += (_, _) => ShowCityMenu(at, when);
            parts.Add(Tips.Set(chip, $"Shows this menu: {what}."));
        }
        return FormLine([.. parts]);
    }

    /// <summary>The menu as the game draws it: a click on a line leaves it out or shows it again; a PNG dropped on it goes behind it.</summary>
    private StackPanel MenuDrawn(RecordsProject project, string id, JsonObject json, MenuPlace place, string when, bool night, JsonObject? menu,
        Action<Func<JsonObject, StoryEdit>> edit, TextBlock why)
    {
        var way = WayIn.Named(place.Way)!;
        var lines = CityMenuLines.OfCard[night && way.NightCard is { } atNight ? atNight : way.DayCard];
        var hidden = StoryWays.WordsOf(menu ?? [], "hide");
        var closed = StoryWays.WordsOf(json, "closedShops");
        void Toggle(CityMenuLine line)
        {
            if (line.Kept is { } kept)
            {
                Change($"“{Capital(line.Words)}” always stays: {kept}.", why);
                return;
            }
            edit(s => StoryWays.HideCityMenuLine(s, id, place.Way, when, line.Name, !hidden.Contains(line.Name)));
        }
        string TipOf(CityMenuLine line) => line.Kept is { } kept ? $"{Capital(line.Words)}. Always there: {kept}."
            : hidden.Contains(line.Name) ? $"{Capital(line.Words)}: left out. Click to show it again."
            : line.Shop is { } shop && closed.Contains(shop) ? $"{Capital(line.Words)}: closed, so grey. Click to leave the line out."
            : $"{Capital(line.Words)}. Click to leave it out.";

        var body = new StackPanel { Spacing = 5 };
        _menuPreview ??= new CardPreview(_gameFolder);
        var (drawing, cannot) = _menuPreview.DrawCityMenu(project.Folder, night ? place.Night : place.Day, menu, lines);
        if (drawing is null)
        {
            body.Children.Add(Words(cannot, 12.5, WorkshopTheme.Helper));
            body.Children.Add(FormLine([.. lines.Select(l => Tick(l.Words, !hidden.Contains(l.Name), _ => Toggle(l), TipOf(l)))]));
            return body;
        }
        var (width, height) = (drawing.Image.Width * MenuScale, drawing.Image.Height * MenuScale);
        var canvas = new Canvas { Width = width, Height = height, HorizontalAlignment = HorizontalAlignment.Left, ClipToBounds = true };
        canvas.Children.Add(new Image { Source = Bitmap(drawing.Image), Width = width, Height = height, Stretch = Stretch.Fill });
        foreach (var area in drawing.Lines)
        {
            var line = lines.First(l => l.Lines.Contains(area.Line));
            var over = LineOver(line, hidden.Contains(line.Name), line.Shop is { } shop && closed.Contains(shop), width - 16, area.Height * MenuScale);
            over.Click += (_, _) => Toggle(line);
            Tips.Set(over, TipOf(line));
            Canvas.SetLeft(over, 8);
            Canvas.SetTop(over, area.Y * MenuScale);
            canvas.Children.Add(over);
        }
        // a picture of the modder's own dropped on the menu
        DragDrop.SetAllowDrop(canvas, true);
        canvas.AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            if (e.DataTransfer.TryGetFiles()?.FirstOrDefault()?.TryGetLocalPath() is { } file)
            {
                UseMenuPicture(id, place.Way, when, file, why);
                e.Handled = true;
            }
        });
        body.Children.Add(canvas);
        body.Children.Add(Words("Click a line to leave it out while the state lasts; click it again to bring it back. Drop a PNG picture on the menu to put it behind the words."
            + (drawing.InPages ? " Your words are long, so the player reads this menu in pages; this is the last." : ""), 12.5, WorkshopTheme.Helper));
        return body;
    }

    // what lies over a line of the drawn menu: nothing until the pointer is on it; a line left out is struck through, a closed shop's dimmed
    private static Button LineOver(CityMenuLine line, bool hidden, bool closed, double width, double height)
    {
        var inside = new Grid();
        if (hidden || closed)
        {
            inside.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(hidden ? (byte)0xB4 : (byte)0x6E, 0x14, 0x13, 0x12)), CornerRadius = new CornerRadius(3) });
        }
        if (hidden)
        {
            inside.Children.Add(new Border { Height = 2, Background = B(WorkshopTheme.Bad), VerticalAlignment = VerticalAlignment.Center });
        }
        if (hidden || closed)
        {
            inside.Children.Add(new Border
            {
                Background = B(WorkshopTheme.Bg), CornerRadius = new CornerRadius(3), Padding = new Thickness(6, 1), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = hidden ? "left out" : "closed", FontSize = 11, Foreground = B(WorkshopTheme.Text) },
            });
        }
        return new Button
        {
            Tag = line.Name, Content = inside, Width = width, Height = height, Padding = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
            Cursor = new Cursor(line.Kept is null ? StandardCursorType.Hand : StandardCursorType.Arrow),
        };
    }

    // "Picture: the game's own [Choose a picture…] [Use a picture of my own…] [the game's own again]"
    private WrapPanel MenuPictureLine(RecordsProject project, string id, MenuPlace place, string when, JsonObject? menu, Action<Func<JsonObject, StoryEdit>> edit, TextBlock why)
    {
        var picture = menu?["picture"];
        var own = CardPhrases.Str(picture) is { } name && name.StartsWith("mod:", StringComparison.Ordinal) ? name : null;
        var words = own is not null ? own[(own.LastIndexOf('/') + 1)..] : CardPhrases.Int(picture) is { } n ? CardEditorView.PictureLabel(n) : CardPhrases.Str(picture) ?? "the game's own";
        var choose = WorkshopTheme.Outline(new TextBlock { Text = _menuPictures ? "Hide the pictures" : "Choose a picture…", FontSize = 13 });
        choose.Click += (_, _) =>
        {
            _menuPictures = !_menuPictures;
            ShowCityStates();
        };
        var mine = WorkshopTheme.Outline(new TextBlock { Text = "Use a picture of my own…", FontSize = 13 });
        mine.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this)?.StorageProvider is { } storage && await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "A PNG picture", AllowMultiple = false, FileTypeFilter = [new FilePickerFileType("PNG pictures") { Patterns = ["*.png"] }],
            }) is [var file, ..] && file.TryGetLocalPath() is { } path)
            {
                UseMenuPicture(id, place.Way, when, path, why);
            }
        };
        List<Control> parts =
        [
            FormWords("Picture: " + words), Tips.Set(choose, "Pictures of the mod and of the game to choose from."),
            Tips.Set(mine, "Takes a PNG picture of yours from your disk, copies it into the mod's pictures folder and puts it behind this menu."),
        ];
        if (picture is not null)
        {
            var back = WorkshopTheme.Outline(new TextBlock { Text = "Back to the game's own", FontSize = 13 });
            back.Click += (_, _) => PutMenuPicture(id, place.Way, when, null, why);
            parts.Add(Tips.Set(back, "The menu keeps the picture the game gives it."));
        }
        if (own is not null)
        {
            // a card of the mod with the same picture says the colour for both
            var shared = project.ModCardList.Any(c => string.Equals(CardPhrases.Str(c.Json["picture"]), own, StringComparison.OrdinalIgnoreCase));
            var light = Tick("white words", CardPhrases.Bool(menu!["lightText"]), on => edit(s => StoryWays.SetCityMenuLight(s, own, on)),
                shared ? "A card of the mod shows this picture too, and its words' colour is used." : "White words read better on a dark picture, black ones on a light one. As the lines come, the game darkens the picture behind white words. Behind black ones it pales it, but a dark picture stays dark.");
            light.IsEnabled = !shared;
            parts.Add(light);
        }
        return FormLine([.. parts]);
    }

    // the mod's pictures and the game's, as small pictures to click
    private ScrollViewer MenuPictures(RecordsProject project, JsonObject? menu, Action<JsonNode?> pick)
    {
        var now = menu?["picture"];
        var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
        void Add(Darklands.Workshop.Cards.ArgbImage? drawn, string label, JsonNode value, string tip)
        {
            if (drawn is not null)
            {
                wrap.Children.Add(CardEditorView.PictureChip(new Image { Source = Bitmap(drawn), Width = 128, Height = 80, Stretch = Stretch.Uniform }, label, tip, JsonNode.DeepEquals(now, value), () => pick(value)));
            }
        }
        var folder = Path.Combine(project.Folder, "pictures");
        foreach (var file in Directory.Exists(folder) ? Directory.GetFiles(folder, "*.png").Order(StringComparer.OrdinalIgnoreCase) : Enumerable.Empty<string>())
        {
            var name = Path.GetFileName(file);
            Add(_menuPreview!.OwnPictureFile(file, null, 128), name, $"mod:{project.Id}/pictures/{name}", $"The mod's picture {name}.");
        }
        // some of the game's files have two numbers: the same picture, listed once
        foreach (var (_, number) in PictureNames.All.Select((name, number) => (name, number)).DistinctBy(p => p.name, StringComparer.OrdinalIgnoreCase))
        {
            Add(_menuPreview!.GamePicture(number, 128), CardEditorView.PictureLabel(number), number, $"The game's picture {Num(number)}: {CardEditorView.PictureLabel(number)}.");
        }
        return new ScrollViewer { Content = wrap, MaxHeight = 300, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
    }

    /// <summary>Copies a PNG of the modder's into the mod and puts it behind a menu of the state (the file chooser, a drop, and the tests).</summary>
    internal string? UseMenuPicture(string id, string at, string when, string file, TextBlock? why = null)
    {
        var (name, refused) = OwnPictures.Bring(Project!.Folder, Project.Id, file);
        if (name is null)
        {
            Change(refused, why ?? new TextBlock());
            return refused;
        }
        return PutMenuPicture(id, at, when, name, why);
    }

    // the picture behind a menu chosen, or (null) the game's own again
    private string? PutMenuPicture(string id, string at, string when, JsonNode? picture, TextBlock? why)
    {
        _menuPictures = false;
        var project = Project!;
        var refused = project.EditStory(s => StoryWays.SetCityMenuPicture(s, id, at, when, picture, project.CardJson));
        Change(refused, why ?? new TextBlock());
        return refused;
    }

    // the words before the menu's lines
    private static StackPanel MenuWordsBox(string id, MenuPlace place, string when, JsonObject? menu, Action<Func<JsonObject, StoryEdit>> edit)
    {
        var kept = CardPhrases.Str(menu?["text"]) ?? "";
        var box = new TextBox
        {
            Text = kept, Watermark = "The words the player reads before the lines. Leave this empty for the game's own.", Width = 520, MinHeight = 60, TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 4),
        };
        ToolTip.SetTip(box, "Shown above the menu's lines while the state lasts. $PlaceName is the city's name. Press Enter to keep it.");
        OnKept(box, () => kept, text => edit(s => StoryWays.SetCityMenuText(s, id, place.Way, when, text)));
        box.VerticalContentAlignment = VerticalAlignment.Top;
        return new StackPanel { Spacing = 3, Children = { FormWords("Words before the lines"), box } };
    }

    // "Try it in [Ulm ▾]" on the menu shown, and "Try arriving there" when the state has a card for it
    private WrapPanel MenuTryLine(string id, JsonObject json, MenuPlace place, bool night)
    {
        var city = CityChoice(RecordCatalogue.Kind("city")!.Rows(_data), _exampleCity);
        city.SelectionChanged += (_, _) => _exampleCity = city.City;
        var play = WorkshopTheme.Outline(new TextBlock { Text = "Try this menu" });
        play.Click += (_, _) => TryCityState(id, place.Way, night);
        Tips.Set(play, "Saves the mod and starts the game on this menu, with the state on" + (place.Country || place.Needs != 0 ? ", in the nearest place that has such a menu." : "."));
        List<Control> parts = [FormWords("In the game, at"), city, play];
        if (json.ContainsKey("arrival"))
        {
            var arrive = WorkshopTheme.Outline(new TextBlock { Text = "Try arriving there" });
            arrive.Click += (_, _) => TryCityStateArrival(id);
            parts.Add(Tips.Set(arrive, "Saves the mod and starts the game on the travel map, beside the city: walk in to see your card."));
            // and at the mod's own places where a card begins it
            foreach (var own in OwnPlacesOf(id))
            {
                var there = WorkshopTheme.Outline(new TextBlock { Text = $"Try arriving at {own.Name}" });
                there.Click += (_, _) => TryCityStateArrival(id, own);
                parts.Add(Tips.Set(there, $"Saves the mod and starts the game on the travel map, beside {own.Name}, with the state on there: walk onto it to see your card."));
            }
        }
        return FormLine([.. parts]);
    }

    /// <summary>Saves the mod, checks it, and starts the game on a menu with the state on (the tests and Try). Returns what happened.</summary>
    internal string TryCityState(string id, string at, bool night) =>
        Project is not { } project ? "" : Try(() => RecordsTry.CityState(project.Layered, project.Id, id, MenuPlaces.Of(at)!, _exampleCity, night));

    /// <summary>The same on the travel map, beside the city chosen.</summary>
    internal string TryCityStateArrival(string id) =>
        Project is not { } project ? "" : Try(() => RecordsTry.CityStateArrival(project.Layered, project.Id, id, _exampleCity));

    /// <summary>The same beside a new place of the mod.</summary>
    internal string TryCityStateArrival(string id, StoryPlace own) =>
        Project is not { } project ? "" : Try(() => RecordsTry.CityStateArrival(project.Layered, project.Id, id, own, _exampleCity));

    // the mod's own places, put on the map, where a card begins the state
    private List<StoryPlace> OwnPlacesOf(string id) => Project is not { } project ? []
        : [.. StoryWays.OwnPlacesOf(project.ModCardList, id).Select(p => project.AddedPlaces.FirstOrDefault(a => a.Id == p)).OfType<StoryPlace>().Where(p => p.Square is not null)];

    private static string Capital(string words) => char.ToUpperInvariant(words[0]) + words[1..];
}
