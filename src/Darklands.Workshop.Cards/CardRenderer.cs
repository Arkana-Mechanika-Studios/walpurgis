using Darklands.Cards;
using Darklands.Content;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;

namespace Darklands.Workshop.Cards;

/// <summary>An image as ARGB, row by row.</summary>
public sealed record ArgbImage(int Width, int Height, uint[] Pixels);

/// <summary>Where an option line stands on a drawn card: its number, and its place from the top of the image.</summary>
public sealed record MenuLineArea(int Line, int Y, int Height);

/// <summary>A menu drawn with the places of its lines; <paramref name="InPages"/>: too long for the card, so its last page, the lines', is drawn.</summary>
public sealed record MenuDrawing(ArgbImage Image, IReadOnlyList<MenuLineArea> Lines, bool InPages);

/// <summary>
/// Draws a card as the game's card screen draws it, from the player's own files: its picture, the card window's frame, and a text
/// block laid out by the game's own card text layout in the card font with its decorated capital, the option lines shown and, as they
/// are, the picture behind them paled (<see cref="Fade"/>). The
/// party column left of the window is left out; the text's variables ($PlaceName ...) stay as written.
/// </summary>
public sealed class CardRenderer(GameFiles files)
{
    private readonly GameAssets _assets = new(files);
    private TextPainter? _painter;
    private readonly Dictionary<string, ArgbImage?> _thumbs = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The card window's width (the screen right of the party column).</summary>
    public const int Width = Screen.Width - CardScreen.WindowX;

    public const int Height = Screen.Height;

    public bool HasPicture(string picture) => picture.Length > 0 && _assets.PictureExists(picture);

    /// <summary>A day job's name (the job-name table of the player's DARKLAND.EXE), or "job n" when it cannot be read.</summary>
    public string JobName(int entry)
    {
        try
        {
            return _assets.Words.Text(Content.Formats.Text.Strings.OriginalWords.JobNames, entry);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentOutOfRangeException or FileNotFoundException)
        {
            return $"job {entry}";
        }
    }

    /// <summary>The card window with <paramref name="picture"/> and block <paramref name="block"/> of <paramref name="file"/> (null: none).</summary>
    public ArgbImage Card(string picture, string file, int? block) =>
        Card(HasPicture(picture) ? _assets.Picture(picture) : null,
            block is not null && file.Length > 0 && _assets.IsGameMessageFile(file) ? _assets.Messages(file) : null, block,
            // the text's colour: white on a picture whose name starts with 'x', else black (card-run, DS:EE59)
            picture.StartsWith('x') ? Palette.White : Palette.Black);

    /// <summary>
    /// The card window as a mod card shows it (docs/MODS.md "Pictures"): <paramref name="picture"/> (the 320x200 picture the game makes
    /// from the mod's file, ModPictures) and block <paramref name="block"/> of the card's own texts, black or, with
    /// <paramref name="lightText"/>, white.
    /// </summary>
    public ArgbImage ModCard(Content.Formats.Graphics.Pic picture, MessageFile? texts, int? block, bool lightText) =>
        Card(picture, texts, block, lightText ? Palette.White : Palette.Black, modPicture: true);

    /// <summary>
    /// The card window as a mod card with one of the game's pictures shows it (the card editor's preview): the game's picture
    /// <paramref name="picture"/> (none: a blank card) and block <paramref name="block"/> of the card's own texts, in the colour the game
    /// gives text on that picture.
    /// </summary>
    public ArgbImage GameCard(string picture, MessageFile? texts, int? block) =>
        Card(HasPicture(picture) ? _assets.Picture(picture) : null, texts, block, picture.StartsWith('x') ? Palette.White : Palette.Black);

