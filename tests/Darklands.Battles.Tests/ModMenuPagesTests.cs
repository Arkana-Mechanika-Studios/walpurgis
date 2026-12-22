using System.Text;
using Darklands.Cards;
using Darklands.Content;
using Darklands.Core.Time;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// The mods' lines on the game's real menus, drawn and chosen on the real card screen (docs/MODS.md "Attachments"): each way in shows a
/// line and leads to the mod's card; a menu with far more lines than its window holds is shown in pages of choices, where every line,
/// the game's own too, is reached and does its own thing by mouse and by keyboard. With DARKLANDS_MENU_SHOTS set to a folder, the
/// frames are saved there as pictures (never committed: they show the game's art).
/// </summary>
public sealed class ModMenuPagesTests
{
    /// <summary>A player who reads on past the texts and, in a menu, points at what <paramref name="step"/> says and presses it.</summary>
    private sealed class Player(Func<Player, (int Key, MouseState Mouse)?> step) : IHost, IVideo, IInput, IClock
    {
        private int _key;
        private int _pumps;
        private long _now;

        public IVideo Video => this;
        public IInput Input => this;
        public IAudio Audio { get; } = new SilentAudio();
        public IClock Clock => this;
        public bool QuitRequested { get; private set; }
        public MouseState Mouse { get; private set; } = new(5, 5, MouseButtons.None);
        public bool ShiftHeld => false;
        public long Milliseconds => _now;

        public void Present(Screen screen) { }

        public void Sleep(int milliseconds) => _now += Math.Max(1, milliseconds);

        public void MovePointer(int x, int y) => Mouse = new MouseState(x, y, MouseButtons.None);

        public bool TryReadKey(out int key)
        {
            key = _key;
            _key = 0;
            return key != 0;
        }

        public void Pump()
        {
            _key = 0;
            QuitRequested = ++_pumps > 20000;
            // every other pump: a hand that lets go of the button and leaves the screen time to answer
            if (_pumps % 2 == 0 && step(this) is { } frame)
            {
                (_key, Mouse) = frame;
                return;
            }
            Mouse = Mouse with { Buttons = MouseButtons.None };
        }
    }

    /// <summary>What a run of a card came to: the next card, the menu pages seen (the option numbers on each), and the frames of them.</summary>
    private sealed record Played(int Next, List<List<int>> Pages, List<byte[]> Frames);

    // plays game card `card` at the place and hour with the mods' lines given, choosing option line `target` by mouse or by keyboard
    private static Played Play(GameFiles files, int card, int place, int hour, IReadOnlyList<AttachmentEntry> lines, Func<CardContext, int> target, bool keyboard, string? shot = null)
    {
        var world = WorldData.Load(files);
        GameUi? ui = null;
        CardScreen? screen = null;
        CardContext? context = null;
        var pages = new List<List<int>>();
        var frames = new List<byte[]>();
        // the option number the screen has at a point ("option line 7 (Plain, Enabled)", the developer's inspector), or -1
        int OptionAt(int x, int y) => screen!.Inspect(x, y).FirstOrDefault(l => l.StartsWith("option line ", StringComparison.Ordinal)) is { } said
            ? int.Parse(said.Split(' ')[2], System.Globalization.CultureInfo.InvariantCulture) : -1;
        var player = new Player(self =>
        {
            if (ui?.CommandTargets is null)
            {
                return (Keys.Enter, new MouseState(5, 5, MouseButtons.None));   // a text: read on
            }
            var points = new List<(int X, int Y)>();
            while (CardScreen.OptionPoint(points.Count) is { } point)
            {
                points.Add(point);
            }
            var numbers = points.Select(p => OptionAt(p.X, p.Y)).ToList();
            if (pages.Count == 0 || !pages[^1].SequenceEqual(numbers))
            {
                pages.Add(numbers);
                frames.Add((byte[])ui.Canvas.Screen.Pixels.Clone());
                if (shot is not null)
                {
                    Shot(ui.Canvas.Screen, $"{shot}{(pages.Count > 1 ? $"-page{pages.Count}" : "")}");
                }
            }
            // the line wanted when it is on this page, else the page's last line, which turns to the next
            var goal = numbers.IndexOf(target(context!)) is >= 0 and var at ? at : numbers.Count - 1;
            if (!keyboard)
            {
                return (0, new MouseState(points[goal].X, points[goal].Y, MouseButtons.Left));
            }
            // an item or saint line opened its box, whose lines the keys walk now: Left goes on to the menu's next line
            if (ui.CommandTargets(0) != points[0])
            {
                return (Keys.Left, self.Mouse);
            }
            return OptionAt(self.Mouse.X, self.Mouse.Y) == numbers[goal] ? (Keys.Enter, self.Mouse) : (Keys.Down, self.Mouse);
        });
        ui = new GameUi(player, new GameAssets(files)) { KeyboardCardMenus = keyboard };
        var state = NewGame.Quickstart(world, 1, () => 1);
        state.Data = world;
        state.CurrentLocation = place;
        state.Date = new GameDate((short)hour, state.Date.Day, state.Date.Month, state.Date.Year);
        if (card == 0x38)
        {
            // the monastery turns a famous and virtuous party away at night, before its menu
            state.Party.Slots.ForEach(m => m[Darklands.Core.Characters.Skill.Virtue] = 0);
        }
        screen = new CardScreen(ui, () => context!, new PartyPanel(ui.Assets));
        context = new CardContext(state, world, screen);
        context.Attachments = lines.Count == 0 ? null : new ModAttachments(lines, context).At;
        state.CurrentCard = card;
        var next = new CardRegistry().Find(card)!.Run(context);
        Assert.False(player.QuitRequested, $"card {card}: the player got nowhere");
        // thieves or a city in unrest may come first: the card then follows them
        return new Played(next > CardRegistry.LastOriginalCard ? next : state.SavedCard > CardRegistry.LastOriginalCard ? state.SavedCard : next, pages, frames);
    }

