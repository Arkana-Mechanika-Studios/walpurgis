using Darklands.Core;
using Darklands.Localization;
using Darklands.Platform;
using Darklands.Presentation.Graphics;

namespace Darklands.Presentation.Views;

/// <summary>
/// The quest screen's slots (the 1.2 slot kinds): an open book over the whole screen. The left page holds the title, the list of quests
/// under their groups' headings and the keys' line; the right page the chosen quest's name, its page of tellings, the marks that turn
/// that page and the Close word. Its drawing and its hit tests read the same entries.
/// </summary>
public static class QuestsLayout
{
    /// <summary>Its id in the view catalogue, and the screen its texts are listed under.</summary>
    public const string Screen = "QuestScreen";

    /// <summary>The book's left page (parchment), left of the fold.</summary>
    public static SlotLayout LeftPage { get; } = new(X: 9, Y: 8, Width: 150, Height: 181, Kind: SlotKinds.Area);

    /// <summary>The book's right page (parchment), right of the fold.</summary>
    public static SlotLayout RightPage { get; } = new(X: 161, Y: 8, Width: 150, Height: 181, Kind: SlotKinds.Area);

    /// <summary>The screen's title, centred at the head of the left page (the card font).</summary>
    public static SlotLayout Title { get; } = new(X: 16, Y: 13, Width: 136);

    /// <summary>The rows of the list shown at once.</summary>
    public const int ListRows = 14;

    /// <summary>The list: one row a group's heading, a gap before a group, or one line of a quest's name (a long name wraps onto more rows).</summary>
    public static SlotLayout List { get; } = new(X: 16, Y: 31, Width: 136, Kind: SlotKinds.List, Rows: ListRows, RowHeight: 9);

    /// <summary>The keys' line at the left page's foot: two lines, so a translation's longer words wrap rather than run off.</summary>
    public static SlotLayout KeysLine { get; } = new(X: 16, Y: 166, Width: 136, Lines: 2);

    /// <summary>The chosen quest's name, centred at the head of the right page (the card font, up to two lines).</summary>
    public static SlotLayout Heading { get; } = new(X: 168, Y: 13, Width: 136, Lines: 2);

    /// <summary>The chosen quest's page: its tellings, the newest first; turned by Page Up / Page Down or the marks.</summary>
    public static SlotLayout Page { get; } = new(X: 168, Y: 40, Width: 136, Height: 132, Kind: SlotKinds.Area);

    /// <summary>The mark that turns the page back ("^", at the page's head on the right; shown when there is a page before).</summary>
    public static SlotLayout PageBack { get; } = new(X: 296, Y: 32, Width: 10, Height: 8, Kind: SlotKinds.Area);

    /// <summary>The mark that turns the page on ("v", at the page's foot on the left; shown when there is more).</summary>
    public static SlotLayout PageOn { get; } = new(X: 166, Y: 176, Width: 12, Height: 11, Kind: SlotKinds.Area);

    /// <summary>The Close word, at the right page's foot on the right.</summary>
    public static SlotLayout Close { get; } = new(X: 264, Y: 176, Width: 42, Height: 11, Kind: SlotKinds.Area);
}

