using Darklands.Cards;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Core;
using Darklands.Core.World;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Battles.Tests;

/// <summary>
/// The mods' new places on the game's own screens (docs/MODS.md "New places"): the picture and the name on the travel map, a place that
/// opens with its condition, the arrival card walked to, a mod's town on the party information's small map; and that no pixel changes
/// while no such place is in sight. With DARKLANDS_PLACE_SHOTS set to a folder the pictures are saved there.
/// </summary>
public sealed class NewPlaceScreenTests
{
    /// <summary>Gives the screen one key a frame after <paramref name="lead"/> frames, the mouse where it is put, and keeps every picture shown.</summary>
    private sealed class FilmHost(int lead, int[] keys, MouseState mouse) : IHost, IVideo, IInput, IClock
    {
        private int _frame;
        private int? _key;
        private long _now;

        public List<(byte[] Pixels, uint[] Palette)> Film { get; } = [];
        public IVideo Video => this;
        public IInput Input => this;
        public IAudio Audio { get; } = new SilentAudio();
        public IClock Clock => this;
        public bool QuitRequested { get; private set; }
        public MouseState Mouse => mouse;
        public bool ShiftHeld => false;
        public long Milliseconds => _now;

        public void Present(Screen screen) => Film.Add(((byte[])screen.Pixels.Clone(), (uint[])screen.Palette.Clone()));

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
            var at = _frame++ - lead;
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

    private static readonly MouseState Corner = new(5, 5, MouseButtons.None);

    // open land: a free square with free ones all round it, far from every town and place
    private static (int Column, int Row)? Open()
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var squares = MapSquares.For(GameData.For(files));
        return squares.FitSquares(squares.MainLand).First(s => s.Row > 600 && s.Column is > 60 and < 200
            && Enumerable.Range(-3, 10).All(c => Enumerable.Range(-6, 13).All(r => squares.KindOf(s.Column + c, s.Row + r) == SquareKind.Land)));
    }

    private static ModSet Mod(string places) => ModSet.Load([new ModManifest("x", "old-mill", $$"""
        { "version": "1.0", "state": { "found": { "kind": "flag" } }, "places": { {{places}} },
          "cards": [ { "number": 366, "savesAs": 12, "name": "$Test00", "pages": [ { "id": "p", "text": "The mill.", "next": 12 } ] } ] }
        """, null)], game: GameData.For(GameFolder.Files!));

    // a Quickstart game with the mod played (null: none), its party set down on the map
    private static (GameUi Ui, FilmHost Host, GameState State, CardContext Context) Start(ModSet? mods, (int Column, int Row) from, int lead, int[] keys, MouseState? mouse = null)
    {
        var files = GameFolder.Files!;
        var world = GameData.With(files, mods?.Records ?? []).World;
        var host = new FilmHost(lead, keys, mouse ?? Corner);
        var ui = new GameUi(host, new GameAssets(files));
        var state = NewGame.Quickstart(world, 1, () => 1);
        state.Data = world;
        state.Date = state.Date with { Month = 5, Hour = 9 };
        new GameScenario { Card = CardDispatcher.OverlandMap, MapSquare = [from.Column, from.Row] }.Apply(state);
        return (ui, host, state, new CardContext(state, world, null!));
    }

    private static (int? Card, FilmHost Host, GameState State) Walk(ModSet? mods, (int Column, int Row) from, int[] keys, Action<GameState>? before = null)
    {
        var (ui, host, state, context) = Start(mods, from, 30, keys);
        before?.Invoke(state);
        var map = new WorldMap(Content.Formats.Maps.WorldMapData.Decode(GameFolder.Files!.Read("DARKLAND.MAP")), state.Locations);
        int? card = null;
        try
        {
            card = new OverlandScreen(ui, new PartyPanel(ui.Assets), map) { RefreshNewPlaces = mods is null ? null : () => ModNewPlaces.Refresh(context) }.Travel(state);
        }
        catch (QuitGameException)
        {
        }
        return (card, host, state);
    }

    private static bool Same((byte[] Pixels, uint[] Palette) one, (byte[] Pixels, uint[] Palette) other) =>
        one.Pixels.AsSpan().SequenceEqual(other.Pixels) && one.Palette.AsSpan().SequenceEqual(other.Palette);

