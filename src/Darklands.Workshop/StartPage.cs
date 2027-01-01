using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Darklands.Platform;
using Darklands.Workshop.Text;

namespace Darklands.Workshop;

/// <summary>
/// The Workshop's start page (W-0 polish; release 1.3, the review's §4.4): the project's banner (its emblem, the launcher's painting
/// and wordmark, the version, its links), then two doors side by side. "Make a mod": New mod…, New map…, Open a mod…, the mods opened lately
/// and those in the game's mods folder, and the example mods to learn from (opened as a copy). "Translate the game": the translation
/// packs found on this computer with their progress, the last one opened first, and the actions (filter, open another folder, new
/// pack), then the samples. Under both, "Look around the game": the game's cards and its records, read only. With no game
/// folder, it says what to do.
/// </summary>
// Not in the original: the 1.1 Workshop.
internal sealed class StartPage
{
    private const double Column = 1640;
    private static readonly FontFamily Gothic = new("avares://WalpurgisWorkshop/Assets/Fonts#Grenze Gotisch");
    private static readonly FontFamily Grenze = new("avares://WalpurgisWorkshop/Assets/Fonts#Grenze");

    private readonly IReadOnlyList<PackSummary> _packs;
    private readonly int _total;
    private readonly string? _game;
    private readonly string? _last;
    private readonly StackPanel _rows = new();
    private readonly TextBox _filter;

    /// <summary>Opens a pack (its folder).</summary>
    public required Action<string> Open { get; init; }

    /// <summary>The new pack dialog.</summary>
    public required Action NewPack { get; init; }

    /// <summary>Opens a pack from another folder.</summary>
    public required Action OpenFolder { get; init; }

    /// <summary>Chooses the game folder.</summary>
    public required Action ChooseGame { get; init; }

    /// <summary>A copy of a mod put aside when something went wrong in the Workshop, offered at the next start; null: none.</summary>
    public Shell.PutAsideCopy? PutAside { get; init; }

    /// <summary>Opens the mod with what was put aside of it.</summary>
    public Action<Shell.PutAsideCopy>? TakeBack { get; init; }

    /// <summary>Puts the offer away.</summary>
    public Action<Shell.PutAsideCopy>? NotNow { get; init; }

    /// <summary>Opens a folder in the system's file manager.</summary>
    public Action<string>? ShowFolder { get; init; }

    /// <summary>Opens a web address.</summary>
    public required Action<string> Link { get; init; }

    /// <summary>The sample packs that come with the Workshop (WorkshopApp.SamplesFolder), listed under the packs to open or play.</summary>
    public IReadOnlyList<PackSummary> Samples { get; init; } = [];

    /// <summary>Plays a sample (its folder) straight from the shelf: the game at the church, its test saves apart.</summary>
    public Action<string>? PlaySample { get; init; }

    /// <summary>Starts a pack from a sample (its folder): a copy in the game's packs/languages, under a name asked, opened.</summary>
    public Action<string>? StartFromSample { get; init; }

    /// <summary>Opens the game's cards (Look around the game; also in the menu).</summary>
    public Action? OpenCards { get; init; }

    /// <summary>Developer mode is on: the game's cards then have their map too, and the button says so.</summary>
    public bool DeveloperMode { get; init; }

    /// <summary>Opens the game's records, read only (Look around the game; also in the menu).</summary>
    public Action? OpenRecords { get; init; }

    /// <summary>The mods listed under Make a mod: opened lately, then those in the game's mods folder.</summary>
    public IReadOnlyList<Shell.ModSummary> Mods { get; init; } = [];

    /// <summary>The example mods offered under Make a mod.</summary>
    public IReadOnlyList<Shell.ExampleMod> Examples { get; init; } = [];

    /// <summary>New mod…: the form, then the mod made and opened.</summary>
    public Action? NewMod { get; init; }

    /// <summary>New map…: as <see cref="NewMod"/>, then the page that makes a map in it.</summary>
    public Action? NewMap { get; init; }

    /// <summary>Open a mod…: a folder with a mod.json, opened.</summary>
    public Action? OpenModFolder { get; init; }

    /// <summary>Opens a mod listed (its folder).</summary>
    public Action<string>? OpenMod { get; init; }

    /// <summary>Opens an example (its folder) as a copy in the game's mods folder.</summary>
    public Action<string>? OpenExample { get; init; }

