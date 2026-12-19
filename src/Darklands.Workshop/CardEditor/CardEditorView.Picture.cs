using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Darklands.Cards;
using Darklands.Presentation.Graphics;
using Darklands.Simulation.Mods;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The card's picture, seen and chosen: a tile on the board (pinned at its top left) and in each card's tab showing the picture as
/// the game draws it, and a visual picker in the drawer: a grid of thumbnails of the mod's own pictures and of the game's, with
/// "Use a picture of my own…". The game's pictures are drawn at run time from the player's own game folder and never kept anywhere
/// (without a game folder the picture is named in words). Picking one is one step of the undo history.
/// </summary>
internal sealed partial class CardEditorView
{
    // the picker is open in the drawer (from the tile on the board, or from "Choose a picture…" in the card's settings)
    private bool _picker;

    // the picker is for the game's picture shown when the mod's own is missing, not for the card's picture
    private bool _pickingFallback;

    // where the picker returns to when it is closed: the card's settings, or the board alone
    private bool _pickerFromSettings;

    /// <summary>The wide tile of the board, in pixels (the picture at 200 x 125, the size of the mock-up).</summary>
    internal const int TileWidth = 200;

    /// <summary>The picker is open in the drawer (the tests).</summary>
    internal bool PickerShown => _picker;

    /// <summary>The picker is choosing the picture to show when the mod's own is missing (the tests).</summary>
    internal bool PickingFallback => _pickingFallback;

    /// <summary>Opens or closes the picture picker in the drawer.</summary>
    internal void ShowPicker(bool open, bool fallback = false)
    {
        if (open)
        {
            _pickerFromSettings = _settings || (_picker && _pickerFromSettings);
            _settings = false;
            _page = null;
        }
        _picker = open;
        _pickingFallback = open && fallback;
        Picking = null;
        Refresh();
    }

    /// <summary>
    /// Sets the card's picture (or, when the picker is choosing the fallback, the game's picture shown when the mod's is missing):
    /// a game picture by its number, a picture of the mod (<c>mod:&lt;id&gt;/pictures/&lt;file&gt;</c>), or none. One undo step; the
    /// picker closes. Returns why it was refused, or null.
    /// </summary>
    internal string? PickPicture(JsonNode? picture)
    {
        var refused = _pickingFallback && picture is JsonValue v && v.TryGetValue<int>(out var number)
            ? Edit(c => CardEdits.SetPictureFallback(c, number))
            : Edit(c => CardEdits.SetPicture(c, picture?.DeepClone()));
        if (refused is null)
        {
            ClosePicker();
        }
        return refused;
    }

    // the picker closed: back to the card's settings if it came from there
    private void ClosePicker()
    {
        var back = _pickerFromSettings;
        _picker = false;
        _pickingFallback = false;
        _pickerFromSettings = false;
        _settings = back;
        Refresh();
    }

    // ---- the tile and the thumbnails ----

    /// <summary>
    /// The card's picture drawn <paramref name="width"/> wide as the game draws it: one of the game's from the player's own files, or
    /// the mod's own made as the game makes it; the plain file when there is no game folder to make it with; null when the card has
    /// no picture the editor can draw (then <see cref="PictureWords"/> says what it is).
    /// </summary>
    private Image? PictureImage(ModCard card, int width)
    {
        Avalonia.Media.IImage? source = null;
        if (_preview.CardPicture(_project.Folder, card.Json, width) is { } drawn)
        {
            source = Bitmap(drawn);
        }
        else if (OwnPictureFile(card) is { } file)
        {
            try
            {
                source = new Avalonia.Media.Imaging.Bitmap(file);
            }
            catch (Exception e) when (e is IOException or ArgumentException or NotSupportedException or InvalidOperationException)
            {
                source = null;
            }
        }
        return source is null ? null : new Image { Source = source, Width = width, Height = width * 5 / 8, Stretch = Stretch.Uniform };
    }

