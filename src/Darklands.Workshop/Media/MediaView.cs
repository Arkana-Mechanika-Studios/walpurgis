using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Darklands.Content;
using Darklands.Content.Formats.Graphics;
using Darklands.Content.Records;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;
using Darklands.Simulation.Mods;
using Darklands.Workshop.Cards;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.MediaPage;

/// <summary>Which of the two media pages a <see cref="MediaView"/> is.</summary>
public enum MediaKind
{
    /// <summary>The Pictures page: a mod's own card pictures.</summary>
    Pictures,

    /// <summary>The Sounds page: a mod's own music and sounds.</summary>
    Sounds,
}

/// <summary>
/// The Workshop's Pictures and Sounds pages (release 1.3, beta), pages of the shell (WSUI-2), for a mod's own files
/// (docs/MODS.md "Pictures", "sound"). With a mod open (Open mod…), the Pictures page lists its PNG files and shows each as the
/// game will: the 320x200 picture the game makes from it (what the replay, plain screenshots and the "matched" setting show),
/// the card window with the text of a card that uses it, and the large picture itself; the Sounds page lists its sound files with
/// their length and where the cards play them, and plays one in the system's player. Both import a file into the mod's folder,
/// copy the line a card needs in its mod.json, and check the files as the game will use them. What the page says goes to the
/// shell (<see cref="Said"/>); the shell's toolbar saves, checks and packs the whole mod.
/// </summary>
/// <remarks>Not in the original: the Workshop's media pages. They write only into the mod's folder (an imported file, the zip beside it).</remarks>
internal sealed class MediaView : UserControl
{
    private readonly MediaKind _kind;
    private readonly string _gameFolder;
    private readonly CardRenderer _renderer;
    private readonly Button _import;
    private IReadOnlyList<string> _said = [];
    private readonly ListBox _files = new() { Background = Brushes.Transparent };
    private readonly ContentControl _detail = new();
    private RecordsPage.RecordsProject? _project;

    public MediaView(string gameFolder, MediaKind kind)
    {
        _kind = kind;
        _gameFolder = gameFolder;
        _renderer = new CardRenderer(new GameFiles(gameFolder));
        _import = WorkshopTheme.Outline(WorkshopTheme.IconText("plus", kind == MediaKind.Pictures ? "Import a picture…" : "Import a sound…", 14));
        FontFamily = WorkshopTheme.UiFont;
        FontSize = 13;
        Background = B(WorkshopTheme.Bg);
        Foreground = B(WorkshopTheme.Text);
        Content = Build();
        ShowSelected();
    }

    /// <summary>The page's name: Pictures or Sounds.</summary>
    private string PageName => _kind == MediaKind.Pictures ? "Pictures" : "Sounds";

    /// <summary>The mod open, or null.</summary>
    internal RecordsPage.RecordsProject? Project => _project;

    /// <summary>The mod's media as read when it was opened or last changed (null: no mod).</summary>
    internal ModMedia? Media { get; private set; }

    /// <summary>What the page said last, as plain lines (the tests).</summary>
    internal IReadOnlyList<string> Status => _said;

    /// <summary>Raised with each thing the page says (the shell shows it: status bar, problems panel).</summary>
    internal event Action<Shell.ShellReport>? Said;

    /// <summary>Raised when the mod's files change (an import): the shell's counts follow.</summary>
    internal event Action? ModChanged;

    /// <summary>The names listed (the tests).</summary>
    internal IReadOnlyList<string> Listed => _kind == MediaKind.Pictures
        ? Media?.Pictures.Select(p => p.Name).ToList() ?? []
        : Media?.Sounds.Select(s => s.Name).ToList() ?? [];

    /// <summary>The previews shown for the picture chosen (the tests): the card window, the 320x200 picture, the large one.</summary>
    internal (ArgbImage? Card, ArgbImage? Small, string? Large) Previews { get; private set; }