/// <summary>What the quest screen draws with: the settings screen's look (fonts, words, the rope's colours), the colours of the game's card
/// window, and the cards' illuminated capitals.</summary>
/// <param name="Page">The fonts (the card font for the names and the tellings, the small one for the rest), the words and the page colours.</param>
/// <param name="Colours">The palette entries the book sets (the load screen's: the card window's colours, the capitals' among them).</param>
/// <param name="Capital">The illuminated capital of a letter (a code point), null when it has none.</param>
public sealed record QuestsLook(SettingsLook Page, IReadOnlyDictionary<int, uint> Colours, Func<int, Content.Formats.Graphics.IndexedImage?> Capital)
{
    /// <summary>The look of the game the player runs.</summary>
    public static QuestsLook Of(GameUi ui)
    {
        ArgumentNullException.ThrowIfNull(ui);
        var colours = new Dictionary<int, uint>();
        // the book covers the whole screen, so it sets the colours it draws with whatever the frame under it was (the overland map, a
        //   battle): the load screen's picture defines the card window's colours, the rope's, the parchment and the capitals' alike
        if (ui.Assets.PictureExists("loadscrn") && ui.Assets.Picture("loadscrn").EmbeddedPalette is { } chunk)
        {
            for (var i = chunk.StartIndex; i <= chunk.EndIndex && i < chunk.Entries.Count; i++)
            {
                if (chunk.Entries[i] is { } rgb)
                {
                    colours[i] = 0xFF000000u | (uint)rgb.R << 16 | (uint)rgb.G << 8 | rgb.B;
                }
            }
        }
        var card = ui.CardText;
        // a translation pack's own capital first (as the card screen's text: CardTextLayout), else the game's (ILLMCAPS.PIC, A to Z)
        return new QuestsLook(SettingsLook.Of(ui), colours,
            code => card.Capitals?.Invoke(code) ?? (code is >= 'A' and <= 'Z' ? DropCaps.Get(ui.Assets, (byte)code) : null));
    }
}

/// <summary>
/// The quest screen (1.3, docs/QUESTS.md), a registry view: the party's journal as an open book over the whole screen (the game paused
/// while it is open). The left page lists the quests the party has heard of in four groups, the chosen one marked by a red ribbon; the
/// right page shows the chosen quest's tellings, newest first, each under where it was heard and, smaller and softer, when; the first
/// opens with the cards' illuminated capital. ↑ / ↓ choose a quest (Tab: the page, where they scroll it), Page Up / Page Down turn the
/// page, Home / End go to the first or last; a click on a quest chooses it, on the page gives it ↑ / ↓, on a mark turns the page; Esc,
/// the key that opened it (Alt-J) or Close closes it. It shows what its rows say and changes nothing.
/// </summary>
// Not in the original: the 1.3 quest screen (decisions QUESTS-1, QUESTS-2, QUESTS-Q2..Q20; its look the "journal book", 2026-12-20).
public sealed class QuestsView(QuestsLook look, IReadOnlyList<QuestRow> rows, int? closeKey = null) : IRegistryView
{
    // the colours of the startup palette (0..15) the text uses
    private const byte Ink = 0;
    private const byte Rubric = 4;      // the cards' red: titles, group headings, the ribbon, Close
    private const byte Brown = 6;       // where a telling was heard
    private const byte Soft = 8;        // dark grey: its date, older and lapsed lines, notes
    private const byte Parchment = 0xFF;

    // the height of a line of the list and of the page (a font's line and one pixel)
    private const int LineStep = 9;

    // the gap between two paragraphs of the page, and the illuminated capital's square (as the card screen's, CardTextLayout.DropCapSize)
    private const int ParagraphGap = 5;
    private const int CapitalSize = CardTextLayout.DropCapSize;

    private readonly List<ListLine> _lines = [];
    private bool _listLaidOut;

    private int _chosen;
    private int _listTop;
    private int _pageTop;
    private bool _onPage;

    // the chosen quest's page laid out (made when drawn: the fonts are the look's), and the pieces of it the last frame showed
    private List<PagePiece>? _page;
    private int _pageFor = -1;
    private int _pageShown;

    // a row of the list: a group's heading, a gap before one, or a line of a quest's name (Quest its index in rows, −1 for the others)
    private sealed record ListLine(int Quest, string Text, bool Heading, bool LastOfQuest);

    // a piece of the page, drawn at its top-left (a line, a heading, the capital and its line, a gap)
    private sealed record PagePiece(int Height, Action<Canvas, int, int> Draw);

    public string Id => QuestsLayout.Screen;

    /// <summary>The quest chosen (its index in the rows), −1 with none.</summary>
    public int Chosen => rows.Count == 0 ? -1 : _chosen;