    /// <summary>
    /// One of the game's menus with a mod's line <paramref name="line"/> after its own, as the card screen draws it: block
    /// <paramref name="block"/> of <paramref name="file"/> on <paramref name="picture"/>, its text's <c>$</c>-words put by
    /// <paramref name="words"/>. A menu too long for the window is shown at its last page (<paramref name="inPages"/>), where the line is.
    /// </summary>
    public ArgbImage Menu(string picture, string file, int block, string line, Func<string, string> words, out bool inPages)
    {
        ArgumentNullException.ThrowIfNull(words);
        var place = _assets.Messages(file).Blocks[block];
        // the text's codes as characters, so the words are put in and the control codes stay (every code is a byte); the choices no
        //   script ever opens hold only their number in the file: left out, as the game leaves them out
        var text = words(string.Concat(place.Text.TakeWhile(code => code != 0).Select(code => (char)code)));
        var starts = Enumerable.Range(0, text.Length).Where(i => CardTextLayout.IsOptionMarker(text[i])).ToList();
        var kept = starts.Count == 0 ? text : text[..starts[0]] + string.Concat(starts.Zip(starts.Skip(1).Append(text.Length), (from, to) => text[from..to])
            .Where(choice => !choice.All(c => char.IsControl(c) || c is ' ' or '.' || char.IsAsciiDigit(c))));
        var whole = $"{kept.TrimEnd('\n')}\n{(char)CardTextLayout.PlainOption}{line}";
        int[] codes = [.. whole.Select(c => (int)c)];
        var color = picture.StartsWith('x') ? Palette.White : Palette.Black;
        // the line stands apart as the menu's own do, while all fit (CardScreen.DrawWithAttached)
        if (ChoiceGaps.Between(codes, 1) is { } spaced && FitsWindow(place, spaced, []))
        {
            codes = spaced;
        }
        var paging = CardPaging.ForBlock(Painter(), place, codes, Enumerable.Repeat(true, 32).ToList(), [], letter => DropCaps.Get(_assets, letter));
        inPages = paging is not null;
        var shown = paging is null ? codes : paging.Pages[^1];
        return Card(HasPicture(picture) ? _assets.Picture(picture) : null, new MessageFile(file, [place with { Text = [.. shown.Select(c => (byte)c)] }]), 0, color, dropCap: paging is null);
    }