    /// <summary>Opens a mod folder (one with a mod.json) on this page alone (the tests).</summary>
    internal void OpenMod(string folder)
    {
        Use(RecordsPage.RecordsProject.Open(folder, GameData.For(new GameFiles(_gameFolder))));
        Say([($"Opened {folder}: {Counted.Of(Listed.Count, _kind == MediaKind.Pictures ? "picture" : "sound")}.", WorkshopTheme.Muted)]);
    }

    /// <summary>Shows the mod the shell has open (the same mod as its Records pages), or none.</summary>
    internal void Use(RecordsPage.RecordsProject? project)
    {
        _project = project;
        Reload();
    }

    /// <summary>The mod's files read again (the shell, after a save or a check).</summary>
    internal void Refresh() => Reload();

    /// <summary>Chooses a listed file by its name (the tests).</summary>
    internal void Choose(string name)
    {
        var at = Listed.ToList().FindIndex(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
        if (at >= 0)
        {
            _files.SelectedIndex = at;
        }
    }

    /// <summary>
    /// Copies a file into the mod's folder (pictures/ or sound/, named as it was; an existing name gets a number) and lists it.
    /// Returns its name in the mod (mod:&lt;id&gt;/&lt;path&gt;), or null with the reason in the status strip (the tests and Import…).
    /// </summary>
    internal string? Import(string file)
    {
        if (_project is not { } project)
        {
            return null;
        }
        var extension = Path.GetExtension(file).ToLowerInvariant();
        var allowed = _kind == MediaKind.Pictures ? ModFileNames.PictureExtensions : ModFileNames.MusicExtensions;
        if (!allowed.Contains(extension))
        {
            Say([($"{Path.GetFileName(file)}: the {PageName} page takes {string.Join(", ", allowed)} files.", WorkshopTheme.Bad)]);
            return null;
        }
        if (_kind == MediaKind.Pictures && ModPictures.Check(file, out var why) is null)
        {
            Say([($"{Path.GetFileName(file)}: {why}.", WorkshopTheme.Bad)]);
            return null;
        }
        if (_kind == MediaKind.Pictures && PngCodec.WhyNot(file) is { } damaged)
        {
            Say([($"{Path.GetFileName(file)}: {damaged}.", WorkshopTheme.Bad)]);
            return null;
        }
        var folder = Path.Combine(project.Folder, _kind == MediaKind.Pictures ? "pictures" : "sound");
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, Path.GetFileName(file));
        for (var n = 2; File.Exists(target); n++)
        {
            target = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(file)}-{n}{extension}");
        }
        File.Copy(file, target);
        // a spec-1 mod.json names the kinds the mod now holds: pictures or sound
        RecordsPage.ModManifestKinds.Sync(project.Folder);
        Reload();
        var name = ModFileNames.Prefix + project.Id + "/" + Path.GetRelativePath(project.Folder, target).Replace('\\', '/');
        Choose(name);
        ModChanged?.Invoke();
        Say([($"Imported {name}. {(_kind == MediaKind.Pictures ? "A card shows it with " + ModMedia.PictureLine(name) : "A card plays it with " + ModMedia.SoundLines(name).Music + " or " + ModMedia.SoundLines(name).Effect)} in its mod.json.", WorkshopTheme.Ok)]);
        return name;
    }

    /// <summary>
    /// The check of the mod's files of this page as the game will use them (the tests and Check): problems (which stop packing) in
    /// red, notes in amber. Returns the problems.
    /// </summary>
    internal IReadOnlyList<RecordFinding> RunCheck()
    {
        if (Media is not { } media)
        {
            return [];
        }
        var problems = new List<RecordFinding>();
        var notes = new List<RecordFinding>();
        if (_kind == MediaKind.Pictures)
        {
            foreach (var picture in media.Pictures)
            {
                var (p, n) = media.CheckPicture(picture);
                problems.AddRange(p);
                notes.AddRange(n);
            }
        }
        else
        {
            foreach (var sound in media.Sounds)
            {
                var (p, n) = media.CheckSound(sound);
                problems.AddRange(p);
                notes.AddRange(n);
            }
        }
        var lines = new List<(string, Color)>
        {
            problems.Count == 0
                ? ($"The check of the mod's {PageName.ToLowerInvariant()} found nothing to fix.", WorkshopTheme.Ok)
                : ($"The check of the mod's {PageName.ToLowerInvariant()} found {Counted.Of(problems.Count, "problem")}: the game would show a card's fallback picture or play nothing for them, and Pack refuses them.", WorkshopTheme.Bad),
        };
        lines.AddRange(problems.Select(f => (f.ToString(), WorkshopTheme.Bad)));
        lines.AddRange(notes.Select(f => ("Note: " + f, WorkshopTheme.Warn)));
        Say(lines, check: true);
        return problems;
    }

    /// <summary>Packs the mod into a zip in <paramref name="into"/>, as the Records page does (the tests; the shell's Pack to share…).</summary>
    internal string? PackTo(string into)
    {
        if (_project is not { } project)
        {
            return null;
        }
        var (zip, findings) = project.Pack(into);
        Say(zip is not null ? [($"Packed: {zip}", WorkshopTheme.Ok)]
            : [($"Not packed: the check found {Counted.Of(findings.Count, "mistake")}.", WorkshopTheme.Bad), .. findings.Select(f => (f.ToString(), WorkshopTheme.Bad))]);
        return zip;
    }

    // the page: the mod's files on the left (Import… above them), the one chosen on the right
    private Control Build()
    {
        _import.Click += async (_, _) => await PickImport();
        _import.HorizontalAlignment = HorizontalAlignment.Stretch;
        _import.Margin = new Thickness(0, 0, 0, 10);
        _files.SelectionChanged += (_, _) => ShowSelected();
        var listHead = Words(_kind == MediaKind.Pictures ? "The mod's pictures" : "The mod's sounds", 13, WorkshopTheme.Helper);
        listHead.Margin = new Thickness(4, 0, 0, 6);
        DockPanel.SetDock(_import, Dock.Top);
        DockPanel.SetDock(listHead, Dock.Top);
        var left = new Border
        {
            Background = B(WorkshopTheme.Side),
            BorderBrush = B(WorkshopTheme.Line),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Padding = new Thickness(10, 12),
            Child = new DockPanel { Children = { _import, listHead, _files } },
        };
        // the page's spacing is the content's margin, not the scroll viewer's padding: the scroll viewer measures its content at
        //   its whole width and only arranges it inside the padding, so a page measured with the padding ran 36 pixels past the
        //   right edge (a wrapped paragraph and the panels' right borders cut off)
        _detail.Margin = new Thickness(24, 18);
        var right = new ScrollViewer { Content = _detail };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("300,*") };
        Grid.SetColumn(right, 1);
        grid.Children.Add(left);
        grid.Children.Add(right);
        Buttons();
        return grid;
    }

    // reads the mod's media again and lists them (the choice is kept by name)
    private void Reload()
    {
        var chosen = _files.SelectedIndex >= 0 && _files.SelectedIndex < Listed.Count ? Listed[_files.SelectedIndex] : null;
        Media = _project is { } project ? ModMedia.Read(project.Folder) : null;
        _files.Items.Clear();
        foreach (var name in Listed)
        {
            var used = _kind == MediaKind.Pictures
                ? Media!.Pictures.First(p => p.Name == name).IsUsed
                : Media!.Sounds.First(s => s.Name == name).Uses.Count > 0;
            var shown = name[(name.IndexOf('/') + 1)..];
            _files.Items.Add(new ListBoxItem
            {
                Content = new StackPanel
                {
                    Children =
                    {
                        Words(shown, 12.5, wrap: false),
                        Words(used ? "used by the mod's cards" : "no card uses it yet", 11, used ? WorkshopTheme.Ok : WorkshopTheme.Faint),
                    },
                },
                Padding = new Thickness(8, 5),
            });
        }
        _files.SelectedIndex = chosen is not null ? Math.Max(0, Listed.ToList().IndexOf(chosen)) : Listed.Count > 0 ? 0 : -1;
        Buttons();
        ShowSelected();
    }

    // Import… needs a mod
    private void Buttons() => _import.IsEnabled = _project is not null;

    private void ShowSelected()
    {
        Previews = (null, null, null);
        if (Media is not { } media || _files.SelectedIndex < 0 || _files.SelectedIndex >= Listed.Count)
        {
            _detail.Content = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    Words(_kind == MediaKind.Pictures
                        ? "Open a mod (Open mod…) to see its pictures as the game will show them, import new ones and check them. A card names its picture in mod.json as \"picture\": \"mod:<id>/pictures/<file>.png\"; 1280x800 (four times 320x200) is the advised size, and the party column covers its left 240 pixels (60 of 320)."
                        : "Open a mod (Open mod…) to see its music and sounds, import new ones and check them. A card names its music in mod.json as \"music\": \"mod:<id>/sound/<file>.ogg\", and a page or choice plays a sound once with \"do\": { \"sound\": \"mod:<id>/sound/<file>.ogg\" }.",
                        12.5, WorkshopTheme.Muted),
                },
            };
            return;
        }
        _detail.Content = _kind == MediaKind.Pictures
            ? PictureDetail(media, media.Pictures[_files.SelectedIndex])
            : SoundDetail(media, media.Sounds[_files.SelectedIndex]);
    }

    // a picture: how the game draws it (the card window, the 320x200 picture), the large one, what goes with it, its check
    private Control PictureDetail(ModMedia media, MediaPicture picture)
    {
        var page = new StackPanel { Spacing = 10 };
        page.Children.Add(Heading(picture.Name));
        if (picture.OnlyOnTheMap)
        {
            MapPictureDetail(page, media, picture);
            return page;
        }
        var use = picture.Use;
        Pic? small = null;
        string? problem = null;
        if (ModPictures.Check(picture.Path, out var why) is { } size)
        {
            try
            {
                var source = use?.SmallPath is { } hand && ModPictures.Check(hand, out _) == (PictureReducer.Width, PictureReducer.Height) ? hand : picture.Path;
                var image = PngCodec.Read(source);
                small = ModPictures.ToPic(picture.Name, PictureReducer.Reduce(image.Width, image.Height, image.Argb), SharedColors());
                page.Children.Add(Words($"{size.Width}x{size.Height}{(source != picture.Path ? "; its hand-made 320x200 picture is " + Path.GetFileName(source) : "; the game makes its 320x200 picture itself")}.", 12, WorkshopTheme.Muted));
            }
            catch (Exception e) when (e is InvalidDataException or IOException)
            {
                problem = e.Message;
            }
        }
        else
        {
            problem = why;
        }
        if (small is null)
        {
            page.Children.Add(Words($"The game cannot show it: {problem}.", 12.5, WorkshopTheme.Bad));
        }
        else
        {
            // the card as a card that shows it does: the text of its first page with text, over the 320x200 picture
            var card = media.Mod.Cards.FirstOrDefault(c => picture.Cards.Any(u => u.Card == c.Number));
            var block = card?.Pages.FirstOrDefault(p => p.Block >= 0)?.Block;
            var window = _renderer.ModCard(small, card?.Texts, block, use?.LightText ?? false);
            var whole = _renderer.Screen320(small);
            var large = PngCodec.Read(picture.Path);
            Previews = (window, whole, picture.Path);
            var row = new WrapPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(Shot(window, 2, card is null ? "The card window (no card uses it yet)" : $"Card {card.Number} as the game draws it (its first text)"));
            row.Children.Add(Shot(whole, 2, "The 320x200 picture the game makes (the replay, plain screenshots and the Matched setting show it)"));
            page.Children.Add(row);
            page.Children.Add(Shot(new ArgbImage(large.Width, large.Height, large.Argb), 640.0 / large.Width, "The picture as made (the Full setting draws it over the 320x200 one; the party column covers its left 3/16)"));
        }
        // what goes with it in the cards that show it
        var uses = new StackPanel { Spacing = 3 };
        if (!picture.IsUsed)
        {
            uses.Children.Add(None("No card of the mod shows it yet. A card does with the line below in its mod.json."));
        }
        foreach (var where in picture.OnTheMap)
        {
            uses.Children.Add(Words($"On the travel map: {where}. The game draws it one square large (16x12), as its form shows it.", 12.5));
        }
        foreach (var (state, _) in picture.States)
        {
            uses.Children.Add(Words($"Behind a menu while the city state “{state}” lasts (Story › City states)", 12.5));
        }
        foreach (var (border, _) in picture.Borders)
        {
            uses.Children.Add(Words($"Behind {border} (New in this mod › Maps)", 12.5));
        }
        foreach (var (number, entry) in picture.Cards)
        {
            uses.Children.Add(Words($"Card {number}: fallback {(entry.Fallback.Length > 0 ? "the game's picture " + entry.Fallback : "none (a blank card)")}; "
                + $"{(entry.SmallPath is { } s ? "hand-made 320x200 picture " + Path.GetFileName(s) : "the game makes the 320x200 picture")}; text {(entry.LightText ? "white (lightText)" : "black")}.", 12));
        }
        page.Children.Add(Panel("In the mod's cards", uses));
        page.Children.Add(CopyLine(ModMedia.PictureLine(picture.Name)));
        page.Children.Add(Findings(media.CheckPicture(picture)));
        return page;
    }

    // a picture of the travel map only: itself, what it is there, and its check (its form shows it on the map)
    private void MapPictureDetail(StackPanel page, ModMedia media, MediaPicture picture)
    {
        Previews = (null, null, picture.Path);
        if (MapPicture.Check(picture.Path, out _) is var (width, height))
        {
            try
            {
                var image = PngCodec.Read(picture.Path);
                page.Children.Add(Shot(new ArgbImage(image.Width, image.Height, image.Argb), Math.Max(1, Math.Floor(320.0 / width)), $"The picture as made, {width}x{height}"));
            }
            catch (Exception e) when (e is InvalidDataException or IOException)
            {
                // the check below says why
            }
        }
        page.Children.Add(Panel("In the mod", new StackPanel
        {
            Spacing = 3,
            Children = { Words($"On the travel map: {string.Join(", ", picture.OnTheMap)}. The game draws it one square large ({MapPicture.Width}x{MapPicture.Height}); its form shows it there.", 12.5) },
        }));
        page.Children.Add(Findings(media.CheckPicture(picture)));
    }

    // a sound: its length and size, where the cards play it, the lines a card needs, its check; Play opens it in the system's player
    private Control SoundDetail(ModMedia media, MediaSound sound)
    {
        var page = new StackPanel { Spacing = 10 };
        page.Children.Add(Heading(sound.Name));
        if (File.Exists(sound.Path))
        {
            var length = ModMedia.Length(sound.Path);
            var bytes = new FileInfo(sound.Path).Length;
            page.Children.Add(Words($"{Path.GetExtension(sound.Path).TrimStart('.').ToUpperInvariant()}, {bytes / 1024.0:0.#} KB"
                + (length is { } l ? $", {l:m\\:ss\\.f}" : ", length known only when played (MIDI)") + ".", 12, WorkshopTheme.Muted));
            var play = Shell.Tips.Set(WorkshopTheme.Outline(new TextBlock { Text = "Play" }), Shell.Tips.PlayMedia);
            play.Click += (_, _) => Play(sound.Path);
            page.Children.Add(play);
        }
        var uses = new StackPanel { Spacing = 3 };
        if (sound.Uses.Count == 0)
        {
            uses.Children.Add(None("No card of the mod plays it yet. A card does with one of the lines below in its mod.json."));
        }
        foreach (var where in sound.Uses)
        {
            uses.Children.Add(Words(where, 12));
        }
        page.Children.Add(Panel("Where the mod's cards play it", uses));
        var (music, effect) = ModMedia.SoundLines(sound.Name);
        page.Children.Add(CopyLine(music, "As a card's music (it plays while the card shows):"));
        if (ModFileNames.SoundExtensions.Contains(Path.GetExtension(sound.Path).ToLowerInvariant()))
        {
            page.Children.Add(CopyLine(effect, "Once, when a page shows or a choice is picked (in its \"do\"):"));
        }
        page.Children.Add(Findings(media.CheckSound(sound)));
        return page;
    }

    private Palette256? _shared;

    // the colours every card picture of the game shares (entries 128 to 159), from the game folder's card picture, read once
    private Palette256? SharedColors()
    {
        if (_shared is null)
        {
            var assets = new GameAssets(new GameFiles(_gameFolder));
            _shared = assets.PictureExists(ModPictures.SharedColorsPicture) ? assets.Picture(ModPictures.SharedColorsPicture).Palette : null;
        }
        return _shared;
    }

    private static TextBlock Heading(string name) => new() { Text = name, FontFamily = Mono, FontSize = 14, Foreground = B(WorkshopTheme.Accent) };

    // an image at a scale, with its caption under it
    private static Control Shot(ArgbImage image, double scale, string caption) => new StackPanel
    {
        Margin = new Thickness(0, 0, 16, 8),
        Spacing = 4,
        Children =
        {
            new Border
            {
                BorderBrush = B(WorkshopTheme.Line),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = new Image { Source = Bitmap(image), Width = image.Width * scale, Height = image.Height * scale, Stretch = Stretch.Fill },
            },
            Words(caption, 11, WorkshopTheme.Faint),
        },
    };

    // a line for mod.json with a button that copies it
    private Control CopyLine(string line, string? caption = null)
    {
        var copy = WorkshopTheme.Ghost(new TextBlock { Text = "Copy" });
        copy.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
            {
                await clipboard.SetTextAsync(line);
                Say([($"Copied: {line}", WorkshopTheme.Ok)]);
            }
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { Code(line, 12), copy } };
        return caption is null ? row : new StackPanel { Spacing = 3, Children = { Words(caption, 12, WorkshopTheme.Muted), row } };
    }

    private static Control Findings((IReadOnlyList<RecordFinding> Problems, IReadOnlyList<RecordFinding> Notes) check)
    {
        var lines = new StackPanel { Spacing = 3 };
        if (check.Problems.Count == 0 && check.Notes.Count == 0)
        {
            lines.Children.Add(Words("Nothing to fix.", 12, WorkshopTheme.Ok));
        }
        foreach (var problem in check.Problems)
        {
            lines.Children.Add(Words(problem.Message + (problem.Where.Length > 0 ? $" ({problem.Where})" : ""), 12, WorkshopTheme.Bad));
        }
        foreach (var note in check.Notes)
        {
            lines.Children.Add(Words("Note: " + note.Message + (note.Where.Length > 0 ? $" ({note.Where})" : ""), 12, WorkshopTheme.Warn));
        }
        return Panel("The check", lines);
    }

    private void Play(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Say([($"No player opened {Path.GetFileName(path)}: {e.Message}", WorkshopTheme.Bad)]);
        }
    }

    // tells the shell lines in the pages' colours (green done, red a problem, amber a "Note:", grey quiet); a problem's place is
    //   this page (<paramref name="check"/>: the whole of a check, which replaces the problems panel's list)
    private void Say(IEnumerable<(string Text, Color Colour)> lines, bool check = false)
    {
        var part = _kind == MediaKind.Pictures ? Shell.ShellPart.PicturesKey : Shell.ShellPart.SoundsKey;
        var messages = lines.Select(l => new Shell.ShellMessage(l.Text, Shell.ShellMessage.LevelOf(l.Text, l.Colour), new Shell.ProblemPlace(part))).ToList();
        _said = [.. messages.Select(m => m.Text)];
        Said?.Invoke(new Shell.ShellReport(messages, check));
    }

    private async Task PickImport()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return;
        }
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = _kind == MediaKind.Pictures ? "A PNG picture" : "A sound file (.ogg, .wav or .mid)",
            AllowMultiple = false,
            FileTypeFilter =
            [
                _kind == MediaKind.Pictures
                    ? new FilePickerFileType("PNG pictures") { Patterns = ["*.png"] }
                    : new FilePickerFileType("Sounds") { Patterns = ["*.ogg", "*.wav", "*.mid", "*.midi"] },
            ],
        });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } file)
        {
            try
            {
                Import(file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Say([(e.Message, WorkshopTheme.Bad)]);
            }
        }
    }
}