    // the file of the card's own picture if it has one and the file is there
    private string? OwnPictureFile(ModCard card) =>
        card.Picture is JsonValue v && v.TryGetValue<string>(out var s) && s.StartsWith("mod:", StringComparison.Ordinal)
            && Path.Combine(_project.Folder, "pictures", s[(s.LastIndexOf('/') + 1)..]) is var file && File.Exists(file) ? file : null;

    /// <summary>
    /// The tile pinned at the top left of the board: the card's picture, "No picture yet" when there is none, or the picture's name in
    /// words when it cannot be drawn (no game folder). A click opens the picker.
    /// </summary>
    internal Control PictureTile(ModCard card)
    {
        var height = TileWidth * 5 / 8;
        Control face = PictureImage(card, TileWidth) is { } image
            ? image
            : new TextBlock
            {
                Text = card.Picture is null ? "No picture yet" : PictureWords(card),
                FontSize = 12.5,
                Foreground = B(WorkshopTheme.Muted),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = Avalonia.Media.TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0),
            };
        var caption = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0xB0, 0x14, 0x13, 0x12)),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(7, 2),
            Margin = new Thickness(6),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
            Child = new TextBlock { Text = "✎ Picture", FontSize = 12, Foreground = B(WorkshopTheme.Text) },
        };
        var frame = new Border
        {
            Width = TileWidth,
            Height = height,
            CornerRadius = new CornerRadius(9),
            ClipToBounds = true,
            Background = B(WorkshopTheme.Raised),
            BorderBrush = B(_picker ? WorkshopTheme.Accent : WorkshopTheme.Line2),
            BorderThickness = new Thickness(_picker ? 2 : 1),
            Child = new Grid { Children = { face, caption } },
        };
        var tile = new Button { Content = frame, Padding = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) };
        tile.Click += (_, _) => ShowPicker(!_picker);
        return Tips.Set(tile, "Change the card's picture");
    }

    // a small thumbnail of a card's picture for its tab (null: the card has no picture the editor can draw)
    private Control? TabThumb(ModCard card)
    {
        const int width = 32;
        return PictureImage(card, width) is { } image
            ? new Border { CornerRadius = new CornerRadius(3), ClipToBounds = true, BorderBrush = B(WorkshopTheme.Line2), BorderThickness = new Thickness(1), Child = image, VerticalAlignment = VerticalAlignment.Center }
            : null;
    }

    // ---- the picker ----

    // the drawer's picker: the mod's own pictures and the game's, as thumbnails to click
    private Control PictureDrawer()
    {
        if (Current is not { } card)
        {
            return ShellUi.Explained("No card chosen.", "Pick a card in the tabs, or start a new one.");
        }
        var form = new StackPanel { Spacing = 12 };
        var close = Small("✕", "Closes the picker without changing the picture.", () => ClosePicker());
        form.Children.Add(new DockPanel
        {
            Children = { Right(close), new TextBlock { Text = _pickingFallback ? "If the picture is missing, show…" : "Choose a picture", FontSize = 18, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center } },
        });
        form.Children.Add(Words(_pickingFallback
            ? "The game's picture the card shows if the file of your own picture cannot be read. Click one."
            : "The picture behind the card's text. Click one to use it; Ctrl+Z takes it back.", 12.5, WorkshopTheme.Muted));
        var current = card.Json["picture"];
        var own = card.Picture is JsonValue ov && ov.TryGetValue<string>(out var ownName) && ownName.StartsWith("mod:", StringComparison.Ordinal);
        if (!_pickingFallback)
        {
            form.Children.Add(Block("This mod's pictures", OwnPictures(card, current), "No picture, the pictures in the mod's pictures folder, and a button to add one of your own."));
        }
        else
        {
            form.Children.Add(Words(own ? "Now: " + FallbackWords(card) : "", 12.5, WorkshopTheme.Helper));
        }
        if (own && !_pickingFallback)
        {
            form.Children.Add(Block("If the picture is missing, show", FallbackLine(card), "Shown if the file of your own picture cannot be read."));
        }
        form.Children.Add(Block("The game's pictures", GamePictures(card, current), _preview.HasGame ? "Drawn from your own game folder." : null));
        return form;
    }

    // the mod's own pictures as chips, and the button to bring one of the user's own into the mod
    private Control OwnPictures(ModCard card, JsonNode? current)
    {
        var panel = new StackPanel { Spacing = 8 };
        var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
        wrap.Children.Add(PictureChip(null, "No picture", "A blank card: no picture behind the text.", card.Picture is null, () => PickPicture(null)));
        var folder = Path.Combine(_project.Folder, "pictures");
        if (Directory.Exists(folder))
        {
            foreach (var file in Directory.GetFiles(folder, "*.png").Order(StringComparer.OrdinalIgnoreCase))
            {
                var name = Path.GetFileName(file);
                var value = JsonValue.Create($"mod:{_project.Id}/pictures/{name}");
                var drawn = _preview.OwnPictureFile(file, null, 128);
                Control face = drawn is not null ? new Image { Source = Bitmap(drawn), Width = 128, Height = 80, Stretch = Stretch.Uniform } : Placeholder(128, 80, "no preview");
                var users = ModCardsUsing(_project.ModCardList, value.GetValue<string>());
                wrap.Children.Add(PictureChip(face, name, $"Uses the mod's picture {name} behind this card.", JsonNode.DeepEquals(current, value), () => PickPicture(value),
                    UsedByWords(users, "not used yet"), UsedByTip(users, "not used yet")));
            }
        }
        panel.Children.Add(wrap);
        var mine = WorkshopTheme.Outline(new TextBlock { Text = "Use a picture of my own…", FontSize = 13 });
        mine.Padding = new Thickness(10, 4);
        mine.HorizontalAlignment = HorizontalAlignment.Left;
        mine.Click += async (_, _) => await ChooseOwnPicture();
        Tips.Set(mine, "Takes a PNG picture of yours from your disk, copies it into the mod's pictures folder and uses it behind this card.");
        panel.Children.Add(mine);
        return panel;
    }

    // a file of the user's chosen, copied into the mod, and used
    private async Task ChooseOwnPicture()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return;
        }
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "A PNG picture",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("PNG pictures") { Patterns = ["*.png"] }],
        });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } file)
        {
            UseOwnPicture(file);
        }
    }

    /// <summary>
    /// Copies a PNG into the mod's pictures folder (an existing name gets a number) and makes it the card's picture, in one step of
    /// the history. Returns why it was refused, or null (the file chooser and the tests).
    /// </summary>
    internal string? UseOwnPicture(string file)
    {
        if (!string.Equals(Path.GetExtension(file), ".png", StringComparison.OrdinalIgnoreCase))
        {
            return _refused = $"{Path.GetFileName(file)}: only PNG pictures can be used.";
        }
        if (ModPictures.Check(file, out var why) is null)
        {
            _refused = $"{Path.GetFileName(file)}: {why}.";
            RefreshAround();
            return _refused;
        }
        var folder = Path.Combine(_project.Folder, "pictures");
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, Path.GetFileName(file));
        for (var n = 2; File.Exists(target) && !FileEquals(file, target); n++)
        {
            target = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(file)}-{n}.png");
        }
        if (!File.Exists(target))
        {
            File.Copy(file, target);
        }
        // a spec-1 mod.json names the kinds the mod holds: now pictures
        RecordsPage.ModManifestKinds.Sync(_project.Folder);
        _pickingFallback = false;
        return PickPicture(JsonValue.Create($"mod:{_project.Id}/pictures/{Path.GetFileName(target)}"));
    }

    private static bool FileEquals(string a, string b) => new FileInfo(a).Length == new FileInfo(b).Length && File.ReadAllBytes(a).AsSpan().SequenceEqual(File.ReadAllBytes(b));

    // "If the picture is missing, show: [thumbnail]" with a button to change it
    private Control FallbackLine(ModCard card)
    {
        var fallback = card.Json["pictureFallback"];
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        var drawn = _preview.GamePicture(fallback, 96);
        row.Children.Add(drawn is not null
            ? new Border { CornerRadius = new CornerRadius(4), ClipToBounds = true, Child = new Image { Source = Bitmap(drawn), Width = 96, Height = 60, Stretch = Stretch.Uniform } }
            : Placeholder(96, 60, fallback is null ? "none" : "no preview"));
        var change = WorkshopTheme.Outline(new TextBlock { Text = "Change…", FontSize = 13 });
        change.Padding = new Thickness(10, 4);
        change.VerticalAlignment = VerticalAlignment.Center;
        change.Click += (_, _) => ShowPicker(true, fallback: true);
        Tips.Set(change, "Picks, from the game's pictures, the one the card shows if the file of your own picture cannot be read.");
        row.Children.Add(change);
        row.Children.Add(new TextBlock { Text = FallbackWords(card), FontSize = 12.5, Foreground = B(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    private string FallbackWords(ModCard card) => card.Json["pictureFallback"] switch
    {
        JsonValue v when v.TryGetValue<int>(out var n) => GamePictureWords(n),
        null => "no fallback: a blank card",
        var other => CardWords.Plain(other),
    };

    // the game's pictures, each once, as chips with their names
    private Control GamePictures(ModCard card, JsonNode? current)
    {
        var panel = new StackPanel { Spacing = 8 };
        var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
        var chosen = _pickingFallback ? card.Json["pictureFallback"] : current;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (_preview.HasGame)
        {
            for (var number = 0; number < PictureNames.All.Length; number++)
            {
                // some files have two numbers: the same picture, listed once
                if (!seen.Add(PictureNames.All[number]))
                {
                    continue;
                }
                var n = number;
                var drawn = _preview.GamePicture(JsonValue.Create(number), 128);
                if (drawn is null)
                {
                    continue;
                }
                var label = PictureLabel(number);
                var users = GameCardsUsing(number);
                var value = JsonValue.Create(number);
                var isCurrent = chosen is JsonValue c && (c.TryGetValue<int>(out var cn) && PictureNames.All[Math.Clamp(cn, 0, PictureNames.All.Length - 1)].Equals(PictureNames.All[number], StringComparison.OrdinalIgnoreCase)
                    || c.TryGetValue<string>(out var cs) && cs.Equals(PictureNames.All[number], StringComparison.OrdinalIgnoreCase));
                wrap.Children.Add(PictureChip(new Image { Source = Bitmap(drawn), Width = 128, Height = 80, Stretch = Stretch.Uniform }, label,
                    $"The game's picture {Num(n)} ({PictureNames.All[n]}): {label}.", isCurrent, () => PickPicture(value),
                    UsedByWords(users, "no card uses it"), UsedByTip(users, "no card uses it")));
            }
            panel.Children.Add(wrap);
        }
        else
        {
            panel.Children.Add(Words("The game's pictures are drawn from your game folder, and none is set. You can still use one by its number.", 12.5, WorkshopTheme.Muted));
        }
        // by number: for a game without its files here, and for a number looked up in docs/modding/PICTURE-NUMBERS.md
        var byNumber = new NumericUpDown { Minimum = 0, Maximum = PictureNames.All.Length - 1, Increment = 1, FormatString = "0", Width = 90, ShowButtonSpinner = false, Watermark = "number" };
        ToolTip.SetTip(byNumber, $"One of the game's pictures by its number, 0 to {Num(PictureNames.All.Length - 1)} (docs/modding/PICTURE-NUMBERS.md lists them). Press Enter.");
        byNumber.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter && byNumber.Value is decimal d)
            {
                PickPicture(JsonValue.Create((int)d));
            }
        };
        panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { Words("Or by number:", 12.5, WorkshopTheme.Muted), byNumber } });
        return panel;
    }

    /// <summary>
    /// The numbers of the game's cards that show a game picture, in card order: every card whose picture is the same file as
    /// <paramref name="picture"/> (a file may have two picture numbers).
    /// </summary>
    internal static IReadOnlyList<int> GameCardsUsing(int picture)
    {
        if (picture < 0 || picture >= PictureNames.All.Length)
        {
            return [];
        }
        var file = PictureNames.All[picture];
        return [.. CardTable.All.Where(c => c.Picture >= 0 && c.Picture < PictureNames.All.Length
            && PictureNames.All[c.Picture].Equals(file, StringComparison.OrdinalIgnoreCase)).Select(c => c.Number).Order()];
    }

    /// <summary>The numbers of the mod's cards whose picture is the mod's picture <paramref name="value"/> ("mod:id/pictures/name.png").</summary>
    internal static IReadOnlyList<int> ModCardsUsing(IEnumerable<ModCard> cards, string value) =>
        [.. cards.Where(c => c.Picture is JsonValue v && v.TryGetValue<string>(out var s) && s.Equals(value, StringComparison.OrdinalIgnoreCase)).Select(c => c.Number).Order()];

    /// <summary>"used by cards 12, 40, 41": the first few card numbers then "+N more"; <paramref name="none"/> when no card uses it.</summary>
    internal static string UsedByWords(IReadOnlyList<int> cards, string none)
    {
        const int Shown = 4;
        if (cards.Count == 0)
        {
            return none;
        }
        var list = string.Join(", ", cards.Take(Shown).Select(Num));
        return $"used by {(cards.Count == 1 ? "card" : "cards")} {list}" + (cards.Count > Shown ? $" +{Num(cards.Count - Shown)} more" : "");
    }

    /// <summary>The tooltip of that line: all the cards.</summary>
    internal static string UsedByTip(IReadOnlyList<int> cards, string none) =>
        cards.Count == 0 ? none : $"Used by {(cards.Count == 1 ? "card" : "cards")} {string.Join(", ", cards.Select(Num))}.";

    /// <summary>
    /// A game picture in plain words: the first card that shows it ("City walls by night") from the game's own card list, else its
    /// file name. Only our names for the cards, never the game's words.
    /// </summary>
    internal static string PictureLabel(int picture)
    {
        var shown = CardTable.All.Where(c => c.Name.Length > 0 && c.Picture == picture).Select(c => (CardInfo?)c).FirstOrDefault();
        var file = picture >= 0 && picture < PictureNames.All.Length ? PictureNames.All[picture] : Num(picture);
        if (shown is not { } info)
        {
            return file;
        }
        var words = CardWords.GameCard(info.Number);
        const string prefix = "the game's card “";
        return words.StartsWith(prefix, StringComparison.Ordinal) ? words[prefix.Length..^1] : Capital(words);
    }

    // a thumbnail with its name under it, to click; the one in use framed
    private static Control PictureChip(Control? face, string label, string tip, bool current, Action pick, string? usedBy = null, string? usedByTip = null)
    {
        var inside = new StackPanel { Spacing = 3, Width = 132 };
        inside.Children.Add(new Border
        {
            Width = 132,
            Height = 84,
            CornerRadius = new CornerRadius(6),
            ClipToBounds = true,
            Background = B(WorkshopTheme.Bg),
            BorderBrush = B(current ? WorkshopTheme.Accent : WorkshopTheme.Line2),
            BorderThickness = new Thickness(current ? 2 : 1),
            Child = face ?? new TextBlock { Text = "no picture", FontSize = 12, Foreground = B(WorkshopTheme.Muted), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        });
        inside.Children.Add(new TextBlock { Text = label, FontSize = 11.5, Foreground = B(current ? WorkshopTheme.Text : WorkshopTheme.Muted), TextTrimming = TextTrimming.CharacterEllipsis });
        if (usedBy is not null)
        {
            // a quiet line under the name: the cards that show the picture (the tooltip lists them all)
            var used = new TextBlock { Text = usedBy, FontSize = 10.5, Foreground = B(WorkshopTheme.Faint), TextWrapping = TextWrapping.Wrap, MaxHeight = 28 };
            ToolTip.SetTip(used, usedByTip ?? usedBy);
            inside.Children.Add(used);
        }
        var button = new Button { Content = inside, Padding = new Thickness(3), Margin = new Thickness(0, 0, 4, 4), Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
        button.Click += (_, _) => pick();
        return Tips.Set(button, tip);
    }

    private static Control Placeholder(int width, int height, string words) =>
        new Border { Width = width, Height = height, Background = B(WorkshopTheme.Bg), CornerRadius = new CornerRadius(4), Child = new TextBlock { Text = words, FontSize = 11.5, Foreground = B(WorkshopTheme.Muted), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
}