    /// <summary>
    /// The page's buttons by name, for the tests: "New mod", "New map", "Open a mod", "Cards", "Records", "mod:&lt;folder&gt;",
    /// "example:&lt;folder&gt;".
    /// </summary>
    internal Dictionary<string, Button> ToolButtons { get; } = [];

    public StartPage(IReadOnlyList<PackSummary> packs, int total, string? game, string? last)
    {
        _packs = packs;
        _total = total;
        _game = game;
        _last = last;
        _filter = new TextBox { Watermark = "Filter packs", Width = 240, Height = 32, VerticalContentAlignment = VerticalAlignment.Center };
        _filter.TextChanged += (_, _) => FillRows();
    }

    /// <summary>The page.</summary>
    public Control Build()
    {
        var body = new StackPanel { MaxWidth = Column, Margin = new Thickness(40, 24, 40, 24), HorizontalAlignment = HorizontalAlignment.Stretch };
        if (_game is null)
        {
            body.Children.Add(Callout("Find your game first", "The Workshop reads your own Darklands: its texts for a translation, its records and cards for a mod. Choose the folder that holds DARKLAND.EXE.",
                "Choose the game folder…", ChooseGame, Shell.Tips.ChooseGame));
        }
        if (PutAside is { } copy)
        {
            body.Children.Add(PutAsideOffer(copy));
        }
        // a game older than the Workshop needs (WorkshopVersion.NeedsGame): said in words, before Play in game is tried
        if (WorkshopApp.OlderGame() is { } older)
        {
            body.Children.Add(Callout("Update the game to play your pack", older, "Open the releases page", () => Link(ProjectLinks.Releases), Shell.Tips.Releases));
        }
        // the two doors side by side, as tall as the taller; one under the other in a narrow window
        var doors = new Grid();
        var translate = Shell.Tips.Set(Door("globe", "Translate the game", "A language pack: every card, screen and name of the game in your language, with a preview as the game draws it.", TranslateContent()), Shell.Tips.TranslateDoor);
        doors.Children.Add(Shell.Tips.Set(Door("cards", "Make a mod", "New items, saints and enemies, cards with their own story, pictures and sounds, or a land of your own; or change the game's prices and bands.", ModContent()), Shell.Tips.ModDoor));
        doors.Children.Add(translate);
        StandDoors(doors, sideBySide: true);
        body.SizeChanged += (_, e) => StandDoors(doors, e.NewSize.Width >= SideBySide);
        body.Children.Add(doors);
        if (OpenCards is not null || OpenRecords is not null)
        {
            body.Children.Add(LookAround());
        }
        var page = new DockPanel();
        var banner = Banner();
        DockPanel.SetDock(banner, Dock.Top);
        page.Children.Add(banner);
        page.Children.Add(new ScrollViewer { Content = body });
        return page;
    }

    /// <summary>
    /// The room the two doors need to stand side by side: in less, the packs' table had no place left for the languages, and lines and
    /// buttons ended behind the door's edge.
    /// </summary>
    private const double SideBySide = 1140;

    // the doors beside one another, or the second under the first
    private static void StandDoors(Grid doors, bool sideBySide)
    {
        if (doors.ColumnDefinitions.Count == (sideBySide ? 3 : 1))
        {
            return;
        }
        doors.ColumnDefinitions = new ColumnDefinitions(sideBySide ? "*,24,*" : "*");
        doors.RowDefinitions = new RowDefinitions(sideBySide ? "Auto" : "Auto,24,Auto");
        Grid.SetColumn(doors.Children[1], sideBySide ? 2 : 0);
        Grid.SetRow(doors.Children[1], sideBySide ? 0 : 2);
    }

