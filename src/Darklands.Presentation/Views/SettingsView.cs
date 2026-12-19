using Darklands.Localization;
using Darklands.Platform;
using Darklands.Presentation.Graphics;

namespace Darklands.Presentation.Views;

/// <summary>When a setting's change takes effect.</summary>
public enum SettingApplies
{
    /// <summary>At once (the screens that read it pick it up at their next opening).</summary>
    AtOnce,

    /// <summary>For the next new game: a game being played keeps the rules it started with.</summary>
    NewGames,

    /// <summary>At the program's next start (what is read once as it starts: packs, fonts, sound).</summary>
    NextStart,

    /// <summary>To the game being played, after the player confirms (the rules of this game: DarklandsGame.ConvertRules); nothing goes to the settings file.</summary>
    ThisGame,
}

/// <summary>One value a setting can take: as the settings file writes it, and as the screen shows it.</summary>
public sealed record SettingChoice(string Value, string Label);

/// <summary>
/// One row of the settings screen: its settings-file key (docs/SETTINGS.md), its label, its choices with the current one, when a change
/// takes effect, and what fixes it (a command-line option or an environment variable: the row is shown but cannot change; null: free).
/// </summary>
/// <param name="Note">A note of its own to show instead of the one its <see cref="Applies"/> gives (the result of the last change, or why it cannot change now); null: the usual note.</param>
/// <param name="Page">The rows of a page of its own that the row opens (Enter, →, a click), the row itself changing nothing; null: a row of values.</param>
/// <param name="Level">A level (a volume): its choices go from the lowest to the highest, drawn as a bar; a step stops at either end instead of going round.</param>
public sealed record SettingRow(string Key, string Label, IReadOnlyList<SettingChoice> Choices, int Current, SettingApplies Applies, string? FixedBy = null,
    string? Note = null, IReadOnlyList<SettingRow>? Page = null, bool Level = false)
{
    /// <summary>The current value's label ("" with no choices).</summary>
    public string ValueLabel => Choices.Count == 0 ? "" : Choices[Math.Clamp(Current, 0, Choices.Count - 1)].Label;

    /// <summary>Whether the player can change it here: not fixed, not a page's opener, and more than one choice.</summary>
    public bool CanChange => FixedBy is null && Page is null && Choices.Count > 1;

    /// <summary>The choice <paramref name="step"/> places on (round; a level stops at its ends), null when it cannot change or a level is at its end.</summary>
    public SettingChoice? Stepped(int step)
    {
        if (!CanChange)
        {
            return null;
        }
        var n = Choices.Count;
        if (Level)
        {
            var to = Math.Clamp(Current + step, 0, n - 1);
            return to == Current ? null : Choices[to];
        }
        return Choices[(((Current + step) % n) + n) % n];
    }
}

/// <summary>The settings screen's command: set <paramref name="Key"/> to <paramref name="Value"/> (the host carries it out and writes the file).</summary>
public sealed record SettingChange(string Key, string Value);

/// <summary>
/// What the settings screen asks before it carries out a change to the game being played: the lines to show (already in the player's words;
/// the first is the question), and whether the change is refused (the lines then say why, and the screen only waits for a key).
/// </summary>
public sealed record SettingConfirmation(IReadOnlyList<string> Lines, bool Refused = false);

