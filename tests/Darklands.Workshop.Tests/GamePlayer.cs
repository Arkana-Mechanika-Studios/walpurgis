using Darklands.Content;
using Darklands.Rendering;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Tactics;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The game itself, played on a host without a window by somebody who looks before he presses a key: his way is a list of steps that
/// reads the game between them (which card, which town, whether a menu is open), and each step says how many frames he waits next.
/// </summary>
/// <remarks>
/// It is the whole program behind the screen, as the player's: the mod, the scenario a Try hands over, the saved games. With
/// DARKLANDS_WALK_SHOTS set to a folder its pictures and a list of all it chose are kept there.
/// </remarks>
internal sealed class GamePlayer : IHost, IVideo, IInput, IClock
{
    /// <summary>The card of the travel map.</summary>
    public const int Map = 0x0C;

    /// <summary>A town's cards: before its walls, its gate and its wharf, the main street, and what that leads to.</summary>
    public const int Outside = 0x04, Gate = 0x02, GateAtNight = 0x03, Street = 0x06, StreetAtNight = 0x08, Market = 0x15, MarketAtNight = 0x16,
        Inn = 0x1D, InnAtNight = 0x1E, Docks = 0x1F, WayOut = 0x3A, Wharf = 0x5A;

    /// <summary>
    /// The line that leads towards the main street, counted from 0, on the cards where it is not the last one. Those without a name here:
    /// the side streets and the square by day and at night, the churches, the crafts, the docks at night, the grove, the town hall, a church.
    /// </summary>
    private static readonly Dictionary<int, int> ToTheStreet = new()
    {
        [Outside] = 0, [Gate] = 0, [Market] = 6, [MarketAtNight] = 5, [Inn] = 6, [InnAtNight] = 6, [0x09] = 0, [0x0A] = 0, [0x12] = 4, [0x13] = 3,
        [0x14] = 4, [0x19] = 2, [0x20] = 1, [0x21] = 3, [0x22] = 3, [0x2B] = 3, [0x34] = 5, [Wharf] = 1,
    };

    /// <summary>The line of the main street to what it leads to; the way out is its last.</summary>
    private static readonly Dictionary<int, int> FromTheStreet = new() { [Market] = 1, [Inn] = 4, [Docks] = 5 };

    // longer than any way here; a game that hangs ends with a message instead of never
    private const int MostFrames = 2_000_000;

    private readonly Queue<int> _keys = new();
    private readonly string _name;
    private readonly Dictionary<(string Town, int Card, int Line), int> _chosen = [];
    private IEnumerator<int>? _steps;
    private int _wait, _frames, _fighting, _shots;

    private GamePlayer(string name) => _name = name;

    public DarklandsGame Game { get; private set; } = null!;

    /// <summary>The game being played.</summary>
    public GameState State => Game.Playing ?? throw new InvalidOperationException($"{_name}: no game is played any more");

    /// <summary>What was done and seen, line by line.</summary>
    public List<string> Told { get; } = [];

    /// <summary>The cards whose menu was open, with the town they were in.</summary>
    public HashSet<(string Town, int Card)> Menus { get; } = [];

    /// <summary>The screens that came up before a menu did, by the card they belong to: a shop's, a sheet, a message.</summary>
    public HashSet<(string Town, int Card, string Screen)> Screens { get; } = [];

    public int Battles { get; private set; }

    /// <summary>
    /// Plays <paramref name="way"/> from a scenario or a saved game to its end, with the mod in <paramref name="mod"/>, in the fixed rules
    /// (a map is never played in the original's), and returns what was seen.
    /// </summary>
    public static GamePlayer Play(string name, GameFiles files, string mod, string saves, GameScenario? start, string? save,
        Func<GamePlayer, IEnumerable<IEnumerable<int>>> way)
    {
        var mods = ModSet.Load([ModFolders.Read(mod)], game: GameData.For(files));
        Assert.True(mods.Played.Count == 1, string.Join("\n", mods.Log));
        var player = new GamePlayer(name);
        player.Game = new DarklandsGame(player, files)
        {
            Seed = () => 27, PartyTicks = () => 27, PlayOpening = false, ShowStartUp = false, Behaviour = OriginalBehaviour.Of(RulePreset.Fixed), Mods = mods,
            RecordedRules = true, SaveDirectory = saves, StartWithSave = save, StartAt = start is null ? null : StartAt.FromScenario(start),
        };
        player.Game.Log = player.Tell;
        player.Game.Ui.KeyboardCardMenus = true;
        player._steps = player.ToTheGame().Concat(way(player).SelectMany(step => step)).GetEnumerator();
        try
        {
            player.Game.Run();
        }
        finally
        {
            player.Keep();
        }
        return player;
    }

    // ---- what the player sees and does ----

    /// <summary>A card's menu is open and waits for a choice (a shop opened from it covers it: then it is not).</summary>
    public static bool AtAMenu => CardScreen.WordsOnTheMenu().Count > 0;

    /// <summary>How many lines of the open menu can be chosen.</summary>
    public static int Lines => Enumerable.Range(0, 20).TakeWhile(line => CardScreen.OptionPoint(line) is not null).Count();

