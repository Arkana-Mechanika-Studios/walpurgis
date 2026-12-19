using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Core;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Presentation.Views;

namespace Darklands.Battles.Tests;

/// <summary>
/// The settings screen's row Sound volumes and its page (1.3, decision AUDIO-2): the row shows both volumes and opens the page; on the
/// page ← / → move a volume by 5 % and stop at 0 and 100, a click on a bar sets it there, Esc or Enter go back; each change goes at
/// once to the host's volumes (heard as the screen closes: the game's sound stands still while it is open) and to the settings file as
/// a whole number of percent; with no sound the page says so.
/// </summary>
public sealed class SettingsVolumesTests
{
    private sealed class FakeHost : ISettingsHost
    {
        public List<(int Music, int Effects)> Heard { get; } = [];

        public List<IReadOnlyDictionary<string, JsonNode?>> Written { get; } = [];

        public void SetFilter(PictureFilter filter)
        {
        }

        public void SetWindow(int width, int height, bool fullscreen)
        {
        }

        public void SetCurvature(bool on)
        {
        }

        public void SetMouseWheel(bool on)
        {
        }

        public void SetVolumes(int music, int effects) => Heard.Add((music, effects));

        public (int Width, int Height)? UsableScreen => (1600, 900);

        public (IReadOnlyList<string> Packs, IReadOnlyList<string> SoundFonts) Found() => ([], []);

        public SettingsPackKind KindOf(string folder) => SettingsPackKind.None;

        public void Write(IReadOnlyDictionary<string, JsonNode?> values) => Written.Add(values);

        /// <summary>What was written, one "key=value" a change.</summary>
        public List<string> Lines => [.. Written.Select(w => string.Join(", ", w.Select(v => $"{v.Key}={v.Value?.ToJsonString()}")))];
    }

    // a game being played (for the row Rules for this game: the screen at its fullest, 15 rows)
    private sealed class PlayedGame : IGameRules
    {
        public OriginalBehaviour? Current { get; } = OriginalBehaviour.Of(RulePreset.Fixed);

        public string? Refusal() => null;

        public RulesChanged Convert(RulePreset preset) => new(false, null, null);
    }

