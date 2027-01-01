using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// New in this mod › Places (docs/MODS.md "New places"): the villages, castles, caves and towns of cards the mod adds to the travel map. A
/// place's form says, in the order a beginner asks: its name, where it stands (a click on the map), what it is and its picture there,
/// what the party finds when it arrives, whether its name shows on the map (not unless ticked), and when it is there at all; then a Try beside it. Written
/// into mod.json's <c>places</c>, each change one step of the history (<see cref="PlaceEdits"/>).
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsView
{
    /// <summary>
    /// The condition of a place (by its key) as the card editor's phrases, given by the shell, whose card editor draws them; the second
    /// argument is called after a change, with why it was refused or null.
    /// </summary>
    internal Func<string, Action<string?>, Control>? PlaceCondition { get; set; }

    /// <summary>Raised to open a card of the mod in the card editor.</summary>
    internal event Action<int>? OpenCard;

    // the map of the place shown, kept looking where it looked when the form is drawn anew, and the pictures of the icons
    private (string Key, WorldMapPicker Picker)? _placePicker;
    private PlaceIcons? _placeIcons;
    private PlacePreview? _placePreview;
    private bool _placeIconsRead;

    // the place (by its id) whose form offers pictures of the modder's own while none is chosen yet
    private string? _ownPictureAsked;

    // why the last change of the place shown was refused, said over its form
    private string? _placeRefused;

    /// <summary>The map of the place shown, or null (the tests).</summary>
    internal WorldMapPicker? NewPlacePicker => ShownThing == NewThing.Places ? _placePicker?.Picker : null;

    /// <summary>
    /// Adds a new place called <paramref name="name"/> to the mod, on free land in the middle of the map, and shows its form, whose map
    /// moves it (the tests and Add). Returns why it was refused, or null.
    /// </summary>
    internal string? AddNewPlace(string name, string kind)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        var (column, row) = FreePlaceSquare(project);
        var key = "";
        var refused = project.EditStory(s => PlaceEdits.Add(s, name, kind, column, row, out key, project.UsedBefore(UsedIds.Places)));
        Say([refused is null ? ($"Added the new place {project.Id}:{key}. Click the map to put it where you want.", WorkshopTheme.Ok) : ("Not added: " + refused, WorkshopTheme.Bad)]);
        ModHasChanged();
        if (refused is null)
        {
            _placeRefused = null;
            ShowSelected();
        }
        return refused;
    }

    // free land a short walk from the example's city, clear of the mod's other places
    private (int Column, int Row) FreePlaceSquare(RecordsProject project)
    {
        var squares = SpotWords.Squares(project.MapFor(null));
        var (column, row) = squares.OutsideCity(_exampleCity);
        return squares.Circle(column, row, 12).Where(s => !MapSquares.Within(column, row, s.Column, s.Row, 3) && ModNewPlaces.Square(squares, s.Column, s.Row).Problem is null)
            .OrderBy(s => Math.Abs(s.Column - column) * 4 + Math.Abs(s.Row - row)).Append(squares.MainLand).First();
    }

    /// <summary>Sets a field of a new place (null: taken out) and draws the form again (the form, and the tests). Returns why it was refused, or null.</summary>
    internal string? SetNewPlace(string key, string field, JsonNode? value)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        _placeRefused = project.EditStory(s => PlaceEdits.Set(s, key, field, value));
        ModHasChanged();
        ShowAgain();
        return _placeRefused;
    }

    // the form that adds a place: its name and what it is; where it stands is picked on its page
    private Control NewPlacesPanel()
    {
        var name = new TextBox { Watermark = "Name, like Old Mill", Width = 220, Padding = new Thickness(6, 3), MaxLength = ModPlaceEntry.MaxName };
        var kind = new ComboBox { ItemsSource = NewPlaceKind.All.Select(k => k.Title).ToList(), SelectedIndex = 0, MinWidth = 180 };
        var why = Words("", 12, WorkshopTheme.Bad);
        var add = WorkshopTheme.Outline(new TextBlock { Text = "Add the place" });
        Tips.Set(add, "Adds the place to the mod, on free land in the middle of the map, and opens its page, where a click on the map moves it.");
        add.Click += (_, _) => why.Text = AddNewPlace(name.Text ?? "", NewPlaceKind.All[kind.SelectedIndex].Word) ?? "";
        return new StackPanel
        {
            Children =
            {
                NewHeading(NewThing.Places),
                Panel("New place", new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        Words("Give it a name and say what it is. Then you put it on the map with a click. The game's own places stay as they are, and games already begun get the new place too.", 12.5, WorkshopTheme.Muted),
                        Row(name, Words("is a", 13), kind, add),
                        why,
                    },
                }),
            },
        };
    }

    // one new place's form
    private Control NewPlaceBlock(StoryPlace place)
    {
        var project = Project!;
        var name = new TextBox { Text = place.Name, Width = 240, Padding = new Thickness(6, 3), MaxLength = ModPlaceEntry.MaxName };
        ToolTip.SetTip(name, "The place's name, as the cards, the map and the quests write it. Press Enter to keep it.");
        OnKept(name, () => place.Name, text => SetNewPlace(place.Key, "name", JsonValue.Create(text)));
        var remove = WorkshopTheme.Ghost(new TextBlock { Text = "Take this place out", Foreground = B(WorkshopTheme.Bad) });
        remove.HorizontalAlignment = HorizontalAlignment.Left;
        Tips.Set(remove, "Takes the place out of the mod. Refused while something in the mod names it, and it says where. Ctrl+Z puts it back.");
        remove.Click += (_, _) => RemoveNewPlace(place.Key);
        var form = new StackPanel { Spacing = 4 };
        if (_placeRefused is { } refused)
        {
            form.Children.Add(Words(refused, 12.5, WorkshopTheme.Bad));
        }
        form.Children.Add(FormRow("Name", FormLine(name, Code(place.Id)),
            Words("The small name beside it is what the story and saved games know the place by. It stays, also when you change the name.", 12.5, WorkshopTheme.Helper)));
        form.Children.Add(Rule());
        form.Children.Add(FormRow("Where", PlaceMap(project, place)));
        form.Children.Add(Rule());
        form.Children.Add(FormRow("What it is", [KindLine(place), .. LookChoice(project, place), .. OnTheMap(project, place)]));
        form.Children.Add(Rule());
        form.Children.Add(ArrivalRow(project, place));
        form.Children.Add(NoticeRow(place));
        form.Children.Add(ConditionRow(place));
        form.Children.Add(Rule());
        form.Children.Add(FormRow("Try", NewPlaceTry(place)));
        form.Children.Add(remove);
        // a picture dropped anywhere on the form is the place's
        OwnMapPicture.TakeDrops(form, file => UseOwnPlacePicture(place.Key, file));
        return Panel(place.Name.Length > 0 ? place.Name : "(no name)", form, place.Kind.Title);
    }

    /// <summary>Takes a new place out, unless the story names it (its button, and the tests). Returns why it was refused, or null.</summary>
    internal string? RemoveNewPlace(string key)
    {
        var project = Project!;
        _placeRefused = project.EditStory(s => PlaceEdits.Remove(s, key, project.NamesPlace($"{project.Id}:{key}")));
        ModHasChanged();
        ShowSelected();
        return _placeRefused;
    }

    // ---- where ----

    private WorldMapPicker PlaceMap(RecordsProject project, StoryPlace place)
    {
        // the map without the place itself: its own square stays free to pick
        var game = project.MapFor(place.Id);
        var squares = SpotWords.Squares(game);
        var others = project.LaidPlaces.Where(p => p.Id != place.Id).ToList();
        var conditional = place.Json["if"] is not null;
        SquareCheck Check(int column, int row)
        {
            // two places of the mod may share a square when each has a condition (a mill, then its ruin)
            var there = project.AddedPlaces.FirstOrDefault(p => p.Id != place.Id && p.Square == (column, row));
            if (there is not null)
            {
                return conditional && there.Json["if"] is not null
                    ? new(null, $"{there.Name} stands there too: see that only one of them is there at a time")
                    : new($"where {there.Name} stands. Two places share a square only when each has a condition under “When it is there”", null);
            }
            return ModNewPlaces.Square(squares, column, row);
        }
        var old = _placePicker is { } kept && kept.Key == place.Id ? kept.Picker : null;
        var picker = new WorldMapPicker(game, new MapPick
        {
            Picked = place.Square,
            // (two places of the mod may share the square: a mill, then its ruin)
            Standing = place.Name,
            Own = (place.Icon, place.Picture),
            Check = Check,
            // after the click is done with: the form, and the map with it, is drawn anew
            OnPicked = (column, row) => Avalonia.Threading.Dispatcher.UIThread.Post(() => SetNewPlace(place.Key, "at", new JsonArray(column, row))),
            Within = place.Notice > 0 ? place.Notice : null,
            Marks = [.. others.Select(p => new MapMark(p.X, p.Y, Colors.White, Filled: false))],
            Looking = old?.View.Looking ?? (place.Square is var (x, y) ? (x, y, WorldMapView.Near) : null),
            Hint = "Click where the place stands. Drag the map to move it, turn the wheel to zoom. Dark squares cannot be picked: water, another place, or land the party cannot walk to."
                + (others.Count > 0 ? " Outlined in white: the mod's other places." : ""),
            Height = 340,
        }, name => OwnMapPicture.FileOf(project.Folder, project.Id, name));
        _placePicker = (place.Id, picker);
        return picker;
    }

    // ---- what it is, and its picture on the map ----

    private WrapPanel KindLine(StoryPlace place) => FormLine(
        FormChoice([.. NewPlaceKind.All.Select(k => (k.Word, k.Title))], place.Kind.Word, word => SetNewPlace(place.Key, "kind", JsonValue.Create(word)),
            "What the place is. A quest that leads to “a random village” may choose this mod's villages too. A whole new city, with its shops and streets, cannot be added: a town is made of your cards."),
        Words("and looks like this on the travel map:", 13));

    // one of the game's icons, or a picture of the modder's own: the choice made shows its pictures under it
    private IEnumerable<Control> LookChoice(RecordsProject project, StoryPlace place)
    {
        var own = place.Picture is not null || _ownPictureAsked == place.Id;
        yield return FormLine(Round("one of the game's icons", !own, () =>
        {
            _ownPictureAsked = null;
            if (place.Picture is null)
            {
                ShowSelected();
            }
            else
            {
                SetNewPlace(place.Key, "icon", null);
            }
        }));
        ReadPlacePictures();
        if (!own)
        {
            yield return IconChips(place);
        }
        yield return FormLine(Round("a picture of my own", own, () =>
        {
            _ownPictureAsked = place.Id;
            ShowSelected();
        }));
        if (own)
        {
            yield return OwnMapPicture.Choice(project.Folder, project.Id, place.Picture, name => SetNewPlace(place.Key, "icon", JsonValue.Create(name)), file => UseOwnPlacePicture(place.Key, file));
        }
    }

    /// <summary>
    /// Copies a PNG into the mod and makes it the place's picture on the map (the file chooser, a file dropped on the form, and the tests).
    /// Returns why it was refused, or null.
    /// </summary>
    internal string? UseOwnPlacePicture(string key, string file)
    {
        var project = Project!;
        var (name, why) = OwnMapPicture.Bring(project.Folder, project.Id, file);
        if (name is null)
        {
            _placeRefused = why;
            ShowSelected();
            return why;
        }
        return SetNewPlace(key, "icon", JsonValue.Create(name));
    }

    // the player's own pictures of the map, read once
    private void ReadPlacePictures()
    {
        if (!_placeIconsRead)
        {
            (_placeIconsRead, _placeIcons, _placePreview) = (true, PlaceIcons.From(Project!.Game.Files), PlacePreview.From(Project.Game.Files));
        }
    }

    // the pictures of the game's places, the chosen one lit
    private WrapPanel IconChips(StoryPlace place)
    {
        var chips = new WrapPanel { Orientation = Orientation.Horizontal };
        var chosen = PlaceIcons.LooksLike(place.Icon);
        foreach (var (icon, words) in PlaceIcons.Offered)
        {
            var on = icon == chosen;
            Control shown = _placeIcons is { } pictures ? new Image { Source = pictures.Of(icon), Width = 48, Height = 36, Stretch = Stretch.Fill } : Words(words, 12);
            RenderOptions.SetBitmapInterpolationMode(shown, BitmapInterpolationMode.None);
            var chip = new ToggleButton
            {
                Content = shown, IsChecked = on, Tag = icon, Padding = new Thickness(4), Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(2), BorderBrush = B(on ? WorkshopTheme.Accent : WorkshopTheme.Line2), Background = on ? B(WorkshopTheme.AccentSoft) : Brushes.Transparent,
            };
            AutomationProperties.SetName(chip, words);
            // the kind's own picture is not written: another kind then brings its own
            chip.Click += (_, _) => SetNewPlace(place.Key, "icon", icon == PlaceIcons.LooksLike(place.Kind.Icon) ? null : JsonValue.Create(icon));
            chips.Children.Add(Tips.Set(chip, $"The map shows {words}{(icon == 8 ? ", mostly hidden by the land in front of them, as the game's own villages are" : "")}. The picture comes from the player's own game; the mod holds only its number."));
        }
        return chips;
    }

    // the place at its very square as the game draws it, in summer and in winter; nothing when the player's pictures cannot be read
    private IEnumerable<Control> OnTheMap(RecordsProject project, StoryPlace place)
    {
        if (_placePreview is not { } preview || place.Square is not var (column, row))
        {
            yield break;
        }
        var map = project.MapFor(null);
        var places = map.World.CreateLocations();
        // another place of the mod on the same square (a mill, then its ruin) is not drawn over this one
        var shown = places.Where(p => p.ModPlace is not { } own || own.Id == place.Id || (own.X, own.Y) != (column, row)).ToList();
        var terrain = SpotWords.Squares(map).Map.Data;
        var pictures = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var (month, season) in new[] { (6, "in summer"), (1, "in winter") })
        {
            var image = new Image { Source = preview.Picture(terrain, shown, column, row, month, name => OwnMapPicture.FileOf(project.Folder, project.Id, name)), Width = PlacePreview.Width * 3, Height = PlacePreview.Height * 3, Stretch = Stretch.Fill };
            RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);
            AutomationProperties.SetName(image, $"The place on the travel map {season}, in the middle, with the party beside it");
            var framed = new Border { BorderBrush = B(WorkshopTheme.Line2), BorderThickness = new Thickness(1), Child = image, HorizontalAlignment = HorizontalAlignment.Left, Tag = "map-preview" };
            pictures.Children.Add(new StackPanel { Spacing = 2, Margin = new Thickness(0, 0, 10, 0), Children = { framed, Words(season, 11.5, WorkshopTheme.Muted) } });
        }
        yield return Words("On the travel map, at its square, the player sees it like this (in the middle; the party stands beside it):", 12.5, WorkshopTheme.Helper);
        yield return pictures;
    }

    // ---- the arrival ----

    private Grid ArrivalRow(RecordsProject project, StoryPlace place)
    {
        var cards = project.ModCardList.Where(c => c.Number >= CardWords.FirstNewCard).ToList();
        var pick = new SearchPick([.. cards.Select(c => new HelpOption(Num(c.Number), $"{Num(c.Number)}  {c.Display(40)}"))], place.Card is { } now ? Num(now) : "", "Choose a card…",
            value => SetNewPlace(place.Key, "card", JsonValue.Create(int.Parse(value, CultureInfo.InvariantCulture))));
        var line = FormLine(Round("one of my cards", place.Card is not null, () => pick.Flyout?.ShowAt(pick)), pick);
        if (place.Card is { } card)
        {
            line.Children.Add(ShellUi.Link("open the card", () => OpenCard?.Invoke(card)));
        }
        var make = WorkshopTheme.Outline(new TextBlock { Text = "Make a new card for it", FontSize = 13 });
        make.HorizontalAlignment = HorizontalAlignment.Left;
        Tips.Set(make, "Adds a card to the mod, shown when the party arrives, and opens it in the card editor.");
        make.Click += (_, _) => MakeArrivalCard(place.Key);
        return FormRow("On arrival",
            FormLine(Round("a plain page: its name, and back to the map", place.Card is null, () => SetNewPlace(place.Key, "card", null))),
            line,
            make,
            Words("The party arrives by walking onto the place. A card that leads to “the travel map” lets it out again just below the place.", 12.5, WorkshopTheme.Helper));
    }

    /// <summary>Adds a card to the mod, makes it the place's arrival card, in one step, and opens it (its button, and the tests). Returns its number, 0 when refused.</summary>
    internal int MakeArrivalCard(string key)
    {
        var project = Project!;
        var number = project.FreeCardNumber();
        var label = $"New card {Num(number)} for a place";
        _placeRefused = project.Together(label,
            () => project.AddCard(CardEdits.NewCard(number, CardWords.TravelMap), label),
            () => project.EditStory(s => PlaceEdits.Set(s, key, "card", JsonValue.Create(number))));
        ModHasChanged();
        ShowSelected();
        if (_placeRefused is not null)
        {
            return 0;
        }
        OpenCard?.Invoke(number);
        return number;
    }

    // ---- its name on the map, and when it is there ----

    // not shown unless the modder ticks it, which writes the usual distance; unticked, nothing stays written
    private Grid NoticeRow(StoryPlace place)
    {
        var number = FormNumber(place.Notice == 0 ? ModPlaceEntry.UsualNotice : place.Notice, (1, ModPlaceEntry.MaxNotice), n => SetNewPlace(place.Key, "notice", JsonValue.Create(n)));
        number.IsEnabled = place.Notice > 0;
        return FormRow("Its name",
            FormLine(Tick("shows on the travel map when the party is within", place.Notice > 0, on => SetNewPlace(place.Key, "notice", on ? JsonValue.Create(ModPlaceEntry.UsualNotice) : null),
                "Unticked, the player sees only the place's picture on the travel map, as with the game's own places. Ticked, its name is written below the picture when the party is near; the pictures of the map above show it."), number, FormWords("squares of the place")));
    }

    private Grid ConditionRow(StoryPlace place)
    {
        var always = place.Json["if"] is null;
        var lines = new List<Control> { FormWords(always ? "Always." : "Only while this holds:") };
        if (PlaceCondition?.Invoke(place.Key, refused =>
        {
            _placeRefused = refused;
            ShowAgain();
        }) is { } phrases)
        {
            lines.Add(phrases);
        }
        lines.Add(Words("While it does not hold, the place is not on the map and cannot be entered. For a place that changes (a mill, then its ruin), make two places on the same square, each with its condition. "
            + "The game asks when the party comes onto the map, and each hour there.", 12.5, WorkshopTheme.Helper));
        return FormRow("When it is there", [.. lines]);
    }

    // ---- Try ----

    private Control NewPlaceTry(StoryPlace place)
    {
        var start = WorkshopTheme.Outline(WorkshopTheme.IconText("play", "Start a few steps beside it", 14));
        start.HorizontalAlignment = HorizontalAlignment.Left;
        start.Click += (_, _) => TryNewPlace(place.Key);
        var body = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Words("Saves and checks the mod, then starts the game on the travel map with the party a few steps from the place, by day. Walk onto it to arrive.", 12.5, WorkshopTheme.Muted),
                start,
            },
        };
        if (place.Json["if"] is { } condition && !RecordsTry.CanHold(condition))
        {
            body.Children.Add(Words("Its condition may not hold at the start of the Try: the place is then not on the map until it does.", 12.5, WorkshopTheme.Warn));
        }
        return body;
    }

    /// <summary>Saves the mod, checks it, and starts the game beside the new place (the tests and Try). Returns what happened.</summary>
    internal string TryNewPlace(string key)
    {
        var project = Project!;
        var place = project.AddedPlaces.First(p => p.Key == key);
        if (place.Square is not var (column, row))
        {
            return "The place stands nowhere yet: click the map first.";
        }
        return Try(() => RecordsTry.NewPlace(SpotWords.Squares(project.MapFor(null)), column, row, place.Json["if"], _exampleCity, project.Id));
    }
}