    /// <summary>Whether ↑ / ↓ scroll the page (Tab) rather than choose a quest.</summary>
    public bool OnPage => _onPage;

    /// <summary>The first piece of the page shown (a line, a heading or a gap; turned by Page Up / Page Down, scrolled by ↑ / ↓ on the page).</summary>
    public int PageTop => _pageTop;

    private TextPainter Small => look.Page.Small;

    private TextPainter Card => look.Page.Text;

    private string W(string id) => look.Page.Words(GameText.Of(id));

    public ViewResult Handle(ViewInput input)
    {
        if (input.Key is { } key)
        {
            return Key(key);
        }
        if (input.Click)
        {
            if (QuestsLayout.Close.Contains(input.Mouse.X, input.Mouse.Y))
            {
                return ViewResult.Close;
            }
            Click(input.Mouse.X, input.Mouse.Y);
        }
        return ViewResult.Stay;
    }

    private ViewResult Key(int key)
    {
        switch (key)
        {
            case Keys.Escape:
                return ViewResult.Close;
            case Keys.Tab:
                _onPage = !_onPage && rows.Count > 0;
                break;
            case Keys.Up:
                if (_onPage)
                {
                    ScrollPage(-1);
                }
                else
                {
                    Choose(_chosen - 1);
                }
                break;
            case Keys.Down:
                if (_onPage)
                {
                    ScrollPage(1);
                }
                else
                {
                    Choose(_chosen + 1);
                }
                break;
            case Keys.PageUp:
                TurnBack();
                break;
            case Keys.PageDown:
                TurnOn();
                break;
            case Keys.Home:
                if (_onPage)
                {
                    _pageTop = 0;
                }
                else
                {
                    Choose(0);
                }
                break;
            case Keys.End:
                if (_onPage)
                {
                    _pageTop = LastTop();
                }
                else
                {
                    Choose(rows.Count - 1);
                }
                break;
            default:
                if (key == closeKey)
                {
                    return ViewResult.Close;
                }
                break;
        }
        return ViewResult.Stay;
    }

    // a click on a quest's line chooses it (the list keeps ↑ / ↓); on a mark it turns the page; on the page it gives ↑ / ↓ to the page
    private void Click(int x, int y)
    {
        LayOutList();
        var row = QuestsLayout.List.RowAt(x, y);
        if (row >= 0 && _listTop + row < _lines.Count && _lines[_listTop + row].Quest is var quest and >= 0)
        {
            Choose(quest);
            _onPage = false;
        }
        else if (QuestsLayout.PageBack.Contains(x, y))
        {
            TurnBack();
        }
        else if (QuestsLayout.PageOn.Contains(x, y))
        {
            TurnOn();
        }
        else if (QuestsLayout.Page.Contains(x, y) && rows.Count > 0)
        {
            _onPage = true;
        }
    }

    private void Choose(int quest)
    {
        if (rows.Count == 0)
        {
            return;
        }
        LayOutList();
        var chosen = Math.Clamp(quest, 0, rows.Count - 1);
        if (chosen != _chosen)
        {
            _pageTop = 0;
        }
        _chosen = chosen;
        // the chosen quest's lines in view, and its group's heading too when it is just above
        var first = _lines.FindIndex(l => l.Quest == _chosen);
        var last = _lines.FindLastIndex(l => l.Quest == _chosen);
        if (first - 1 >= 0 && _lines[first - 1].Heading)
        {
            first--;
        }
        if (first < _listTop)
        {
            _listTop = first;
        }
        else if (last >= _listTop + QuestsLayout.ListRows)
        {
            _listTop = Math.Min(first, last - QuestsLayout.ListRows + 1);
        }
    }

    // ---- the page: its pieces, turned a page or a piece at a time ----

    private int PageHeight => QuestsLayout.Page.Height ?? 0;

    private void ScrollPage(int pieces) => _pageTop = Math.Clamp(_pageTop + pieces, 0, LastTop());