/// <summary>The keys of the settings screen's own texts (new texts: the original has no such screen), translatable by a language pack.</summary>
public static class SettingsTexts
{
    public const string Title = "id:rw.settings.title";
    public const string Close = "id:rw.settings.close";
    public const string AppliesAtOnce = "id:rw.settings.applies.at-once";
    public const string AppliesNewGames = "id:rw.settings.applies.new-games";
    public const string AppliesNextStart = "id:rw.settings.applies.next-start";
    public const string AppliesThisGame = "id:rw.settings.applies.this-game";
    public const string FixedBy = "id:rw.settings.fixed-by";
    public const string Keys = "id:rw.settings.keys";
    public const string MenuLine = "id:rw.settings.menu";
    public const string PictureFilter = "id:rw.settings.row.filter";
    public const string Window = "id:rw.settings.row.window";
    public const string Fullscreen = "id:rw.settings.row.fullscreen";
    public const string Curvature = "id:rw.settings.row.curvature";
    public const string Interface = "id:rw.settings.row.interface";
    public const string Rules = "id:rw.settings.row.rules";
    public const string RulesThisGame = "id:rw.settings.row.rules-game";
    public const string RulesNoGame = "id:rw.settings.rules-game.no-game";
    public const string RulesQuestion = "id:rw.settings.rules-game.question";
    public const string RulesKeepsEffects = "id:rw.settings.rules-game.keeps-effects";
    public const string RulesKeepsState = "id:rw.settings.rules-game.keeps-state";
    public const string RulesStandings = "id:rw.settings.rules-game.standings";
    public const string RulesGoingBack = "id:rw.settings.rules-game.going-back";
    public const string RulesCopy = "id:rw.settings.rules-game.copy";
    public const string RulesChanged = "id:rw.settings.rules-game.changed";
    public const string RulesNotChanged = "id:rw.settings.rules-game.not-changed";
    public const string RulesNotSaved = "id:rw.settings.rules-game.not-saved";
    public const string RulesRefusedBattle = "id:rw.settings.rules-game.refused.battle";
    public const string RulesRefusedSaving = "id:rw.settings.rules-game.refused.saving";
    public const string Yes = "id:rw.settings.yes";
    public const string No = "id:rw.settings.no";
    public const string Language = "id:rw.settings.row.language";
    public const string Fonts = "id:rw.settings.row.fonts";
    public const string SoundCard = "id:rw.settings.row.sound-card";
    public const string Roms = "id:rw.settings.row.roms";
    public const string AudioPack = "id:rw.settings.row.audio-pack";
    public const string SoundFont = "id:rw.settings.row.soundfont";
    public const string CleanDrawing = "id:rw.settings.row.clean-drawing";
    /// <summary>The row that opens the volumes' page (decision AUDIO-2), and its value: "100% / 80%" (music, effects).</summary>
    public const string Volumes = "id:rw.settings.row.volumes";
    public const string VolumesValue = "id:rw.settings.volumes.value";
    public const string VolumesNote = "id:rw.settings.volumes.note";
    /// <summary>The volumes' page: its two rows, their notes, a level ("80%"), the note with no sound, its keys' line, its button.</summary>
    public const string Music = "id:rw.settings.volumes.music";
    public const string MusicNote = "id:rw.settings.volumes.music-note";
    public const string Effects = "id:rw.settings.volumes.effects";
    public const string EffectsNote = "id:rw.settings.volumes.effects-note";
    public const string Level = "id:rw.settings.volumes.level";
    public const string NoSoundNote = "id:rw.settings.volumes.no-sound";
    public const string PageKeys = "id:rw.settings.volumes.keys";
    public const string Back = "id:rw.settings.back";
    public const string On = "id:rw.settings.on";
    public const string Off = "id:rw.settings.off";
    public const string None = "id:rw.settings.none";
    public const string Default = "id:rw.settings.default";
    public const string Classic = "id:rw.settings.interface.classic";
    public const string Comfort = "id:rw.settings.interface.comfort";
    public const string Original = "id:rw.settings.rules.original";
    public const string Fixed = "id:rw.settings.rules.fixed";
    public const string Restored = "id:rw.settings.rules.restored";
    /// <summary>A game with switches set by hand (developer mode, loader question 7): "Custom (Fixed, 2 switches set by hand)".</summary>
    public const string Custom = "id:rw.settings.rules.custom";
    /// <summary>The same on the row "Rules for this game", whose value column is narrow at 320x200: "Custom (Fixed)"; its note says how many.</summary>
    public const string CustomRow = "id:rw.settings.rules.custom-row";
    /// <summary>The note of that row for a Custom game: "2 switches set by hand (developer mode)."</summary>
    public const string CustomNote = "id:rw.settings.rules-game.custom-note";
    public const string OriginalFonts = "id:rw.settings.fonts.original";
    public const string AsSetUp = "id:rw.settings.sound.as-set-up";
    public const string NoSound = "id:rw.settings.sound.none";

    /// <summary>The picture filter's label (display.filter's name: sharp, even ...).</summary>
    public static string Filter(string name) => "id:rw.settings.filter." + name;
}

