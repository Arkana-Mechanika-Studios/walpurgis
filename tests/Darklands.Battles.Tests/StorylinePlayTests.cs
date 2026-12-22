using Darklands.Cards;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Tactics;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Battles.Tests;

/// <summary>
/// The sample storyline "The Grey Keep" (docs/mods/grey-keep) played through the whole game from its first card to its last, a leg at a
/// time: each leg starts from a saved game, is played by keys, and is saved again. The long walks between two legs are left out: the party is
/// set down some squares from where it goes and walks the rest. With DARKLANDS_STORY_SHOTS set to a folder every stage's picture and
/// saved game are kept there.
/// </summary>
public sealed class StorylinePlayTests
{
    private const string Id = "grey-keep";
    private const string SaveNow = "c:1F00";
    private const int Errand = 366, Delivered = 367, Forester = 368, Gate = 369, Ruin = 370, Lines = 371, Late = 372, Fires = 373, Inn = 0x1D, IronSpike = 60;

    // the other mod's cards, which begin at 366 too, as the legs name them
    private const int Others = 100000, OthersRain = Others + 368;
    private const int Map = CardDispatcher.OverlandMap;

    private static readonly string? Shots = Environment.GetEnvironmentVariable("DARKLANDS_STORY_SHOTS") is { Length: > 0 } s ? s : null;

    /// <summary>What one leg came to: the game as it stood at the end, the cards on the way, the saves made and the last picture.</summary>
    private sealed record Leg(GameState State, List<int> Cards, List<string> Saves, (byte[] Pixels, uint[] Palette) Shown);

    /// <summary>One player: the mods that are on, the rules, the folder of saved games, and the legs played.</summary>
    private sealed class Player
    {
        private readonly GameFiles _files;
        private readonly string _name;
        private int _shot;

        public Player(GameFiles files, string name, uint seed, OriginalBehaviour? rules = null, params ModManifest[] others)
        {
            (_files, _name, Seed, Rules) = (files, name, seed, rules ?? OriginalBehaviour.Faithful);
            Mods = Load([.. others, Manifest()]);
            ModPictures.ReadImage = path => Darklands.Rendering.PngCodec.Read(path) is var i ? (i.Width, i.Height, i.Argb) : default;
            FontPack.ReadImage = Darklands.Rendering.PngCodec.ReadAlpha;
            Folder = Shots is null ? TempCopies.Create("darklands-story-") : Directory.CreateDirectory(Path.Combine(Shots, name, "saves")).FullName;
        }

        /// <summary>What the game said of the mods and their saves while it was played.</summary>
        public List<string> Log { get; } = [];

        /// <summary>The number the town seal has in this player's game.</summary>
        public int Seal => GameData.With(_files, Mods.Records).NewItemCode(Id + ":town-seal")!.Value;

        public uint Seed { get; }
        public OriginalBehaviour Rules { get; }
        public ModSet Mods { get; set; }
        public string Folder { get; }
        /// <summary>The folder of the language pack played with, or null.</summary>
        public string? Language { get; init; }
        /// <summary>Done once in every leg, as soon as its game is under way: another game played in between.</summary>
        public Action? Between { get; init; }

        public ModSet Load(params ModManifest[] mods)
        {
            var set = ModSet.Load(mods, game: GameData.For(_files));
            Assert.True(set.Played.Count == mods.Length, string.Join("\n", set.Log));
            return set;
        }

        public SaveFolder Saves(ModSet? mods = null) => new(Folder) { Mods = (mods ?? Mods).Modded ? ModDungeonSaveTests.SaveMods(_files, mods ?? Mods) : null };

        public GameState Read(string save, ModSet? mods = null) => Saves(mods).Load(save, GameData.With(_files, (mods ?? Mods).Records).World).State;

        /// <summary>The card by its number in its own mod, whatever number it has in this game: the story's as it is, another mod's from <see cref="Others"/> up.</summary>
        public int Named(int card, ModSet? mods = null) => (mods ?? Mods).Cards.IdOf(card) is { } id ? (id.Mod == Id ? 0 : Others) + id.Card : card;

        /// <summary>The saved game changed and saved anew: the time and the walk between two legs.</summary>
        public string Later(string save, Action<GameState> change)
        {
            var state = Read(save);
            change(state);
            return Saves().Save(state, "later", true, true);
        }