    private static void Shot(Screen screen, string name)
    {
        if (Environment.GetEnvironmentVariable("DARKLANDS_MENU_SHOTS") is not { Length: > 0 } folder)
        {
            return;
        }
        Directory.CreateDirectory(folder);
        const int Factor = 2;
        var argb = new uint[Screen.Width * Factor * Screen.Height * Factor];
        for (var i = 0; i < argb.Length; i++)
        {
            var (x, y) = (i % (Screen.Width * Factor) / Factor, i / (Screen.Width * Factor) / Factor);
            argb[i] = 0xFF000000u | screen.Palette[screen.Pixels[y * Screen.Width + x]];
        }
        Darklands.Rendering.PngCodec.Write(new Darklands.Rendering.RgbaImage(Screen.Width * Factor, Screen.Height * Factor, argb), Path.Combine(folder, name + ".png"));
    }

    /// <summary><paramref name="count"/> lines at way in <paramref name="at"/>, each to its own card from 366 on.</summary>
    private static IReadOnlyList<AttachmentEntry> Lines(string at, int count, string words = "...ask about matter {0}.")
    {
        var cards = string.Join(",", Enumerable.Range(366, count).Select(n => $$"""{ "number": {{n}}, "savesAs": 2, "pages": [ { "text": "a", "next": "previous" } ] }"""));
        var list = string.Join(",", Enumerable.Range(1, count).Select(k => $$"""{ "at": "{{at}}", "card": {{365 + k}}, "text": "{{string.Format(System.Globalization.CultureInfo.InvariantCulture, words, k)}}" }"""));
        var mod = ModFolder.Parse("x", "m", $$"""{ "cards": [ {{cards}} ], "attachments": [ {{list}} ] }""");
        Assert.Empty(mod.Problems);
        return mod.Attachments;
    }

    /// <summary>A place where the game shows the way in: one with that arrival card, else a city (Thorn).</summary>
    private static int PlaceOf(GameFiles files, WayIn way) =>
        WorldData.Load(files).CreateLocations().FirstOrDefault(l => l.Index >= Darklands.Core.World.Location.CityCount && l.ArrivalCard == way.DayCard)?.Index ?? 3;

    // the number of the first mod's line on the menu shown
    private static int FirstAdded(CardContext c) => c.AttachedFrom;