    private static (SettingsModel Model, FakeHost Host)? Model(GameSettings? file = null, bool game = false, string? languagePack = null)
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        file ??= new GameSettings();
        var ui = new GameUi(new BattleScreenTests.SilentHost(), new GameAssets(files));
        if (languagePack is not null)
        {
            Assert.True(ui.UseLanguagePack(languagePack, _ => { }));
        }
        var host = new FakeHost();
        var running = ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, file);
        var model = new SettingsModel(host, ui, _ => { }, running, file, new Dictionary<string, string>()) { ThisGame = game ? new PlayedGame() : null };
        return (model, host);
    }

    private static ViewInput Key(int key) => new(key, default, false);

    private static ViewInput Click(int x, int y) => new(null, new MouseState(x, y, MouseButtons.Left), true);

    // the screen opened with the row Sound volumes chosen
    private static SettingsView OnVolumesRow(SettingsModel model)
    {
        var view = model.View(Keys.AltT);
        var index = model.Rows().ToList().FindIndex(r => r.Key == "sound.volumes");
        for (var i = 0; i < index; i++)
        {
            view.Handle(Key(Keys.Down));
        }
        return view;
    }

    private static SettingRow VolumesRow(SettingsModel model) => model.Rows().Single(r => r.Key == "sound.volumes");

    [Fact]
    public void TheRowShowsBothVolumesAndOpensTheirPage()
    {
        if (Model(new GameSettings { MusicVolume = 80 }) is not var (model, host))
        {
            return;
        }
        var row = VolumesRow(model);
        Assert.Equal("Sound volumes", row.Label);
        Assert.Equal("80% / 100%", row.ValueLabel);
        Assert.False(row.CanChange);
        Assert.Equal(["sound.musicVolume", "sound.effectsVolume"], row.Page!.Select(r => r.Key));
        Assert.Equal(["Music", "Sound effects"], row.Page!.Select(r => r.Label));
        Assert.All(row.Page!, r => Assert.True(r.Level));
        Assert.Equal(["80%", "100%"], row.Page!.Select(r => r.ValueLabel));
        Assert.Equal(21, row.Page![0].Choices.Count);
        var view = OnVolumesRow(model);
        // ← leaves it closed; Enter, → and a click open it; Esc and Enter go back to the rows, the row still chosen
        view.Handle(Key(Keys.Left));
        Assert.Null(view.OpenPageKey);
        foreach (var open in new[] { Keys.Enter, Keys.Right, Keys.Space })
        {
            view.Handle(Key(open));
            Assert.Equal("sound.volumes", view.OpenPageKey);
            Assert.Equal(0, view.PageChosen);
            view.Handle(Key(open == Keys.Right ? Keys.Escape : Keys.Enter));
            Assert.Null(view.OpenPageKey);
        }
        Assert.Equal(model.Rows().ToList().FindIndex(r => r.Key == "sound.volumes"), view.Chosen);
        Assert.Empty(host.Written);
        var list = SettingsLayout.Rows(model.Rows().Count);
        var (x, y, _, _) = list.Rectangle!.Value;
        view.Handle(Click(x + 5, y + (view.Chosen * list.RowHeight!.Value) + 2));
        Assert.Equal("sound.volumes", view.OpenPageKey);
        // Back (the Close button's place) goes back; the key that opened the screen closes it from the page too
        var (cx, cy, _, _) = SettingsLayout.Close.Rectangle!.Value;
        Assert.Equal(ViewResult.Stay, view.Handle(Click(cx + 2, cy + 2)));
        Assert.Null(view.OpenPageKey);
        view.Handle(Key(Keys.Enter));
        Assert.Equal(ViewResult.Close, view.Handle(Key(Keys.AltT)));
    }

    [Fact]
    public void ArrowsMoveAVolumeByFiveStopAtItsEndsAndAreHeardAtOnceAndWritten()
    {
        if (Model() is not var (model, host))
        {
            return;
        }
        var view = OnVolumesRow(model);
        view.Handle(Key(Keys.Enter));
        view.Handle(Key(Keys.Right));   // music at 100: nothing
        view.Handle(Key(Keys.Left));
        view.Handle(Key(Keys.Left));
        view.Handle(Key(Keys.Down));
        view.Handle(Key(Keys.Left));
        Assert.Equal([(95, 100), (90, 100), (90, 95)], host.Heard);
        Assert.Equal(["sound.musicVolume=95", "sound.musicVolume=90", "sound.effectsVolume=95"], host.Lines);
        Assert.Equal("90% / 95%", VolumesRow(model).ValueLabel);
        // down to 0 and no further
        for (var i = 0; i < 25; i++)
        {
            view.Handle(Key(Keys.Left));
        }
        Assert.Equal((90, 0), host.Heard[^1]);
        Assert.Equal(3 + 19, host.Heard.Count);
        Assert.Equal("sound.effectsVolume=0", host.Lines[^1]);
        Assert.Equal("0%", VolumesRow(model).Page![1].ValueLabel);
        // ↑ / ↓ go round the page's two rows
        view.Handle(Key(Keys.Down));
        Assert.Equal(0, view.PageChosen);
        view.Handle(Key(Keys.Up));
        Assert.Equal(1, view.PageChosen);
    }

    [Fact]
    public void AClickOnABarSetsTheVolumeThereAndTheHeldPointerDragsIt()
    {
        if (Model() is not var (model, host))
        {
            return;
        }
        var view = OnVolumesRow(model);
        view.Handle(Key(Keys.Enter));
        var list = SettingsLayout.Rows(2);
        var (x, y, _, _) = list.Rectangle!.Value;
        var step = list.RowHeight!.Value;
        var bar = x + SettingsLayout.ValueColumn;
        view.Handle(Click(bar, y + step + 3));                                   // the left end of Sound effects' bar: 0
        view.Handle(Click(bar + SettingsLayout.BarWidth - 1, y + 3));            // the right end of Music's: 100, already
        view.Handle(Click(bar + (SettingsLayout.BarWidth / 2), y + 3));          // its middle: 50
        // held and moved along the bar: dragged (one change a step of 5 %)
        view.Handle(new ViewInput(null, new MouseState(bar + (SettingsLayout.BarWidth / 4), y + 3, MouseButtons.Left), false));
        // a click on a label only chooses its row
        view.Handle(Click(x + 2, y + step + 3));
        Assert.Equal(1, view.PageChosen);
        Assert.Equal(["sound.effectsVolume=0", "sound.musicVolume=50", "sound.musicVolume=25"], host.Lines);
        Assert.Equal("25% / 0%", VolumesRow(model).ValueLabel);
        Assert.Equal(0, SettingsLayout.LevelAt(bar, 21));
        Assert.Equal(20, SettingsLayout.LevelAt(bar + SettingsLayout.BarWidth - 1, 21));
        Assert.Null(SettingsLayout.LevelAt(bar - 10, 21));
        Assert.Null(SettingsLayout.LevelAt(bar + SettingsLayout.BarWidth + 10, 21));
    }

    [Fact]
    public void AVolumeOffTheStepsIsShownInItsPlaceAndBadValuesChangeNothing()
    {
        if (Model(new GameSettings { MusicVolume = 73 }) is not var (model, host))
        {
            return;
        }
        var music = VolumesRow(model).Page![0];
        Assert.Equal("73%", music.ValueLabel);
        Assert.Equal("75", music.Stepped(1)!.Value);
        Assert.Equal("70", music.Stepped(-1)!.Value);
        model.Carry(new("sound.musicVolume", "150"));
        model.Carry(new("sound.musicVolume", "-5"));
        model.Carry(new("sound.musicVolume", "loud"));
        model.Carry(new("sound.volumes", ""));
        Assert.Empty(host.Heard);
        Assert.Empty(host.Written);
        Assert.Equal("73%", VolumesRow(model).Page![0].ValueLabel);
    }

    [Fact]
    public void WithNoSoundThePageSaysSoAndKeepsTheVolumes()
    {
        if (Model(new GameSettings { SoundCard = "none" }) is not var (model, host))
        {
            return;
        }
        var page = VolumesRow(model).Page!;
        Assert.All(page, r => Assert.Equal("The game runs with no sound (No sound, or --no-audio). The volumes are kept for later.", r.Note));
        model.Carry(new("sound.effectsVolume", "40"));
        Assert.Equal(["sound.effectsVolume=40"], host.Lines);
        // with sound, each row's note says what it covers
        if (Model() is var (withSound, _))
        {
            Assert.Equal(["The game's pieces. Heard as the screen closes.", "The battles' sounds, the opening's clips, the ending's speech. Heard as the screen closes."],
                VolumesRow(withSound).Page!.Select(r => r.Note));
        }
    }

    /// <summary>A language pack that holds the texts of the row and its page shows them there, its placeholders filled.</summary>
    [Fact]
    public void APackThatHoldsTheTextsShowsThemOnTheRowAndThePage()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var folder = Path.Combine(Path.GetTempPath(), "dl-volumes-pack-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "text", "de"));
            File.WriteAllText(Path.Combine(folder, "pack.json"), """{ "language": "de" }""");
            File.WriteAllLines(Path.Combine(folder, "text", "de", "ui.ftl"),
            [
                "id-rw-settings-row-volumes = Lautstärke",
                "id-rw-settings-volumes-value = Musik { $music } %, Effekte { $effects } %",
                "id-rw-settings-volumes-music = Musik",
                "id-rw-settings-volumes-effects = Geräusche",
                "id-rw-settings-volumes-level = { $percent } %",
                "id-rw-settings-volumes-music-note = Die Stücke des Spiels.",
                "id-rw-settings-volumes-keys = Pfeile: Zeile, Lautstärke. Esc: zurück.",
                "id-rw-settings-back = Zurück",
            ]);
            if (Model(new GameSettings { MusicVolume = 60 }, languagePack: folder) is not var (model, _))
            {
                return;
            }
            var row = VolumesRow(model);
            Assert.Equal("Lautstärke", row.Label);
            Assert.Equal("Musik 60 %, Effekte 100 %", row.ValueLabel);
            Assert.Equal(["Musik", "Geräusche"], row.Page!.Select(r => r.Label));
            Assert.Equal(["60 %", "100 %"], row.Page!.Select(r => r.ValueLabel));
            Assert.Equal("Die Stücke des Spiels.", row.Page![0].Note);
            // a text the pack lacks keeps its English
            Assert.Equal("Enter: the volumes of the music and of the sound effects.", row.Note);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    /// The page is drawn as the screen's rows are: its title the row's label, a bar a volume filled as far as it goes, Back in the Close
    /// button's place, the page's keys. With DARKLANDS_SETTINGS_SHOTS set to a folder, the screen with the row chosen and the page are
    /// written there as PNG files (320x200, as the game draws them).
    /// </summary>
    [Fact]
    public void ThePageIsDrawnInTheScreensStyleWithItsBars()
    {
        if (Model(new GameSettings { MusicVolume = 50, EffectsVolume = 100 }, game: true) is not var (model, _) || GameFolder.Files is not { } files)
        {
            return;
        }
        Assert.Equal(15, model.Rows().Count);
        var view = OnVolumesRow(model);
        var rowsShot = Frame(files);
        view.Draw(rowsShot);
        view.Handle(Key(Keys.Enter));
        var pageShot = Frame(files);
        view.Draw(pageShot);
        // the bars: Music's filled half way, Sound effects' all the way, in the rope's middle brown
        var list = SettingsLayout.Rows(2);
        var (x, y, _, _) = list.Rectangle!.Value;
        int Filled(int row) => Enumerable.Range(x + SettingsLayout.ValueColumn, SettingsLayout.BarWidth)
            .Count(px => pageShot.Pixels[((y + (row * list.RowHeight!.Value) + 4) * Screen.Width) + px] == 0x84);
        Assert.Equal(SettingsLayout.BarWidth - 4, Filled(1));
        Assert.Equal((SettingsLayout.BarWidth - 4) / 2, Filled(0));
        if (Environment.GetEnvironmentVariable("DARKLANDS_SETTINGS_SHOTS") is { Length: > 0 } shots)
        {
            Directory.CreateDirectory(shots);
            PngWriter.Write(rowsShot, Path.Combine(shots, "settings-volumes-row.png"));
            PngWriter.Write(pageShot, Path.Combine(shots, "settings-volumes-page.png"));
        }
    }

    // a game frame under the screen: the load screen's picture with its palette
    private static Screen Frame(GameFiles files)
    {
        var screen = new Screen();
        var assets = new GameAssets(files);
        if (assets.PictureExists("loadscrn"))
        {
            var picture = assets.Picture("loadscrn");
            new Canvas(screen).Draw(picture.Image, 0, 0);
            if (picture.EmbeddedPalette is { } chunk)
            {
                for (var i = chunk.StartIndex; i <= chunk.EndIndex && i < chunk.Entries.Count; i++)
                {
                    if (chunk.Entries[i] is { } rgb)
                    {
                        screen.Palette[i] = 0xFF000000u | (uint)rgb.R << 16 | (uint)rgb.G << 8 | rgb.B;
                    }
                }
            }
        }
        return screen;
    }
}