    // the next page starts with the first piece the last frame could not show
    private void TurnOn() => _pageTop = Math.Min(_pageTop + Math.Max(1, _pageShown), LastTop());

    // the page before: as many pieces back as fit in the page's height
    private void TurnBack()
    {
        if (_page is null)
        {
            _pageTop = 0;
            return;
        }
        var height = 0;
        var top = _pageTop;
        while (top > 0 && height + _page[top - 1].Height <= PageHeight)
        {
            height += _page[--top].Height;
        }
        _pageTop = top == _pageTop ? Math.Max(0, top - 1) : top;
    }

    // the last top that still fills the page (the page's end at its foot)
    private int LastTop()
    {
        if (_page is null || _page.Count == 0)
        {
            return 0;
        }
        var height = 0;
        var top = _page.Count;
        while (top > 0 && height + _page[top - 1].Height <= PageHeight)
        {
            height += _page[--top].Height;
        }
        return Math.Min(top, _page.Count - 1);
    }

    // ---- drawing ----

    public void Draw(Screen screen)
    {
        ArgumentNullException.ThrowIfNull(screen);
        SetColours(screen);
        var canvas = new Canvas(screen);
        var browns = Browns(screen);
        DrawBook(canvas, browns);
        LayOutList();
        // the left page: the title, an ornament under it, the list, the keys
        var title = W(QuestsTexts.Title);
        var t = QuestsLayout.Title;
        Card.Draw(canvas, (t.X ?? 0) + ((t.Width ?? 0) - Card.Measure(title)) / 2, t.Y ?? 0, title, Rubric);
        Ornament(canvas, browns, (t.X ?? 0) + 20, (t.Y ?? 0) + 11, (t.Width ?? 0) - 40);
        DrawList(canvas);
        var keys = QuestsLayout.KeysLine;
        var keyLines = SettingsWrap.Lines(Small, W(QuestsTexts.Keys), keys.Width ?? 0);
        for (var i = 0; i < keyLines.Count && i < keys.Lines; i++)
        {
            Small.Draw(canvas, keys.X ?? 0, (keys.Y ?? 0) + i * LineStep, keyLines[i], Soft, (keys.X ?? 0) + (keys.Width ?? 0));
        }
        // the right page: the chosen quest's name, an ornament, its page; Close at the foot
        if (rows.Count > 0)
        {
            var h = QuestsLayout.Heading;
            var nameLines = SettingsWrap.Lines(Card, rows[_chosen].Title, h.Width ?? 0);
            for (var i = 0; i < nameLines.Count && i < h.Lines; i++)
            {
                // a name longer than two lines ends its second with "..." (the list shows it whole)
                var line = i == h.Lines - 1 && nameLines.Count > h.Lines ? Fit(Card, nameLines[i] + " " + nameLines[i + 1], h.Width ?? 0) : nameLines[i];
                Card.Draw(canvas, (h.X ?? 0) + ((h.Width ?? 0) - Card.Measure(line)) / 2, (h.Y ?? 0) + i * LineStep, line, Rubric);
            }
            Ornament(canvas, browns, (h.X ?? 0) + 20, (QuestsLayout.Page.Y ?? 0) - 6, (h.Width ?? 0) - 40);
            DrawPage(canvas);
        }
        var close = W(QuestsTexts.Close);
        if (QuestsLayout.Close.Rectangle is var (cx, cy, cw, ch))
        {
            Small.Draw(canvas, cx + cw - Small.Measure(close), cy + (ch - Small.LineHeight) / 2 + 1, close, Rubric);
        }
    }

    // the colours the book is drawn in: the startup sixteen, and the card window's (it covers the whole screen, whatever was under it)
    private void SetColours(Screen screen)
    {
        for (var i = 0; i < Palette.StartupColors.Count; i++)
        {
            var c = Palette.StartupColors[i];
            screen.Palette[i] = 0xFF000000u | (uint)c.R << 16 | (uint)c.G << 8 | c.B;
        }
        foreach (var (index, colour) in look.Colours)
        {
            screen.Palette[index] = colour;
        }
        foreach (var (index, colour) in look.Page.PageColors)
        {
            screen.Palette[index] = colour;
        }
        if (!look.Colours.ContainsKey(Parchment) && !look.Page.PageColors.ContainsKey(Parchment))
        {
            screen.Palette[Parchment] = 0xFFFFE7DBu;
        }
    }