        /// <summary>
        /// Plays from <paramref name="save"/> (or a new party in <paramref name="scenario"/>) by <paramref name="script"/>: the steps of the
        /// scripted host, and "x:menu" (until a menu is chosen from), "x:line <n>" (the pointer on line n of the menu, "last" its last line), "x:walk <key>" (until a card comes), "x:shot <name>", "x:check".
        /// </summary>
        public Leg Play(string? save, GameScenario? scenario, string[] script, ModSet? mods = null, ModDungeonPlayTests.Plays? dungeon = null, Action<GameState>? check = null)
        {
            var host = new RcPlayTests.RcHost(script);
            var game = new DarklandsGame(host, _files)
            {
                Seed = () => Seed, PartyTicks = () => (ushort)Seed, PlayOpening = false, ShowStartUp = false, Behaviour = Rules, Mods = mods ?? Mods,
                SaveDirectory = Folder, StartWithSave = save, StartAt = scenario is null ? null : StartAt.FromScenario(scenario),
            };
            game.Ui.KeyboardCardMenus = true;
            game.Log = line => Log.Add(line);
            if (Language is { } pack)
            {
                Assert.True(game.Ui.UseLanguagePack(pack, _ => { }));
            }
            var before = Saves(mods).Names().ToHashSet();
            List<int> cards = [];
            GameState? state = null;
            var (fought, awaited, walking, steps) = (0, 0, 0, 0);
            var between = Between;
            host.EveryFrame = _ =>
            {
                state = game.Playing ?? state;
                if (state is not null && Named(state.CurrentCard, mods) is var card && (cards.Count == 0 || cards[^1] != card))
                {
                    cards.Add(card);
                }
                if (state is not null && between is { } other)
                {
                    between = null;
                    other();
                }
            };
            // the script waits while a battle runs that this leg plays by itself
            host.Hold = () =>
            {
                // a walk on the map, until a card comes up
                if (walking > 0)
                {
                    Assert.True(++steps < 3000, $"{_name}: the walk leads to no card, party at {state?.MapPosition}");
                    if (state?.CurrentCard != Map)
                    {
                        walking = steps = 0;
                        return false;
                    }
                    if (steps == 25)
                    {
                        Shot(host, "walking");
                    }
                    if (steps % 3 == 0)
                    {
                        host.Press(walking);
                    }
                    return true;
                }
                // a menu awaited: Space passes the text before it
                if (awaited > 0)
                {
                    if (CardScreen.WordsOnTheMenu().Count > 0)
                    {
                        awaited = 0;
                        return true;
                    }
                    Assert.True(++awaited < 2000, $"{_name}: no menu comes on card {state?.CurrentCard}, after {string.Join(" ", cards)}");
                    if (awaited % 40 == 0)
                    {
                        // off every line: Space over one would choose it
                        host.MovePointer(5, 195);
                        host.Press(Keys.Space);
                    }
                    return true;
                }
                if (dungeon is null || !game.Fighting || game.Battles?.Current?.Tactics is not { } battle)
                {
                    return false;
                }
                if ((bool)typeof(Presentation.Battles.BattleScreen).GetField("_messageWaiting", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(game.Battles.Current)!)
                {
                    host.Press(Keys.Space);
                    return true;
                }
                battle.PendingOrderMember = -1;
                if (battle.Paused)
                {
                    battle.TogglePause();
                }
                Assert.True(fought < 5000, $"the dungeon does not end: result {battle.Battle.Result}, floor {battle.Levels.ShownIndex}");
                if (fought is 0 or 60)
                {
                    Shot(host, "dungeon-" + fought);
                }
                InBattle = (state!, battle);
                dungeon(battle, fought++);
                // the loot the foes leave is passed over
                if (fought % 40 == 39)
                {
                    host.Press(Keys.Escape);
                }
                return true;
            };
            host.Reached = step =>
            {
                var words = step.Split(' ');
                switch (words[0])
                {
                    case "menu":
                        awaited = 1;
                        break;
                    case "line":
                        var n = words[1] == "last" ? LastLine() : words[1] == "before-last" ? LastLine() - 1 : int.Parse(words[1], System.Globalization.CultureInfo.InvariantCulture);
                        Assert.True(CardScreen.OptionPoint(n) is not null, $"{_name}: no line {words[1]} on card {state?.CurrentCard}, after {string.Join(" ", cards)}, frame {host.Frames}");
                        var (x, y) = CardScreen.OptionPoint(n)!.Value;
                        host.MovePointer(x, y);
                        break;
                    case "walk":
                        walking = int.Parse(words[1], System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);
                        awaited = 0;
                        break;
                    case "shot":
                        Shot(host, words[1]);
                        break;
                    case "check":
                        check!(state!);
                        break;
                }
            };
            game.Run();
            return new Leg(state!, cards, [.. Saves(mods).Names().Where(s => !before.Contains(s))], host.Shown!.Value);
        }

        /// <summary>The game and the battle a dungeon's play is in.</summary>
        public (GameState State, TacticalBattle Battle) InBattle { get; private set; }

        private static int LastLine()
        {
            var n = 0;
            while (CardScreen.OptionPoint(n + 1) is not null)
            {
                n++;
            }
            return n;
        }

        private void Shot(RcPlayTests.RcHost host, string shot)
        {
            if (Shots is null || host.Shown is not var (pixels, palette))
            {
                return;
            }
            const int Factor = 3;
            var argb = new uint[Screen.Width * Factor * Screen.Height * Factor];
            for (var i = 0; i < argb.Length; i++)
            {
                argb[i] = palette[pixels[i / (Screen.Width * Factor) / Factor * Screen.Width + i % (Screen.Width * Factor) / Factor]] | 0xFF000000u;
            }
            Darklands.Rendering.PngCodec.Write(new Darklands.Rendering.RgbaImage(Screen.Width * Factor, Screen.Height * Factor, argb), Path.Combine(Shots, _name, $"{++_shot:D2}-{shot}.png"));
        }
    }