    private string Town => Game.Playing?.Here?.Name ?? "the map";

    /// <summary>Writes a line into what was seen.</summary>
    public void Tell(string line) => Told.Add(line);

    public void Press(int key) => _keys.Enqueue(key);

    // the program has read the scenario or the saved game, and plays
    private IEnumerable<int> ToTheGame()
    {
        for (var tries = 0; Game.Playing is null; tries++)
        {
            if (tries > 200)
            {
                Assert.Fail($"{_name}: no game begins; see {Shot("no-game")}");
            }
            yield return 12;
        }
    }

    /// <summary>The party is on the travel map, with nothing in its way.</summary>
    public bool OnTheMap => State.CurrentCard == Map && !AtAMenu && !Game.Fighting && ScreenNames.Current() is "OverlandScreen";

    /// <summary>Turns the pages until a menu is open, and no fight is on; or until the party is on the travel map.</summary>
    public IEnumerable<int> ToAMenu(bool orMap = false)
    {
        for (var tries = 0; (!AtAMenu || Game.Fighting) && !(orMap && OnTheMap); tries++)
        {
            if (tries > 200)
            {
                Assert.Fail($"{_name}: no menu comes at card {State.CurrentCard:X} in {Town}; see {Shot("no-menu")}");
            }
            if (!Game.Fighting)
            {
                if (ScreenNames.Current() is { } screen && Screens.Add((Town, State.CurrentCard, screen)))
                {
                    Shot($"card-{State.CurrentCard:X}-{screen}");
                }
                // (a screen of its own, as a shop's, is left with Esc)
                Press(tries % 10 == 9 ? Keys.Escape : Keys.Space);
            }
            yield return 12;
        }
        if (AtAMenu && Menus.Add((Town, State.CurrentCard)))
        {
            Shot($"card-{State.CurrentCard:X}");
        }
    }

    /// <summary>Chooses line <paramref name="line"/> of the open menu, counted from 0 as they stand there: the hand on it, then Enter.</summary>
    public IEnumerable<int> Choose(int line)
    {
        foreach (var wait in ToAMenu())
        {
            yield return wait;
        }
        var point = CardScreen.OptionPoint(line);
        if (point is null)
        {
            Assert.Fail($"{_name}: card {State.CurrentCard:X} in {Town} has no line {line + 1}; see {Shot("no-line")}");
        }
        Tell($"{Now}: card {State.CurrentCard:X}, line {line + 1} of {Lines}");
        var key = (Town, State.CurrentCard, line);
        _chosen[key] = _chosen.GetValueOrDefault(key) + 1;
        Mouse = new MouseState(point!.Value.X, point.Value.Y, MouseButtons.None);
        yield return 3;
        Press(Keys.Enter);
        yield return 12;
    }

    /// <summary>Chooses the line of the open menu that was chosen least, the upper of two: after a while every line of every card.</summary>
    public IEnumerable<int> ChooseSomethingNew()
    {
        foreach (var wait in ToAMenu())
        {
            yield return wait;
        }
        foreach (var wait in Choose(Enumerable.Range(0, Lines).MinBy(line => _chosen.GetValueOrDefault((Town, State.CurrentCard, line)))))
        {
            yield return wait;
        }
    }

    /// <summary>
    /// Goes to a card of the town the party is in or before, by its main street, and waits there at the open menu. At night the guards are
    /// not troubled: the party waits before the walls for the day.
    /// </summary>
    public IEnumerable<int> GoTo(params int[] cards)
    {
        for (var tries = 0; ; tries++)
        {
            foreach (var wait in ToAMenu())
            {
                yield return wait;
            }
            var card = State.CurrentCard;
            if (cards.Contains(card))
            {
                break;
            }
            if (tries > 60)
            {
                Assert.Fail($"{_name}: no way to card {cards[0]:X} from {card:X} in {Town}; see {Shot("no-way")}");
            }
            foreach (var wait in Choose(card is not (Street or StreetAtNight) ? ToTheStreet.GetValueOrDefault(card, Lines - 1)
                : FromTheStreet.GetValueOrDefault(cards[0], Lines - 1)))
            {
                yield return wait;
            }
        }
    }

    /// <summary>Opens the shop behind a line of the menu, buys the first thing it offers ("Purchase an item") and leaves.</summary>
    public IEnumerable<int> Buy(int line)
    {
        foreach (var wait in Choose(line))
        {
            yield return wait;
        }
        for (var tries = 0; ScreenNames.Current() is not "BarterScreen"; tries++)
        {
            if (tries > 40)
            {
                Assert.Fail($"{_name}: no shop opens; see {Shot("no-shop")}");
            }
            yield return 12;
        }
        Screens.Add((Town, State.CurrentCard, "BarterScreen"));
        Press(Keys.ForCharacter('p'));
        yield return 20;
        Shot("bought");
        Press(Keys.Escape);
        yield return 12;
    }

