using System.Diagnostics;
using System.Security.Cryptography;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Core;
using Darklands.Core.Time;
using Darklands.Core.World;
using Darklands.Platform;
using Darklands.Platform.Recording;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Presentation.Recording;
using Darklands.Rendering;
using Darklands.Simulation;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Battles.Tests;

/// <summary>
/// A map's own tiles while the game is played: they are only seen. The same keys give the same travel with them, without them and with
/// others, to the game at the end, and a recording made with one set plays with another; and the land changes with the day on which a season
/// begins. The land and all tiles are made up here.
/// </summary>
[Collection(MapPixels.Alone)]
public sealed class MapTilesetPlayTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private const string Map = "f-six:land";

    private const int QuickstartKey = 0x1071;

    /// <summary>A frame of the host: the keys it gives.</summary>
    private sealed class ScriptHost(IReadOnlyList<int[]> frames, Action<Screen>? present = null, Action? atEnd = null) : IHost, IVideo, IInput, IClock
    {
        private readonly Queue<int> _keys = new();
        private int _next;
        private long _now;

        public IVideo Video => this;
        public IInput Input => this;
        public IClock Clock => this;
        public IAudio Audio { get; } = new SilentAudio();
        public bool ShiftHeld => false;
        public void Present(Screen screen) => present?.Invoke(screen);
        public MouseState Mouse => new(5, 5, MouseButtons.None);
        public bool TryReadKey(out int key) => _keys.TryDequeue(out key);
        public bool TryReadKeyTransition(out int scanCode, out bool released)
        {
            (scanCode, released) = (0, false);
            return false;
        }

        public long Milliseconds => _now;
        public void Sleep(int milliseconds) => _now += Math.Max(1, milliseconds);
        public bool QuitRequested { get; private set; }

        public void Pump()
        {
            if (_next >= frames.Count)
            {
                if (!QuitRequested)
                {
                    atEnd?.Invoke();
                }
                QuitRequested = true;
                return;
            }
            foreach (var key in frames[_next++])
            {
                _keys.Enqueue(key);
            }
        }
    }

    private static IEnumerable<int[]> Times(int count, params int[] keys) => Enumerable.Range(0, count).Select(_ => keys);

    // about the land, across the view's thresholds
    private static List<int[]> Walk() =>
    [
        .. Times(30), .. Times(90, Keys.Right), .. Times(160, Keys.Down), .. Times(120, Keys.Left), .. Times(60, Keys.PageDown), .. Times(160, Keys.Up), .. Times(60, Keys.Right),
    ];

    // the mod of the small land with a set of tiles: every kind, every picture, one plain colour each, and others for the winter
    private static string Mod(int shade, bool turning = false)
    {
        ModPictures.ReadImage = path => PngCodec.Read(path) is var i ? (i.Width, i.Height, i.Argb) : default;
        return SmallMapOnAMapTests.WriteMod(60, 90, intoTheMap: world =>
        {
            var json = Path.Combine(world, "world.json");
            File.WriteAllText(json, File.ReadAllText(json).Replace("\"map\": \"land.txt\"", "\"map\": \"land.txt\", \"tiles\": \"tiles\"", StringComparison.Ordinal));
            var pics = Directory.CreateDirectory(Path.Combine(world, "tiles", "PICS")).FullName;
            foreach (var (season, more) in turning ? [("", 0)] : new[] { ("", 0), (".winter", 90) })
            {
                foreach (var sheet in new[] { "MAPICONS", "MAPICON2" })
                {
                    var image = new RgbaImage(256, 192, [.. Enumerable.Range(0, 256 * 192).Select(i =>
                        0xFF000000u | (uint)((i / 256 / 12 * 16 + shade + more) % 256) << 16 | (uint)(i % 256 / 16 * 16) << 8 | (uint)((shade * 3 + more) % 256))]);
                    PngCodec.Write(image, Path.Combine(pics, $"{sheet}.PIC{season}.png"));
                }
            }
            if (turning)
            {
                File.WriteAllText(Path.Combine(world, "tiles", "pack.json"), """{ "map": { "seasons": "palette" } }""");
            }
        });
    }

    private static ModSet Set(GameFiles files, string folder)
    {
        var set = ModSet.Load([ModFolders.Read(folder)], game: GameData.For(files));
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        return set;
    }

    private sealed record Travelled(List<string> Trace, List<string> Passes, string Final, HashSet<string> Seen, List<byte[]> Frames);

    // the map screen on the mod's land from the first city on
    private static Travelled Travel(GameFiles files, string folder, TileGeometry geometry, GameDate from, bool withTiles, List<int[]> frames)
    {
        var set = Set(files, folder);
        var home = WorldData.Load(files);
        var state = NewGame.Quickstart(home, 3, () => 1);
        state.Data = home;
        var world = GameData.With(files, set.Records).MapWorld(Map)!;
        MapStart.Put(state, world, 0);
        state.Date = from;
        var travelled = new Travelled([], [], "", [], []);
        var ui = new GameUi(new ScriptHost(frames, screen =>
        {
            foreach (var item in screen.MapLayer?.Items ?? [])
            {
                if (MapIcons.IsOfMap(item.Owner))
                {
                    travelled.Seen.Add(ScreenOwners.NameOf(item.Owner)!);
                }
            }
            travelled.Frames.Add(SHA256.HashData(screen.Pixels));
        }), new GameAssets(files)) { MapGeometry = geometry, MapTilesets = withTiles ? new MapTilesets(set.MapTiles, line => Assert.Fail(line)) : MapTilesets.None };
        var map = new WorldMap(Content.Formats.Maps.WorldMapData.Decode(Assert.Single(set.Played[0].Maps).Terrain.ToMapFile()), state.Locations);
        ui.MapTrace = travelled.Trace.Add;
        ui.MapPassHook = read =>
        {
            if (read)
            {
                var bytes = Enumerable.Range(0, CellBuffer.Rows * CellBuffer.Columns + CellBuffer.After).Select(i => (byte)map.Buffer[i]).ToArray();
                travelled.Passes.Add($"{state.MapPosition.X},{state.MapPosition.Y} {state.Date} {Convert.ToHexString(SHA256.HashData(bytes))[..16]}");
            }
        };
        try
        {
            // (whatever it meets on the way, or a town it comes to, is written down, and it goes on from the middle of the land)
            var screen = new OverlandScreen(ui, new PartyPanel(ui.Assets), map);
            for (var i = 0; i < 100; i++)
            {
                travelled.Trace.Add($"card {screen.Travel(state)}");
                state.MapPosition = new MapPosition(30, 50);
            }
        }
        catch (QuitGameException)
        {
        }
        var (sav, _) = Persistence.OriginalSaves.Write(state, "Darklands", staysInMemory: true);
        return travelled with { Final = Convert.ToHexString(SHA256.HashData(sav)) + " " + state.Random.Below(1_000_000) };
    }

    /// <summary>
    /// The same keys with the tiles, without them and with others: every step, every cell the steps read, and the game at the end.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTilesAreOnlySeen(bool bigger)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var geometry = bigger ? TileGeometry.Create(32, 24, null, null, null, out _)! : TileGeometry.Original;
        // from the last evening of November: the winter begins on the way
        var from = new GameDate(20, 30, 10, 1402);
        var (one, other) = (Mod(20), Mod(130, turning: true));
        var without = Travel(files, one, geometry, from, withTiles: false, Walk());
        Assert.True(without.Passes.Count > 100, $"only {without.Passes.Count} passes");
        Assert.True(without.Passes.Select(p => p.Split(' ')[0]).Distinct().Count() > 8, "the party hardly moved");
        Assert.Empty(without.Seen);
        foreach (var folder in new[] { one, other })
        {
            var with = Travel(files, folder, geometry, from, withTiles: true, Walk());
            Assert.Equal(without.Trace, with.Trace);
            Assert.Equal(without.Passes, with.Passes);
            Assert.Equal(without.Final, with.Final);
            Assert.NotEmpty(with.Seen);
            Assert.Equal(without.Frames.Count, with.Frames.Count);
            Assert.NotEqual(without.Frames[^1], with.Frames[^1]);
            // the files of the winter are seen from its first day on, beside those of the days before; tiles that turn have none
            Assert.Equal(folder == one, with.Seen.Any(n => n.EndsWith(".winter", StringComparison.Ordinal)));
            Assert.Contains(with.Seen, n => !n.EndsWith(".winter", StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// What a large set costs, written into the test's output: 512 single pictures of 96x72 and as many for the winter, or four sheets of the
    /// same. Only with DARKLANDS_TILESET_MEASURE set, for it writes a thousand files; it only measures, and asserts no time.
    /// </summary>
    [Fact]
    public void WhatALargeSetCosts()
    {
        if (GameFolder.Files is not { } files || Environment.GetEnvironmentVariable("DARKLANDS_TILESET_MEASURE") is not { Length: > 0 })
        {
            return;
        }
        ModPictures.ReadImage = path => PngCodec.Read(path) is var i ? (i.Width, i.Height, i.Argb) : default;
        const int Width = 96, Height = 72;
        var assets = new GameAssets(files);
        var canvas = new Canvas(new Screen());
        canvas.UsePalette(assets.Picture("mapicons"));
        var palette = (uint[])canvas.Screen.Palette.Clone();
        // grain in every pixel, as a painted tile has
        static uint Grain(int i, int seed) => 0xFF000000u | (uint)((i * 48271 + seed * 7919) >> 3 & 0x3F3F3F) + 0x203040u;
        var (singles, sheets) = (TempCopies.Create("darklands-tiles-"), TempCopies.Create("darklands-tiles-"));
        foreach (var (at, season) in new[] { (0, ""), (1, ".winter") })
        {
            for (var sheet = 0; sheet < 2; sheet++)
            {
                var name = $"{(sheet == 0 ? "MAPICONS" : "MAPICON2")}.PIC";
                foreach (var mod in new[] { singles, sheets })
                {
                    Directory.CreateDirectory(Path.Combine(mod, "world", "land", "tiles", "PICS"));
                }
                for (var i = 0; i < 256; i++)
                {
                    PngCodec.Write(new RgbaImage(Width, Height, [.. Enumerable.Range(0, Width * Height).Select(p => Grain(p, i + 256 * sheet + 1000 * at))]),
                        Path.Combine(singles, "world", "land", "tiles", "PICS", $"{name}#r{i / 16}c{i % 16}{season}.png"));
                }
                PngCodec.Write(new RgbaImage(16 * Width, 16 * Height, [.. Enumerable.Range(0, 256 * Width * Height).Select(p => Grain(p, sheet + 1000 * at))]),
                    Path.Combine(sheets, "world", "land", "tiles", "PICS", $"{name}{season}.png"));
            }
        }
        using var field = System.Text.Json.JsonDocument.Parse("\"tiles\"");
        foreach (var (what, mod) in new[] { ("1024 pictures", singles), ("4 sheets", sheets) })
        {
            var clock = Stopwatch.StartNew();
            double Lap()
            {
                var ms = clock.Elapsed.TotalMilliseconds;
                clock.Restart();
                return ms;
            }
            var read = MapTileReader.Read(mod, "world/land", field.RootElement, new MapFindings())!;
            output.WriteLine($"{what}: read by name at the start {Lap():0} ms");
            foreach (var geometry in new[] { TileGeometry.Original, TileGeometry.Create(32, 24, null, null, null, out _)! })
            {
                var tiles = new OverlandTiles(assets.Picture("mapicons").Image, assets.Picture("mapicon2").Image, assets.Picture("charicon").Image, geometry);
                var sets = new MapTilesets(new Dictionary<string, MapTileFiles> { [Map] = read });
                foreach (var (step, when) in new[] { ((string?)null, "first visit"), ("winter", "season's change") })
                {
                    Lap();
                    tiles.UseMapTiles(sets.Of(Map), step, palette);
                    for (var i = 0; i < 40; i++)
                    {
                        tiles.Tile(1 + i % 6, i % 16);
                    }
                    var view = Lap();
                    for (var i = 0; i < 512; i++)
                    {
                        tiles.Tile(i / 16, i % 16);
                    }
                    output.WriteLine($"  {geometry.CellWidth}x{geometry.CellHeight}, {when}: a view of 40 pictures {view:0} ms, all 512 {view + Lap():0} ms");
                }
            }
            var pack = HdPack.Empty.WithLayer([.. new MapTilesets(new Dictionary<string, MapTileFiles> { [Map] = read }).Full]);
            Lap();
            for (var i = 0; i < 512; i++)
            {
                Assert.NotNull(pack.Find(MapIcons.OfMap(Map, i / 16, i % 16, "")));
            }
            output.WriteLine($"  full pictures of one season: {Lap():0} ms, {pack.MapTileBytes / 1048576.0:0.0} MB");
        }
    }

    /// <summary>
    /// The memory that very large tiles take, written into the test's output: both sheets at sixteen times, for all four seasons
    /// (eight files of 4096x3072). Only with DARKLANDS_TILESET_MEASURE set, as <see cref="WhatALargeSetCosts"/>.
    /// </summary>
    [Fact]
    public void WhatTheLargestSheetsCost()
    {
        if (GameFolder.Files is not { } files || Environment.GetEnvironmentVariable("DARKLANDS_TILESET_MEASURE") is not { Length: > 0 })
        {
            return;
        }
        ModPictures.ReadImage = path => PngCodec.Read(path) is var i ? (i.Width, i.Height, i.Argb) : default;
        MapTileCheck.ReadPng = ModPictures.ReadImage;
        const int Width = 4096, Height = 3072;
        var assets = new GameAssets(files);
        var canvas = new Canvas(new Screen());
        canvas.UsePalette(assets.Picture("mapicons"));
        var palette = (uint[])canvas.Screen.Palette.Clone();
        var mod = TempCopies.Create("darklands-tiles-");
        Directory.CreateDirectory(Path.Combine(mod, "world", "land", "tiles", "PICS"));
        string[] seasons = ["", ".autumn", ".winter", ".spring"];
        foreach (var (name, i) in seasons.SelectMany(s => new[] { $"MAPICONS.PIC{s}.png", $"MAPICON2.PIC{s}.png" }).Select((name, i) => (name, i)))
        {
            PngCodec.Write(new RgbaImage(Width, Height, [.. Enumerable.Range(0, Width * Height).Select(p => 0xFF000000u | (uint)((p / 8 + 40 * i) & 0x7F7F7F))]),
                Path.Combine(mod, "world", "land", "tiles", "PICS", name));
        }
        using var field = System.Text.Json.JsonDocument.Parse("\"tiles\"");
        var read = MapTileReader.Read(mod, "world/land", field.RootElement, new MapFindings())!;
        foreach (var step in new[] { (string?)null, "autumn", "winter", "spring" })
        {
            output.WriteLine($"{step ?? "summer"}: the check reckons {MapTileCheck.Bytes(read, step) / 1048576.0:0.0} MB");
        }
        double Held() => GC.GetTotalMemory(forceFullCollection: true) / 1048576.0;
        var start = Held();
        var tiles = new OverlandTiles(assets.Picture("mapicons").Image, assets.Picture("mapicon2").Image, assets.Picture("charicon").Image, TileGeometry.Original);
        var sets = new MapTilesets(new Dictionary<string, MapTileFiles> { [Map] = read });
        var pack = HdPack.Empty.WithLayer([.. sets.Full]);
        foreach (var step in new[] { (string?)null, "autumn", "winter", "spring" })
        {
            var clock = Stopwatch.StartNew();
            pack.LetMapTilesGo();
            tiles.UseMapTiles(sets.Of(Map), step, palette);
            for (var i = 0; i < 512; i++)
            {
                tiles.Tile(i / 16, i % 16);
            }
            var small = clock.Elapsed.TotalMilliseconds;
            for (var i = 0; i < 512; i++)
            {
                Assert.NotNull(pack.Find(MapIcons.OfMap(Map, i / 16, i % 16, step ?? "")));
            }
            output.WriteLine($"{step ?? "summer"}: 320x200 pictures {small:0} ms, full ones {clock.Elapsed.TotalMilliseconds - small:0} ms; held {Held() - start:0.0} MB, "
                + $"of it full pictures {pack.MapTileBytes / 1048576.0:0.0} MB");
        }
        GC.KeepAlive((tiles, pack));
    }

    /// <summary>A recording of the whole program on the map, played again with the same tiles, with none and with others.</summary>
    [Fact]
    public void ARecordingPlaysWithWhateverTilesThereAre()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var work = TempCopies.Create("darklands-tiles-replay-");
        var saves = Directory.CreateDirectory(Path.Combine(work, "saves")).FullName;
        var with = Mod(20);
        List<int[]> frames = [.. Times(40), .. Times(1, QuickstartKey), .. Times(60), .. Walk()];
        InputRecording? taken = null;
        GameRecording? recording = null;
        recording = new GameRecording(new ScriptHost(frames, atEnd: () => taken = recording!.Snapshot(InputRecording.Checksum(files.Read("DARKLAND.EXE")))));
        List<string> cells = [];
        HashSet<string> seen = [];
        void Begin(DarklandsGame game, List<string> into)
        {
            game.NewGameOnMap = MapStartPlace.Of(Map, GameData.For(game.Ui.Assets.Files).ModMaps, out var problem);
            Assert.True(game.NewGameOnMap is not null, problem);
            game.Ui.MapPassHook = read =>
            {
                if (read && game.Playing is { } state)
                {
                    into.Add($"{state.Data.Map?.FullName} {state.MapPosition.X},{state.MapPosition.Y}");
                }
            };
        }
        var recorded = new DarklandsGame(recording.Host, files)
        {
            ShowStartUp = false, PlayOpening = false, SaveDirectory = saves, QuickstartCard = 0x0C, Seed = () => 1, PartyTicks = () => 0x1234,
            Behaviour = OriginalBehaviour.Of(RulePreset.Fixed),
        };
        recorded.Mods = Set(files, with);
        recording.TakeSaves(saves);
        recording.Attach(recorded);
        recording.StartSettings["quickstartCard"] = "C";
        recording.StartSettings["mods"] = "f-six";
        Begin(recorded, cells);
        Assert.NotNull(recorded.Ui.MapTilesets.Of(Map));
        try
        {
            recorded.Run();
        }
        catch (QuitGameException)
        {
        }
        recording.Dispose();
        Assert.True(cells.Count > 60 && cells.Distinct().Count() > 10, $"{cells.Count} passes, {cells.Distinct().Count()} places: {cells.FirstOrDefault()}");
        Assert.All(cells, c => Assert.StartsWith(Map, c, StringComparison.Ordinal));
        foreach (var (name, folder) in new[] { ("the same", with), ("others", Mod(130, turning: true)), ("none", SmallMapOnAMapTests.WriteMod(60, 90)) })
        {
            List<string> again = [];
            var replay = GameReplay.Run(taken!, files, Path.Combine(work, name), mods: _ => Set(files, folder), setUp: g => Begin(g, again));
            Assert.True(replay.Parted is null, $"{name}: {replay.Parted}");
            Assert.True(replay.FinalStateSame, $"{name}: the game at the end differs");
            Assert.Equal(cells, again);
        }
    }
}
