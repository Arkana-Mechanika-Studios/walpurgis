using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Content.Maps;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Maps;

/// <summary>
/// The page that makes a map from nothing (docs/workshop/14-maps.md "Making a map"): its name, its size, the shape it begins with, its two
/// towns and how the party comes there, each with a good answer already, and a picture of the land that follows the choices. "Make the map"
/// writes it into the mod, where the game can play it at once.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed class NewMapForm : UserControl
{
    private const double FormWidth = 560;

    // the page's width from which the picture stands beside the questions, and how high it is above them on a narrower one
    private const double Wide = 900, LowPicture = 130;

    // the choice of numbers of one's own, after the sizes offered
    private static int OwnSize => NewMapSize.All.Count;

    private readonly RecordsProject _project;
    private readonly Action<string> _done;
    private readonly TextBox _name = Box("The New Land", "The map's name", ModMapBuilder.MostLongName);
    private readonly TextBox _harbour = Box("Newhaven", "The harbour's name", ModMapBuilder.MostName);
    private readonly TextBox _town = Box("Oakstead", "The other town's name", ModMapBuilder.MostName);
    private readonly TextBlock _code = Words("", 12.5, WorkshopTheme.Muted);
    private readonly NumericUpDown _columns = Number(200, NewLand.LeastColumns, NewLand.MostColumns, "Squares across");
    private readonly NumericUpDown _rows = Number(600, NewLand.LeastRows, NewLand.MostRows, "Rows");
    private readonly TextBlock _own = Words("", 12.5, WorkshopTheme.Muted);
    private readonly SearchPick _home;
    private readonly Image _picture = new() { Stretch = Stretch.None };
    private readonly TextBlock _caption = Words("", 12.5, WorkshopTheme.Muted);
    private readonly TextBlock _why = Words("", 13, WorkshopTheme.Bad);
    private readonly Button _make = WorkshopTheme.Primary(WorkshopTheme.IconText("check", "Make the map", 15));

    // how the party comes: by ship, by a new game, or both
    private bool _byShip = true, _byNewGame = true;
    private int _size;
    private NewLandShape _shape = NewLandShape.Sea;
    private uint _seed = 1;

    // the land in the picture with the choices it was made of
    private (int Columns, int Rows, NewLandShape Shape, uint Seed, NewLand Land)? _made;

    /// <summary>The form for a new map of <paramref name="project"/>; <paramref name="done"/> gets its code once it is in the mod.</summary>
    public NewMapForm(RecordsProject project, Action<string> done, Action cancel)
    {
        (_project, _done) = (project, done);
        var harbours = HomeTowns.Harbours(project).ToList();
        // a harbour from which no ship sails to another map of the mod has a line free at its docks
        var taken = project.Maps.SelectMany(MapEdits.CrossingsOf).Select(c => c.Home).ToHashSet();
        // (the first proposed is one by the sea: most of the game's harbours lie on rivers)
        var home = harbours.OrderBy(h => h.Name.StartsWith("Hamburg", StringComparison.OrdinalIgnoreCase) ? 0 : 1).Select(h => (int?)h.Number)
            .FirstOrDefault(h => !taken.Contains(h)) ?? harbours[0].Number;
        _home = Tips.Set(new SearchPick([.. harbours.Select(t => new HelpOption(N(t.Number), t.Name))], N(home), "Choose a town…", _ => Ask()),
            "The harbour of the game's lands from which ships sail to your map, and back.");

        var page = new StackPanel { Spacing = 14, MaxWidth = FormWidth, Margin = new Thickness(28, 22, 20, 22), HorizontalAlignment = HorizontalAlignment.Left };
        page.Children.Add(new TextBlock { Text = "Make a new map", FontSize = 22, FontWeight = FontWeight.SemiBold });
        page.Children.Add(Words("Every question has an answer already: press Make the map when you like the picture. You can change all of it later but the size.",
            13, WorkshopTheme.Muted));
        page.Children.Add(Question("What is it called?", _name, _code));
        // (the choice that changes all the others comes first, in sight without scrolling)
        page.Children.Add(Question("What is the land to begin with?", Shapes(), _another, _next));
        page.Children.Add(Question("How large is it?", Sizes()));
        _ofReadyMade = [
            Question("Its two towns, a day's walk apart, with a road between them", TownRow("A harbour", _harbour), TownRow("A town inland", _town),
                Words("They begin small. Once the map is made you choose how large each is, its buildings and its shops: click the town on the map.", 12.5, WorkshopTheme.Muted)),
            Question("How does the party come there?", Ways())];
        page.Children.AddRange(_ofReadyMade);
        _make.Click += (_, _) => Make();
        var stop = WorkshopTheme.Outline(new TextBlock { Text = "Cancel" });
        stop.Click += (_, _) => cancel();
        Tips.Set(stop, "Goes back; nothing is made.");
        // the picture and the buttons stay in sight while one goes through the questions
        var buttons = new Border
        {
            Background = B(WorkshopTheme.Side), BorderBrush = B(WorkshopTheme.Line), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(28, 10),
            Child = new StackPanel { Spacing = 6, Children = { _why, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _make, stop } } } },
        };
        DockPanel.SetDock(buttons, Dock.Bottom);
        _frame.Child = _picture;
        Content = new DockPanel { Children = { buttons, _seen, new ScrollViewer { Content = page } } };
        Fit();
        SizeChanged += (_, _) => Fit();
        // the keyboard begins at the first question, and what is typed takes the place of the name proposed
        AttachedToVisualTree += (_, _) => MapsPage.Later(() =>
        {
            _name.Focus();
            _name.SelectAll();
        });
        foreach (var box in new[] { _name, _harbour, _town })
        {
            box.PropertyChanged += (_, e) =>
            {
                if (e.Property == TextBox.TextProperty)
                {
                    Ask();
                }
            };
        }
        foreach (var number in new[] { _columns, _rows })
        {
            number.ValueChanged += (_, _) => Choose(() => _size = OwnSize);
        }
        Choose(() => { });
    }

    // the picture with its words: beside the questions, or low above them with the words at its side
    private readonly DockPanel _seen = new();
    private readonly Border _frame = new()
    {
        BorderBrush = B(WorkshopTheme.Line2), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
    };

    private void Fit()
    {
        var beside = Bounds.Width is 0 or >= Wide;
        _seen.Children.Clear();
        DockPanel.SetDock(_seen, beside ? Dock.Right : Dock.Top);
        DockPanel.SetDock(_frame, beside ? Dock.Top : Dock.Left);
        (_seen.Margin, _seen.Width) = (beside ? new Thickness(8, 26, 28, 0) : new Thickness(28, 14, 20, 0), beside ? 302 : double.NaN);
        (_picture.Stretch, _picture.Height) = beside ? (Stretch.None, double.NaN) : (Stretch.Uniform, LowPicture);
        _caption.Margin = beside ? new Thickness(0, 6, 0, 0) : new Thickness(12, 0, 0, 0);
        _seen.Children.AddRange([_frame, _caption]);
    }

    /// <summary>What is chosen now.</summary>
    public NewMap Chosen
    {
        get
        {
            var (columns, rows) = _size < OwnSize ? (NewMapSize.All[_size].Columns, NewMapSize.All[_size].Rows) : ((int)(_columns.Value ?? 0), (int)(_rows.Value ?? 0));
            return new NewMap(_name.Text ?? "", columns, rows, _shape, _seed, _harbour.Text ?? "", _town.Text ?? "",
                _byShip ? I(_home.Selected) : null, _byNewGame);
        }
    }

    /// <summary>Done when the picture shows the land of what is chosen now.</summary>
    public Task Ready { get; private set; } = Task.CompletedTask;

    /// <summary>Why the map cannot be made so, or "".</summary>
    public string Why => _why.Text ?? "";

    /// <summary>The words under the picture.</summary>
    public string Caption => _caption.Text ?? "";

    // ---- the questions ----

    private static StackPanel Question(string words, params Control[] answers)
    {
        var title = new TextBlock { Text = words, FontSize = 14, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
        var part = new StackPanel { Spacing = 5, Children = { title } };
        part.Children.AddRange(answers);
        return part;
    }

    private static TextBox Box(string text, string name, int most)
    {
        var box = new TextBox
        {
            Text = text, MaxLength = most, Width = most > ModMapBuilder.MostName ? 260 : 172, Padding = new Thickness(6, 3), FontSize = 13,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalContentAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(box, name);
        return Tips.Set(box, name + $"; {N(most)} letters at most.");
    }

    private static NumericUpDown Number(int value, int least, int most, string name)
    {
        var box = new NumericUpDown
        {
            Value = value, Minimum = least, Maximum = most, Increment = 10, ClipValueToMinMax = true, FormatString = "0", Width = 118, FontSize = 13,
        };
        AutomationProperties.SetName(box, name);
        return Tips.Set(box, $"{name}: {N(least)} to {N(most)}.");
    }

    // the choices of one question as round buttons, one under the other
    private static RadioButton Round(string group, Control words, bool chosen, Action choose)
    {
        var button = new RadioButton { Content = words, IsChecked = chosen, GroupName = group, MinHeight = 26, VerticalContentAlignment = VerticalAlignment.Top };
        button.IsCheckedChanged += (_, _) =>
        {
            if (button.IsChecked == true)
            {
                choose();
            }
        };
        return button;
    }

    // each size with the days across it and what can be painted on it
    private StackPanel Sizes()
    {
        var sizes = new StackPanel { Spacing = 4 };
        for (var i = 0; i < NewMapSize.All.Count; i++)
        {
            var (number, size) = (i, NewMapSize.All[i]);
            var button = Round("size", Lines(string.Create(CultureInfo.InvariantCulture, $"{size.Words}: {size.Columns} squares wide, {size.Rows} rows")
                + (i == OwnSize - 1 ? ", about the size of the game's own" : ""), SizeWords(size.Columns, size.Rows)), i == _size, () => Choose(() => _size = number));
            AutomationProperties.SetName(button, size.Words);
            sizes.Children.Add(button);
        }
        var by = Words("squares wide,", 13, wrap: false);
        var rows = Words("rows", 13, wrap: false);
        (by.VerticalAlignment, rows.VerticalAlignment) = (VerticalAlignment.Center, VerticalAlignment.Center);
        var own = Round("size", Words("My own numbers", 13), _size == OwnSize, () => Choose(() => _size = OwnSize));
        AutomationProperties.SetName(own, "My own numbers");
        _sizes = [.. sizes.Children.Cast<RadioButton>(), own];
        sizes.Children.Add(own);
        sizes.Children.Add(new StackPanel
        {
            Spacing = 3, Margin = new Thickness(28, 0, 0, 0),
            Children = { new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _columns, by, _rows, rows } }, _own },
        });
        return sizes;
    }

    private RadioButton[] _sizes = [];

    private static StackPanel Lines(string first, string second) => new() { Spacing = 0, Children = { Words(first, 13), Words(second, 12.5, WorkshopTheme.Muted) } };

    private static string SizeWords(int columns, int rows)
    {
        var (across, down) = NewMapSize.Days(columns, rows);
        return $"About {Counted.Of(across, "day")} on foot from west to east, {N(down)} from north to south. {LandRoom.WordsFor(columns)}";
    }

    // the four beginnings in the form's order, each with what it is called and what there is to know of it
    private static readonly (NewLandShape Shape, string Words, string Tip)[] Beginnings =
    [
        (NewLandShape.Sea, "Empty sea", "Nothing but sea. You paint the land on it, and put down the towns."),
        (NewLandShape.Grass, "Empty grassland", "Open grassland with the sea along the map's edges. You paint on it, and put down the towns."),
        (NewLandShape.Island, "An island, ready made", "An island with woods and hills, two towns and a road. You can walk on it at once, and paint over what you do not like."),
        (NewLandShape.Coast, "Wide land, ready made",
            "Land nearly to the map's edges, with a coast all around, two towns and a road. You can walk on it at once, and paint over what you do not like."),
    ];

    // a small picture of each beginning with its words under it, side by side
    private WrapPanel Shapes()
    {
        const int Columns = 80, Rows = 240;
        const double Width = 122, High = 66;
        var shapes = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        foreach (var (shape, words, tip) in Beginnings)
        {
            var land = NewLand.Of(Columns, Rows, shape, 1);
            var picture = new Border
            {
                BorderBrush = B(WorkshopTheme.Line2), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left,
                Child = new Image { Source = MapThumb.Of(MapTerrain.Parse(land.Text, [])!, land.Towns), Stretch = Stretch.Uniform, Height = High },
            };
            var button = Round("land", new StackPanel { Spacing = 3, Children = { picture, Words(words, 12.5) } }, shape == _shape, () => Choose(() => _shape = shape));
            (button.Width, button.VerticalAlignment) = (Width, VerticalAlignment.Top);
            AutomationProperties.SetName(button, words);
            shapes.Children.Add(Tips.Set(button, tip));
        }
        _another.Padding = new Thickness(10, 4);
        _another.HorizontalAlignment = HorizontalAlignment.Left;
        _another.Click += (_, _) => Choose(() => _seed++);
        AutomationProperties.SetName(_another, "Another shape");
        Tips.Set(_another, "Makes another land of this kind, with other bays and woods, as often as you like.");
        _shapes = [.. shapes.Children.Cast<RadioButton>()];
        return shapes;
    }

    private RadioButton[] _shapes = [];

    // the questions that only a land with towns asks, and the button that makes another of its kind; what comes next on an empty one
    private StackPanel[] _ofReadyMade = [];
    private readonly Button _another = WorkshopTheme.Outline(WorkshopTheme.IconText("redo", "Another shape", 13));
    private readonly TextBlock _next = Words("", 13);

    // what the author does with an empty land once it is made, and how the party will come there, which the form does not ask then
    private static string NextWords(NewLandShape shape) => (shape == NewLandShape.Sea
        ? "You paint the land with a brush, then put down two towns: then you can try your map. "
        : "You put down two towns, and can try your map. The sea, woods, hills and roads you paint with a brush, before or after. ")
        + "A new game can begin in your towns. Ships from the game's own lands you add on the map, once it has a harbour.";

    private static WrapPanel TownRow(string words, TextBox name)
    {
        var what = Words(words + ", called", 13, wrap: false);
        (what.VerticalAlignment, what.Width) = (VerticalAlignment.Center, 132);
        return new WrapPanel { ItemSpacing = 8, LineSpacing = 4, Children = { what, name } };
    }

    private StackPanel Ways()
    {
        var harbour = Words("The harbour from which the ships sail:", 13, WorkshopTheme.Muted, wrap: false);
        harbour.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(_home, "The harbour of the game's lands");
        var from = new WrapPanel { ItemSpacing = 8, Margin = new Thickness(28, 0, 0, 0), Children = { harbour, _home } };
        RadioButton Way(string words, bool ship, bool newGame) => Round("way", Words(words, 13), (ship, newGame) == (_byShip, _byNewGame), () =>
        {
            ((_byShip, _byNewGame), from.IsVisible) = ((ship, newGame), ship);
            Ask();
        });
        return new StackPanel
        {
            Spacing = 3,
            Children =
            {
                Way("Both: by ship from a harbour of the game, and in a new game that begins here", true, true),
                Way("By ship only", true, false),
                Way("In a new game that begins here only", false, true),
                from,
            },
        };
    }

    private static string N(int number) => number.ToString(CultureInfo.InvariantCulture);

    private static int I(string number) => int.Parse(number, CultureInfo.InvariantCulture);

    // ---- what follows the choices ----

    // a choice about the land: the picture is made anew
    private void Choose(Action choice)
    {
        choice();
        _makeWaits = false;
        if (_sizes.ElementAtOrDefault(_size) is { IsChecked: not true } button)
        {
            button.IsChecked = true;
        }
        if (_shapes.ElementAtOrDefault(Array.FindIndex(Beginnings, b => b.Shape == _shape)) is { IsChecked: not true } land)
        {
            land.IsChecked = true;
        }
        ShowQuestions();
        Ask();
        Ready = Picture();
    }

    // an empty land has no towns to ask about; what was answered for them is kept, should the choice change again
    private void ShowQuestions()
    {
        var empty = NewLand.IsEmpty(_shape);
        foreach (var question in _ofReadyMade)
        {
            question.IsVisible = !empty;
        }
        (_another.IsVisible, _next.IsVisible, _next.Text) = (!empty, empty, empty ? NextWords(_shape) : "");
        AutomationProperties.SetName(_picture, empty ? "The new land, still empty" : "The new land, with a red mark for each town");
        Tips.Set(_make, empty ? "Writes the map into the mod, shows it and takes the brush in hand. Undo (Ctrl+Z) takes it out again."
            : "Writes the map into the mod and shows it. Undo (Ctrl+Z) takes it out again.");
    }

    // whether it can be made as it is asked for now
    private void Ask()
    {
        var chosen = Chosen;
        _code.Text = $"Its code: {NewMap.CodeFor(_project, chosen.Name.Trim())}. Your stories and saved games know the map by it, so it stays for good.";
        _own.Text = SizeWords((int)Math.Clamp(_columns.Value ?? NewLand.LeastColumns, NewLand.LeastColumns, NewLand.MostColumns),
            (int)Math.Clamp(_rows.Value ?? NewLand.LeastRows, NewLand.LeastRows, NewLand.MostRows));
        var why = chosen.Refused;
        (_why.Text, _why.IsVisible, _make.IsEnabled) = (why ?? "", why is not null, why is null && !_makeWaits);
        _why.Foreground = B(WorkshopTheme.Bad);
    }

    // "Make the map" was pressed before the land was there: it is made as soon as that is, unless another choice is made meanwhile
    private bool _makeWaits;

    // a large land takes a moment, so it is made beside the page; the last one asked for is shown
    private async Task Picture()
    {
        var chosen = Chosen;
        bool IsNow() => Chosen is var now && (now.Columns, now.Rows, now.Shape, now.Seed) == (chosen.Columns, chosen.Rows, chosen.Shape, chosen.Seed);
        if (chosen.Columns is < NewLand.LeastColumns or > NewLand.MostColumns || chosen.Rows is < NewLand.LeastRows or > NewLand.MostRows)
        {
            return;
        }
        // (numbers typed or clicked one after the other: only the last)
        await Task.Delay(chosen.Columns * chosen.Rows > 400_000 ? 150 : 0).ConfigureAwait(true);
        if (!IsNow())
        {
            return;
        }
        var (land, terrain) = await Task.Run(() =>
        {
            var made = chosen.Land();
            return (made, MapTerrain.Parse(made.Text, [])!);
        }).ConfigureAwait(true);
        if (!IsNow())
        {
            return;
        }
        _made = (chosen.Columns, chosen.Rows, chosen.Shape, chosen.Seed, land);
        _picture.Source = MapThumb.Of(terrain, land.Towns);
        _caption.Text = chosen.Shape switch
        {
            NewLandShape.Sea => "The whole map, nothing but sea: the land is yours to paint.",
            NewLandShape.Grass => "The whole map: open grassland. Its edges are sea, so that the party never comes to its end.",
            _ => "The whole map. The two red marks are its towns. What you do not like you paint over later: sea, woods, hills, rivers and roads.",
        };
        if (_makeWaits)
        {
            _makeWaits = false;
            Ask();
            Make();
        }
    }

    /// <summary>
    /// Makes the map (the button, the tests). A large land takes a second: while it is on its way the page says so and stays alive.
    /// </summary>
    public void Make()
    {
        var chosen = Chosen;
        var land = _made is { } made && (made.Columns, made.Rows, made.Shape, made.Seed) == (chosen.Columns, chosen.Rows, chosen.Shape, chosen.Seed) ? made.Land : null;
        if (land is null && chosen.Refused is null)
        {
            (_makeWaits, _make.IsEnabled) = (true, false);
            (_why.Text, _why.IsVisible, _why.Foreground) = ("The land is being made: a moment, and the map comes by itself.", true, B(WorkshopTheme.Muted));
            return;
        }
        if (chosen.Make(_project, land, out var code) is { } refused)
        {
            (_why.Text, _why.IsVisible) = (refused, true);
            return;
        }
        _done(code);
    }

    /// <summary>Chooses as the author would (the tests): null leaves an answer as it is.</summary>
    internal void Answer(string? name = null, int? size = null, (int Columns, int Rows)? own = null, NewLandShape? shape = null, uint? seed = null,
        string? harbour = null, string? town = null, (bool Ship, bool NewGame)? way = null)
    {
        (_name.Text, _harbour.Text, _town.Text) = (name ?? _name.Text, harbour ?? _harbour.Text, town ?? _town.Text);
        (_byShip, _byNewGame) = way ?? (_byShip, _byNewGame);
        if (own is var (columns, rows))
        {
            (_columns.Value, _rows.Value) = (columns, rows);
        }
        Choose(() => (_size, _shape, _seed) = (size ?? (own is null ? _size : OwnSize), shape ?? _shape, seed ?? _seed));
    }
}
