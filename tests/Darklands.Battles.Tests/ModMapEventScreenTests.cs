using Darklands.Cards;
using Darklands.Content;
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
/// The mods' map events on the travel map's own screen (docs/MODS.md "Map events"): without a mark every picture is the one the map draws
/// without mods, pixel for pixel; a mark changes its own cell and nothing else, however the party walks by, at the original's size and at a
/// picture pack's; walking there leads to the event's card. With DARKLANDS_MAPMARK_SHOTS set to a folder the pictures are saved there.
/// </summary>
[Collection(MapPixels.Alone)]
public sealed class ModMapEventScreenTests
{
    /// <summary>Gives the map one key a frame and keeps every picture shown.</summary>
    private sealed class FilmHost(int lead, int[] keys) : IHost, IVideo, IInput, IClock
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
        public MouseState Mouse => new(5, 5, MouseButtons.None);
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

    private const int Lead = 30;

    // the party of a Quickstart game set down in the open country, walking by the keys; the card the map leads to (null: still on the map)
    private static (int? Card, FilmHost Host, GameState State)? Walk((int Column, int Row) from, int[] keys, IReadOnlyList<MapEventEntry>? events, int month = 5, bool marksEveryTime = false)
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var world = WorldData.Load(files);
        var host = new FilmHost(Lead, keys);
        var ui = new GameUi(host, new GameAssets(files));
        var state = NewGame.Quickstart(world, 1, () => 1);
        state.Data = world;
        state.Date = state.Date with { Month = (short)month, Hour = 9 };
        new GameScenario { Card = CardDispatcher.OverlandMap, MapSquare = [from.Column, from.Row] }.Apply(state);
        var map = new WorldMap(Content.Formats.Maps.WorldMapData.Decode(files.Read("DARKLAND.MAP")), state.Locations);
        var context = new CardContext(state, world, null!);
        int? card = null;
        try
        {
            var screen = new OverlandScreen(ui, new PartyPanel(ui.Assets), map) { ModMapEvents = events is null ? null : new ModMapEvents(events, context) };
            if (marksEveryTime)
            {
                // the screen forgets what it worked the marks out for, so every picture works them out again
                var marksFor = typeof(OverlandScreen).GetField("_marksFor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
                ui.MapPassHook = _ => marksFor.SetValue(screen, null);
            }
            card = screen.Travel(state);
        }
        catch (QuitGameException)
        {
        }
        return (card, host, state);
    }

    private static MapEventEntry Event((int Column, int Row) at, bool mark, int within = 1) =>
        new("m", "hermit", new MapSpot.Square(at.Column, at.Row), within, 366, EncounterTime.Any, 100, null, null, mark);