    // the rope's browns (the card pictures' 0x81..0x8E), darkest first: the book's leather, its edges and its fold are drawn in them
    private static byte[] Browns(Screen screen) =>
        [.. SettingsView.PageIndices.Where(i => i != Parchment).Select(i => (byte)i).OrderBy(i => Luma(screen.Palette[i]))];

    private static int Luma(uint argb) => (int)((argb >> 16 & 0xFF) * 3 + (argb >> 8 & 0xFF) * 6 + (argb & 0xFF));

    // the open book: the darkest brown around it, the leather cover, two pages over the edges of their leaves, the fold between them
    private static void DrawBook(Canvas canvas, byte[] browns)
    {
        var dark = browns[0];
        var light = browns[^1];
        canvas.Fill(0, 0, Canvas.Width, Canvas.Height, dark);
        canvas.Fill(3, 3, 314, 194, browns[2]);
        canvas.Outline(3, 3, 313, 193, browns[1]);
        foreach (var page in new[] { QuestsLayout.LeftPage, QuestsLayout.RightPage })
        {
            if (page.Rectangle is var (x, y, w, h))
            {
                // the leaves' edges show under the page as two thin lines
                canvas.Fill(x, y + 1, w, h + 3, browns[^2]);
                canvas.Fill(x, y + 1, w, h + 1, light);
                canvas.Fill(x, y, w, h, Parchment);
            }
        }
        // the fold: the pages darken into it
        if (QuestsLayout.LeftPage.Rectangle is var (lx, ly, lw, lh))
        {
            var fold = lx + lw;
            canvas.Fill(fold - 3, ly, 3, lh, light);
            canvas.Fill(fold - 1, ly, 2, lh + 1, browns[^2]);
            canvas.Fill(fold + 1, ly, 1, lh + 2, browns[3]);
            canvas.Fill(fold + 2, ly, 2, lh, light);
        }
    }

    // a thin ornament: a line in the rope's brown, a small diamond in its middle with a red heart, a dot at each end
    private static void Ornament(Canvas canvas, byte[] browns, int x, int y, int width)
    {
        var mid = x + width / 2;
        canvas.Fill(x + 3, y, mid - x - 7, 1, browns[3]);
        canvas.Fill(mid + 5, y, x + width - mid - 8, 1, browns[3]);
        canvas.Fill(x, y, 1, 1, browns[1]);
        canvas.Fill(x + width - 1, y, 1, 1, browns[1]);
        for (var d = 0; d <= 2; d++)
        {
            canvas.Fill(mid - 2 + d, y - d, 5 - 2 * d, 1 + 2 * d, browns[d + 1]);
        }
        canvas.Fill(mid, y, 1, 1, Rubric);
    }

    // ---- the list ----

    // the list's rows: each group's heading (a gap before all but the first), then its quests' names wrapped to the list's width; a
    //   lapsed quest's name ends with the word "lapsed", on its last line when it fits
    private void LayOutList()
    {
        if (_listLaidOut)
        {
            return;
        }
        _listLaidOut = true;
        var width = (QuestsLayout.List.Width ?? 0) - 6;
        var lapsed = W(QuestsTexts.Lapsed);
        for (var i = 0; i < rows.Count; i++)
        {
            if (i == 0 || rows[i - 1].Group != rows[i].Group)
            {
                if (i > 0)
                {
                    _lines.Add(new ListLine(-1, "", false, false));
                }
                _lines.Add(new ListLine(-1, W(QuestsTexts.Group(rows[i].Group)), true, false));
            }
            var name = SettingsWrap.Lines(Small, rows[i].Title, width).ToList();
            if (rows[i].Lapsed && Small.Measure(name[^1] + " " + lapsed) > width)
            {
                name.Add("");
            }
            for (var k = 0; k < name.Count; k++)
            {
                _lines.Add(new ListLine(i, name[k], false, k == name.Count - 1));
            }
        }
    }

