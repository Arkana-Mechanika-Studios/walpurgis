using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Characters.Creation;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Simulation;

namespace Darklands.Battles.Tests;

/// <summary>
/// The member sheet opened from the "Create a new party" menu and the gear trick (OriginalBehaviour.FixNoGivesAtCreation, GEAR-1 and
/// GEAR-2): in the Original rules the sheet gives as in a game, so a kit given away comes back when its owner is deleted from the
/// party and added again; in the Fixed and Restored rules the menu's sheet gives nothing (1..5, Shift + 1..5, a drag onto a member's
/// row) while viewing and readying work as always, and the sheet of a begun game gives as before.
/// </summary>
public sealed class CreationSheetGivesTests
{
    /// <summary>A host that plays one frame per pump (a key, the mouse, Shift held), then idles until the sheet is left.</summary>
    private sealed class FrameHost(IEnumerable<(int Key, MouseState Mouse, bool Shift)> frames) : IHost, IVideo, IInput, IClock
    {
        private readonly Queue<(int Key, MouseState Mouse, bool Shift)> _frames = new(frames);
        private int _key;
        private int _idle;
        private long _now;

        public IVideo Video => this;
        public IInput Input => this;
        public IAudio Audio { get; } = new SilentAudio();
        public IClock Clock => this;
        public bool QuitRequested { get; private set; }
        public MouseState Mouse { get; private set; } = new(5, 5, MouseButtons.None);
        public bool ShiftHeld { get; private set; }
        public long Milliseconds => _now;

        public void Present(Screen screen) { }

        public void Sleep(int milliseconds) => _now += Math.Max(1, milliseconds);

        public bool TryReadKey(out int key)
        {
            (key, _key) = (_key, 0);
            return key != 0;
        }

        public void Pump()
        {
            _now += 10;
            if (!_frames.TryDequeue(out var frame))
            {
                QuitRequested = ++_idle > 1000;
                (_key, Mouse) = (0, Mouse with { Buttons = MouseButtons.None });
                return;
            }
            (_key, Mouse, ShiftHeld) = frame;
        }
    }

    /// <summary>The key "2" (give to member 1) as the host reports it.</summary>
    private const int Two = 0x0332;

    private const int PackX = 100;

    /// <summary>The y of pack line n (the scroll at y 30, its lines from y 39, 8 pixels each).</summary>
    private static int Line(int n) => 39 + n * 8 + 3;

    private static IEnumerable<(int, MouseState, bool)> Idle(int n, int x = 5, int y = 5) =>
        Enumerable.Repeat((0, new MouseState(x, y, MouseButtons.None), false), n);

    private static IEnumerable<(int, MouseState, bool)> Key(int key, bool shift = false, int idle = 1) =>
        new[] { (key, new MouseState(5, 5, MouseButtons.None), shift) }.Concat(Idle(idle));

    /// <summary>The left button pressed at (x, y), the pointer moved with it held to (tx, ty), let go there.</summary>
    private static IEnumerable<(int, MouseState, bool)> Drag(int x, int y, int tx, int ty, bool shift = false) =>
        Enumerable.Repeat((0, new MouseState(x, y, MouseButtons.Left), shift), 3)
            .Concat(Enumerable.Repeat((0, new MouseState(tx, ty, MouseButtons.Left), shift), 3))
            .Concat(Enumerable.Repeat((0, new MouseState(tx, ty, MouseButtons.None), shift), 3))
            .Concat(Idle(60, tx, ty));

    /// <summary>Opens the Pack on member 0's sheet (Down three times, Enter).</summary>
    private static IEnumerable<(int, MouseState, bool)> OpenPack() =>
        Key(Keys.Down).Concat(Key(Keys.Down)).Concat(Key(Keys.Down)).Concat(Key(Keys.Enter, idle: 60));