/// <summary>
/// The settings screen's slots (the 1.2 slot kinds, design 2.2): the rows as a list, the Close button as an area. Its drawing and its
/// hit tests read the same entries, so a layout that moves one moves the other.
/// </summary>
public static class SettingsLayout
{
    /// <summary>Its id in the view catalogue, and the screen its texts are listed under.</summary>
    public const string Screen = "Settings";

    /// <summary>The page's left edge: the card window's rope frame (260 x 200) centred on the screen.</summary>
    public const int PageX = (Screen320 - PageWidth) / 2;

    public const int PageWidth = 260;

    private const int Screen320 = 320;

    /// <summary>The rows: a list from under the title, one row a setting (15 fit over the note: the 1.3 row Sound volumes made them 15).</summary>
    public static SlotLayout Rows(int count) => new(X: PageX + 12, Y: 20, Width: PageWidth - 24, Kind: SlotKinds.List, Rows: count, RowHeight: 9);

    /// <summary>The Close button, at the page's foot on the right.</summary>
    public static SlotLayout Close { get; } = new(X: PageX + PageWidth - 12 - 44, Y: 181, Width: 44, Height: 11, Kind: SlotKinds.Area);

    /// <summary>The keys' line, over the page's foot.</summary>
    public static SlotLayout KeysLine { get; } = new(X: PageX + 12, Y: 171, Width: PageWidth - 24);

    /// <summary>The note on the row chosen (when its change takes effect, what fixes it), at the page's foot on the left.</summary>
    public static SlotLayout Note { get; } = new(X: PageX + 12, Y: 156, Width: PageWidth - 24, Lines: 2);

    /// <summary>Where the values start in a row (the labels on its left).</summary>
    public const int ValueColumn = 112;

    /// <summary>A level's bar (a volume), from the value column: its width and height in a row; its percentage is drawn after it.</summary>
    public const int BarWidth = 84;

    public const int BarHeight = 7;

    /// <summary>
    /// The choice of a level whose bar is under <paramref name="x"/> (a screen column): the nearest of <paramref name="count"/> choices
    /// spread along the bar, the first at its left end; null when <paramref name="x"/> is off the bar.
    /// </summary>
    public static int? LevelAt(int x, int count)
    {
        var left = Rows(1).X!.Value + ValueColumn;
        if (count < 2 || x < left - 2 || x > left + BarWidth + 2)
        {
            return null;
        }
        return (int)Math.Round(Math.Clamp(x - left, 0, BarWidth - 1) * (count - 1) / (double)(BarWidth - 1), MidpointRounding.AwayFromZero);
    }
}

/// <summary>What the settings screen draws with: the game's fonts, the words (a language pack's when one is loaded), the card window's rope frame and the colours of its page.</summary>
/// <param name="Text">The card window's font (slot 3): the title and the rows.</param>
/// <param name="Small">The menu bar's font (slot 1): the note and the button.</param>
/// <param name="Words">A text's words by its key.</param>
/// <param name="Rope">The rope frame's four pictures (top, left, right, bottom; null: drawn without them).</param>
/// <param name="PageColors">The page's colours by index (the rope's and the parchment's, as the card pictures define them).</param>
public sealed record SettingsLook(TextPainter Text, TextPainter Small, Func<Core.GameText, string> Words,
    (Content.Formats.Graphics.IndexedImage Top, Content.Formats.Graphics.IndexedImage Left, Content.Formats.Graphics.IndexedImage Right, Content.Formats.Graphics.IndexedImage Bottom)? Rope,
    IReadOnlyDictionary<int, uint> PageColors)
{
    /// <summary>The look of the game the player runs: its fonts and words as the screens have them, the rope pictures, and the page's colours from LOADSCRN.PIC.</summary>
    public static SettingsLook Of(GameUi ui)
    {
        ArgumentNullException.ThrowIfNull(ui);
        var assets = ui.Assets;
        (Content.Formats.Graphics.IndexedImage, Content.Formats.Graphics.IndexedImage, Content.Formats.Graphics.IndexedImage, Content.Formats.Graphics.IndexedImage)? rope =
            new[] { "rpbdrtop", "rpbdrlft", "rpbdrrgt", "rpbdrbtm" }.All(assets.PictureExists)
                ? (assets.Picture("rpbdrtop").Image, assets.Picture("rpbdrlft").Image, assets.Picture("rpbdrrgt").Image, assets.Picture("rpbdrbtm").Image)
                : null;
        var colors = new Dictionary<int, uint>();
        // the card pictures all define the rope's colours (0x81..0x8E) and the parchment (0xFF) alike; the load screen's picture is one
        if (assets.PictureExists("loadscrn") && assets.Picture("loadscrn").EmbeddedPalette is { } chunk)
        {
            foreach (var i in SettingsView.PageIndices)
            {
                if (i >= chunk.StartIndex && i <= chunk.EndIndex && i < chunk.Entries.Count && chunk.Entries[i] is { } rgb)
                {
                    colors[i] = 0xFF000000u | (uint)rgb.R << 16 | (uint)rgb.G << 8 | rgb.B;
                }
            }
        }
        return new SettingsLook(ui.CardText, ui.Text, t => ui.Words(t), rope, colors);
    }
}