    private void DrawList(Canvas canvas)
    {
        var list = QuestsLayout.List;
        if (list.Rectangle is not var (lx, ly, lw, _))
        {
            return;
        }
        if (rows.Count == 0)
        {
            var empty = SettingsWrap.Lines(Small, W(QuestsTexts.Empty), lw);
            for (var i = 0; i < empty.Count; i++)
            {
                Small.Draw(canvas, lx, ly + i * LineStep, empty[i], Soft, lx + lw);
            }
            return;
        }
        var lapsed = W(QuestsTexts.Lapsed);
        for (var i = 0; i < QuestsLayout.ListRows && _listTop + i < _lines.Count; i++)
        {
            var line = _lines[_listTop + i];
            var y = ly + i * LineStep;
            if (line.Heading)
            {
                Small.Draw(canvas, lx, y, line.Text, Rubric, lx + lw);
                continue;
            }
            if (line.Quest < 0)
            {
                continue;
            }
            var row = rows[line.Quest];
            var chosen = line.Quest == _chosen;
            if (chosen)
            {
                // the ribbon in the margin beside the chosen quest's lines (grey while ↑ / ↓ scroll the page: the page has its own then)
                canvas.Fill(lx - 6, y, 3, LineStep - (line.LastOfQuest ? 1 : 0), _onPage ? Soft : Rubric);
            }
            var ink = chosen ? Palette.Highlight : row.Lapsed ? Soft : Ink;
            Small.Draw(canvas, lx + 6, y, line.Text, ink, lx + lw);
            if (row.Lapsed && line.LastOfQuest)
            {
                var x = line.Text.Length == 0 ? lx + 6 : lx + 6 + Small.Measure(line.Text + " ");
                Small.Draw(canvas, x, y, lapsed, Soft, lx + lw);
            }
        }
        // more above or below: a small mark at the list's right edge
        if (_listTop > 0)
        {
            Small.Draw(canvas, lx + lw - Small.Measure("^"), ly - 6, "^", Soft);
        }
        if (_listTop + QuestsLayout.ListRows < _lines.Count)
        {
            Small.Draw(canvas, lx + lw - Small.Measure("v"), ly + QuestsLayout.ListRows * LineStep - 6, "v", Soft);
        }
    }

    // ---- the right page ----

    private void DrawPage(Canvas canvas)
    {
        if (QuestsLayout.Page.Rectangle is not var (px, py, pw, ph))
        {
            return;
        }
        if (_page is null || _pageFor != _chosen)
        {
            _page = LayOutPage(rows[_chosen], pw);
            _pageFor = _chosen;
            _pageTop = Math.Min(_pageTop, LastTop());
        }
        var y = py;
        _pageShown = 0;
        for (var i = _pageTop; i < _page.Count && y + _page[i].Height <= py + ph + 1; i++)
        {
            _page[i].Draw(canvas, px, y);
            y += _page[i].Height;
            _pageShown++;
        }
        if (_onPage)
        {
            // the ribbon beside the page while ↑ / ↓ scroll it
            canvas.Fill(px - 5, py, 3, ph, Rubric);
        }
        // the marks that turn the page, where there is a page before or more after
        if (_pageTop > 0 && QuestsLayout.PageBack.Rectangle is var (bx, by, bw, _))
        {
            Small.Draw(canvas, bx + bw - Small.Measure("^"), by + 1, "^", Rubric);
        }
        if (_pageTop + _pageShown < _page.Count && QuestsLayout.PageOn.Rectangle is var (ox, oy, _, oh))
        {
            Small.Draw(canvas, ox + 2, oy + (oh - Small.LineHeight) / 2 + 1, "v", Rubric);
        }
    }

