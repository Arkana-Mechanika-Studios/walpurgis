using Darklands.Content;
using Darklands.Core;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Platform;
using Darklands.Presentation;

namespace Darklands.Battles.Tests;

/// <summary>
/// The load screen and the save dialog on the player's files, driven by keys: the list, the
/// cursor, deleting and loading, and saving under the next free name. The saved games are copies
/// of the player's SAVES folder in a temporary folder.
/// </summary>
public sealed class LoadScreenTests
{
    [Fact]
    public void TheLoadScreensButtonsComeFromTheProgram()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var texts = Content.Formats.Saves.LoadScreenTexts.Decode(files.Read("DARKLAND.EXE"));
        Assert.Contains("oad Saved Game", texts[0]);
        Assert.Contains("elete Saved Game", texts[1]);
        Assert.Contains("eturn to Main Menu", texts[2]);
    }

    [Fact]
    public void DownDeleteAndLoadPickTheGamesInTheirRows()
    {
        if (GameFolder.Files is not { } files || Copy(files, "DKSAVE1.SAV", "DKSAVE2.SAV", "DKSAVE3.SAV") is not { } folder)
        {
            return;
        }
        // Down to the second row, delete it (y), then load the second row (now the third game).
        var host = new KeyHost(Keys.Down, Key('d'), Key('y'), Key('l'));
        var ui = new GameUi(host, new GameAssets(files));
        var screen = new LoadGameScreen(ui, folder, Content.Formats.Saves.LoadScreenTexts.Decode(files.Read("DARKLAND.EXE")));
        string? loadedName = null;
        var loaded = screen.Run(fromStartScreen: true, name =>
        {
            loadedName = name;
            return folder.Load(name, NoGameData.Instance);
        });
        Assert.NotNull(loaded);
        Assert.Equal("DKSAVE3.SAV", loadedName);
        Assert.Equal(["DKSAVE1.SAV", "DKSAVE3.SAV"], folder.Names());
        Assert.Equal("side", loaded.Comment);
        Assert.Equal(10, loaded.State.CurrentLocation);
    }

    [Fact]
    public void TheGameBeingPlayedCannotBeDeletedAndEscLeaves()
    {
        if (GameFolder.Files is not { } files || Copy(files, "DKSAVE1.SAV", "DKSAVE2.SAV") is not { } folder)
        {
            return;
        }
        var host = new KeyHost(Key('d'), Key('y'), Keys.Escape);
        var ui = new GameUi(host, new GameAssets(files));
        var screen = new LoadGameScreen(ui, folder, ["", "", ""]) { Playing = "DKSAVE1.SAV" };
        Assert.Null(screen.Run(fromStartScreen: false, _ => throw new InvalidOperationException("no load")));
        Assert.Equal(["DKSAVE1.SAV", "DKSAVE2.SAV"], folder.Names());
    }

    [Fact]
    public void TheSaveDialogSavesUnderTheNextFreeName()
    {
        if (GameFolder.Files is not { } files || Copy(files, "DKSAVE0.SAV", "DKSAVE1.SAV", "DKSAVE12.SAV", "DKSAVE12.BSV") is not { } folder)
        {
            return;
        }
        var state = folder.Load("DKSAVE12.SAV", NoGameData.Instance).State;
        // Enter keeps the offered comment, "Darklands".
        var ui = new GameUi(new KeyHost(Keys.Backspace, Key('X'), Keys.Enter), new GameAssets(files));
        Assert.Equal("dksave2.sav", new SaveGameDialog(ui, folder).Run(state));
        Assert.Equal("DarklandX", folder.Summary("DKSAVE2.SAV").Comment);
        // The game had not changed: the file is the one it was read from but for the comment, and its battle file is copied.
        var before = File.ReadAllBytes(Path.Combine(folder.Path, "DKSAVE12.SAV"));
        var after = File.ReadAllBytes(Path.Combine(folder.Path, "DKSAVE2.SAV"));
        Assert.Equal(before.Length, after.Length);
        Assert.Equal(before[0x64..], after[0x64..]);
        Assert.Equal(File.ReadAllBytes(Path.Combine(folder.Path, "DKSAVE12.BSV")), File.ReadAllBytes(Path.Combine(folder.Path, "DKSAVE2.BSV")));
        Assert.Equal("dksave2.sav", OriginalSaves.FileNameOf(state));

        // Esc empties the comment: nothing is saved.
        var esc = new GameUi(new KeyHost(Keys.Escape), new GameAssets(files));
        Assert.Null(new SaveGameDialog(esc, folder).Run(state));
        Assert.DoesNotContain("DKSAVE3.SAV", folder.Names());
    }

    /// <summary>
    /// A saved game of a modded game (its own companion file) carries the mod mark on the load screen only where the screens are drawn
    /// clean (GameOptions.CleanDrawing): Classic draws the very picture of a plain saved game; a companion file of an earlier save is no mark.
    /// </summary>
    [Fact]
    public void AModdedGamesSaveIsMarkedOnlyWhereTheScreensAreDrawnClean()
    {
        if (GameFolder.Files is not { } files || Copy(files, "DKSAVE1.SAV") is not { } plain || Copy(files, "DKSAVE1.SAV") is not { } modded)
        {
            return;
        }
        var state = modded.Load("DKSAVE1.SAV", NoGameData.Instance).State;
        ModdedSaves.MarkUsed(state, [new ModMark("wayside-shrine", "Wayside shrine", "1")]);
        var name = modded.Save(state, "marked", true, true);
        File.Copy(Path.Combine(modded.Path, name.ToUpperInvariant()), Path.Combine(plain.Path, name.ToUpperInvariant()));
        Assert.True(modded.IsModded(name.ToUpperInvariant()));
        Assert.False(modded.IsModded("DKSAVE1.SAV"));
        Assert.False(plain.IsModded(name.ToUpperInvariant()));

        byte[] Shown(SaveFolder folder, bool clean)
        {
            var host = new KeyHost(Keys.Escape);
            var ui = new GameUi(host, new GameAssets(files));
            ui.Options.CleanDrawing = clean;
            Assert.Null(new LoadGameScreen(ui, folder, ["", "", ""]).Run(fromStartScreen: false, _ => null));
            return host.Last!;
        }
        Assert.Equal(Shown(plain, clean: false), Shown(modded, clean: false));
        var withMark = Shown(modded, clean: true);
        var without = Shown(plain, clean: true);
        // the mark is on the new save's row, at the right end of its first line (row r at y = (r + 1) * 16 + 6): nothing else changed
        var top = (modded.Names().ToList().IndexOf(name.ToUpperInvariant()) + 1) * 16 + 6;
        var changed = Enumerable.Range(0, withMark.Length).Where(i => withMark[i] != without[i]).ToList();
        Assert.NotEmpty(changed);
        Assert.All(changed, i => Assert.True(i % Screen.Width >= 0x130 && i / Screen.Width >= top && i / Screen.Width < top + 9, $"pixel ({i % Screen.Width}, {i / Screen.Width})"));

        // the companion file of an earlier save of that name: the .SAV replaced, no mark
        File.Copy(Path.Combine(plain.Path, "DKSAVE1.SAV"), Path.Combine(modded.Path, name.ToUpperInvariant()), overwrite: true);
        Assert.False(modded.IsModded(name.ToUpperInvariant()));
    }

    /// <summary>
    /// Opened from a battle (Alt-L), the load screen stops the battle's palette cycles before its picture sets the colours, as the
    /// original (R037+0x8400..0x8426): the list shows the load screen's own colours, not the battle's water and fire turning over
    /// them (reported as flashing neon colours on the saved games list, rc1).
    /// </summary>
    [Fact]
    public void FromABattleTheListShowsItsOwnColoursNotTheBattlesCycles()
    {
        if (GameFolder.Files is not { } files || Copy(files, "DKSAVE1.SAV", "DKSAVE2.SAV") is not { } folder)
        {
            return;
        }
        uint[] Shown(bool battleCycles)
        {
            // a few keys' frames on the list, then Esc
            var host = new KeyHost(Keys.None, Keys.None, Keys.None, Keys.None, Keys.None, Keys.None);
            var ui = new GameUi(host, new GameAssets(files));
            if (battleCycles)
            {
                // the battle's cycles as BattleScreen starts them, over colours unlike the load screen's (the battlefield's palette)
                for (var i = 0x10; i <= 0x1E; i++)
                {
                    ui.Canvas.SetColor(i, new Content.Formats.Graphics.Rgb24(0xFF, (byte)(i * 8), 0xFF));
                }
                ui.TakeCycle(1, 4, 0x10, 0x15);
                ui.TakeCycle(2, 6, 0x18, 0x1E);
                ui.TakeCycle(4, 5, 0x16, 0x17);
                ui.Cycles.Start(1);
                ui.Cycles.Start(-2);
                ui.Cycles.Start(4);
                ui.RunCycles(true);
                // the battle has been on screen for a while: the cycles have written their ranges
                host.Sleep(500);
                ui.Present();
            }
            Assert.Null(new LoadGameScreen(ui, folder, ["", "", ""]).Run(fromStartScreen: false, _ => null));
            Assert.False(ui.Cycles.Running);
            return host.LastPalette!;
        }
        Assert.Equal(Shown(battleCycles: false), Shown(battleCycles: true));
    }

    /// <summary>
    /// The Interface switch (GameUi.ComfortInterface): Comfort shows every saved game on one line, the newest first (by the file's
    /// time), its comment and the real date it was saved in one column, the buttons narrowed to short labels; its keys, rows and
    /// loading are the original's. Classic (the default, the oracle's) draws the original's screen.
    /// </summary>
    [Fact]
    public void TheComfortListShowsAGameALineTheNewestFirstAndClassicIsTheOriginal()
    {
        if (GameFolder.Files is not { } files || Copy(files, "DKSAVE1.SAV", "DKSAVE2.SAV", "DKSAVE3.SAV") is not { } folder)
        {
            return;
        }
        File.SetLastWriteTime(Path.Combine(folder.Path, "DKSAVE1.SAV"), new DateTime(2026, 11, 20, 18, 5, 0));
        File.SetLastWriteTime(Path.Combine(folder.Path, "DKSAVE2.SAV"), new DateTime(2026, 11, 21, 19, 23, 0));
        File.SetLastWriteTime(Path.Combine(folder.Path, "DKSAVE3.SAV"), new DateTime(2026, 11, 19, 8, 0, 0));
        Assert.Equal(new DateTime(2026, 11, 21, 19, 23, 0), folder.SavedAt("DKSAVE2.SAV"));
        var labels = Content.Formats.Saves.LoadScreenTexts.Decode(files.Read("DARKLAND.EXE"));

        (byte[] Pixels, uint[] Palette, string? Loaded) Shown(bool? comfort, params int[] keys)
        {
            var host = new KeyHost(keys);
            var ui = new GameUi(host, new GameAssets(files));
            if (comfort is { } on)
            {
                ui.ComfortInterface = on;
            }
            string? loaded = null;
            new LoadGameScreen(ui, folder, labels).Run(fromStartScreen: true, name => { loaded = name; return null; });
            return (host.Last!, host.LastPalette!, loaded);
        }
        var original = Shown(null);
        var classic = Shown(false);
        var comfort = Shown(true);
        Assert.Equal(original.Pixels, classic.Pixels);
        Assert.NotEqual(classic.Pixels, comfort.Pixels);

        // the first row: the original's first file (DKSAVE1), the comfort list's newest (DKSAVE2); the original's keys move on them
        Assert.Equal("DKSAVE1.SAV", Shown(false, Key('l')).Loaded);
        Assert.Equal("DKSAVE2.SAV", Shown(true, Key('l')).Loaded);
        Assert.Equal("DKSAVE1.SAV", Shown(true, Keys.Down, Keys.Down, Keys.Up, Key('l')).Loaded);
        Assert.Equal("DKSAVE3.SAV", Shown(true, Keys.End, Key('l')).Loaded);

        // one line a game: three rows of text from y 0x15, ten pixels apart; the dates in one column (their first ink within a glyph's
        //   own blank column of each other), right of the comments
        int At(byte[] p, int x, int y) => p[y * Screen.Width + x];
        bool Ink(byte[] p, int x, int y) => At(p, x, y) is 0x10 or 0x12;
        var firstDate = new List<int>();
        for (var row = 0; row < 3; row++)
        {
            var rows = Enumerable.Range(0x15 + row * 10, 10).ToArray();
            Assert.Contains(rows, y => Enumerable.Range(0x80, 0xB8).Any(x => Ink(comfort.Pixels, x, y)));
            firstDate.Add(Enumerable.Range(0xF8, 0x40).First(x => rows.Any(y => Ink(comfort.Pixels, x, y))));
        }
        Assert.True(firstDate.Max() - firstDate.Min() <= 2, string.Join(", ", firstDate));
        Assert.DoesNotContain(Enumerable.Range(0x15 + 3 * 10, 0x60).SelectMany(y => Enumerable.Range(0x90, 0xA8).Select(x => At(comfort.Pixels, x, y))), c => c is 0x12);

        if (Environment.GetEnvironmentVariable("DARKLANDS_LOADLIST_SHOTS") is { Length: > 0 } shots)
        {
            Directory.CreateDirectory(shots);
            foreach (var (name, shown) in new[] { ("load-classic", classic), ("load-comfort", comfort) })
            {
                File.WriteAllBytes(Path.Combine(shots, name + ".idx"), shown.Pixels);
                File.WriteAllBytes(Path.Combine(shots, name + ".pal"), shown.Palette.SelectMany(BitConverter.GetBytes).ToArray());
            }
        }
    }

    /// <summary>The comfort list's details have the date and time a game was saved whole, to the last digit of the widest one.</summary>
    [Theory]
    [InlineData(2026, 12, 29, 18, 29)]
    [InlineData(2026, 8, 28, 20, 8)]
    [InlineData(2046, 10, 26, 22, 56)]
    [InlineData(2026, 11, 11, 11, 11)]
    public void TheDetailsHaveTheWholeDate(int year, int month, int day, int hour, int minute)
    {
        if (GameFolder.Files is not { } files || Copy(files, "DKSAVE1.SAV") is not { } folder)
        {
            return;
        }
        File.SetLastWriteTime(Path.Combine(folder.Path, "DKSAVE1.SAV"), new DateTime(year, month, day, hour, minute, 0));
        var host = new KeyHost();
        var ui = new GameUi(host, new GameAssets(files)) { ComfortInterface = true };
        new LoadGameScreen(ui, folder, Content.Formats.Saves.LoadScreenTexts.Decode(files.Read("DARKLAND.EXE"))).Run(fromStartScreen: true, _ => null);

        // the line's ink from the plates' left edge to the list's box, against the same words drawn where nothing cuts them
        const int left = 0x46, top = 0x63 + 3 * 9 + 4;
        var width = ui.Text.Measure($"{year}-{month:00}-{day:00} {hour:00}:{minute:00}");
        ui.Canvas.Fill(0, 0, Screen.Width, 20, 0);
        ui.Text.Draw(ui.Canvas, 0, 0, $"{year}-{month:00}-{day:00} {hour:00}:{minute:00}", 0x10);
        string Ink(byte[] pixels, int x, int y) =>
            string.Join('/', Enumerable.Range(0, 8).Select(row => string.Concat(Enumerable.Range(0, width).Select(column => pixels[(y + row) * Screen.Width + x + column] == 0x10 ? '#' : '.'))));
        Assert.Equal(Ink([.. ui.Canvas.Screen.Pixels], 0, 0), Ink(host.Last!, left, top));
    }

    /// <summary>
    /// A game saved on a mod's map is listed with its place and, where there is room, its land; the date after them is always whole, with the
    /// longest names a map can have (20 letters of the widest a place, 31 a land) and with the mod's mark at the end of the line too.
    /// </summary>
    [Theory]
    [InlineData("Harbour", "Northland")]
    [InlineData("Harbour Town", "The Northland")]
    [InlineData("WWWWWWWWWWWWWWWWWWWW", "WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW")]
    public void TheDateOfAGameOnAMapIsNeverCut(string place, string land)
    {
        if (GameFolder.Files is not { } files || Copy(files, "DKSAVE1.SAV") is not { } folder)
        {
            return;
        }
        // the same game three times: as it is, and (by the mark in its header, docs/SAVES.md) saved on the map at a place of a short name, and at the one asked for
        var plain = File.ReadAllBytes(Path.Combine(folder.Path, "DKSAVE1.SAV"));
        var marked = (byte[])plain.Clone();
        "MP"u8.CopyTo(marked.AsSpan(0xED));
        foreach (var (name, at) in new[] { ("DKSAVE2", "Hill"), ("DKSAVE3", place) })
        {
            File.WriteAllBytes(Path.Combine(folder.Path, name + ".SAV"), marked);
            File.WriteAllText(Path.Combine(folder.Path, name + ".MODS.JSON"), new System.Text.Json.Nodes.JsonObject
            {
                ["format"] = 2, ["save"] = name + ".SAV", ["sha256"] = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(marked)),
                ["mods"] = new System.Text.Json.Nodes.JsonArray(new System.Text.Json.Nodes.JsonObject { ["id"] = "test-land", ["name"] = "Test Land", ["version"] = "1.0.0" }),
                ["maps"] = new System.Text.Json.Nodes.JsonObject { ["on"] = new System.Text.Json.Nodes.JsonObject { ["map"] = "test-land:northland", ["name"] = land, ["place"] = at } },
            }.ToJsonString());
        }
        Assert.Equal((place, ("test-land:northland", land)), (folder.Summary("DKSAVE3.SAV").Place, folder.Summary("DKSAVE3.SAV").Map!.Value));
        var labels = Content.Formats.Saves.LoadScreenTexts.Decode(files.Read("DARKLAND.EXE"));

        (byte[] Pixels, uint[] Palette) Shown(bool clean, bool comfort)
        {
            var host = new KeyHost();
            var ui = new GameUi(host, new GameAssets(files)) { ComfortInterface = comfort };
            ui.Options.CleanDrawing = clean;
            new LoadGameScreen(ui, folder, labels).Run(fromStartScreen: true, _ => null);
            return (host.Last!, host.LastPalette!);
        }

        foreach (var clean in new[] { false, true })
        {
            var (pixels, palette) = Shown(clean, comfort: false);
            // the end of a row's first line, up to its last ink before the mark's corner; the first row, the game at home, has the date whole
            string End(int row)
            {
                var top = (row << 4) + 6;
                bool Ink(int x, int y) => pixels[(top + y) * Screen.Width + x] is 0x10 or 0x12;
                var limit = clean && row > 1 ? 0x136 : 0x13C;
                var last = Enumerable.Range(0xC5, limit - 0xC5).Last(x => Enumerable.Range(0, 7).Any(y => Ink(x, y)));
                return string.Join('/', Enumerable.Range(0, 7).Select(y => string.Concat(Enumerable.Range(last - 44, 45).Select(x => Ink(x, y) ? '#' : '.'))));
            }
            Assert.Equal(End(1), End(2));
            Assert.Equal(End(1), End(3));
            Shot(pixels, palette, $"load-{place.Length}-{(clean ? "marked" : "plain")}");
        }
        // the comfort list, with the details of the first row beside it
        var details = Shown(clean: true, comfort: true);
        Shot(details.Pixels, details.Palette, $"load-{place.Length}-comfort");

        static void Shot(byte[] pixels, uint[] palette, string name)
        {
            if (Environment.GetEnvironmentVariable("DARKLANDS_LOADLIST_SHOTS") is { Length: > 0 } shots)
            {
                Directory.CreateDirectory(shots);
                File.WriteAllBytes(Path.Combine(shots, name + ".idx"), pixels);
                File.WriteAllBytes(Path.Combine(shots, name + ".pal"), palette.SelectMany(BitConverter.GetBytes).ToArray());
            }
        }
    }

    /// <summary>A mod that is switched on but refused is not called switched off: the player is sent to the log.</summary>
    [Fact]
    public void ARefusedModIsNotCalledSwitchedOff()
    {
        var folder = Path.Combine(TempCopies.Create("darklands-refused-"), "test-land");
        Directory.CreateDirectory(folder);
        // (refused for want of all else a manifest needs)
        File.WriteAllText(Path.Combine(folder, "mod.json"), """{ "spec": 1, "id": "test-land" }""");
        var refused = Simulation.Mods.ModSet.Load([Content.ModFolders.Read(folder)]);
        Assert.Empty(refused.Played);
        var map = new Persistence.MapLoaded(Persistence.LeftAbroad.ModNotPlayed, "test-land:northland", "Northland", new("test-land", "Test Land", "1.0.0"));
        Assert.Equal(Persistence.LeftAbroad.MapNotUsable, DarklandsGame.WhyNotThere(map, refused));
        Assert.Equal(Persistence.LeftAbroad.ModNotPlayed, DarklandsGame.WhyNotThere(map, Simulation.Mods.ModSet.None()));
        Assert.Equal(Persistence.LeftAbroad.MapGone, DarklandsGame.WhyNotThere(map with { Why = Persistence.LeftAbroad.MapGone }, refused));
        Assert.Null(DarklandsGame.WhyNotThere(map with { Why = null }, refused));
    }

    private static int Key(char c) => Keys.ForCharacter(c);

    /// <summary>A copy of some of the player's saved games in a new temporary folder.</summary>
    private static SaveFolder? Copy(GameFiles files, params string[] names)
    {
        var saves = Path.Combine(files.Root, "SAVES");
        if (!names.All(n => File.Exists(Path.Combine(saves, n))))
        {
            return null;
        }
        var copy = TempCopies.Create("darklands-load-screen-");
        foreach (var n in names)
        {
            File.Copy(Path.Combine(saves, n), Path.Combine(copy, n));
        }
        return new SaveFolder(copy);
    }

    /// <summary>A host that types the given keys, one per frame, then Esc forever.</summary>
    private sealed class KeyHost(params int[] keys) : IHost, IVideo, IInput, IClock, IAudio
    {
        private readonly Queue<int> _keys = new(keys);
        private long _now;
        private int _frames;

        public IVideo Video => this;
        public IInput Input => this;
        public IAudio Audio => this;
        public IClock Clock => this;
        public bool QuitRequested => false;
        public MouseState Mouse => new(0, 0, MouseButtons.None);
        public bool ShiftHeld => false;
        public long Milliseconds => _now;

        /// <summary>The pixels last shown.</summary>
        public byte[]? Last { get; private set; }

        /// <summary>The colours last shown.</summary>
        public uint[]? LastPalette { get; private set; }

        public void Present(Screen screen)
        {
            Last = (byte[])screen.Pixels.Clone();
            LastPalette = (uint[])screen.Palette.Clone();
        }

        public void Pump()
        {
        }

        public bool TryReadKey(out int key)
        {
            // A key every few frames, so that the timed boxes run out first.
            if (++_frames % 3 != 0)
            {
                key = 0;
                return false;
            }
            key = _keys.Count > 0 ? _keys.Dequeue() : Keys.Escape;
            return true;
        }

        public void Sleep(int milliseconds) => _now += milliseconds;

        public void PlayMusic(int tune)
        {
        }

        public void StopMusic()
        {
        }

        public void PlaySound(int effect)
        {
        }
    }
}