    /// <summary>A place out of sight, and one in sight whose condition does not hold: every picture and the random numbers are the game's own.</summary>
    [Fact]
    public void WithNoNewPlaceInSightNoPixelChanges()
    {
        if (Open() is not { } from)
        {
            return;
        }
        int[] keys = [.. Enumerable.Repeat(Keys.Right, 200), .. Enumerable.Repeat(Keys.Down, 100)];
        var plain = Walk(null, from, keys);
        Assert.True(plain.Host.Film.Count > 40);
        var random = plain.State.Random.NextRaw();
        foreach (var place in new[]
        {
            $$""" "mill": { "name": "Old Mill", "kind": "castle", "at": [{{from.Column + 40}}, {{from.Row}}], "card": 366 } """,
            $$""" "mill": { "name": "Old Mill", "kind": "castle", "at": [{{from.Column + 3}}, {{from.Row}}], "card": 366, "if": { "state": "found" } } """,
        })
        {
            var with = Walk(Mod(place), from, keys);
            Assert.Equal(plain.Host.Film.Count, with.Host.Film.Count);
            for (var i = 0; i < plain.Host.Film.Count; i++)
            {
                Assert.True(Same(plain.Host.Film[i], with.Host.Film[i]), $"picture {i}");
            }
            Assert.Equal(random, with.State.Random.NextRaw());
        }
    }

    [Theory]
    [InlineData("village")]
    [InlineData("town")]
    [InlineData("castle")]
    [InlineData("ruins")]
    [InlineData("hermitage")]
    [InlineData("cave")]
    public void APlaceIsSeenNamedAndWalkedTo(string kind)
    {
        if (Open() is not { } from)
        {
            return;
        }
        var set = Mod($$""" "mill": { "name": "Old Mill", "kind": "{{kind}}", "at": [{{from.Column + 3}}, {{from.Row}}], "notice": 3, "card": 366 } """);
        var walk = Walk(set, from, [.. Enumerable.Repeat(Keys.Right, 900)]);
        Assert.True(walk.Card == 366, $"card {walk.Card}, the party at {walk.State.MapPosition}, from {from}");
        Assert.Equal(Location.GameCount, walk.State.CurrentLocation);
        // seen from the start, and its name read: the same walk without the mod shows neither
        var plain = Walk(null, from, []);
        var changed = Differences(walk.Host.Film[0].Pixels, plain.Host.Film[0].Pixels);
        // the picture, and the name below it (OverlandPlaceNameTests: where exactly); nothing at the top of the map, where the coordinates go
        Assert.NotEmpty(changed);
        Assert.DoesNotContain(changed, i => i / Screen.Width < 45);
        Shot(walk.Host.Film[walk.Host.Film.Count / 3], "game-map-" + kind);
        // a mod that does not ask for the name shows the picture alone
        var silent = Walk(Mod($$""" "mill": { "name": "Old Mill", "kind": "{{kind}}", "at": [{{from.Column + 3}}, {{from.Row}}] } """), from, []);
        var alone = Differences(silent.Host.Film[0].Pixels, plain.Host.Film[0].Pixels);
        Assert.NotEmpty(alone);
        Assert.True(changed.Count > alone.Count + 40 && changed.Max() / Screen.Width > alone.Max() / Screen.Width, "the name is not below the picture");
    }

