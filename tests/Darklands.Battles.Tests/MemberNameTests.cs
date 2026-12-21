using Darklands.Content;
using Darklands.Core.Characters;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Simulation;

namespace Darklands.Battles.Tests;

/// <summary>
/// A party member's name as shown with a translation pack (GitHub issue 20): the Quickstart members' English names in the pack's words
/// (the keys the translator's template offers), a typed name as typed and never translated, nothing changed without a pack; the name
/// box takes Cyrillic letters only with a pack and typed names on, through the host's text input. The pack's words are made up here.
/// </summary>
public sealed class MemberNameTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dl-member-names-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    // a pack translating the first Quickstart member's full and short names (DS:0E50 / DS:0E61), with the Russian sample's pixel fonts
    private string Pack()
    {
        // the pixel fonts' pictures read as the hosts read them
        FontPack.ReadImage = Darklands.Rendering.PngCodec.ReadAlpha;
        Directory.CreateDirectory(Path.Combine(_folder, "text", "ru"));
        File.WriteAllText(Path.Combine(_folder, "pack.json"), """{ "language": "ru" }""");
        File.WriteAllText(Path.Combine(_folder, "text", "ru", "names.ftl"), "exe-ds-0e50 = Первая Участница\nexe-ds-0e61 = Первая\n");
        var fonts = Path.Combine(Root(), "docs", "language-samples", "sample-ru", "fonts");
        Directory.CreateDirectory(Path.Combine(_folder, "fonts"));
        foreach (var file in Directory.GetFiles(fonts))
        {
            File.Copy(file, Path.Combine(_folder, "fonts", Path.GetFileName(file)));
        }
        return _folder;
    }

    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Darklands.slnx")))
        {
            dir = dir.Parent;
        }
        return dir!.FullName;
    }

    [Fact]
    public void AQuickstartMembersEnglishNameIsShownInThePacksWords()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var ui = new GameUi(new BattleScreenTests.SilentHost(), new GameAssets(files));
        var world = WorldData.Load(files);
        var party = NewGame.Quickstart(world, 1, () => 1).Party;
        var first = party.Slots[0];
        var second = party.Slots[1];
        // no pack: the records' names, as always
        Assert.Equal(first.Name, ui.MemberName(first));
        Assert.Equal(first.ShortName, ui.MemberShortName(first));

        Assert.True(ui.UseLanguagePack(Pack(), _ => { }));
        Assert.Equal("Первая Участница", ui.MemberName(first));
        Assert.Equal("Первая", ui.MemberShortName(first));
        // a name the pack has no words for stays the record's
        Assert.Equal(second.Name, ui.MemberName(second));
        // the record is never changed
        Assert.Equal(world.QuickstartNames[0].Name, first.Name);
        // the battle menu's copy of a short name: the member holding it
        Assert.Equal("Первая", ui.MemberNameText(party, first.ShortName, shortName: true));
        Assert.Equal("Nobody", ui.MemberNameText(party, "Nobody", shortName: true));

        // the player typed that very name: not translated
        first.TypedName = first.Name;
        Assert.Equal(world.QuickstartNames[0].Name, ui.MemberName(first));
        // a typed Cyrillic name, its stand-in in the record: shown as typed (the pack's fonts draw it)
        second.Name = TypedNames.StandIn("Иван Петров", shortName: false);
        second.TypedName = "Иван Петров";
        Assert.Equal("Ivan Petrov", second.Name);
        Assert.Equal("Иван Петров", ui.MemberName(second));
        // renamed since: the record's name
        second.Name = "Somebody";
        Assert.Equal("Somebody", ui.MemberName(second));

        ui.Language = null;
        Assert.Equal(world.QuickstartNames[0].ShortName, ui.MemberShortName(first));
    }

    /// <summary>A host giving keys one a pump, and keeping what the game told it of the name box's typing.</summary>
    private sealed class KeyHost(params int[] keys) : IHost, IVideo, IInput, IClock
    {
        private readonly Queue<int> _keys = new(keys);
        private int _key;
        private long _now;

        public IVideo Video => this;
        public IInput Input => this;
        public IAudio Audio { get; } = new SilentAudio();
        public IClock Clock => this;
        public bool QuitRequested => false;
        public MouseState Mouse => new(5, 5, MouseButtons.None);
        public bool ShiftHeld => false;
        public long Milliseconds => _now;
        public List<bool> Typing { get; } = [];

        public bool UnicodeTyping
        {
            get => Typing.Count > 0 && Typing[^1];
            set => Typing.Add(value);
        }

        public void Present(Screen screen)
        {
        }

        public void Sleep(int milliseconds) => _now += Math.Max(1, milliseconds);

        public bool TryReadKey(out int key)
        {
            key = _key;
            _key = 0;
            return key != 0;
        }

        public void Pump() => _key = _keys.TryDequeue(out var k) ? k : Keys.Enter;
    }

    private static readonly int[] TypedIvan = [Keys.Typed('И'), Keys.Typed('в'), Keys.Typed('а'), Keys.Typed('н'), Keys.Typed('€'), Keys.ForCharacter('x'), Keys.Enter];

    [Fact]
    public void TheNameBoxTakesCyrillicOnlyWithAPackAndTypedNamesOn()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        // no pack, or the switch off: the typed letters are no keys, the box as the original's (and the host's typing never turned on)
        var host = new KeyHost(TypedIvan);
        var ui = new GameUi(host, new GameAssets(files)) { TypedNames = true };
        Assert.Equal("x", new TextInputBox(ui).Ask("Name:", 23, letters: true));
        Assert.Empty(host.Typing);

        host = new KeyHost(TypedIvan);
        ui = new GameUi(host, new GameAssets(files));
        Assert.True(ui.UseLanguagePack(Pack(), _ => { }));
        Assert.Equal("x", new TextInputBox(ui).Ask("Name:", 23, letters: true));
        Assert.Empty(host.Typing);

        // a pack and the switch on: the letters the fonts draw (not '€', no letter); the host's typing on while the box waits, then off
        host = new KeyHost(TypedIvan);
        ui = new GameUi(host, new GameAssets(files)) { TypedNames = true };
        Assert.True(ui.UseLanguagePack(_folder, _ => { }));
        Assert.Equal("Иванx", new TextInputBox(ui).Ask("Name:", 23, letters: true));
        Assert.Equal([true, false], host.Typing);

        // the save's comment box (no letters): ASCII only, as before
        host = new KeyHost(TypedIvan);
        ui = new GameUi(host, new GameAssets(files)) { TypedNames = true };
        Assert.True(ui.UseLanguagePack(_folder, _ => { }));
        Assert.Equal("x", new TextInputBox(ui).Ask("Comment:", 23));
        Assert.Empty(host.Typing);
    }
}