    /// <summary>
    /// A game of the creation menu's kind: the menu's party (members 0 and 1 of a new game, member 0 with three stacks of its own)
    /// on a game that runs the 1992 rules (CharacterCreationScreen.SheetState keeps Faithful), and the sheet with the player's
    /// rules in <c>CreationMenu</c> when <paramref name="creationMenu"/> is given (null: the sheet of a begun game).
    /// </summary>
    private static (GameState State, CreationRoster Roster)? Play(OriginalBehaviour? creationMenu, IEnumerable<(int, MouseState, bool)> input,
        Action<GameState>? setUp = null)
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var frames = Idle(2).Concat(OpenPack()).Concat(input).Concat(Key(Keys.Escape)).Concat(Key(Keys.Escape));
        var host = new FrameHost(frames);
        var world = WorldData.Load(files);
        var ui = new GameUi(host, new GameAssets(files));
        var state = NewGame.Quickstart(world, 1, () => 1);
        state.Data = world;
        ThreeStacks(state, state.Party.Slot(0));
        // the menu's roster: the new game's members as the menu's characters, the first two added to the party
        var roster = new CreationRoster(state.Party.Slots.Select(c => c.Copy()), [.. Enumerable.Range(0, 5).Select(i => new byte[24])]);
        roster.AddToParty(0, "F01");
        roster.AddToParty(1, "F01");
        state.Party = roster.ToParty(1)!;
        setUp?.Invoke(state);
        var panel = new PartyPanel(ui.Assets);
        var formulas = FormulaBook.Load(ui.Assets.Files, world);
        var sheet = new CharacterSheetScreen(ui, panel, formulas, world.Items.Saints.Select(s => s.FullName).ToList(), new AlchemyScreen(ui, panel, formulas))
        {
            PartySize = () => 0,
            CreationMenu = creationMenu,
        };
        sheet.Show(state, 0);
        Assert.False(host.QuitRequested);
        return (state, roster);
    }

    /// <summary>Three stacks in a member's pack: a hand weapon not readied, two items that are no hand weapons (the second two of them).</summary>
    private static void ThreeStacks(GameState s, Character m)
    {
        var weapon = Enumerable.Range(1, 0x40).First(c => (s.Item(c).Flags & Darklands.Core.Items.ItemFlags.HandWeapon) != 0);
        var others = Enumerable.Range(1, 0x40).Where(c => c != weapon && (s.Item(c).Flags & Darklands.Core.Items.ItemFlags.HandWeapon) == 0).Take(2).ToArray();
        m.Weapon = EquippedItem.None;
        m.Pack.Stacks = 3;
        m.Pack[0] = new ItemStack(weapon, s.Item(weapon).Type, 25, 1, s.Item(weapon).Weight);
        m.Pack[1] = new ItemStack(others[0], s.Item(others[0]).Type, 20, 1, s.Item(others[0]).Weight);
        m.Pack[2] = new ItemStack(others[1], s.Item(others[1]).Type, 20, 2, s.Item(others[1]).Weight);
    }

    private static int Items(Character m) => Enumerable.Range(0, Math.Max(0, (int)m.Pack.Stacks)).Sum(i => m.Pack[i].Count);

    public static TheoryData<RulePreset, bool> Presets => new()
    {
        { RulePreset.Original, false },
        { RulePreset.Fixed, true },
        { RulePreset.Restored, true },
    };

    [Theory]
    [MemberData(nameof(Presets))]
    public void TheSwitchIsOffInOriginalAndOnInFixedAndRestored(RulePreset preset, bool on)
    {
        Assert.Equal(on, OriginalBehaviour.Of(preset).FixNoGivesAtCreation);
        Assert.False(OriginalBehaviour.Faithful.FixNoGivesAtCreation);
    }

    /// <summary>
    /// The trick through the sheet: member 0 gives its three stacks to member 1 (Shift + 2), is deleted from the party and added
    /// again. In Original the kit is back and member 1 keeps the given items too; in Fixed and Restored nothing was given.
    /// </summary>
    [Theory]
    [MemberData(nameof(Presets))]
    public void TheKitComesBackOnlyInTheOriginalRules(RulePreset preset, bool on)
    {
        var giveAll = Enumerable.Range(0, 3).SelectMany(_ => Key(Two, shift: true, idle: 10));
        if (Play(OriginalBehaviour.Of(preset), giveAll) is not { } run)
        {
            return;
        }
        var (state, roster) = run;
        var receiver = roster.Member(1)!;
        var had = Items(roster.Characters[1]);
        Assert.Equal(on ? 4 : 0, Items(roster.Member(0)!));
        Assert.Equal(on ? had : had + 4, Items(receiver));

        roster.DropFromParty(0);
        roster.AddToParty(0, "F01");
        // the kit is read from the menu's record again: in Original member 1 now holds it too
        Assert.Equal(4, Items(roster.Member(0)!));
        Assert.Equal(on ? had : had + 4, Items(state.Party.Slot(1)));
    }

    /// <summary>On the creation menu the sheet gives nothing with the fix on: 2, Shift + 2 and a drag onto member 1's row (with and without Shift).</summary>
    [Theory]
    [MemberData(nameof(Presets))]
    public void EveryWayToGiveDoesNothingOnTheCreationMenuWithTheFix(RulePreset preset, bool on)
    {
        var ways = new[]
        {
            Key(Two, idle: 10),
            Key(Two, shift: true, idle: 10),
            Drag(PackX, Line(2), 20, 60),
            Drag(PackX, Line(2), 20, 60, shift: true),
        };
        foreach (var way in ways)
        {
            if (Play(OriginalBehaviour.Of(preset), way) is not { } run)
            {
                return;
            }
            var state = run.State;
            var given = 4 - Items(state.Party.Slot(0));
            Assert.True(on ? given == 0 : given > 0, $"{preset}: {given} given");
        }
    }

    /// <summary>With the fix on the menu's sheet still readies: a hand weapon dragged onto the equipment box is readied.</summary>
    [Fact]
    public void ReadyingStillWorksOnTheCreationMenuWithTheFix()
    {
        if (Play(OriginalBehaviour.Of(RulePreset.Fixed), Drag(PackX, Line(0), 220, 110)) is not { } run)
        {
            return;
        }
        var state = run.State;
        var m = state.Party.Slot(0);
        Assert.Equal(25, m.Weapon.Quality);
        Assert.Equal(4, Items(m));
    }

    /// <summary>After Begin the Adventure (the sheet of a game, no creation menu) the Fixed and Restored rules give as always.</summary>
    [Theory]
    [InlineData(RulePreset.Fixed)]
    [InlineData(RulePreset.Restored)]
    public void TheSheetOfABegunGameGivesAsAlways(RulePreset preset)
    {
        if (Play(null, Key(Two, shift: true, idle: 10), s => s.Behaviour = OriginalBehaviour.Of(preset)) is not { } run)
        {
            return;
        }
        var state = run.State;
        Assert.Equal(3, Items(state.Party.Slot(0)));
    }
}