/// <summary>
/// The in-game settings screen (1.2, S-1; design 3.2-3.3), the first registry view: a page in the game's own style (the card window's
/// rope frame on parchment, the game's fonts) over the game's frame darkened. ↑ / ↓ choose a row, ← / → (Enter, Space) change it, a
/// click on a row changes it, Esc or the key that opened it (or Close) closes it. A change is a command (<see cref="SettingChange"/>)
/// the host carries out and writes to the settings file; the rows it shows are the host's (read again each frame).
/// </summary>
// Not in the original: the 1.2 settings screen (design note DESIGN-view-registry-and-settings, 3.2-3.3).
public sealed class SettingsView(SettingsLook look, Func<IReadOnlyList<SettingRow>> rows, Action<SettingChange> carryOut, int? closeKey = null,
    Func<SettingChange, SettingConfirmation?>? confirm = null, Action<string>? report = null) : IRegistryView
{
    // the colours of the startup palette (0..15, the same on every screen) the page's text uses
    private const byte Ink = 0;
    private const byte ValueInk = 6;
    // the chosen row: the menus' highlight colour, as the game's menus mark their chosen line (no pointer: the user's choice, 2026-11-25)
    private const byte ChosenInk = Palette.Highlight;
    private const byte FixedInk = 7;
    private const byte TitleInk = 4;
    private const byte NoteInk = 8;
    private const byte Parchment = 0xFF;

    /// <summary>The palette entries the page draws with: the startup colours, the rope's, the parchment.</summary>
    internal static readonly int[] PageIndices = [0x81, 0x82, 0x83, 0x84, 0x86, 0x8A, 0x8E, Parchment];

    private int _chosen;

    // a change waiting for the player's yes (a row of ThisGame): the change and what is asked; while it waits it takes every key and click
    private (SettingChange Change, SettingConfirmation Ask)? _asking;

    // the box's layout for those texts, made when the question is asked (the fonts are the page's)
    private QuestionLayout? _box;

    // the darkened frame under the page, made once from the frame the view opened over
    private Screen? _darkened;

    public string Id => SettingsLayout.Screen;

    /// <summary>The row chosen (0 the first).</summary>
    public int Chosen => _chosen;

    /// <summary>The question waiting for the player's answer (null: none): what a change to the game being played asks first.</summary>
    public SettingConfirmation? Asking => _asking?.Ask;

    /// <summary>The layout of the question's box (null: none is waiting): where its lines, its buttons and its edges are.</summary>
    public QuestionLayout? Question => _box;

    public ViewResult Handle(ViewInput input)
    {
        var all = rows();
        if (all.Count == 0)
        {
            return ViewResult.Close;
        }
        _chosen = Math.Clamp(_chosen, 0, all.Count - 1);
        if (_asking is { } asking)
        {
            Answer(asking, input);
            return ViewResult.Stay;
        }
        if (OpenPage(all) is { } page)
        {
            return HandlePage(page, input);
        }
        if (input.Key is { } key)
        {
            switch (key)
            {
                case Keys.Escape:
                    return ViewResult.Close;
                case Keys.Up:
                    _chosen = (_chosen + all.Count - 1) % all.Count;
                    break;
                case Keys.Down:
                    _chosen = (_chosen + 1) % all.Count;
                    break;
                case Keys.Left:
                    Change(all[_chosen], -1);
                    break;
                case Keys.Right:
                case Keys.Enter:
                case Keys.Space:
                    Change(all[_chosen], 1);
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
        var (x, y) = (input.Mouse.X, input.Mouse.Y);
        var list = SettingsLayout.Rows(all.Count);
        var row = list.RowAt(x, y);
        if (input.Click)
        {
            if (SettingsLayout.Close.Contains(x, y))
            {
                return ViewResult.Close;
            }
            if (row >= 0)
            {
                _chosen = row;
                Change(all[row], 1);
            }
        }
        else if (row >= 0 && input.Mouse != _lastPointer)
        {
            // the pointer over a row chooses it (as the card menus light the line under it)
            _chosen = row;
        }
        _lastPointer = input.Mouse;
        return ViewResult.Stay;
    }

    private MouseState _lastPointer;

    // the page open over the rows (the key of the row that opened it; null: the rows themselves), and the row chosen on it
    private string? _page;
    private int _pageChosen;

    /// <summary>The key of the row whose page is open (null: none, the screen's own rows are shown).</summary>
    public string? OpenPageKey => _page;

    /// <summary>The row chosen on the open page (0 the first).</summary>
    public int PageChosen => _pageChosen;

    // the open page's opener as the rows are now (null: no page open, or its row is gone)
    private SettingRow? OpenPage(IReadOnlyList<SettingRow> all)
    {
        if (_page is null)
        {
            return null;
        }
        if (all.FirstOrDefault(r => r.Key == _page) is { Page.Count: > 0 } opener)
        {
            return opener;
        }
        _page = null;
        return null;
    }

    // a page (the volumes): ↑ / ↓ choose a row, ← / → change it (a level stops at its ends), Esc or Enter (or Back) go back to the
    // screen's rows, the key that opened the screen closes it; a click on a level's bar sets it there, and the pointer held on the bar
    // drags it; a click on a label chooses the row
    private ViewResult HandlePage(SettingRow opener, ViewInput input)
    {
        var page = opener.Page!;
        _pageChosen = Math.Clamp(_pageChosen, 0, page.Count - 1);
        if (input.Key is { } key)
        {
            switch (key)
            {
                case Keys.Escape:
                case Keys.Enter:
                    _page = null;
                    break;
                case Keys.Up:
                    _pageChosen = (_pageChosen + page.Count - 1) % page.Count;
                    break;
                case Keys.Down:
                    _pageChosen = (_pageChosen + 1) % page.Count;
                    break;
                case Keys.Left:
                    Change(page[_pageChosen], -1);
                    break;
                case Keys.Right:
                    Change(page[_pageChosen], 1);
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
        var (x, y) = (input.Mouse.X, input.Mouse.Y);
        var row = SettingsLayout.Rows(page.Count).RowAt(x, y);
        var held = input.Mouse.Buttons.HasFlag(MouseButtons.Left);
        if (input.Click && SettingsLayout.Close.Contains(x, y))
        {
            _page = null;
        }
        else if (row >= 0 && (input.Click || (held && row == _pageChosen && input.Mouse != _lastPointer)))
        {
            _pageChosen = row;
            if (page[row] is { Level: true, CanChange: true } level && SettingsLayout.LevelAt(x, level.Choices.Count) is { } at && at != level.Current)
            {
                carryOut(new SettingChange(level.Key, level.Choices[at].Value));
            }
        }
        else if (row >= 0 && !held && input.Mouse != _lastPointer)
        {
            _pageChosen = row;
        }
        _lastPointer = input.Mouse;
        return ViewResult.Stay;
    }

    private string W(string id) => look.Words(Core.GameText.Of(id));

    private void Change(SettingRow row, int step)
    {
        // a page's opener opens its page forward (→, Enter, Space, a click); ← leaves it closed
        if (row.Page is not null)
        {
            if (step > 0)
            {
                (_page, _pageChosen) = (row.Key, 0);
            }
            return;
        }
        if (row.Stepped(step) is not { } choice)
        {
            return;
        }
        var change = new SettingChange(row.Key, choice.Value);
        if (row.Applies == SettingApplies.ThisGame && confirm?.Invoke(change) is { } ask)
        {
            _asking = (change, ask);
            _box = QuestionLayout.Of(ask.Lines, look.Text, look.Small, ask.Refused);
            if (_box.Hidden > 0)
            {
                report?.Invoke($"the settings screen's question for {change.Key} is too long for its box: {_box.Hidden} line(s) are left out (the last shown ends with an ellipsis)");
            }
            return;
        }
        carryOut(change);
    }

    private static bool In((int X, int Y, int Width, int Height) r, int x, int y) => x >= r.X && x < r.X + r.Width && y >= r.Y && y < r.Y + r.Height;

    // the player's answer to the question of a change to the game being played: Enter, Space or Y (or a click on Yes) carries it out; Esc, N
    // (or a click on No) drops it; a refusal only waits for a key or a click. The answer never closes the screen.
    private void Answer((SettingChange Change, SettingConfirmation Ask) asking, ViewInput input)
    {
        bool? yes = null;
        if (input.Key is { } key)
        {
            yes = key switch
            {
                Keys.Enter or Keys.Space => true,
                Keys.Escape => false,
                _ when key == Keys.ForCharacter('y') || key == Keys.ForCharacter('Y') => true,
                _ when key == Keys.ForCharacter('n') || key == Keys.ForCharacter('N') => false,
                _ => null,
            };
            if (asking.Ask.Refused)
            {
                yes = false;
            }
        }
        else if (input.Click)
        {
            yes = asking.Ask.Refused ? false
                : _box is { } box && In(box.Yes, input.Mouse.X, input.Mouse.Y) ? true
                : _box is { } other && In(other.No, input.Mouse.X, input.Mouse.Y) ? false
                : null;
        }
        if (yes is null)
        {
            return;
        }
        _asking = null;
        _box = null;
        if (yes == true)
        {
            carryOut(asking.Change);
        }
    }

    public void Draw(Screen screen)
    {
        ArgumentNullException.ThrowIfNull(screen);
        Darken(screen);
        foreach (var (index, color) in look.PageColors)
        {
            screen.Palette[index] = color;
        }
        if (!look.PageColors.ContainsKey(Parchment))
        {
            screen.Palette[Parchment] = 0xFFFFE7DBu;
        }
        var canvas = new Canvas(screen);
        var x0 = SettingsLayout.PageX;
        canvas.Fill(x0 + 7, 0, SettingsLayout.PageWidth - 15, Canvas.Height, Parchment);
        if (look.Rope is var (top, left, right, bottom))
        {
            // the card frame's four pictures, where the card screen draws them in its window (CardScreen.DrawFrame)
            canvas.Draw(left, x0, 0, transparent: true);
            canvas.Draw(right, x0 + 0xFC, 0, transparent: true);
            canvas.Draw(top, x0 + 7, 0, transparent: true);
            canvas.Draw(bottom, x0 + 7, 0xC2, transparent: true);
        }
        // a page open over the rows (the volumes) is drawn on the same parchment, its opener's label as its title
        var opener = OpenPage(rows());
        var title = opener?.Label ?? W(SettingsTexts.Title);
        look.Text.Draw(canvas, x0 + (SettingsLayout.PageWidth - look.Text.Measure(title)) / 2, 9, title, TitleInk);
        var all = opener?.Page ?? rows();
        ref var chosenRow = ref (opener is null ? ref _chosen : ref _pageChosen);
        chosenRow = Math.Clamp(chosenRow, 0, Math.Max(0, all.Count - 1));
        var list = SettingsLayout.Rows(all.Count);
        if (list.Rectangle is var (lx, ly, lw, _) && list.RowHeight is { } rowHeight)
        {
            for (var i = 0; i < all.Count; i++)
            {
                var row = all[i];
                var y = ly + i * rowHeight;
                var chosen = i == chosenRow;
                // the chosen row's label is always in the highlight colour (a fixed row too: its value stays grey, its note says why)
                var ink = chosen ? ChosenInk : row.FixedBy is not null ? FixedInk : Ink;
                var valueInk = row.FixedBy is not null ? FixedInk : chosen ? ChosenInk : ValueInk;
                look.Text.Draw(canvas, lx, y + 1, row.Label, ink, lx + SettingsLayout.ValueColumn - 4);
                if (row.Level)
                {
                    DrawLevel(canvas, lx + SettingsLayout.ValueColumn, y + 1, row, valueInk, lx + lw);
                    continue;
                }
                var value = row.ValueLabel;
                if (chosen && row.CanChange)
                {
                    value = "< " + value + " >";
                }
                look.Text.Draw(canvas, lx + SettingsLayout.ValueColumn, y + 1, value, valueInk, lx + lw);
            }
        }
        if (all.Count > 0)
        {
            DrawNote(canvas, all[chosenRow], W(opener is null ? SettingsTexts.Keys : SettingsTexts.PageKeys));
        }
        if (SettingsLayout.Close.Rectangle is var (cx, cy, cw, ch))
        {
            // a button framed in the rope's browns (the dark outside, the light a pixel in), as the game's boxes are framed
            canvas.Fill(cx, cy, cw, ch, Parchment);
            canvas.Outline(cx, cy, cw - 1, ch - 1, 0x86);
            canvas.Outline(cx + 1, cy + 1, cw - 3, ch - 3, 0x82);
            // on a page the button goes back to the rows
            var close = W(opener is null ? SettingsTexts.Close : SettingsTexts.Back);
            look.Small.Draw(canvas, cx + (cw - look.Small.Measure(close)) / 2, cy + (ch - look.Small.LineHeight) / 2 + 1, close, Ink);
        }
        // the question over the whole page, Close and the notes included: nothing else can be done while it waits
        if (_asking is not null && _box is { } question)
        {
            DrawQuestion(canvas, question);
        }
    }

    // the question of a change to the game being played, from its layout: a box as tall as its lines need, the question in the page's font,
    // a Yes and a No button at its foot (a refusal has its reason and nothing to answer)
    private void DrawQuestion(Canvas canvas, QuestionLayout box)
    {
        canvas.Fill(box.X, box.Y, box.Width, box.Height, Parchment);
        canvas.Outline(box.X, box.Y, box.Width - 1, box.Height - 1, 0x86);
        canvas.Outline(box.X + 1, box.Y + 1, box.Width - 3, box.Height - 3, 0x82);
        foreach (var line in box.Lines)
        {
            var font = line.Title ? look.Text : look.Small;
            font.Draw(canvas, box.X + 8, line.Y, line.Text, line.Title ? TitleInk : Ink, box.X + box.Width - 8);
        }
        if (box.HasButtons)
        {
            DrawButton(canvas, box.Yes, W(SettingsTexts.Yes));
            DrawButton(canvas, box.No, W(SettingsTexts.No));
        }
    }

    private void DrawButton(Canvas canvas, (int X, int Y, int Width, int Height) rectangle, string label)
    {
        var (x, y, w, h) = rectangle;
        canvas.Fill(x, y, w, h, Parchment);
        canvas.Outline(x, y, w - 1, h - 1, 0x86);
        canvas.Outline(x + 1, y + 1, w - 3, h - 3, 0x82);
        look.Small.Draw(canvas, x + (w - look.Small.Measure(label)) / 2, y + (h - look.Small.LineHeight) / 2 + 1, label, Ink);
    }

    // the note on the row chosen: its own (the result of the last change, or why it cannot change), when its change takes effect, or what fixes it; then the keys
    private void DrawNote(Canvas canvas, SettingRow row, string keysLine)
    {
        var note = row.Note ?? (row.FixedBy is { } by
            ? look.Words(Core.GameText.Of(SettingsTexts.FixedBy, ("by", by)))
            : W(row.Applies switch
            {
                SettingApplies.NewGames => SettingsTexts.AppliesNewGames,
                SettingApplies.NextStart => SettingsTexts.AppliesNextStart,
                SettingApplies.ThisGame => SettingsTexts.AppliesThisGame,
                _ => SettingsTexts.AppliesAtOnce,
            }));
        var layout = SettingsLayout.Note;
        var (x, y, width) = (layout.X ?? 0, layout.Y ?? 0, layout.Width ?? 0);
        var lines = Wrap(note, width).Take(layout.Lines).ToList();
        for (var i = 0; i < lines.Count; i++)
        {
            look.Small.Draw(canvas, x, y + i * (look.Small.LineHeight + 1), lines[i], NoteInk, x + width);
        }
        var keys = SettingsLayout.KeysLine;
        look.Small.Draw(canvas, keys.X ?? 0, keys.Y ?? 0, keysLine, NoteInk, (keys.X ?? 0) + (keys.Width ?? 0));
    }

    // a level (a volume): a bar framed as the page's buttons are (the rope's dark brown outside, its light brown a pixel in), filled
    // from the left as far as the level goes in the rope's middle brown, then its percentage in the value's ink
    private void DrawLevel(Canvas canvas, int x, int y, SettingRow row, byte ink, int right)
    {
        var (w, h) = (SettingsLayout.BarWidth, SettingsLayout.BarHeight);
        canvas.Fill(x, y, w, h, Parchment);
        canvas.Outline(x, y, w - 1, h - 1, 0x86);
        var count = row.Choices.Count;
        var filled = count < 2 ? 0 : (int)Math.Round((w - 4) * Math.Clamp(row.Current, 0, count - 1) / (double)(count - 1), MidpointRounding.AwayFromZero);
        if (filled > 0)
        {
            canvas.Fill(x + 2, y + 2, filled, h - 4, 0x84);
        }
        look.Text.Draw(canvas, x + w + 6, y, row.ValueLabel, ink, right);
    }

    // the small font's lines no wider than width: at spaces and hyphens, and between Chinese or Japanese characters (SettingsWrap)
    private IReadOnlyList<string> Wrap(string text, int width) => SettingsWrap.Lines(look.Small, text, width);

    /// <summary>
    /// The game's frame darkened: every colour the frame uses at a third of its light, the colours the page itself draws with (the
    /// startup colours, the rope's, the parchment) taken by the nearest darkened colour of the others, so the page's colours and the
    /// darkened frame share one palette.
    /// </summary>
    private void Darken(Screen screen)
    {
        if (_darkened is null || !SameFrame(screen))
        {
            _darkened = Darkened(screen);
        }
        _darkened.Pixels.CopyTo(screen.Pixels, 0);
        _darkened.Palette.CopyTo(screen.Palette, 0);
    }

    // the view host copies the same frame under the view each time: the darkened one is kept while it is the same
    private bool SameFrame(Screen frame) => _source is { } source && source.AsSpan().SequenceEqual(frame.Pixels) && _sourcePalette.AsSpan().SequenceEqual(frame.Palette);

    private byte[]? _source;
    private uint[] _sourcePalette = [];

    private Screen Darkened(Screen frame)
    {
        _source = (byte[])frame.Pixels.Clone();
        _sourcePalette = (uint[])frame.Palette.Clone();
        var reserved = new bool[256];
        for (var i = 0; i < 16; i++)
        {
            reserved[i] = true;
        }
        foreach (var i in PageIndices)
        {
            reserved[i] = true;
        }
        var dark = new uint[256];
        for (var i = 0; i < 256; i++)
        {
            dark[i] = Dim(frame.Palette[i]);
        }
        // a reserved colour's pixels take the free colour nearest to its darkened colour
        var map = new byte[256];
        for (var i = 0; i < 256; i++)
        {
            map[i] = (byte)i;
            if (!reserved[i])
            {
                continue;
            }
            var best = -1;
            var bestDistance = long.MaxValue;
            for (var j = 16; j < 256; j++)
            {
                if (reserved[j])
                {
                    continue;
                }
                var distance = Distance(dark[i], dark[j]);
                if (distance < bestDistance)
                {
                    (best, bestDistance) = (j, distance);
                }
            }
            map[i] = (byte)(best < 0 ? 0 : best);
        }
        var result = new Screen();
        for (var p = 0; p < frame.Pixels.Length; p++)
        {
            result.Pixels[p] = map[frame.Pixels[p]];
        }
        // the startup colours as every screen keeps them (the page's inks)
        for (var i = 0; i < 16; i++)
        {
            var c = Palette.StartupColors[i];
            result.Palette[i] = 0xFF000000u | (uint)c.R << 16 | (uint)c.G << 8 | c.B;
        }
        for (var i = 16; i < 256; i++)
        {
            result.Palette[i] = dark[i];
        }
        return result;
    }

    private static uint Dim(uint argb) =>
        0xFF000000u | (((argb >> 16) & 0xFF) / 3) << 16 | (((argb >> 8) & 0xFF) / 3) << 8 | ((argb & 0xFF) / 3);

    private static long Distance(uint a, uint b)
    {
        long dr = (int)((a >> 16) & 0xFF) - (int)((b >> 16) & 0xFF);
        long dg = (int)((a >> 8) & 0xFF) - (int)((b >> 8) & 0xFF);
        long db = (int)(a & 0xFF) - (int)(b & 0xFF);
        return (dr * dr) + (dg * dg) + (db * db);
    }
}