    private static string Root()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root!.FullName, "Darklands.slnx")))
        {
            root = root.Parent;
        }
        return root.FullName;
    }

    private static ModManifest Manifest() => ModFolders.Read(Path.Combine(Root(), "docs", "mods", Id));

    // ---- the parts of a script ----

    private static string[] Opened(string shot) => ["x:menu", "w:20", "x:shot " + shot];

    private static string[] Choose(string line) => ["x:menu", "x:line " + line, "w:3", "k:enter", "w:60"];

    private static readonly string[] Next = ["k:space", "w:60"];

    // the save dialogue: the comment as it stands
    private static readonly string[] SaveHere = [SaveNow, "w:40", "k:enter", "w:60"];

    // walks one way on the map until a card comes up
    private static string[] WalkOn(string way) => ["w:60", "x:walk " + way, "w:60"];

    private static GameScenario At(int card, int place, int day, int hour = 12) => new() { Title = "story", Card = card, Place = place, Hour = hour, DayOfYear = day };

    private static int Place(GameState state, string name) => state.Locations.Select((l, i) => (l, i)).First(p => p.l.Name == name).i;

    private static ModQuest Quest(GameState state, string id) => ModStates.Of(state, Id).Quests[id];

    /// <summary>Sets the party down on the map some squares beside a square, on open land, and gives the way to walk there (a key's code).</summary>
    private static string Beside(GameFiles files, GameState state, int column, int row)
    {
        var squares = MapSquares.For(GameData.For(files));
        // on open land, with nothing between that stops the party (a city stands by its river)
        var (away, dx, dy, key) = (from n in new[] { 3, 4, 5, 6 }
                                   from w in new[] { (X: -1, Y: 0, Key: "4D00"), (X: 1, Y: 0, Key: "4B00"), (X: 0, Y: -2, Key: "5000"), (X: 0, Y: 2, Key: "4800") }
                                   where squares.KindOf(column + n * w.X, row + n * w.Y) == SquareKind.Land
                                       && Enumerable.Range(1, n).All(k => squares.KindOf(column + k * w.X, row + k * w.Y) is not (SquareKind.Rim or SquareKind.Sea or SquareKind.GreatRiver))
                                   select (n, w.X, w.Y, w.Key)).First();
        (state.CurrentLocation, state.CurrentCard) = (GameState.Wilderness, Map);
        // the map stands the party one row south of the point it leaves from
        state.MapPosition = new MapPosition(column + away * dx, row + away * dy - 1);
        state.Date = state.Date with { Hour = 12 };
        return key;
    }

    private static void InTheCity(GameState state, int place, int card, int hour = 12)
    {
        (state.CurrentLocation, state.CurrentCard) = (place, card);
        state.MapPosition = new MapPosition(state.Locations[place].X, state.Locations[place].Y);
        state.Date = state.Date with { Hour = (short)hour };
    }

    private static int Card(string way) => WayIn.All.First(w => w.Name == way).DayCard;

    // what the party does in the keep, by the page it comes to; the frame counts from 0
    private static readonly Dictionary<string, Action<Player, TacticalBattle, int>> Outcomes = new()
    {
        ["fled"] = (_, battle, frame) => ModDungeonPlayTests.WalkOut(battle, frame),
        ["yielded"] = (_, battle, _) => battle.Battle.Result = BattleResult.Surrendered,
        // (the dice may also leave nobody alive, and then the game is over: this is the defeat with somebody still breathing)
        ["beaten"] = (_, battle, _) => battle.Battle.Result = BattleResult.Lost,
        ["won"] = (me, battle, frame) => TakeTheSealAndTheCaptain(me, battle, frame),
    };

    /// <summary>The party empties the seal's chest, then goes to the captain's floor and beats him.</summary>
    private static void TakeTheSealAndTheCaptain(Player me, TacticalBattle battle, int frame)
    {
        if (frame == 0)
        {
            var (state, seal) = (me.InBattle.State, me.Seal);
            var (floor, chest) = ModDungeonSaveTests.ChestWith(battle, seal);
            var post = battle.Levels.Activations[floor].FirstOrDefault();
            if (floor != battle.Levels.ShownIndex && post is not null)
            {
                ModDungeonSaveTests.GoTo(battle, floor, new MapPoint(post.X, post.Y));
            }
            Inventory.Add(state, 0, seal);
            battle.Battle[0].Items.CopyFrom(state.Party.Slots[0].Pack);
            battle.Levels[floor].SetByte(ModDungeonSaveTests.ChestsAt + ModDungeonSaveTests.ChestSize * chest + ModDungeonSaveTests.ThingsAt, 0);
            battle.Levels.Changed = true;
            return;
        }
        var captains = Enumerable.Range(0, battle.Levels.Count)
            .Where(l => battle.Levels.Activations[l].Any(g => Enumerable.Range(0, 3).Any(j => g.Kinds[j] >= 0 && g.Counts[j] > 0 && battle.Field.Forces.Kinds[l]![g.Kinds[j]].EndsBattleWhenKilled != 0))).ToList();
        if (frame == 20 && captains.Count > 0 && captains[0] != battle.Levels.ShownIndex)
        {
            var post = battle.Levels.Activations[captains[0]][0];
            ModDungeonSaveTests.GoTo(battle, captains[0], new MapPoint(post.X, post.Y));
        }
        else if (frame > 40)
        {
            ModDungeonPlayTests.BeatTheLeader(battle, frame - 41);
        }
        // the captain down and the seal in a pack: out again, past the chests not looked into
        if (frame > 1500)
        {
            ModDungeonPlayTests.WalkOut(battle, frame);
        }
    }

    /// <summary>One story played by one player: each stage's saved game, by the stage's name.</summary>
    private sealed class Story(GameFiles files, Player me)
    {
        public Dictionary<string, string> At { get; } = [];

        /// <summary>Where the story's own line is on a menu with lines of mods.</summary>
        public string Line { get; init; } = "last";

        /// <summary>The other mod is on (its rain comes a day before midsummer).</summary>
        public bool Neighboured { get; init; }

        public int Ulm { get; } = Place(NewGame.Quickstart(WorldData.Load(files), 7), "Ulm");

        private string Keep(string stage, Leg leg) => At[stage] = Assert.Single(leg.Saves);

        /// <summary>Set down beside a square, then walked onto it.</summary>
        private (string Save, string Way) Beside(string stage, Func<GameState, (int Column, int Row)> where, int days = 0)
        {
            var way = "";
            var save = me.Later(At[stage], s =>
            {
                s.Date = s.Date.AddHours(24 * days);
                var (column, row) = where(s);
                way = StorylinePlayTests.Beside(files, s, column, row);
            });
            return (save, way);
        }

        /// <summary>The first card, in Ulm: the clerk's letter taken.</summary>
        public void TakeTheLetter(int day = 100)
        {
            var leg = me.Play(null, StorylinePlayTests.At(Card("craftsQuarter"), Ulm, day),
                [.. Opened("crafts-quarter"), .. Choose(Line), .. Opened("clerk"), .. Choose("0"), .. Opened("clerk-told"), .. SaveHere, .. Choose("0"), .. Opened("back")]);
            Assert.Equal([Card("craftsQuarter"), Errand, Card("craftsQuarter")], leg.Cards);
            Assert.Equal(QuestStatus.Active, Quest(leg.State, "letter").Status);
            Keep("letter", leg);
        }

        /// <summary>The letter's city, the reward paid and the forester's quest taken; or, with full packs, sent away unpaid.</summary>
        public void Deliver(bool full = false)
        {
            var street = Card("mainStreet");
            var save = me.Later(At["letter"], s =>
            {
                s.Date = s.Date.AddHours(24 * 5);
                InTheCity(s, Assert.IsType<ModQuestTarget.Place>(Quest(s, "letter").Details!.Destination).Index, street);
                for (var who = 0; full && who < s.Party.Slots.Count; who++)
                {
                    for (var item = 0; s.Party.Slots[who].OccupiesSlot && item < 200; item++)
                    {
                        // every pack full, of everything but the reward's lantern
                        if (item != 61)
                        {
                            Inventory.Add(s, who, item);
                        }
                    }
                }
            });
            if (full)
            {
                var sent = me.Play(save, null, [.. Opened("street"), .. Choose(Line), .. Opened("cousin"), .. Choose("0"), "x:shot no-room", .. SaveHere, .. Next, .. Opened("street-again")]);
                Assert.Equal([street, Delivered, street], sent.Cards);
                Assert.Equal(QuestStatus.Active, Quest(sent.State, "letter").Status);
                Keep("no-room", sent);
                return;
            }
            var leg = me.Play(save, null, [.. Opened("street"), .. Choose(Line), .. Opened("cousin"), .. Choose("0"), .. Opened("paid"), .. Choose("0"), "x:shot where", .. SaveHere, .. Next, .. Opened("street-after")]);
            Assert.Equal([street, Delivered, street], leg.Cards);
            Assert.Equal((QuestStatus.Done, QuestStatus.Active), (Quest(leg.State, "letter").Status, Quest(leg.State, "watch").Status));
            Keep("watch", leg);
        }

        /// <summary>The fire at the quest's random spot: the forester's news begins the sieges and opens the keep.</summary>
        public void FindTheForester()
        {
            var (save, way) = Beside("watch", s => Assert.IsType<ModQuestTarget.Square>(Quest(s, "watch").Details!.Destination) is var at ? (at.Column, at.Row) : default, days: 3);
            var leg = me.Play(save, null, ["w:60", "x:shot smoke-on-the-map", .. WalkOn(way), .. Opened("forester"), .. SaveHere, .. Choose("0"), "x:shot forester-told", .. Next, "w:60", "x:shot map-after"]);
            Assert.Equal([Map, Forester, Map], leg.Cards);
            Assert.Equal((QuestStatus.Done, QuestStatus.Active), (Quest(leg.State, "watch").Status, Quest(leg.State, "keep").Status));
            var states = ModStates.Of(leg.State, Id).Places;
            Assert.Equal(1, states[Ulm]["underSiege"]);
            Assert.Equal(1, states[Place(leg.State, "Augsburg")]["underSiege"]);
            At["forester"] = Assert.Single(leg.Saves);
            // the map after the talk, saved by the next leg's own start
            At["siege"] = me.Saves().Save(leg.State, "the siege", true, true);
        }

        /// <summary>Ulm under siege: the card before the walls by day and by night, and the market with its state.</summary>
        public void ComeToTheBesiegedCity()
        {
            var (save, way) = Beside("siege", s => (s.Locations[Ulm].X, s.Locations[Ulm].Y));
            var purse = me.Read(save).Party.Purse;
            var leg = me.Play(save, null, [.. WalkOn(way), .. Opened("before-ulm"), .. SaveHere, .. Choose("0"), .. Opened("gate")]);
            Assert.Equal([Map, Lines, 2], leg.Cards);
            Assert.NotEqual(purse, leg.State.Party.Purse);
            Keep("lines", leg);
            var night = me.Later(At["lines"], s => s.Date = s.Date with { Hour = 23 });
            Assert.Equal([Lines, 3], me.Play(night, null, [.. Choose("0"), .. Opened("gate-by-night")]).Cards);
            Assert.Equal([Lines, Map], me.Play(At["lines"], null, [.. Choose("1"), "w:60"]).Cards);
            var market = me.Later(At["siege"], s => InTheCity(s, Ulm, Card("marketplace")));
            var stalls = me.Play(market, null, [.. Opened("market-in-the-siege"), .. SaveHere, .. Choose("0"), "w:200", "x:shot merchants", "k:space", "w:200", "x:shot merchants-goods"]);
            Keep("market", stalls);
        }

        /// <summary>The keep entered from its own place, and what came of it.</summary>
        public void StormTheKeep(string outcome)
        {
            var (save, way) = Beside("siege", s => (s.Locations[Named(s, "grey-keep")].X, s.Locations[Named(s, "grey-keep")].Y), days: 6);
            var paid = me.Read(save).Party.Purse;
            var saved = "";
            var leg = me.Play(save, null, ["w:60", "x:shot keep-on-the-map", .. WalkOn(way), .. Opened("before-the-keep"), .. SaveHere, .. Choose("0"), "w:200", "x:shot " + outcome, "k:space", "w:200", "k:space", "w:100", "x:shot after-" + outcome],
                dungeon: (battle, frame) =>
                {
                    if (frame == 30)
                    {
                        saved = ModDungeonSaveTests.Save(me.Folder, me.Saves().Mods, me.InBattle.State, battle);
                    }
                    if (frame > 60)
                    {
                        Outcomes[outcome](me, battle, frame - 61);
                    }
                });
            Assert.Equal([Map, Gate, Map], leg.Cards);
            At["in-the-keep"] = saved;
            At["keep"] = leg.Saves.First(s => s != saved);
            At[outcome] = me.Saves().Save(leg.State, outcome, true, true);
            var won = outcome == "won";
            Assert.Equal(won ? QuestStatus.Done : QuestStatus.Active, Quest(leg.State, "keep").Status);
            Assert.Equal(!won, ModStates.Of(leg.State, Id).Places.TryGetValue(Ulm, out var here) && here.GetValueOrDefault("underSiege") == 1);
            // the winners may have searched the fallen
            Assert.Equal(outcome switch { "beaten" => paid.TotalPfennigs - 480, "yielded" => paid.TotalPfennigs - 960, "fled" => paid.TotalPfennigs, _ => leg.State.Party.Purse.TotalPfennigs },
                leg.State.Party.Purse.TotalPfennigs);
        }

        /// <summary>The same square once the captain is beaten.</summary>
        public void SeeTheRuin()
        {
            var (save, way) = Beside("won", s => (s.Locations[Named(s, "ruin-of-grey-keep")].X, s.Locations[Named(s, "ruin-of-grey-keep")].Y));
            var leg = me.Play(save, null, ["w:60", "x:shot ruin-on-the-map", .. WalkOn(way), "x:shot ruin", .. SaveHere, .. Next, "w:60", "x:shot map-at-the-end"]);
            Assert.Equal([Map, Ruin, Map], leg.Cards);
            Keep("ruin", leg);
        }

        /// <summary>A long stay at the inn, ended by a dated card: midsummer, or the letter's deadline.</summary>
        public void StayAtTheInn(string stage, int daysBefore, int card)
        {
            var save = me.Later(At["letter"], s =>
            {
                // (months are counted from 0)
                s.Date = card == Fires ? s.Date with { Month = 5, Day = (short)(24 - daysBefore) } : s.Date.AddHours(24 * (20 - daysBefore));
                if (card == Fires)
                {
                    // the letter's own deadline is long past by midsummer: a party that never took it
                    ModStates.Of(s, Id).Quests.Remove("letter");
                }
                InTheCity(s, Ulm, Inn, 20);
            });
            var days = Enumerable.Repeat(new[] { "k:s", "w:400" }, daysBefore + 2).SelectMany(d => d);
            var leg = me.Play(save, null, ["x:menu", "k:3", "w:60", "x:shot stay-" + stage, .. days, .. Neighboured && card == Fires ? [.. Next, "x:menu", "k:3", "w:60", .. days] : (string[])[], "x:shot " + stage, .. SaveHere, .. Next, .. Opened("inn-after-" + stage)]);
            Assert.Equal(Neighboured && card == Fires ? [Inn, OthersRain, Inn, card, Inn] : [Inn, card, Inn], leg.Cards);
            Keep(stage, leg);
            if (card == Late)
            {
                Assert.Equal(QuestStatus.Expired, Quest(leg.State, "letter").Status);
                Assert.Contains("step3", Quest(leg.State, "letter").Entries);
                // nobody waits for the letter at its city any more: no line on its street
                var street = me.Later(At[stage], s => InTheCity(s, Assert.IsType<ModQuestTarget.Place>(Quest(s, "letter").Details!.Destination).Index, Card("mainStreet")));
                Assert.DoesNotContain(Delivered, me.Play(street, null, [.. Opened("street-too-late"), .. Choose("last"), "w:60"]).Cards);
            }
        }

        /// <summary>Every stage's saved game loaded again with the mod: the same card in the same place, and in the keep the way out leads on.</summary>
        public void LoadEveryStage()
        {
            foreach (var (stage, save) in At.ToList())
            {
                var saved = me.Read(save);
                var inside = stage == "in-the-keep";
                var leg = me.Play(save, null, ["m:5,195", "w:60", "x:check", "x:shot " + stage + "-loaded", .. inside ? ["w:200", .. Next, "w:60"] : (string[])[]],
                    dungeon: inside ? (battle, frame) =>
                    {
                        if (frame > 61)
                        {
                            ModDungeonPlayTests.WalkOut(battle, frame);
                        }
                    }
                : null, check: s =>
                {
                    Assert.Equal((saved.CurrentCard, saved.CurrentLocation), (s.CurrentCard, s.CurrentLocation));
                    Assert.Equal(ModStates.Of(saved, Id).Quests.Select(q => (q.Key, q.Value.Status, q.Value.Entry)), ModStates.Of(s, Id).Quests.Select(q => (q.Key, q.Value.Status, q.Value.Entry)));
                });
                Assert.Equal(inside ? [Gate, Map] : [me.Named(saved.CurrentCard)], leg.Cards);
            }
        }

        /// <summary>Every stage's saved game loaded without the mod, saved again there, and loaded with the mod put back.</summary>
        public void TakeTheModAwayAndPutItBack()
        {
            var none = ModSet.None();
            foreach (var (stage, save) in At.ToList())
            {
                var with = me.Read(save);
                var before = me.Log.Count;
                // (the first key passes the notice that the mod is not loaded)
                var leg = me.Play(save, null, ["m:5,195", "w:60", "k:space", "w:100", "k:space", "w:100", "x:shot " + stage + "-without-the-mod", .. SaveHere], none, stage == "in-the-keep" ? (battle, frame) =>
                {
                    if (frame > 10)
                    {
                        ModDungeonPlayTests.WalkOut(battle, frame);
                    }
                }
                : null);
                Assert.True(leg.Cards.All(c => c <= CardRegistry.LastOriginalCard), $"{stage}: cards {string.Join(" ", leg.Cards)}");
                var back = me.Read(Assert.Single(leg.Saves));
                var (was, now) = (ModStates.Of(with, Id), ModStates.Of(back, Id));
                Assert.Equal(was.Quests.Select(q => (q.Key, q.Value.Status)), now.Quests.Select(q => (q.Key, q.Value.Status)));
                Assert.Equal(was.Places.SelectMany(q => q.Value.Select(v => (q.Key, v.Key, v.Value))), now.Places.SelectMany(q => q.Value.Select(v => (q.Key, v.Key, v.Value))));
                // the seal was the game's iron spike without the mod, and is the seal again
                Assert.Equal((Inventory.PartyTotal(with, me.Seal), Inventory.PartyTotal(with, IronSpike)), (Inventory.PartyTotal(back, me.Seal), Inventory.PartyTotal(back, IronSpike)));
                if (Shots is not null)
                {
                    File.AppendAllText(Path.Combine(me.Folder, "without.txt"), $"{stage}: card {with.CurrentCard} at {with.CurrentLocation} {with.MapPosition}; without the mod {string.Join(" ", leg.Cards)} at {leg.State.CurrentLocation} {leg.State.MapPosition}; back {back.CurrentCard} at {back.CurrentLocation}\n"
                        + string.Concat(me.Log.Skip(before).Select(l => "    " + l + "\n")));
                }
            }
        }

        private static int Named(GameState state, string place) => NewPlaces.Find(state.Locations, Id + ":" + place) ?? throw new InvalidOperationException(place);
    }

    [Theory]
    [InlineData(27u, RulePreset.Original)]
    [InlineData(4u, RulePreset.Fixed)]
    [InlineData(311u, RulePreset.Restored)]
    [InlineData(9000u, RulePreset.Fixed)]
    public void TheStoryIsPlayedFromTheFirstCardToTheRuin(uint seed, RulePreset rules)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        PlayAll(new Story(files, new Player(files, $"{rules}-{seed}", seed, OriginalBehaviour.Of(rules))));
    }

    /// <summary>A mod's card without a picture comes after a dark one of the game's: its black words are on pale paper, not on the colour that one left.</summary>
    [Fact]
    public void ACardWithoutAPictureIsReadable()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var me = new Player(files, "paper", 27);
        var story = new Story(files, me);
        var (pixels, palette) = me.Play(null, At(Card("craftsQuarter"), story.Ulm, 100), [.. Choose("last"), .. Opened("paper")]).Shown;
        // the foot of the card's window, below the words
        var paper = palette[pixels[180 * Screen.Width + 200]];
        Assert.All(new[] { paper >> 16 & 0xFF, paper >> 8 & 0xFF, paper & 0xFF }, part => Assert.True(part > 0xB0, $"the page is {paper:X8}"));
    }

    /// <summary>A second mod whose cards begin at 366 too, in the same cities, with a line on the same menus, a state of its own in Ulm, and a place and a spot beside the keep.</summary>
    private const string Neighbour = """
        { "spec": 1, "id": "fen-watch", "name": "Fen Watch", "version": "1.0.0", "engine": ">=1.3.0 <2.0.0", "kinds": ["cards", "world"],
          "cards": [ { "number": 366, "savesAs": 26, "pages": [ { "id": "a", "text": "A ferryman nods to you.", "next": "previous" } ] },
                     { "number": 367, "savesAs": 12, "pages": [ { "id": "a", "text": "Reeds stand round a low tower.", "next": 12 } ] },
                     { "number": 368, "savesAs": 12, "pages": [ { "id": "a", "text": "It rains.", "do": { "cityState": "flood" }, "next": "previous" } ] } ],
          "attachments": [ { "at": "craftsQuarter", "when": "day", "card": 366, "text": "...greet the ferryman." },
                           { "at": "mainStreet", "when": "day", "card": 366, "text": "...greet the ferryman." } ],
          "events": [ { "id": "rain", "on": { "day": 23, "month": 6 }, "card": 368, "where": "city" } ],
          "cityStates": { "flood": { "title": "Flood", "prices": { "buy": 120 }, "menus": [ { "at": "marketplace", "text": "Water stands between the stalls." } ] } },
          "places": { "fen-tower": { "name": "Fen Tower", "kind": "castle", "at": [109, 787], "card": 367 } } }
        """;

    /// <summary>The story among another mod's, read after it or before it: every line, place and state is still its own.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheStoryIsPlayedBesideAnotherMod(bool neighbourLast)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var me = new Player(files, neighbourLast ? "before-another" : "after-another", 27, OriginalBehaviour.Of(RulePreset.Fixed));
        ModManifest other = new("x", "fen-watch", Neighbour, null);
        me.Mods = neighbourLast ? me.Load(Manifest(), other) : me.Load(other, Manifest());
        PlayAll(new Story(files, me) { Line = neighbourLast ? "before-last" : "last", Neighboured = true });
    }

    /// <summary>In the middle of every leg another game is begun over the same game folder, once without mods and once with another's: the story goes on with its own.</summary>
    [Fact]
    public void OtherGamesArePlayedInBetween()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var plain = new Player(files, "between-plain", 27) { Mods = ModSet.None() };
        var fens = new Player(files, "between-fens", 27);
        fens.Mods = fens.Load(new ModManifest("x", "fen-watch", Neighbour, null));
        var turn = 0;
        var me = new Player(files, "between", 27, OriginalBehaviour.Of(RulePreset.Fixed))
        {
            Between = () =>
            {
                var (other, places) = turn++ % 2 == 0 ? (plain, 414) : (fens, 415);
                Assert.Equal(places, other.Play(null, At(Card("craftsQuarter"), 0, 100), Opened("between")).State.Locations.Count);
            },
        };
        PlayAll(new Story(files, me));
        Assert.True(turn > 10, $"{turn} games in between");
    }

    /// <summary>Games played at the same time over one game folder, each with other mods: none sees another's places, items or cards.</summary>
    [Fact]
    public void GamesWithDifferentModsArePlayedAtTheSameTime()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        ModManifest other = new("x", "fen-watch", Neighbour, null);
        var alone = new Player(files, "side-alone", 27, OriginalBehaviour.Of(RulePreset.Fixed));
        var beside = new Player(files, "side-beside", 27, OriginalBehaviour.Of(RulePreset.Fixed));
        beside.Mods = beside.Load(other, Manifest());
        var plain = new Player(files, "side-plain", 27) { Mods = ModSet.None() };
        Parallel.Invoke(
            () => PlayAll(new Story(files, alone)),
            () => PlayAll(new Story(files, beside) { Line = "last", Neighboured = true }),
            () =>
            {
                // the game without mods is started again and again while the others play
                for (var n = 0; n < 20; n++)
                {
                    var state = plain.Play(null, At(Card("craftsQuarter"), 0, 100), [.. Opened("side-plain")]).State;
                    Assert.Equal(414, state.Locations.Count);
                }
            });
    }

    /// <summary>The mod with a translation in its own folder, played in a language pack's language: its texts and its quests' words are the translation's.</summary>
    [Fact]
    public void TheStoryIsPlayedInAnotherLanguage()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var folder = Path.Combine(TempCopies.Create("darklands-story-fr-"), Id);
        foreach (var file in Directory.GetFiles(Path.Combine(Root(), "docs", "mods", Id), "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(folder, Path.GetRelativePath(Path.Combine(Root(), "docs", "mods", Id), file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
        // a translation in the mod's own folder is a kind the mod.json names
        var manifest = Path.Combine(folder, "mod.json");
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\"kinds\": [", "\"kinds\": [\"text\", ", StringComparison.Ordinal));
        Directory.CreateDirectory(Path.Combine(folder, "text", "fr"));
        File.WriteAllText(Path.Combine(folder, "text", "fr", "cards.ftl"), French);
        var me = new Player(files, "french", 27, OriginalBehaviour.Of(RulePreset.Fixed)) { Language = Path.Combine(Root(), "docs", "language-samples", "sample-fr") };
        me.Mods = me.Load(ModFolders.Read(folder));
        var story = new Story(files, me);
        PlayAll(story);
        // no translation was turned down
        Assert.DoesNotContain(me.Log, l => l.Contains("mod-" + Id, StringComparison.Ordinal) || l.Contains("mod:" + Id, StringComparison.Ordinal));
    }

    // a few texts of the story, one of each sort
    private const string French = """
        mod-grey-keep-card-366-start = Une jeune clerc attend au coin de la ruelle, une lettre scellée dans les mains.
        mod-grey-keep-card-366-start-option-1 = ...lui demander ce qui la tourmente.
        mod-grey-keep-card-366-start-option-2 = ...passer votre chemin.
        mod-grey-keep-card-366-told = « Je suis $letterGiver », dit-elle. « Cette lettre doit arriver chez mon cousin à $letterDestination en $letterDays jours. Il vous donnera $letterReward. »
        mod-grey-keep-card-366-told-option-1 = ...prendre la lettre et partir.
        mod-grey-keep-card-371-start = Des tentes et des feux entourent les murs de $PlaceName. Un garde barre la route et tend la main.
        mod-grey-keep-card-371-start-option-1 = ...lui donner deux groschen et aller à la porte.
        mod-grey-keep-card-371-start-option-2 = ...faire demi-tour.
        mod-grey-keep-quest-letter-title = Une lettre pour $letterDestination
        mod-grey-keep-attach-craftsquarter-366 = ...parler à la clerc au coin de la rue.
        mod-grey-keep-city-undersiege-marketplace-1 = La moitié des étals de $PlaceName sont vides, et le reste coûte cher.

        """;

    private static void PlayAll(Story story)
    {
        story.TakeTheLetter();
        story.Deliver(full: true);
        story.Deliver();
        story.FindTheForester();
        story.ComeToTheBesiegedCity();
        story.StormTheKeep("beaten");
        story.StormTheKeep("yielded");
        story.StormTheKeep("fled");
        story.StormTheKeep("won");
        story.SeeTheRuin();
        story.StayAtTheInn("midsummer", 3, Fires);
        story.StayAtTheInn("too-late", 3, Late);
        story.LoadEveryStage();
        story.TakeTheModAwayAndPutItBack();
    }
}