    /// <summary>
    /// One of the game's menus as a city state of a mod changes it (docs/MODS.md "City states"), with every line the state may touch still
    /// drawn, so each can be clicked: the lines in <paramref name="lines"/> of block <paramref name="block"/> of <paramref name="file"/>, after
    /// the block's own words or <paramref name="opening"/>.
    /// </summary>
    /// <param name="file">The game's message file.</param>
    /// <param name="block">The menu's block in it.</param>
    /// <param name="picture">The game's picture behind it, when <paramref name="own"/> is null.</param>
    /// <param name="own">The mod's own picture behind it, or null.</param>
    /// <param name="lightText">The words are white on the mod's own picture.</param>
    /// <param name="opening">The state's words before the lines, or null: the game's.</param>
    /// <param name="lines">The numbers of the option lines shown.</param>
    /// <param name="words">Puts the <c>$</c>-words of a text.</param>
    public MenuDrawing CityMenu(string file, int block, string picture, Content.Formats.Graphics.Pic? own, bool lightText, string? opening,
        IReadOnlyCollection<int> lines, Func<string, string> words)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(words);
        var place = _assets.Messages(file).Blocks[block];
        var game = string.Concat(place.Text.TakeWhile(code => code != 0).Select(code => (char)code));
        // the state's words take the place of the game's where the card screen puts them
        var lead = CardBlockText.OpeningEnd([.. game.Select(c => (int)c)]);
        int[] codes = [.. words(opening is null ? game : opening + game[lead..]).Select(c => (int)c)];
        // the passages the game shows only at times are all shown here, so the lines keep their numbers
        var conditions = Enumerable.Repeat(true, 32).ToList();
        List<OptionState> states = [.. Enumerable.Range(0, 32).Select(k => lines.Contains(k) ? OptionState.Enabled : OptionState.Hidden)];
        var paging = CardPaging.ForBlock(Painter(), place, codes, conditions, states, letter => DropCaps.Get(_assets, letter));
        var color = own is not null ? lightText ? Palette.White : Palette.Black : picture.StartsWith('x') ? Palette.White : Palette.Black;
        var shown = new MessageFile(file, [place with { Text = [.. (paging is null ? codes : paging.Pages[^1]).Select(c => (byte)c)] }]);
        var image = Card(own ?? (HasPicture(picture) ? _assets.Picture(picture) : null), shown, 0, color, out var areas, dropCap: paging is null, options: states, modPicture: own is not null);
        return new MenuDrawing(image, [.. areas.Select(a => new MenuLineArea(a.Option, a.Y, a.Height))], paging is not null);
    }

    /// <summary>The whole 320x200 screen with a picture alone (the party column's place included), in the game's colours.</summary>
    public ArgbImage Screen320(Content.Formats.Graphics.Pic picture)
    {
        var canvas = StartupCanvas();
        canvas.DrawPicture(picture);
        return Crop(canvas.Screen, 0, 0, Screen.Width, Screen.Height);
    }

    private static Canvas StartupCanvas()
    {
        var canvas = new Canvas(new Screen());
        for (var i = 0; i < Palette.StartupColors.Count; i++)
        {
            canvas.SetColor(i, Palette.StartupColors[i]);
        }
        canvas.SetColor(Palette.Blank, new Content.Formats.Graphics.Rgb24(0x20, 0x1A, 0x14));
        return canvas;
    }

    // the text, every passage shown, ends above the foot of the card's window
    private bool FitsWindow(MessageBlock block, int[] text, IReadOnlyList<OptionState> options) =>
        CardPaging.Fits(Painter(), block, CardPaging.Resolve(text, Enumerable.Repeat(true, 32).ToList()), options, letter => DropCaps.Get(_assets, letter), roomForPrompt: false);

    private ArgbImage Card(Content.Formats.Graphics.Pic? picture, MessageFile? messages, int? block, byte color, bool dropCap = true, bool modPicture = false) =>
        Card(picture, messages, block, color, out _, dropCap, modPicture: modPicture);

    // ... with where each option line that can be chosen was drawn, and the lines' states (none: every line is shown); modPicture: the picture
    //   is a mod's own, which pales or darkens its own way (CardScreen.FadeUploads)
    private ArgbImage Card(Content.Formats.Graphics.Pic? picture, MessageFile? messages, int? block, byte color, out List<OptionArea> areas, bool dropCap,
        IReadOnlyList<OptionState>? options = null, bool modPicture = false)
    {
        areas = [];
        var canvas = StartupCanvas();
        if (picture is not null)
        {
            canvas.DrawPicture(picture);
        }
        else
        {
            if (color == Palette.Black)
            {
                // as the game shows a mod's card without a picture (CardScreen.ShowPicture)
                canvas.SetColor(Palette.Blank, Palette.Paper);
            }
            canvas.Fill(0, 0, Screen.Width, Screen.Height, Palette.Blank);
        }
        Frame(canvas);
        if (block is int n && messages is not null && n >= 0 && n < messages.Blocks.Count)
        {
            var b = messages.Blocks[n];
            // a mod's page: its choices apart from the text and from each other while all fit (CardScreen.DrawBlock)
            var text = messages.TextKeys is not null && ChoiceGaps.Of(b.Text, options ?? []) is var spaced
                && FitsWindow(b, [.. spaced.Select(c => (int)c)], options ?? []) ? spaced : b.Text;
            var (x, width) = (CardScreen.WindowX + b.X + 5, b.Width - 10);
            areas = new CardTextLayout(Painter()).Draw(canvas, text, x, b.Y + 5, width, new CardTextLayout.Settings
            {
                Options = options ?? [],
                Conditions = Enumerable.Repeat(true, 32).ToList(),
                Color = color,
                OptionColor = OptionColor,
                OptionMode = TextMode.Xor,
                DropCap = dropCap ? letter => DropCaps.Get(_assets, letter) : null,
            });
            if (areas.Count > 0)
            {
                Fade(canvas, color == Palette.White, modPicture, x, width, areas);
            }
        }
        return Crop(canvas.Screen, CardScreen.WindowX, 0, Width, Height);
    }

    // the option lines' colour until the picture pales: drawn by xor, they do not show before (CardScreen.OptionColor)
    private const byte OptionColor = 0x80;

    /// <summary>
    /// The picture as it stands once the player may choose: the end of the game's own fade, by the card screen's functions, and the option
    /// lines, which only now show, in the text's colour. A test compares the drawing with the game's screen, pixel by pixel.
    /// </summary>
    private static void Fade(Canvas canvas, bool whiteWords, bool modPicture, int x, int width, IReadOnlyList<OptionArea> areas)
    {
        var palette = canvas.Screen.Palette;
        var uploads = CardScreen.FadeUploads(palette, whiteWords, modPicture);
        CardScreen.Upload(palette, uploads, uploads.Count - 2);
        CardScreen.Upload(palette, uploads, uploads.Count - 1);
        CardScreen.ShowOptionLines(canvas, areas, x, width, whiteWords);
    }

    /// <summary>The picture alone, scaled down to <paramref name="width"/> (for the graph's nodes); null without the picture.</summary>
    public ArgbImage? Thumbnail(string picture, int width = 80)
    {
        if (_thumbs.TryGetValue(picture, out var known))
        {
            return known;
        }
        ArgbImage? result = null;
        if (HasPicture(picture))
        {
            try
            {
                var canvas = new Canvas(new Screen());
                for (var i = 0; i < Palette.StartupColors.Count; i++)
                {
                    canvas.SetColor(i, Palette.StartupColors[i]);
                }
                canvas.DrawPicture(_assets.Picture(picture));
                var whole = Crop(canvas.Screen, CardScreen.WindowX, 0, Width, Height);
                result = Scale(whole, width, width * Height / Width);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or Content.Formats.Graphics.PicDecodeException)
            {
                result = null;
            }
        }
        _thumbs[picture] = result;
        return result;
    }

    /// <summary>
    /// The whole 320x200 picture <paramref name="picture"/> of the game, scaled down to <paramref name="width"/> (the card editor's
    /// tiles and picker); null without the picture. Kept for the next call.
    /// </summary>
    public ArgbImage? Picture320(string picture, int width)
    {
        var key = $"{picture}@{width}";
        if (_thumbs.TryGetValue(key, out var known))
        {
            return known;
        }
        ArgbImage? result = null;
        if (HasPicture(picture))
        {
            try
            {
                result = Picture320(_assets.Picture(picture), width);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or Content.Formats.Graphics.PicDecodeException)
            {
                result = null;
            }
        }
        _thumbs[key] = result;
        return result;
    }

    /// <summary>A picture (one of the game's, or a mod's made 320x200 as the game makes it) whole, scaled down to <paramref name="width"/>.</summary>
    public ArgbImage Picture320(Content.Formats.Graphics.Pic picture, int width) =>
        Scale(Screen320(picture), width, Math.Max(1, width * Screen.Height / Screen.Width));

    private TextPainter Painter() => _painter ??= new TextPainter(_assets.Font(3));

    private void Frame(Canvas canvas)
    {
        // the four border pictures around the text area (CardScreen.DrawFrame)
        Draw(canvas, "rpbdrtop", CardScreen.WindowX + 7, 0);
        Draw(canvas, "rpbdrrgt", CardScreen.WindowX + 0xFC, 0);
        Draw(canvas, "rpbdrlft", CardScreen.WindowX, 0);
        Draw(canvas, "rpbdrbtm", CardScreen.WindowX + 7, 0xC2);
    }

    private void Draw(Canvas canvas, string picture, int x, int y)
    {
        if (_assets.PictureExists(picture))
        {
            canvas.Draw(_assets.Picture(picture).Image, x, y, transparent: true);
        }
    }

    private static ArgbImage Crop(Screen screen, int left, int top, int width, int height)
    {
        var argb = new uint[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                argb[y * width + x] = 0xFF000000u | screen.Palette[screen.Pixels[(top + y) * Screen.Width + left + x]];
            }
        }
        return new ArgbImage(width, height, argb);
    }

    // a box filter: each output pixel the mean of the pixels it covers
    private static ArgbImage Scale(ArgbImage image, int width, int height)
    {
        var argb = new uint[width * height];
        for (var y = 0; y < height; y++)
        {
            var y0 = y * image.Height / height;
            var y1 = Math.Max(y0 + 1, (y + 1) * image.Height / height);
            for (var x = 0; x < width; x++)
            {
                var x0 = x * image.Width / width;
                var x1 = Math.Max(x0 + 1, (x + 1) * image.Width / width);
                long r = 0, g = 0, b = 0, n = 0;
                for (var yy = y0; yy < y1; yy++)
                {
                    for (var xx = x0; xx < x1; xx++)
                    {
                        var p = image.Pixels[yy * image.Width + xx];
                        r += (p >> 16) & 0xFF;
                        g += (p >> 8) & 0xFF;
                        b += p & 0xFF;
                        n++;
                    }
                }
                argb[y * width + x] = 0xFF000000u | (uint)(r / n) << 16 | (uint)(g / n) << 8 | (uint)(b / n);
            }
        }
        return new ArgbImage(width, height, argb);
    }
}