    /// <summary>
    /// Walks over the travel map to a town, with the arrow keys, and stands before it. Whoever is met on the way is answered with a
    /// line not chosen yet.
    /// </summary>
    public IEnumerable<int> WalkTo(string town)
    {
        var goal = State.Locations.First(l => l.Name == town).Position;
        for (var tries = 0; ; tries++)
        {
            foreach (var wait in ToAMenu(orMap: true))
            {
                yield return wait;
            }
            if (!OnTheMap && State.CurrentCard is Outside or Gate or GateAtNight && State.Here?.Name == town)
            {
                break;
            }
            if (tries > 4000)
            {
                Assert.Fail($"{_name}: {town} is not reached from {State.MapPosition}; see {Shot("lost")}");
            }
            if (!OnTheMap)
            {
                foreach (var wait in ChooseSomethingNew())
                {
                    yield return wait;
                }
            }
            else
            {
                var (x, y) = (goal.X - State.MapPosition.X, goal.Y - State.MapPosition.Y);
                Press(Math.Abs(x) * 4 > Math.Abs(y) ? x > 0 ? Keys.Right : Keys.Left : y > 0 ? Keys.Down : Keys.Up);
                yield return 3;
            }
        }
    }

    /// <summary>Saves with the game's own dialogue (Alt-S, its name for the game, Enter).</summary>
    public IEnumerable<int> Save()
    {
        foreach (var wait in ToAMenu())
        {
            yield return wait;
        }
        Press(Keys.AltS);
        yield return 30;
        Shot("save");
        Press(Keys.Enter);
        yield return 60;
    }

    /// <summary>The day and hour, the town, the purse: a word on how things stand.</summary>
    public string Now => $"{State.Date.Day}.{State.Date.Month}., {State.Date.Hour}h, {Town}, {State.Party.Purse}";

    /// <summary>Keeps the screen as it is, when a folder is given for it; returns its name.</summary>
    public string Shot(string what)
    {
        var name = $"{_name}-{++_shots:00}-{what}";
        if (Folder is { } folder && _shown is var (pixels, palette))
        {
            Directory.CreateDirectory(folder);
            PngCodec.Write(new RgbaImage(Screen.Width, Screen.Height, [.. pixels.Select(p => palette[p] | 0xFF000000u)]), Path.Combine(folder, name + ".png"));
        }
        return name;
    }

    private static string? Folder => Environment.GetEnvironmentVariable("DARKLANDS_WALK_SHOTS") is { Length: > 0 } folder ? folder : null;

    private void Keep()
    {
        if (Folder is { } folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllLines(Path.Combine(folder, _name + ".txt"), Told);
        }
    }

    // a fight: after a moment everybody the party fights falls, as from a blow, and the field is left
    private void Fight(TacticalBattle battle)
    {
        if (++_fighting == 1)
        {
            Battles++;
            Tell($"{Now}: a fight");
        }
        if (_fighting == 40)
        {
            Shot("fight");
        }
        if (_fighting < 40)
        {
            return;
        }
        if (_fighting > 3000)
        {
            Assert.Fail($"{_name}: a fight whose place the party has to walk out of, which this player cannot; see {Shot("long-fight")}");
        }
        battle.PendingOrderMember = -1;
        if (battle.Paused)
        {
            battle.TogglePause();
        }
        for (var i = Combatant.PartySlots; i < Combatant.Count; i++)
        {
            if (battle.Battle[i].IsAble)
            {
                (battle.Battle[i].QueuedEndurance, battle.Battle[i].QueuedStrength) = (40, 100);
                Attacks.ApplyDamage(battle.Battle, i);
            }
        }
        if (_fighting % 40 == 39)
        {
            Press(Keys.Escape);
        }
    }

    // ---- the host ----

    private (byte[] Pixels, uint[] Palette)? _shown;

    public IVideo Video => this;
    public IInput Input => this;
    public IAudio Audio { get; } = new SilentAudio();
    public IClock Clock => this;
    public bool QuitRequested { get; private set; }
    public MouseState Mouse { get; private set; } = new(5, 195, MouseButtons.None);
    public bool ShiftHeld => false;
    public long Milliseconds { get; private set; }

    public void Present(Screen screen) => _shown = ([.. screen.Pixels], [.. screen.Palette]);

    public void Sleep(int milliseconds) => Milliseconds += Math.Max(1, milliseconds);

    public void MovePointer(int x, int y) => Mouse = Mouse with { X = x, Y = y };

    public bool TryReadKey(out int key) => _keys.TryDequeue(out key);

    public void Pump()
    {
        Milliseconds += 16;
        Assert.True(++_frames < MostFrames, $"{_name}: the game does not end; the last thing done: {Told.LastOrDefault()}");
        if (Game.Fighting && Game.Battles?.Current?.Tactics is { } battle)
        {
            Fight(battle);
            return;
        }
        _fighting = 0;
        if (--_wait > 0 || _steps is null || QuitRequested)
        {
            return;
        }
        if (_steps.MoveNext())
        {
            _wait = _steps.Current;
        }
        else
        {
            QuitRequested = true;
        }
    }
}