    // a stretch of open land: a free square whose neighbours east are free too
    private static (int Column, int Row)? Open(int columns)
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var squares = MapSquares.For(GameData.For(files));
        return squares.FitSquares(squares.MainLand).First(s => s.Row > 600 && s.Column is > 60 and < 200
            && Enumerable.Range(-2, columns + 2).All(c => Enumerable.Range(-6, 13).All(r => squares.KindOf(s.Column + c, s.Row + r) == SquareKind.Land)));
    }

    [Fact]
    public void WithoutAMarkEveryPictureIsTheMapsOwn()
    {
        if (Open(6) is not { } from)
        {
            return;
        }
        int[] keys = [.. Enumerable.Repeat(Keys.Right, 200), .. Enumerable.Repeat(Keys.Down, 100)];
        var plain = Walk(from, keys, null)!.Value;
        var far = Walk(from, keys, [Event((from.Column + 40, from.Row), mark: false)])!.Value;
        Assert.Equal(plain.Host.Film.Count, far.Host.Film.Count);
        Assert.True(plain.Host.Film.Count > 40);
        for (var i = 0; i < plain.Host.Film.Count; i++)
        {
            Assert.True(plain.Host.Film[i].Pixels.AsSpan().SequenceEqual(far.Host.Film[i].Pixels) && plain.Host.Film[i].Palette.AsSpan().SequenceEqual(far.Host.Film[i].Palette), $"picture {i}");
        }
        Assert.Equal(plain.State.Random.NextRaw(), far.State.Random.NextRaw());
    }

    [Theory]
    [InlineData(5, "summer")]
    [InlineData(0, "winter")]
    public void AMarkIsSeenAndWalkedTo(int month, string season)
    {
        if (Open(6) is not { } from)
        {
            return;
        }
        var spot = (Column: from.Column + 3, from.Row);
        int[] keys = [.. Enumerable.Repeat(Keys.Right, 900)];
        // the event a square away from the way's end: 3 squares are 48 steps, its circle begins a square before
        var walk = Walk(from, keys, [Event(spot, mark: true)], month)!.Value;
        Assert.True(walk.Card == 366, $"card {walk.Card}, the party at {walk.State.MapPosition}, from {from}");
        Assert.True(ModStates.EncounterUnderWay(walk.State));
        Assert.True(MapSquares.Within(spot.Column, spot.Row, walk.State.MapPosition.X, walk.State.MapPosition.Y, 1));
        // the last picture, before the party came near: the pennant's red beside the party
        var (pixels, palette) = walk.Host.Film[^1];
        Assert.InRange(pixels.Count(p => p == 32), 20, 60);
        Shot(pixels, palette, "map-mark-" + season);
    }

    /// <summary>A condition that changes with the hour and with the party's square, and counts how often it is asked.</summary>
    private sealed record Now : CardTest
    {
        public int Asked { get; set; }

        public override bool Holds(CardContext c)
        {
            Asked++;
            return (c.State.Date.Hour + c.State.MapPosition.X) % 2 == 0;
        }
    }

    /// <summary>The marks are worked out when something they look at may have changed, not for every picture; the pictures are the same.</summary>
    [Fact]
    public void TheMarksAreWorkedOutOnlyWhenTheyMayChangeAndThePicturesAreTheSame()
    {
        if (Open(6) is not { } from)
        {
            return;
        }
        // the party waits, walks, waits, walks on the other way
        int[] keys = [.. Enumerable.Repeat(0, 60), .. Enumerable.Repeat(Keys.Right, 120), .. Enumerable.Repeat(0, 60), .. Enumerable.Repeat(Keys.Down, 80), .. Enumerable.Repeat(0, 60)];
        (Now Test, FilmHost Host) Film(bool everyTime)
        {
            var test = new Now();
            var walk = Walk(from, keys, [Event((from.Column + 2, from.Row - 4), mark: true, within: 0) with { If = new CardCondition(0, [test]) }], marksEveryTime: everyTime)!.Value;
            return (test, walk.Host);
        }
        var (always, needed) = (Film(true), Film(false));
        Assert.Equal(always.Host.Film.Count, needed.Host.Film.Count);
        for (var i = 0; i < always.Host.Film.Count; i++)
        {
            Assert.True(always.Host.Film[i].Pixels.AsSpan().SequenceEqual(needed.Host.Film[i].Pixels), $"picture {i}");
        }
        // the mark was there in some of the pictures and not in others
        Assert.True(needed.Host.Film.Select(f => f.Pixels.Count(p => p == 32)).Distinct().Count() > 1);
        Assert.True(needed.Test.Asked > 4 && needed.Test.Asked < always.Test.Asked / 2, $"asked {needed.Test.Asked} times, {always.Test.Asked} when always");
    }

    [Fact]
    public void AMarkChangesItsOwnCellOnlyWhereverThePartyWalks()
    {
        if (GameFolder.Files is not { } files || Open(6) is not { } from)
        {
            return;
        }
        var assets = new GameAssets(files);
        var map = new WorldMap(Content.Formats.Maps.WorldMapData.Decode(files.Read("DARKLAND.MAP")), WorldData.Load(files).CreateLocations());
        foreach (var geometry in new[] { TileGeometry.Original, TileGeometry.Create(32, 24, null, null, null, out _)! })
        {
            var tiles = new OverlandTiles(assets.Picture("mapicons").Image, assets.Picture("mapicon2").Image, assets.Picture("charicon").Image, geometry);
            foreach (var odd in new[] { 0, 1 })
            {
                var spot = (from.Column, Row: from.Row / 2 * 2 + odd);
                var (column, top, rows) = (spot.Column - 6, spot.Row - 60, 40);
                (List<int> Pixels, (int, int) Camera)? whole = null;
                foreach (var (dx, dy) in new[] { (-36, 0), (-20, -6), (-8, 0), (0, 8), (10, -12), (24, 3), (60, 40) })
                {
                    (byte[] Pixels, int[] Owners, (int, int) Camera) Draw(bool marked)
                    {
                        var page = new OverlandPage(geometry);
                        Assert.Equal(marked, page.Mark(marked ? [spot] : []));
                        Assert.False(page.Mark(marked ? [spot] : []));
                        var (x, y) = (6 * 16 + dx, 20 * 4 + dy);
                        if (geometry.IsOriginal)
                        {
                            map.Rows.Open(top);
                            page.DrawMap(map, tiles, column, top, rows, 0x68, null, null);
                            // the party walks over it and on: what it leaves behind must be the map with its mark
                            for (var step = 0; step < 6; step++)
                            {
                                page.DrawParty(tiles, top + rows, x + step, y, 3, step, 0x68);
                            }
                        }
                        else
                        {
                            page.PlaceCamera(spot.Column - 4, spot.Row - 10);
                            page.DrawScaled(map, tiles, (column * 16) + x, (top + rows) * 4 + y, 3, 0, 0x68);
                        }
                        return (page.Screen.Pixels, page.Screen.Owners, page.Camera);
                    }
                    var ((with, owners, camera), (without, _, _)) = (Draw(true), Draw(false));
                    var changed = Enumerable.Range(0, with.Length).Where(i => with[i] != without[i]).ToList();
                    Assert.True(changed.Count > 0 || whole is not null);
                    var (left, right) = (changed.Select(i => i % Screen.Width).DefaultIfEmpty().Min(), changed.Select(i => i % Screen.Width).DefaultIfEmpty().Max());
                    var (upper, lower) = (changed.Select(i => i / Screen.Width).DefaultIfEmpty().Min(), changed.Select(i => i / Screen.Width).DefaultIfEmpty().Max());
                    Assert.True(right - left < geometry.CellWidth && lower - upper < geometry.CellHeight, $"{geometry}: {left},{upper} to {right},{lower}");
                    // drawn whole while the party is far; nearer, what is not seen of it is behind the party
                    if (whole is null)
                    {
                        whole = (changed, camera);
                    }
                    else if (camera == whole.Value.Camera)
                    {
                        Assert.All(whole.Value.Pixels.Except(changed), i => Assert.True(
                            // behind the party, or the mark's own pixel of the very colour the party has there without it
                            ScreenOwners.NameOf(owners[i]) is { } name && (name == MapIcons.EventMark || name.StartsWith(MapIcons.PartySheet, StringComparison.Ordinal))));
                    }
                }
            }
        }
    }

    private static void Shot(byte[] pixels, uint[] palette, string name)
    {
        if (Environment.GetEnvironmentVariable("DARKLANDS_MAPMARK_SHOTS") is not { Length: > 0 } folder)
        {
            return;
        }
        const int Factor = 3;
        Directory.CreateDirectory(folder);
        var argb = new uint[Screen.Width * Factor * Screen.Height * Factor];
        for (var i = 0; i < argb.Length; i++)
        {
            var (x, y) = (i % (Screen.Width * Factor) / Factor, i / (Screen.Width * Factor) / Factor);
            argb[i] = palette[pixels[y * Screen.Width + x]] | 0xFF000000u;
        }
        Darklands.Rendering.PngCodec.Write(new Darklands.Rendering.RgbaImage(Screen.Width * Factor, Screen.Height * Factor, argb), Path.Combine(folder, name + ".png"));
    }
}