    // one door: its icon and title, a line on what it makes, its content
    private static Border Door(string icon, string title, string words, Control content) => new()
    {
        BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(12),
        Background = WorkshopTheme.Brush(WorkshopTheme.Surface),
        Padding = new Thickness(26, 22),
        Child = new StackPanel
        {
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 12,
                    Children =
                    {
                        WorkshopIcons.Make(icon, 20, WorkshopTheme.Brush(WorkshopTheme.Accent)),
                        new TextBlock { Text = title, FontSize = 22, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center },
                    },
                },
                new TextBlock { Text = words, FontSize = 14, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 16) },
                content,
            },
        },
    };

    // Make a mod: New mod…, New map…, Open a mod…; the mods; the examples to learn from
    private Control ModContent()
    {
        var create = WorkshopTheme.Primary(WorkshopTheme.IconText("plus", "New mod…", 15));
        create.IsEnabled = _game is not null && NewMod is not null;
        create.Click += (_, _) => NewMod?.Invoke();
        Shell.Tips.Set(create, Shell.Tips.NeedsGame(Shell.Tips.MenuNewMod, _game is not null));
        var map = WorkshopTheme.Outline(WorkshopTheme.IconText("map", "New map…", 15));
        map.IsEnabled = _game is not null && NewMap is not null;
        map.Click += (_, _) => NewMap?.Invoke();
        Shell.Tips.Set(map, Shell.Tips.NeedsGame(Shell.Tips.StartNewMap, _game is not null));
        var open = WorkshopTheme.Outline(WorkshopTheme.IconText("folder", "Open a mod…", 15));
        open.IsEnabled = _game is not null && OpenModFolder is not null;
        open.Click += (_, _) => OpenModFolder?.Invoke();
        Shell.Tips.Set(open, Shell.Tips.NeedsGame(Shell.Tips.StartOpenMod, _game is not null));
        ToolButtons["New mod"] = create;
        ToolButtons["New map"] = map;
        ToolButtons["Open a mod"] = open;
        // (in a narrow window they stand in two rows)
        var content = new StackPanel { Children = { new WrapPanel { ItemSpacing = 10, LineSpacing = 8, Children = { create, map, open } } } };
        var rows = new StackPanel { Margin = new Thickness(0, 16, 0, 0) };
        for (var k = 0; k < Mods.Count; k++)
        {
            var row = ModRow(Mods[k]);
            rows.Children.Add(k < Mods.Count - 1 ? Lined(row) : row);
        }
        if (Mods.Count == 0)
        {
            rows.Children.Add(new TextBlock { Text = "No mod yet: New mod… makes one, or learn from an example.", FontSize = 14, TextWrapping = TextWrapping.Wrap, Foreground = WorkshopTheme.Brush(WorkshopTheme.Helper), Margin = new Thickness(0, 4) });
        }
        content.Children.Add(new Border { BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line), BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(0, 16, 0, 0), Child = rows });
        if (Examples.Count > 0)
        {
            content.Children.Add(new TextBlock { Text = "Learn from an example (opened as a copy, yours to change):", FontSize = 14, TextWrapping = TextWrapping.Wrap, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted), Margin = new Thickness(0, 20, 0, 10) });
            var chips = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
            foreach (var example in Examples)
            {
                var chip = WorkshopTheme.Outline(new TextBlock { Text = $"{example.Name} · {example.Shows}", FontSize = 13.5 });
                chip.CornerRadius = new CornerRadius(16);
                chip.Padding = new Thickness(12, 5);
                chip.IsEnabled = _game is not null && OpenExample is not null;
                chip.Click += (_, _) => OpenExample?.Invoke(example.Folder);
                Shell.Tips.Set(chip, Shell.Tips.NeedsGame(Shell.Tips.Example, _game is not null));
                ToolButtons["example:" + example.Folder] = chip;
                chips.Children.Add(chip);
            }
            content.Children.Add(chips);
        }
        return content;
    }

    // one mod: its name, its folder and when it changed; a click opens it
    private Control ModRow(Shell.ModSummary mod)
    {
        var row = new DockPanel { Margin = new Thickness(0, 8) };
        var when = new TextBlock { Text = When(mod.Changed), FontSize = 13, Foreground = WorkshopTheme.Brush(WorkshopTheme.Helper), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        DockPanel.SetDock(when, Dock.Right);
        row.Children.Add(when);
        var icon = WorkshopIcons.Make("cards", 16, WorkshopTheme.Brush(WorkshopTheme.Muted));
        icon.Margin = new Thickness(0, 0, 14, 0);
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        row.Children.Add(new StackPanel
        {
            Children =
            {
                new TextBlock { Text = mod.Name, FontSize = 15, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = $"{Short(mod.Folder)} · {mod.Version}", FontSize = 13, Foreground = WorkshopTheme.Brush(WorkshopTheme.Helper), TextTrimming = TextTrimming.CharacterEllipsis },
            },
        });
        var button = new Button
        {
            Content = row,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(4, 0),
            IsEnabled = _game is not null && OpenMod is not null,
        };
        Shell.Tips.Set(button, Shell.Tips.RecentMod(mod.Name, mod.Folder, button.IsEnabled));
        button.Click += (_, _) => OpenMod?.Invoke(mod.Folder);
        ToolButtons["mod:" + mod.Folder] = button;
        return button;
    }

    // Translate the game: the packs (their filter, open, new), the samples
    private Control TranslateContent()
    {
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,1000*"), Margin = new Thickness(0, 0, 0, 16) };
        var create = WorkshopTheme.Primary(WorkshopTheme.IconText("plus", "New language pack…", 15));
        create.Click += (_, _) => NewPack();
        create.IsEnabled = _game is not null;
        Shell.Tips.Set(create, Shell.Tips.NeedsGame(Shell.Tips.NewPack, _game is not null));
        create.Margin = new Thickness(0, 0, 10, 0);
        head.Children.Add(create);
        var open = WorkshopTheme.Outline(WorkshopTheme.IconText("folder", "Open a pack…", 15));
        open.Click += (_, _) => OpenFolder();
        open.IsEnabled = _game is not null;
        Shell.Tips.Set(open, Shell.Tips.NeedsGame(Shell.Tips.OpenPack, _game is not null));
        Grid.SetColumn(open, 1);
        head.Children.Add(open);
        // the filter, at the right edge, takes what is left beside the buttons, up to 200 (a set width ran past the door in a narrow
        //   window): its column takes the room first, the empty one before it what is over
        head.ColumnDefinitions[3].MaxWidth = 210;
        _filter.Width = double.NaN;
        _filter.MinWidth = 0;
        _filter.Margin = new Thickness(10, 0, 0, 0);
        Grid.SetColumn(_filter, 3);
        head.Children.Add(_filter);
        var content = new StackPanel { Children = { head, GuideLink() } };
        content.Children.Add(new Border
        {
            BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Background = WorkshopTheme.Brush(WorkshopTheme.Side),
            ClipToBounds = true,
            Margin = new Thickness(0, 10, 0, 0),
            Child = _rows,
        });
        FillRows();
        if (Samples.Count > 0)
        {
            content.Children.Add(SamplesSection());
        }
        return content;
    }

    // ---------------------------------------------------------------- the banner
    private Control Banner()
    {
        var band = new Grid { Height = 128, ClipToBounds = true };
        band.Children.Add(new Image
        {
            Source = Asset("banner.png"),
            Stretch = Stretch.UniformToFill,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        var bg = WorkshopTheme.Bg;
        Color A(double a) => Color.FromArgb((byte)(a * 255), bg.R, bg.G, bg.B);
        band.Children.Add(new Border
        {
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops = { new GradientStop(A(.96), 0), new GradientStop(A(.80), .36), new GradientStop(A(.35), .65), new GradientStop(A(.2), 1) },
            },
        });
        band.Children.Add(new Border
        {
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                GradientStops = { new GradientStop(A(.9), 0), new GradientStop(A(0), .55) },
            },
        });
        var inner = new Grid { MaxWidth = Column, Margin = new Thickness(40, 0), ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        var emblem = new Border
        {
            Width = 88,
            Height = 88,
            CornerRadius = new CornerRadius(44),
            ClipToBounds = true,
            VerticalAlignment = VerticalAlignment.Center,
            BoxShadow = new BoxShadows(new BoxShadow { OffsetY = 6, Blur = 20, Color = Color.FromArgb(0x8C, 0, 0, 0) }),
            Child = new Image { Source = WorkshopTheme.Emblem, Stretch = Stretch.UniformToFill },
        };
        inner.Children.Add(emblem);
        var cream = WorkshopTheme.Brush(Color.Parse("#efe4c8"));
        var words = new StackPanel { Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        // the program's name, "Walpurgis" large and "a native engine for Darklands" under it, as on the launcher (the 1.3 rename;
        // until 1.2 "Darklands" and "Restoration Project" side by side). The line under it is drawn up a little into the room
        // the name keeps for its descenders, so that the name, the rule and the Workshop's line ("Walpurgis Workshop", WSUI-12) still fit the band's 128 pixels;
        // the name's own line height is left as it is, or the "p" and the "g" would be cut off.
        words.Children.Add(new TextBlock
        {
            Text = Darklands.Platform.ProgramNames.Name, FontFamily = Gothic, FontWeight = FontWeight.Black, FontSize = 40, Foreground = cream,
        });
        words.Children.Add(new TextBlock
        {
            Text = Darklands.Platform.ProgramNames.Tagline, FontFamily = Grenze, FontWeight = FontWeight.Black, FontSize = 17, Foreground = cream,
            Margin = new Thickness(2, -6, 0, 0),
        });
        words.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(0, 4, 0, 0),
            Opacity = .8,
            Children =
            {
                new Image { Source = Asset("rule-left.png"), Height = 8 },
                new Image { Source = Asset("fleuron.png"), Height = 13 },
                new Image { Source = Asset("rule-right.png"), Height = 8 },
            },
        });
        words.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 14,
            Margin = new Thickness(0, 6, 0, 0),
            Children =
            {
                new TextBlock { Text = Darklands.Platform.ProgramNames.Workshop, FontSize = 12.5, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted) },
                new TextBlock { Text = Versions(), FontSize = 12.5, Foreground = WorkshopTheme.Brush(WorkshopTheme.Helper) },
            },
        });
        Grid.SetColumn(words, 1);
        inner.Children.Add(words);
        var links = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        foreach (var (icon, address, tip) in new[]
        {
            ("globe", ProjectLinks.Website, Shell.Tips.Website),
            ("github", ProjectLinks.Repository, Shell.Tips.GitHub),
            ("chat", ProjectLinks.Discord, Shell.Tips.Discord),
        })
        {
            var button = WorkshopTheme.Ghost(WorkshopIcons.Make(icon, 16), tip);
            button.Background = WorkshopTheme.Brush(Color.FromArgb(0x73, bg.R, bg.G, bg.B));
            button.Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted);
            button.Padding = new Thickness(7);
            button.Click += (_, _) => Link(address);
            links.Children.Add(button);
        }
        Grid.SetColumn(links, 2);
        inner.Children.Add(links);
        band.Children.Add(inner);
        return new Border { Child = band, BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line), BorderThickness = new Thickness(0, 0, 0, 1) };
    }

    /// <summary>"Workshop 1.3.0-beta.1 · Walpurgis 1.3.0", and "· game 1.0.0" when the game beside the Workshop is another version.</summary>
    public static string Versions()
    {
        // the Workshop's own version (WorkshopVersion), then the program's (Walpurgis) this build is of (Directory.Build.props)
        var own = WorkshopVersion.Clean(typeof(StartPage).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
        var words = "Workshop " + WorkshopVersion.Current + " · " + Darklands.Platform.ProgramNames.Name + " " + own;
        if (WorkshopApp.GameProgramVersion() is { } game && game != own)
        {
            words += " · game " + game;
        }
        return words;
    }

    // ---------------------------------------------------------------- the packs
    private void FillRows()
    {
        _rows.Children.Clear();
        var header = Row(36);
        string[] heads = ["Language and pack", "Progress", "Changed", ""];
        for (var k = 0; k < heads.Length; k++)
        {
            var t = new TextBlock { Text = heads[k], FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(t, k);
            header.Children.Add(t);
        }
        _rows.Children.Add(Lined(header));
        var q = _filter.Text ?? "";
        // the last pack opened first, then the newest
        var shown = _packs.Where(p => q.Length == 0 || $"{p.Name} {p.Language} {p.Author} {Languages.Of(p.Language)}".Contains(q, StringComparison.CurrentCultureIgnoreCase))
            .OrderBy(p => IsLast(p) ? 0 : 1).ThenByDescending(p => p.Changed).ToList();
        if (shown.Count == 0)
        {
            _rows.Children.Add(new StackPanel
            {
                Margin = new Thickness(16, 28),
                HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = _packs.Count == 0 ? "No translation pack yet" : "No pack matches the filter", FontSize = 13, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = _packs.Count == 0 ? "Start one with New pack: choose a language, and the Workshop makes the folder." : "Clear the filter to see all your packs.",
                        FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted), Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Center,
                        TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center },
                },
            });
            return;
        }
        for (var k = 0; k < shown.Count; k++)
        {
            var row = PackRow(shown[k]);
            _rows.Children.Add(k < shown.Count - 1 ? Lined(row) : row);
        }
    }

    // a row of the packs: the language with its pack under it, the progress, the change, the arrow. The list has half the page, about
    //   530 pixels in the window as it opens: the language and the pack in a column each had 45 there, and ran into one another.
    private const double ProgressWidth = 120;

    private static Grid Row(double height) => new()
    {
        Height = height,
        ColumnDefinitions = new ColumnDefinitions($"*,{ProgressWidth},76,16"),
        ColumnSpacing = 12,
        Margin = new Thickness(16, 0),
    };

    // two lines beside a language's tile, each cut with "…" where its room ends: a grid gives them that room, where a horizontal
    //   StackPanel would let them run on over the next column
    private static Grid BesideTile(Control tile, Control first, Control second)
    {
        var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { first, second } };
        Grid.SetColumn(lines, 1);
        return new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 12, VerticalAlignment = VerticalAlignment.Center, Children = { tile, lines } };
    }

    private bool IsLast(PackSummary pack) =>
        _last is not null && string.Equals(Path.TrimEndingDirectorySeparator(pack.Folder), Path.TrimEndingDirectorySeparator(_last), StringComparison.OrdinalIgnoreCase);

    private static Control Lined(Control c) => new Border { Child = c, BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line), BorderThickness = new Thickness(0, 0, 0, 1) };

    private Control PackRow(PackSummary pack)
    {
        var last = IsLast(pack);
        var row = Row(60);
        var language = Languages.Of(pack.Language);
        var tile = new Border
        {
            Width = 32,
            Height = 32,
            CornerRadius = new CornerRadius(8),
            Background = WorkshopTheme.Brush(WorkshopTheme.Raised),
            Child = new TextBlock
            {
                Text = pack.Language.Split('-')[0].ToUpperInvariant(),
                FontSize = 12,
                FontWeight = FontWeight.SemiBold,
                Foreground = WorkshopTheme.Brush(last ? WorkshopTheme.Accent : WorkshopTheme.Muted),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        // the first line: the language in its own letters, then its English name and its tag
        var native = new TextBlock { Text = language?.Native ?? pack.Language, FontSize = 14, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        var english = new TextBlock
        {
            Text = language is null ? "" : language.English + " · " + pack.Language,
            FontSize = 12,
            Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        };
        DockPanel.SetDock(native, Dock.Left);
        // the second line: the pack's name, its author, its folder
        var name = new TextBlock
        {
            Text = string.Join(" · ", new[] { pack.Name, pack.Author, Short(pack.Folder) }.Where(w => w is { Length: > 0 })),
            FontSize = 12,
            Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted),
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 2, 0, 0),
        };
        row.Children.Add(BesideTile(tile, new DockPanel { Children = { native, english } }, name));
        if (Shell.Tips.FileNames)
        {
            ToolTip.SetTip(name, pack.Folder);
        }
        var share = _total > 0 ? Math.Clamp((double)pack.Translated / _total, 0, 1) : 0;
        var n = CultureInfo.InvariantCulture;
        var progress = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new Border
                {
                    Height = 4,
                    CornerRadius = new CornerRadius(2),
                    Background = WorkshopTheme.Brush(WorkshopTheme.Line),
                    Child = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = WorkshopTheme.Brush(WorkshopTheme.Accent), HorizontalAlignment = HorizontalAlignment.Left, Width = ProgressWidth * share },
                },
                new TextBlock
                {
                    Text = _total > 0 ? $"{pack.Translated.ToString("N0", n)} of {_total.ToString("N0", n)}" : $"{pack.Translated.ToString("N0", n)} translated",
                    FontSize = 12,
                    Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted),
                    Margin = new Thickness(0, 6, 0, 0),
                },
            },
        };
        Grid.SetColumn(progress, 1);
        row.Children.Add(progress);
        var changed = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { new TextBlock { Text = When(pack.Changed), FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted) } },
        };
        if (last)
        {
            changed.Children.Add(new TextBlock { Text = "last opened", FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint) });
        }
        Grid.SetColumn(changed, 2);
        row.Children.Add(changed);
        var go = WorkshopIcons.Make(last ? "arrow-right" : "chevron-right", 16, WorkshopTheme.Brush(last ? WorkshopTheme.Accent : WorkshopTheme.Faint));
        Grid.SetColumn(go, 3);
        row.Children.Add(go);
        var cell = new Border
        {
            Child = row,
            Background = last ? WorkshopTheme.Brush(WorkshopTheme.AccentSoft) : Brushes.Transparent,
            BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Accent),
            BorderThickness = new Thickness(last ? 2 : 0, 0, 0, 0),
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        Shell.Tips.Set(cell, Shell.Tips.Pack(pack.Name, last));
        cell.PointerEntered += (_, _) => cell.Background = WorkshopTheme.Brush(last ? Color.FromArgb(0x38, 0xC9, 0xA2, 0x4A) : WorkshopTheme.Hover);
        cell.PointerExited += (_, _) => cell.Background = last ? WorkshopTheme.Brush(WorkshopTheme.AccentSoft) : Brushes.Transparent;
        cell.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(cell).Properties.IsLeftButtonPressed)
            {
                Open(pack.Folder);
            }
        };
        return cell;
    }

    // "New to translating? The translator's guide" (docs/TRANSLATING.md), under the packs' heading
    private Control GuideLink()
    {
        var link = new TextBlock
        {
            Text = "New to translating? Read the translator's guide",
            FontSize = 12,
            Foreground = WorkshopTheme.Brush(WorkshopTheme.Accent),
            TextDecorations = TextDecorations.Underline,
            Cursor = new Cursor(StandardCursorType.Hand),
            Margin = new Thickness(0, 4, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        Shell.Tips.Set(link, Shell.Tips.TranslatorGuide);
        link.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(link).Properties.IsLeftButtonPressed)
            {
                Link(ProjectLinks.TranslatorGuide);
            }
        };
        return link;
    }

    // the samples (short excerpts of the opening, on the read-only shelf Workshop/examples/sample-languages): each to play at the
    //   church, or to start a pack from (a copy in the game's packs/languages)
    private Control SamplesSection()
    {
        var section = new StackPanel { Margin = new Thickness(0, 28, 0, 0) };
        section.Children.Add(new TextBlock { Text = "Samples", FontSize = 15, FontWeight = FontWeight.SemiBold });
        section.Children.Add(new TextBlock
        {
            Text = "Short excerpts of the opening (the city square and the church by day, a few screen headings), to see what a translation "
                + "looks like. Play one in the game at the church, or start your own pack from it: a copy in the game's packs, yours to change "
                + "(the samples themselves never change).",
            FontSize = 12,
            Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 12),
        });
        var rows = new StackPanel();
        for (var k = 0; k < Samples.Count; k++)
        {
            var row = SampleRow(Samples[k]);
            rows.Children.Add(k < Samples.Count - 1 ? Lined(row) : row);
        }
        section.Children.Add(new Border
        {
            BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Background = WorkshopTheme.Brush(WorkshopTheme.Side),
            ClipToBounds = true,
            Child = rows,
        });
        return section;
    }

    private Control SampleRow(PackSummary sample)
    {
        var row = new Grid { Height = 48, ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 12, Margin = new Thickness(16, 0) };
        var language = Languages.Of(sample.Language);
        var tile = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(7),
            Background = WorkshopTheme.Brush(WorkshopTheme.Raised),
            Child = new TextBlock
            {
                Text = sample.Language.Split('-')[0].ToUpperInvariant(),
                FontSize = 11,
                FontWeight = FontWeight.SemiBold,
                Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        var english = new TextBlock { Text = language?.English ?? sample.Language, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis };
        var name = new TextBlock { Text = sample.Name, FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted), TextTrimming = TextTrimming.CharacterEllipsis };
        row.Children.Add(BesideTile(tile, english, name));
        if (Shell.Tips.FileNames)
        {
            ToolTip.SetTip(name, sample.Folder);
        }
        var play = WorkshopTheme.Outline(WorkshopTheme.IconText("play", "Play", 13));
        play.IsEnabled = _game is not null && PlaySample is not null;
        play.VerticalAlignment = VerticalAlignment.Center;
        play.Click += (_, _) => PlaySample?.Invoke(sample.Folder);
        Shell.Tips.Set(play, Shell.Tips.NeedsGame(Shell.Tips.PlaySample, _game is not null));
        Grid.SetColumn(play, 1);
        row.Children.Add(play);
        var start = WorkshopTheme.Primary(WorkshopTheme.IconText("plus", "Start from this sample", 13));
        start.IsEnabled = _game is not null && StartFromSample is not null;
        start.VerticalAlignment = VerticalAlignment.Center;
        start.Click += (_, _) => StartFromSample?.Invoke(sample.Folder);
        Shell.Tips.Set(start, Shell.Tips.NeedsGame(Shell.Tips.StartFromSample, _game is not null));
        Grid.SetColumn(start, 2);
        row.Children.Add(start);
        return row;
    }

    // Look around the game: the game's cards and its records, read only (both open without a mod; they read the player's
    //   own game, so without one their buttons are off)
    private Control LookAround()
    {
        // its words go to a second line in a narrow window
        var row = new WrapPanel { ItemSpacing = 12, LineSpacing = 8 };
        row.Children.Add(new TextBlock { Text = "Look around the game", FontSize = 15, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        void Tool(string name, string icon, string words, Action? open, string tip)
        {
            if (open is null)
            {
                return;
            }
            var button = WorkshopTheme.Outline(WorkshopTheme.IconText(icon, words, 14));
            button.IsEnabled = _game is not null;
            button.Click += (_, _) => open();
            Shell.Tips.Set(button, Shell.Tips.NeedsGame(tip, _game is not null));
            ToolButtons[name] = button;
            row.Children.Add(button);
        }
        Tool("Cards", "cards", Shell.Tips.GameCardsWords(DeveloperMode), OpenCards, Shell.Tips.MenuGameCards(DeveloperMode));
        Tool("Records", "sword", "The game's records (read only)", OpenRecords, Shell.Tips.GameRecords);
        row.Children.Add(new TextBlock { Text = "Both open without a mod; open a mod to change things.", FontSize = 14, Foreground = WorkshopTheme.Brush(WorkshopTheme.Helper), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
        return new Border
        {
            BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Background = WorkshopTheme.Brush(WorkshopTheme.Surface),
            Padding = new Thickness(26, 14),
            Margin = new Thickness(0, 24, 0, 0),
            Child = row,
        };
    }

    // what was put aside when something went wrong the last time: the mod opened with it, or the folder looked at
    private Control PutAsideOffer(Shell.PutAsideCopy copy)
    {
        var show = WorkshopTheme.Outline(new TextBlock { Text = "Show the copy" });
        show.Click += (_, _) => ShowFolder?.Invoke(copy.Folder);
        Shell.Tips.Set(show, "Opens the copy's folder.");
        ToolButtons["Show the copy"] = show;
        var not = WorkshopTheme.Outline(new TextBlock { Text = "Not now" });
        not.Click += (_, _) => NotNow?.Invoke(copy);
        Shell.Tips.Set(not, "Puts this away, and it is not asked again. The copy stays in its folder.");
        ToolButtons["Not now"] = not;
        var there = File.Exists(Path.Combine(copy.Mod, Darklands.Content.ModFolders.ManifestName));
        var at = copy.At.ToString("d MMMM, HH:mm", CultureInfo.InvariantCulture);
        return Callout($"Something went wrong while {copy.Name} was open ({at})",
            "What you had not saved was put aside in a copy of the mod. "
            + (there ? $"Open the mod with it: nothing is written until you save, and Undo takes it back. " : $"The mod itself is no longer in {copy.Mod}. ")
            + $"The copy is in {copy.Folder}.",
            there ? $"Open {copy.Name} with it" : null, () => TakeBack?.Invoke(copy), "Opens the mod with the changes that were not saved.", show, not);
    }

    private Control Callout(string title, string text, string? action, Action run, string tip, params Button[] others)
    {
        var button = Shell.Tips.Set(WorkshopTheme.Primary(new TextBlock { Text = action }), tip);
        button.IsVisible = action is not null;
        button.Click += (_, _) => run();
        ToolButtons[title] = button;
        var buttons = new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { button } };
        buttons.Children.AddRange(others);
        return new Border
        {
            Margin = new Thickness(0, 0, 0, 20),
            Padding = new Thickness(16, 14),
            CornerRadius = new CornerRadius(8),
            Background = WorkshopTheme.Brush(Color.FromArgb(0x1A, 0xD9, 0xA0, 0x3F)),
            BorderBrush = WorkshopTheme.Brush(Color.FromArgb(0x55, 0xD9, 0xA0, 0x3F)),
            BorderThickness = new Thickness(1),
            Child = new DockPanel
            {
                Children =
                {
                    WorkshopIcons.Make("alert", 18, WorkshopTheme.Brush(WorkshopTheme.Warn)),
                    new StackPanel
                    {
                        Margin = new Thickness(12, 0),
                        Children =
                        {
                            new TextBlock { Text = title, FontWeight = FontWeight.SemiBold },
                            new TextBlock { Text = text, FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 8) },
                            buttons,
                        },
                    },
                },
            },
        };
    }

    // "Today, 16:42", "Yesterday", "18 Nov", "18 Nov 2025"
    private static string When(DateTime at)
    {
        var today = DateTime.Today;
        return at.Date == today ? "Today, " + at.ToString("HH:mm", CultureInfo.InvariantCulture)
            : at.Date == today.AddDays(-1) ? "Yesterday"
            : at.Year == today.Year ? at.ToString("d MMM", CultureInfo.InvariantCulture)
            : at.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
    }

    // a folder's last two parts, "…\packs\fr"
    private static string Short(string folder)
    {
        var parts = Path.TrimEndingDirectorySeparator(folder).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return parts.Length <= 3 ? folder : "…" + Path.DirectorySeparatorChar + string.Join(Path.DirectorySeparatorChar, parts[^3..]);
    }

    private static Bitmap Asset(string name)
    {
        using var stream = AssetLoader.Open(new Uri("avares://WalpurgisWorkshop/Assets/" + name));
        return new Bitmap(stream);
    }
}