    public static TheoryData<string, int, int> Menus()
    {
        var data = new TheoryData<string, int, int>();
        foreach (var way in WayIn.All)
        {
            data.Add(way.Name, way.DayCard, 12);
            if (way.Hours != WayHours.DayOnly)
            {
                data.Add(way.Name, way.NightCard ?? way.DayCard, 23);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Menus))]
    public void EachWaysRealMenuShowsTheLineAndItLeadsToTheModsCard(string at, int card, int hour)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var place = PlaceOf(files, WayIn.Named(at)!);
        foreach (var keyboard in new[] { false, true })
        {
            var played = Play(files, card, place, hour, Lines(at, 1, "...ask for the clockmaker's shop, matter {0}."), FirstAdded, keyboard, keyboard ? null : $"menu-{at}-{(hour == 12 ? "day" : "night")}");
            Assert.Equal(366, played.Next);
            // one line more never needs a second page of choices
            Assert.Single(played.Pages);
        }
    }

    [Theory]
    [InlineData("sideStreet", 0x09, false)]
    [InlineData("sideStreet", 0x09, true)]
    [InlineData("slums", 0x23, false)]
    [InlineData("slums", 0x23, true)]
    public void EveryLineOfAnOverfullMenuIsReachedAndLeadsWhereItSays(string at, int card, bool keyboard)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        const int Count = 30;
        var lines = Lines(at, Count);
        for (var k = 0; k < Count; k++)
        {
            var wanted = k;
            var played = Play(files, card, 3, 12, lines, c => FirstAdded(c) + wanted, keyboard, k == Count - 1 && !keyboard ? $"overfull-{at}" : null);
            Assert.Equal(366 + k, played.Next);
            if (k == Count - 1)
            {
                Assert.True(played.Pages.Count >= 2, "one page only");
                // each line once and in order, the last line of every page the one that turns it
                var turn = played.Pages[0][^1];
                Assert.All(played.Pages, p => Assert.Equal(turn, p[^1]));
                var all = played.Pages.SelectMany(p => p[..^1]).ToList();
                Assert.Equal(all.Order().Distinct(), all);
                Assert.Equal(Count, all.Count(n => n >= turn - Count));
            }
        }
    }

    [Fact]
    public void TheLastPageTurnsBackToTheGamesOwnChoicesWhichDoTheirOwnThing()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        foreach (var keyboard in new[] { false, true })
        {
            // once round every page: the game's first line, the main street, taken only when it is seen again
            var turns = 0;
            var played = Play(files, 0x09, 3, 12, Lines("sideStreet", 30), c =>
            {
                turns++;
                return turns > 60 ? 0 : -1;
            }, keyboard);
            Assert.Equal(0x06, played.Next);
            Assert.True(played.Pages.Count > 2);
            Assert.Contains(played.Pages.Skip(1), p => p[0] == 0);
        }
    }

    [Fact]
    public void AMenuWithoutAModsLineIsDrawnAndPlayedAsBefore()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        // no mod, and a mod whose line does not hold: the same choices, all on the menu's one page
        var none = ModFolder.Parse("x", "m", """
            { "cards": [ { "number": 366, "savesAs": 9, "pages": [ { "text": "a", "next": "previous" } ] } ],
              "attachments": [ { "at": "sideStreet", "card": 366, "text": "...a", "if": "fame < 0" } ] }
            """).Attachments;
        var plain = Play(files, 0x09, 3, 12, [], _ => 0, false);
        var held = Play(files, 0x09, 3, 12, none, _ => 0, false);
        Assert.Equal(plain.Next, held.Next);
        Assert.Equal(plain.Pages, held.Pages);
        Assert.Equal(plain.Frames, held.Frames);
    }

    [Fact]
    public void TheLinesAreCutIntoPagesInOrderAndNoneIsLost()
    {
        // made-up lines of ten codes each, a page of at most 45: three lines and the one that turns it
        int[] Line(char c) => [CardTextLayout.PlainOption, .. Enumerable.Repeat((int)c, 8), '\n'];
        int[] turn = [CardTextLayout.PlainOption, 'm'];
        int[] lines = [.. "abcdefgh".SelectMany(Line)];
        var pages = MenuPages.Of(lines, turn, (codes, _) => codes.Length <= 45)!;
        Assert.Equal([(0, 4), (4, 4)], pages.Select(p => (p.First, p.Count)));
        Assert.Equal(lines, pages.SelectMany(p => p.Codes[..^turn.Length]));
        Assert.All(pages, p => Assert.Equal(turn, p.Codes[^turn.Length..]));
        // a line taller than a page still gets one of its own
        Assert.Equal([1, 1, 1], MenuPages.Of([.. "abc".SelectMany(Line)], turn, (codes, _) => codes.Length <= 5)!.Select(p => p.Count));
        Assert.Null(MenuPages.Of(lines, turn, (_, _) => true));
    }
}