    // the page in pieces: each paragraph's heading (where it was heard, in brown, and its date after it in the soft grey, or under it
    //   when the line has no room), then its words in the card font; the first telling's words open with the illuminated capital
    private List<PagePiece> LayOutPage(QuestRow row, int width)
    {
        var pieces = new List<PagePiece>();
        var capitalUsed = false;
        for (var k = 0; k < row.Page.Count; k++)
        {
            var paragraph = row.Page[k];
            if (k > 0)
            {
                pieces.Add(new PagePiece(ParagraphGap, (_, _, _) => { }));
            }
            if (paragraph.Heading is { } heading)
            {
                AddHeading(pieces, heading, paragraph.Date, width);
            }
            // older lines (a mod's earlier entries) and the game's word that a quest lapsed in the soft grey
            var ink = paragraph.Dim || (row.Lapsed && paragraph.Heading is null) ? Soft : Ink;
            foreach (var part in paragraph.Text.Split('\n'))
            {
                if (part.Length == 0)
                {
                    pieces.Add(new PagePiece(ParagraphGap - 1, (_, _, _) => { }));
                    continue;
                }
                var withCapital = !capitalUsed && paragraph.Heading is not null;
                capitalUsed |= paragraph.Heading is not null;
                AddWords(pieces, part, width, ink, withCapital);
            }
        }
        return pieces;
    }

    private void AddHeading(List<PagePiece> pieces, string heading, string? date, int width)
    {
        var lines = SettingsWrap.Lines(Small, heading, width);
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var last = i == lines.Count - 1;
            if (last && date is not null && Small.Measure(line + " " + date) <= width)
            {
                pieces.Add(new PagePiece(LineStep, (canvas, x, y) =>
                {
                    Small.Draw(canvas, x, y, line, Brown, x + width);
                    Small.Draw(canvas, x + Small.Measure(line + " "), y, date, Soft, x + width);
                }));
                return;
            }
            pieces.Add(new PagePiece(LineStep, (canvas, x, y) => Small.Draw(canvas, x, y, line, Brown, x + width)));
        }
        if (date is not null)
        {
            pieces.Add(new PagePiece(LineStep, (canvas, x, y) => Small.Draw(canvas, x, y, date, Soft, x + width)));
        }
    }

    // words in the card font, a line a piece; with the capital, its first letter is the illuminated picture and the first line stands at
    //   the picture's foot beside it, as on a card (CardTextLayout: the line at y + DropCapSize - the line's height)
    private void AddWords(List<PagePiece> pieces, string words, int width, byte ink, bool withCapital)
    {
        var first = words.EnumerateRunes().First();
        if (withCapital && look.Capital(first.Value) is { } capital)
        {
            var rest = words[first.Utf16SequenceLength..];
            var beside = SettingsWrap.Lines(Card, rest, width - CapitalSize);
            var line = beside.Count > 0 ? beside[0] : "";
            pieces.Add(new PagePiece(CapitalSize + 1, (canvas, x, y) =>
            {
                canvas.Draw(capital, x, y, transparent: true);
                Card.Draw(canvas, x + CapitalSize, y + CapitalSize - Card.LineHeight, line, ink, x + width);
            }));
            words = rest[Math.Min(rest.Length, line.Length)..].TrimStart(' ');
            if (words.Length == 0)
            {
                return;
            }
        }
        foreach (var line in SettingsWrap.Lines(Card, words, width))
        {
            pieces.Add(new PagePiece(LineStep, (canvas, x, y) => Card.Draw(canvas, x, y, line, ink, x + width)));
        }
    }

    // a line cut to the width with "..." when it is longer
    private static string Fit(TextPainter font, string text, int width)
    {
        if (font.Measure(text) <= width)
        {
            return text;
        }
        var cut = text;
        while (cut.Length > 0 && font.Measure(cut + "...") > width)
        {
            cut = cut[..^1];
        }
        return cut.TrimEnd() + "...";
    }
}