    /// <summary>
    /// A place with a picture of the mod's own (docs/MODS.md "A picture of your own on the map"): walked past and into in summer and in winter, at
    /// the game's size and at a pack's bigger squares, it leads to the same card at the same step with the same random numbers as with the
    /// game's icon; without its file the pictures are those with the game's icon of its kind.
    /// </summary>
    [Fact]
    public void APictureOfTheModsOwnIsOnlySeen()
    {
        if (Open() is not { } from)
        {
            return;
        }
        ModPictures.ReadImage = path => Darklands.Rendering.PngCodec.Read(path) is var i ? (i.Width, i.Height, i.Argb) : default;
        var folder = Directory.CreateTempSubdirectory("dl-own-icon").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "pictures"));
            Darklands.Rendering.PngCodec.Write(MapPictureTests.Town(4), Path.Combine(folder, "pictures", "town.png"));
            var id = Path.GetFileName(folder);
            ModSet With(string icon) => ModSet.Load([new ModManifest(folder, id, $$"""
                { "version": "1.0", "places": { "mill": { "name": "Old Mill", "kind": "town", "at": [{{from.Column + 3}}, {{from.Row}}], "card": 366{{icon}} } },
                  "cards": [ { "number": 366, "savesAs": 12, "name": "$Test00", "pages": [ { "id": "p", "text": "The mill.", "next": 12 } ] } ] }
                """, null)], game: GameData.For(GameFolder.Files!));
            int[] keys = [.. Enumerable.Repeat(Keys.Right, 900)];
            foreach (var bigger in new[] { false, true })
            {
                foreach (var (month, season) in new[] { ((short)5, "summer"), ((short)0, "winter") })
                {
                    (int? Card, FilmHost Host, GameState State) Go(ModSet set)
                    {
                        var (ui, host, state, context) = Start(set, from, 30, keys);
                        state.Date = state.Date with { Month = month };
                        ui.MapPictures = new MapPictures(set.MapPictures);
                        ui.MapGeometry = bigger ? TileGeometry.Create(32, 24, null, null, null, out _)! : TileGeometry.Original;
                        var map = new WorldMap(Content.Formats.Maps.WorldMapData.Decode(GameFolder.Files!.Read("DARKLAND.MAP")), state.Locations);
                        int? card = null;
                        try
                        {
                            card = new OverlandScreen(ui, new PartyPanel(ui.Assets), map) { RefreshNewPlaces = () => ModNewPlaces.Refresh(context) }.Travel(state);
                        }
                        catch (QuitGameException)
                        {
                        }
                        return (card, host, state);
                    }
                    var set = With($", \"icon\": \"mod:{id}/pictures/town.png\"");
                    Assert.Single(set.MapPictures);
                    var (plain, own, missing) = (Go(With("")), Go(set), Go(With($", \"icon\": \"mod:{id}/pictures/none.png\"")));
                    Assert.Equal((366, 366, 366), (plain.Card, own.Card, missing.Card));
                    Assert.Equal(plain.Host.Film.Count, own.Host.Film.Count);
                    Assert.Equal(plain.State.MapPosition, own.State.MapPosition);
                    Assert.Equal(plain.State.Random.NextRaw(), own.State.Random.NextRaw());
                    Assert.NotEmpty(Differences(plain.Host.Film[0].Pixels, own.Host.Film[0].Pixels));
                    for (var i = 0; i < plain.Host.Film.Count; i++)
                    {
                        Assert.True(Same(plain.Host.Film[i], missing.Host.Film[i]), $"picture {i}");
                        // the map's palette is the game's own
                        Assert.Equal(plain.Host.Film[i].Palette, own.Host.Film[i].Palette);
                    }
                    Shot(own.Host.Film[own.Host.Film.Count / 3], $"own-icon-{season}{(bigger ? "-bigger" : "")}");
                    Shot(own.Host.Film[^1], $"own-icon-{season}{(bigger ? "-bigger" : "")}-near");
                }
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void APlaceShowsOnceItsConditionHolds()
    {
        if (Open() is not { } from)
        {
            return;
        }
        var set = Mod($$""" "mill": { "name": "Old Mill", "kind": "castle", "at": [{{from.Column + 3}}, {{from.Row}}], "card": 366, "if": { "state": "found" } } """);
        int[] keys = [.. Enumerable.Repeat(Keys.Right, 900)];
        Assert.Null(Walk(set, from, keys).Card);
        Assert.Equal(366, Walk(set, from, keys, state => ModStates.Of(state, "old-mill").Game["found"] = 1).Card);
    }

    /// <summary>The party information's small map (F6): a mod's town has a dot and its name under the pointer; its other places have none.</summary>
    [Fact]
    public void AModsTownIsOnTheSmallMap()
    {
        if (Open() is not { } from)
        {
            return;
        }
        (byte[] Pixels, uint[] Palette) Look(string? kind, MouseState mouse)
        {
            var set = kind is null ? null : Mod($$""" "mill": { "name": "Old Mill", "kind": "{{kind}}", "at": [{{from.Column + 3}}, {{from.Row}}] } """);
            var (ui, host, state, context) = Start(set, (from.Column, from.Row - 40), 12, [], mouse);
            if (set is not null)
            {
                ModNewPlaces.Refresh(context);
            }
            try
            {
                new PartyInfoScreen(ui, new PartyPanel(ui.Assets)).Show(state);
            }
            catch (QuitGameException)
            {
            }
            return host.Film[^1];
        }
        Assert.True(Same(Look(null, Corner), Look("castle", Corner)));
        var (x, y) = ((int)(116L * (from.Column + 3) / 327) + 0xC8, (int)(106L * from.Row / 931) + 0x46);
        Assert.Contains(y * Screen.Width + x, Differences(Look("town", Corner).Pixels, Look(null, Corner).Pixels));
        var over = new MouseState(x - SmallMapDots.TipDx, y - SmallMapDots.TipDy, MouseButtons.None);
        var named = Look("town", over);
        Assert.Contains(Differences(named.Pixels, Look(null, over).Pixels), i => i / Screen.Width is >= 0x12 and < 0x44);
        Shot(named, "game-small-map-town");
    }

    private static List<int> Differences(byte[] one, byte[] other) => [.. Enumerable.Range(0, one.Length).Where(i => one[i] != other[i])];

    private static void Shot((byte[] Pixels, uint[] Palette) picture, string name)
    {
        if (Environment.GetEnvironmentVariable("DARKLANDS_PLACE_SHOTS") is not { Length: > 0 } folder)
        {
            return;
        }
        const int Factor = 3;
        Directory.CreateDirectory(folder);
        var argb = new uint[Screen.Width * Factor * Screen.Height * Factor];
        for (var i = 0; i < argb.Length; i++)
        {
            var (x, y) = (i % (Screen.Width * Factor) / Factor, i / (Screen.Width * Factor) / Factor);
            argb[i] = picture.Palette[picture.Pixels[y * Screen.Width + x]] | 0xFF000000u;
        }
        Darklands.Rendering.PngCodec.Write(new Darklands.Rendering.RgbaImage(Screen.Width * Factor, Screen.Height * Factor, argb), Path.Combine(folder, name + ".png"));
    }
}
