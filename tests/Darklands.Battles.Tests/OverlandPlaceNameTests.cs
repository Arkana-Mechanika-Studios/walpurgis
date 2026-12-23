using Darklands.Cards;
using Darklands.Content;
using Darklands.Content.Formats.Graphics;
using Darklands.Content.Formats.Maps;
using Darklands.Core;
using Darklands.Core.World;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Battles.Tests;

/// <summary>
/// The name of a mod's new place on the travel map (docs/MODS.md "New places"): below the place's icon and centred on it in every frame of a
/// walk, at the original's cells and a pack's bigger ones, for icons of any size, inside the map's area at its edges and over the
/// party's marker; gone with the icon. With DARKLANDS_NAME_SHOTS set to a folder The Grey Keep's pictures are saved there, with DARKLANDS_NAME_PACK
/// (a picture pack's folder) also as the window shows them with that pack.
/// </summary>
public sealed class OverlandPlaceNameTests
{
    private const int Left = TileGeometry.AreaX, Top = TileGeometry.AreaY, Right = Left + TileGeometry.AreaWidth, Bottom = Top + TileGeometry.AreaHeight;

    // open land where the walks start: the kind NewPlaceScreenTests walks on, far from the game's places
    private static readonly Lazy<(int Column, int Row)?> Land = new(() =>
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var squares = MapSquares.For(GameData.For(files));
        return squares.FitSquares(squares.MainLand).First(s => s.Row > 600 && s.Column is > 60 and < 200
            && Enumerable.Range(-3, 10).All(c => Enumerable.Range(-6, 13).All(r => squares.KindOf(s.Column + c, s.Row + r) == SquareKind.Land)));
    });

    private static TileGeometry Geometry(bool bigger) => bigger ? TileGeometry.Create(32, 24, null, null, null, out _)! : TileGeometry.Original;

    /// <summary>Gives the screen one key a frame after a few, and keeps every screen shown, with what drew each pixel.</summary>
    private sealed class Watcher(int[] keys, bool asksCoordinates) : IHost, IVideo, IInput, IClock
    {
        private const int Lead = 12;
        private int _frame;
        private int? _key;
        private long _now;

        public List<Screen> Film { get; } = [];
        public IVideo Video => this;
        public IInput Input => this;
        public IAudio Audio { get; } = new SilentAudio();
        public IClock Clock => this;
        public bool QuitRequested { get; private set; }
        // the right button with Shift held shows the coordinates
        public MouseState Mouse => new(5, 5, asksCoordinates ? MouseButtons.Right : MouseButtons.None);
        public bool ShiftHeld => asksCoordinates;
        public long Milliseconds => _now;

        public void Present(Screen screen)
        {
            var copy = new Screen();
            screen.Pixels.CopyTo(copy.Pixels, 0);
            screen.Palette.CopyTo(copy.Palette, 0);
            screen.CopyOwnershipTo(copy);
            Film.Add(copy);
        }

        public void Sleep(int milliseconds) => _now += Math.Max(1, milliseconds);

        public bool TryReadKey(out int key)
        {
            key = _key ?? 0;
            var got = _key is not null;
            _key = null;
            return got;
        }

        public bool TryReadKeyTransition(out int scanCode, out bool released)
        {
            (scanCode, released) = (0, false);
            return false;
        }

        public void Pump()
        {
            var at = _frame++ - Lead;
            if (at >= keys.Length)
            {
                QuitRequested = true;
            }
            else if (at >= 0)
            {
                _key = keys[at];
            }
        }
    }

    // the screens of a visit of the map from a square, with the mod played (null: none)
    private static (List<Screen> Film, GameState State, GameUi Ui) Visit(ModSet? mods, (int Column, int Row) from, int[] keys, bool bigger, Action<GameState>? before = null, bool asksCoordinates = false)
    {
        var files = GameFolder.Files!;
        var world = GameData.With(files, mods?.Records ?? []).World;
        var host = new Watcher(keys, asksCoordinates);
        var ui = new GameUi(host, new GameAssets(files)) { MapGeometry = Geometry(bigger) };
        var state = NewGame.Quickstart(world, 1, () => 1);
        state.Data = world;
        state.Date = state.Date with { Month = 5, Hour = 9 };
        before?.Invoke(state);
        new GameScenario { Card = CardDispatcher.OverlandMap, MapSquare = [from.Column, from.Row] }.Apply(state);
        if (mods is not null)
        {
            ui.MapPictures = new MapPictures(mods.MapPictures);
        }
        var context = new CardContext(state, world, null!);
        var map = new WorldMap(WorldMapData.Decode(files.Read("DARKLAND.MAP")), state.Locations);
        try
        {
            new OverlandScreen(ui, new PartyPanel(ui.Assets), map) { RefreshNewPlaces = mods is null ? null : () => ModNewPlaces.Refresh(context) }.Travel(state);
        }
        catch (QuitGameException)
        {
        }
        return (host.Film, state, ui);
    }

    // a mod whose only place is drawn as a plain block of a size, which can be found on the screen
    private sealed class Block : IDisposable
    {
        private readonly string _folder = Directory.CreateTempSubdirectory("dl-place-name").FullName;

        public Block(int width, int height)
        {
            ModPictures.ReadImage = path => PngCodec.Read(path) is var i ? (i.Width, i.Height, i.Argb) : default;
            Directory.CreateDirectory(Path.Combine(_folder, "pictures"));
            PngCodec.Write(new RgbaImage(width, height, [.. Enumerable.Repeat(0xFF9030A0u, width * height)]), Path.Combine(_folder, "pictures", "block.png"));
        }

        public ModSet Mod((int Column, int Row) at, string name, int notice = 20)
        {
            var id = Path.GetFileName(_folder);
            return ModSet.Load([new ModManifest(_folder, id, $$"""
                { "version": "1.0", "places": { "mill": { "name": "{{name}}", "kind": "castle", "at": [{{at.Column}}, {{at.Row}}], "notice": {{notice}}, "icon": "mod:{{id}}/pictures/block.png" } } }
                """, null)], game: GameData.For(GameFolder.Files!));
        }

        public void Dispose() => Directory.Delete(_folder, recursive: true);
    }

    private readonly record struct Box(int X, int Y, int Right, int Bottom)
    {
        public static Box? Of(IEnumerable<int> pixels)
        {
            var all = pixels.Select(i => (X: i % Screen.Width, Y: i / Screen.Width)).ToList();
            return all.Count == 0 ? null : new Box(all.Min(p => p.X), all.Min(p => p.Y), all.Max(p => p.X) + 1, all.Max(p => p.Y) + 1);
        }
    }

    // where the name is: the pixels that differ from the same visit without a name
    private static List<int> Name(Screen with, Screen without) => [.. Enumerable.Range(0, with.Pixels.Length).Where(i => with.Pixels[i] != without.Pixels[i])];

    private static Box? Icon(Screen without) => Box.Of(Enumerable.Range(0, without.Owners.Length).Where(i => MapIcons.IsOwn(without.Owners[i])));

    /// <summary>The rule alone, at every side of the area.</summary>
    [Fact]
    public void TheNameStaysInsideTheArea()
    {
        // in the middle: below, centred
        Assert.Equal((180, 113), OverlandPlaceName.Corner((190, 100, 16, 12), 36, 8));
        // at the sides: moved in
        Assert.Equal((Left, 113), OverlandPlaceName.Corner((Left - 4, 100, 16, 12), 36, 8));
        Assert.Equal((Right - 36, 113), OverlandPlaceName.Corner((Right - 6, 100, 16, 12), 36, 8));
        // at the bottom: the last place where it fits below, then above
        Assert.Equal((180, Bottom - 8), OverlandPlaceName.Corner((190, Bottom - 21, 16, 12), 36, 8));
        Assert.Equal((180, Bottom - 20 - 9), OverlandPlaceName.Corner((190, Bottom - 20, 16, 12), 36, 8));
        // half under the header: still below it
        Assert.Equal((180, Top + 7), OverlandPlaceName.Corner((190, Top - 6, 16, 12), 36, 8));
        // out of sight, by one pixel at each side
        foreach (var icon in new[] { (Left - 16, 100, 16, 12), (Right, 100, 16, 12), (190, Top - 12, 16, 12), (190, Bottom, 16, 12) })
        {
            Assert.Null(OverlandPlaceName.Corner(icon, 36, 8));
        }
        // wider than the area: its beginning is kept
        Assert.Equal(Left, OverlandPlaceName.Corner((190, 100, 16, 12), 400, 8)!.Value.X);
    }

    /// <summary>
    /// A walk past the place, the map scrolling under it: in every frame the name is below the icon as it is drawn there, whatever its size, and
    /// whole over the party's marker.
    /// </summary>
    [Theory]
    [InlineData(false, 16, 12)]
    [InlineData(false, 8, 6)]
    [InlineData(false, 64, 32)]
    [InlineData(true, 16, 12)]
    [InlineData(true, 64, 48)]
    [InlineData(true, 40, 60)]
    public void TheNameFollowsTheIcon(bool bigger, int width, int height)
    {
        if (Land.Value is not { } land)
        {
            return;
        }
        using var block = new Block(width, height);
        (int Column, int Row) place = (land.Column + 3, land.Row), from = (land.Column, land.Row + 3);
        int[] keys = [.. Enumerable.Repeat(Keys.Right, 700), .. Enumerable.Repeat(Keys.Down, 300)];
        var (with, state, _) = Visit(block.Mod(place, "Old Mill"), from, keys, bigger);
        var (without, plain, _) = Visit(block.Mod(place, "Old Mill", notice: 0), from, keys, bigger);
        Assert.Equal(without.Count, with.Count);
        Assert.Equal(plain.MapPosition, state.MapPosition);
        Assert.Equal(plain.Random.NextRaw(), state.Random.NextRaw());
        // the block's own size on the map, where nothing covers it
        var size = MapPicture.SizeOn(Geometry(bigger), width, height);
        var (corners, sizes) = (new HashSet<(int, int)>(), new HashSet<(int, int)>());
        for (var i = 0; i < with.Count; i++)
        {
            var name = Box.Of(Name(with[i], without[i]));
            if (Icon(without[i]) is not { } icon || (icon.Right - icon.X, icon.Bottom - icon.Y) != size || name is not { } n || icon.Bottom > Bottom - 16)
            {
                continue;
            }
            // the letters' own empty lines and the space after the last one aside
            Assert.InRange(n.Y - icon.Bottom, 1, 3);
            if (n.X > Left + 2 && n.Right < Right - 2)
            {
                Assert.InRange(n.X + n.Right - icon.X - icon.Right, -3, 3);
            }
            corners.Add((icon.X, icon.Y));
            sizes.Add((n.Right - n.X, n.Bottom - n.Y));
        }
        Assert.True(corners.Count > 1, "the map never scrolled");
        // one and the same whole name wherever the party stood, over its marker too
        Assert.True(sizes.Count <= 3, string.Join(" ", sizes));
    }

    /// <summary>The party at every distance from the place, so that the icon is at each side of the view and out of it: the name is inside the map's area or not there.</summary>
    [Theory]
    [InlineData(false, "Old Mill")]
    [InlineData(true, "Old Mill")]
    [InlineData(false, "Wolfgangshausen Mark")]
    [InlineData(true, "Wolfgangshausen Mark")]
    public void AtTheEdgesTheNameIsWholeOrAbsent(bool bigger, string words)
    {
        if (Land.Value is not { } land)
        {
            return;
        }
        using var block = new Block(16, 12);
        var place = (land.Column + 3, land.Row);
        var (named, bare) = (block.Mod(place, words), block.Mod(place, words, notice: 0));
        var seen = new HashSet<string>();
        var whole = 0;
        // the party right and left of the place, then above and below it, then in the four corners
        var (side, foot) = bigger ? (6, 16) : (11, 28);
        (int Across, int Down)[] ways = [.. Enumerable.Range(-side, 2 * side + 1).Select(a => (a, 0)), .. Enumerable.Range(-foot, 2 * foot + 1).Select(d => (0, d)),
            .. new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) }.SelectMany(c => Enumerable.Range(1, 4).Select(back => (c.Item1 * (side - back), c.Item2 * (foot - 2 * back))))];
        foreach (var (across, down) in ways)
        {
            var from = (place.Item1 + across, place.Item2 + down);
            var (with, without) = (Visit(named, from, [], bigger).Film[0], Visit(bare, from, [], bigger).Film[0]);
            var pixels = Name(with, without);
            if (Icon(without) is not { } icon)
            {
                Assert.True(pixels.Count == 0, $"{across}, {down}: a name without its icon");
                seen.Add("none");
                continue;
            }
            var n = Box.Of(pixels)!.Value;
            Assert.True(n.X >= Left && n.Right <= Right && n.Y >= Top && n.Bottom <= Bottom, $"{across}, {down}: {n}");
            Assert.True(n.Y >= icon.Bottom + 1 || n.Bottom <= icon.Y - 1, $"{across}, {down}: {n} over {icon}");
            seen.Add(n.Y >= icon.Bottom ? "below" : "above");
            if (n.X > Left + 4 && n.Right < Right - 4)
            {
                whole = Math.Max(whole, n.Right - n.X);
            }
            else
            {
                // moved in from a side, no letter of it is lost
                seen.Add(n.X <= Left + 4 ? "left" : "right");
                Assert.True(whole == 0 || Math.Abs(n.Right - n.X - whole) <= 3, $"{across}, {down}: {n}, {whole} wide elsewhere");
            }
        }
        Assert.Superset(new HashSet<string> { "none", "below", "above", "left", "right" }, seen);
    }

    /// <summary>Of two places near each other the nearest is named, at its own icon; the one named changes as the party walks from one to the other.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OfTwoPlacesTheNearestIsNamedAtItsOwnIcon(bool bigger)
    {
        if (Land.Value is not { } land)
        {
            return;
        }
        ModSet Two(int notice) => ModSet.Load([new ModManifest("x", "m", $$"""
            { "version": "1.0", "places": {
              "a": { "name": "Mill", "kind": "castle", "at": [{{land.Column}}, {{land.Row}}], "notice": {{notice}} },
              "b": { "name": "Wolf Den", "kind": "cave", "at": [{{land.Column + 5}}, {{land.Row}}], "notice": {{notice}} } } }
            """, null)], game: GameData.For(GameFolder.Files!));
        Box At(int across)
        {
            var from = (land.Column + across, land.Row + 4);
            return Box.Of(Name(Visit(Two(10), from, [], bigger).Film[0], Visit(Two(0), from, [], bigger).Film[0]))!.Value;
        }
        var (mill, den) = (At(1), At(4));
        // each seen from its own side, two squares nearer to one than to the other; the longer name is the den's
        Assert.True(den.Right - den.X > mill.Right - mill.X);
        var cell = Geometry(bigger).CellWidth;
        // from 1 the mill is a square to the left of the party, from 4 the den is one to the right: the names are as far apart as that
        Assert.InRange(den.X + den.Right - mill.X - mill.Right, 2 * cell - 6, 10 * cell + 6);
    }

    /// <summary>The letters have black all round them, so that they read on summer's green and on winter's snow.</summary>
    [Theory]
    [InlineData(5, false)]
    [InlineData(5, true)]
    [InlineData(0, false)]
    [InlineData(0, true)]
    public void TheLettersHaveADarkOutlineAllRound(int month, bool bigger)
    {
        if (Land.Value is not { } land)
        {
            return;
        }
        using var block = new Block(16, 12);
        void Season(GameState state) => state.Date = state.Date with { Month = (short)month };
        var (from, place) = ((land.Column, land.Row), (land.Column + 2, land.Row));
        var named = Visit(block.Mod(place, "Old Mill"), from, [], bigger, Season).Film[0];
        var bare = Visit(block.Mod(place, "Old Mill", notice: 0), from, [], bigger, Season).Film[0];
        var letters = Name(named, bare).Where(i => named.Pixels[i] == Palette.White).ToList();
        Assert.True(letters.Count > 40, $"{letters.Count} pixels of letters");
        foreach (var i in letters)
        {
            for (var n = 0; n < 9; n++)
            {
                Assert.True(named.Pixels[i + (n / 3 - 1) * Screen.Width + n % 3 - 1] is 0 or Palette.White, $"beside {i % Screen.Width}, {i / Screen.Width}");
            }
        }
    }

    /// <summary>The coordinates of the right button with Shift keep their place and go before a name: while they show, no place is named.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheCoordinatesGoBeforeTheName(bool bigger)
    {
        if (Land.Value is not { } land)
        {
            return;
        }
        using var block = new Block(16, 12);
        var (from, place) = ((land.Column, land.Row), (land.Column + 2, land.Row));
        // the last screen of a short walk
        Screen Last(int notice, bool asks) => Visit(block.Mod(place, "Old Mill", notice), from, [.. Enumerable.Repeat(Keys.Down, 5)], bigger, asksCoordinates: asks).Film[^1];
        var (silent, named) = (Last(0, false), Last(20, false));
        Assert.NotEmpty(Name(named, silent));
        var (silentAsked, namedAsked) = (Last(0, true), Last(20, true));
        // the coordinates, at the top of the map from column 0x58 on, and nothing else
        var coordinates = Box.Of(Name(silentAsked, silent))!.Value;
        Assert.True(coordinates.X >= 0x58 && coordinates.Y >= 0x1F && coordinates.Bottom <= 0x1F + 10, $"{coordinates}");
        Assert.Empty(Name(namedAsked, silentAsked));
    }

    /// <summary>Without a mod, and with one whose place is far away, every frame is the game's own, and no random number is drawn.</summary>
    [Fact]
    public void TheGameWithoutAModIsUntouched()
    {
        if (Land.Value is not { } land)
        {
            return;
        }
        using var block = new Block(16, 12);
        int[] keys = [.. Enumerable.Repeat(Keys.Right, 200)];
        foreach (var bigger in new[] { false, true })
        {
            var (plain, state, _) = Visit(null, land, keys, bigger);
            var (far, other, _) = Visit(block.Mod((land.Column + 60, land.Row), "Old Mill"), land, keys, bigger);
            Assert.Equal(plain.Count, far.Count);
            Assert.All(Enumerable.Range(0, plain.Count), i => Assert.True(plain[i].Pixels.AsSpan().SequenceEqual(far[i].Pixels), $"picture {i}"));
            Assert.Equal(state.Random.NextRaw(), other.Random.NextRaw());
        }
    }

    /// <summary>
    /// The Grey Keep, the sample mod: as it is, it asks for no name and none shows; with a name asked for, the keep and its ruin, in the middle of
    /// the view, in winter and at its four edges, for the eye.
    /// </summary>
    [Fact]
    public void TheGreyKeepIsNamedOnlyWhenAsked()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        ModPictures.ReadImage = path => PngCodec.Read(path) is var i ? (i.Width, i.Height, i.Argb) : default;
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "Darklands.slnx")))
        {
            root = Path.GetDirectoryName(root)!;
        }
        var (shipped, silent, mod) = (Keep(null), Keep(0), Keep(ModPlaceEntry.UsualNotice));
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_NAME_SHOTS");
        var pack = Environment.GetEnvironmentVariable("DARKLANDS_NAME_PACK");
        const int column = 107, row = 787;
        foreach (var fallen in new[] { false, true })
        {
            void Story(GameState state)
            {
                var own = ModStates.Of(state, "grey-keep");
                own.Quests["keep"] = new ModQuest { Status = QuestStatus.Active };
                own.Game["keepFallen"] = fallen ? 1 : 0;
            }
            foreach (var bigger in new[] { false, true })
            {
                // within the three squares from which the place is named
                foreach (var (words, across, down) in new[] { ("middle", -2, 0), ("beside", -1, 0), ("just-below", 0, 2), ("just-above", 0, -3) })
                {
                    var (film, _, ui) = Visit(mod, (column + across, row + down), [], bigger, Story);
                    var (asIs, _, asIsUi) = Visit(shipped, (column + across, row + down), [], bigger, Story);
                    Assert.Empty(Name(asIs[0], Visit(silent, (column + across, row + down), [], bigger, Story).Film[0]));
                    Assert.NotEmpty(Name(film[0], asIs[0]));
                    Save(film[0], ui, $"{(fallen ? "ruin" : "keep")}-{words}{(bigger ? "-bigger" : "")}", bigger);
                    if (words == "middle")
                    {
                        Save(asIs[0], asIsUi, $"{(fallen ? "ruin" : "keep")}-as-shipped{(bigger ? "-bigger" : "")}", bigger);
                    }
                }
                // on snow
                var (snow, _, snowUi) = Visit(mod, (column - 2, row), [], bigger, state =>
                {
                    Story(state);
                    state.Date = state.Date with { Month = 0 };
                });
                Save(snow[0], snowUi, $"{(fallen ? "ruin" : "keep")}-winter{(bigger ? "-bigger" : "")}", bigger);
            }
        }
        // the four edges: the same place with a notice as wide as the view
        foreach (var bigger in new[] { false, true })
        {
            var far = Keep(ModPlaceEntry.MaxNotice);
            foreach (var (words, across, down) in bigger
                ? new[] { ("left", 4, 0), ("right", -4, 0), ("top", 0, 9), ("bottom", 0, -11) }
                : [("left", 8, 0), ("right", -8, 0), ("top", 0, 16), ("bottom", 0, -28)])
            {
                var (film, _, ui) = Visit(far, (column + across, row + down), [], bigger, state =>
                {
                    ModStates.Of(state, "grey-keep").Quests["keep"] = new ModQuest { Status = QuestStatus.Active };
                });
                Save(film[0], ui, $"keep-edge-{words}{(bigger ? "-bigger" : "")}", bigger);
            }
        }

        // the mod with a notice for each of its places, or as it is (null)
        ModSet Keep(int? notice)
        {
            var folder = ModFolders.Read(Path.Combine(root, "docs", "mods", "grey-keep"));
            var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(root, "docs", "mods", "grey-keep", "mod.json")))!;
            foreach (var (_, place) in json["places"]!.AsObject())
            {
                Assert.False(place!.AsObject().ContainsKey("notice"));
                if (notice is { } squares)
                {
                    place["notice"] = squares;
                }
            }
            return ModSet.Load([new ModManifest(folder.Folder, folder.Id, json.ToJsonString(), null)], game: GameData.For(GameFolder.Files!));
        }

        void Save(Screen screen, GameUi ui, string name, bool bigger)
        {
            if (shots is not { Length: > 0 })
            {
                return;
            }
            Directory.CreateDirectory(shots);
            var look = bigger && pack is { Length: > 0 } ? HdPack.Load(pack) : HdPack.Empty;
            var frame = new HdRenderer(look.WithLayer(ui.FullModPictures)).Render(screen, new DisplayRectangle(0, 0, 1280, 800));
            PngCodec.Write(FrameCompositor.Compose(frame, 1280, 800), Path.Combine(shots, name + ".png"));
        }
    }
}
