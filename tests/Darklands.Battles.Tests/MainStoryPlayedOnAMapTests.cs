using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Tactics;
using Darklands.Core.Characters;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// The game's main story played on a mod's map by a script, through the whole game with its cards and its battles: the night of the sabbat, the
/// Templars' fortress and the last castle, one after the other in one game that is saved and loaded between them. The script answers the
/// cards by lot, strikes down whoever fights, and goes round a dungeon floor by floor, set down at each spot that leads to a card.
/// </summary>
/// <remarks>
/// Not played here: the way from room to room and floor to floor, the fights as fights (the party is healed every frame), the journeys between
/// the three places and the finding of the castle's six keys, which the script puts into a pack. With DARKLANDS_STORY_SHOTS set to a folder
/// the last picture of each part is kept there.
/// </remarks>
public sealed class MainStoryPlayedOnAMapTests
{
    // the story's places in the order of the map's file: their numbers follow the 92 of the cities
    private const int Site = 92, Stone = 93, SecondStone = 94, Fortress = 95, Castle = 96;
    private const int Map = CardDispatcher.OverlandMap;
    private const int Ordinary = 4, FortressIcon = 0x16;

    // the story's cards: the sabbat's first, the summoning, the fortress's gate, the demon prince, the castle's gate, Baphomet
    private const int SabbatNight = 0x13E, Summoning = 330, FortressGate = 298, DarkStone = 297, DemonPrince = 312, CastleGate = 344, Baphomet = 359;

    // the castle's courtyard and halls, and Baphomet's own field: each is built anew when the party comes; the fortress is one field of many floors
    private const int FirstHall = 0x57, LastHall = 0x5D, BaphometsField = 0x6E;

    // the keys of the castle's last gate
    private static readonly int[] SixKeys = [0x8F, 0x8C, 0x8E, 0x8D, 0x90, 0x91];

    // a floor's spots, in its records (TacticalBattle.Dungeon): how many, the first, the size of one and where in it its kind stands
    private const int SpotCountAt = 0x2184, SpotsAt = 0x2186, SpotSize = 14, SpotKind = 6;

    private sealed class Ended : Exception;

    /// <summary>One part as it was played: its cards and battlefields in their order, and the game at the end.</summary>
    private sealed record Part(List<int> Cards, List<int> Fields, GameState State)
    {
        public override string ToString() => $"cards {string.Join(" ", Cards)}; battlefields {string.Join(" ", Fields.Select(f => f.ToString("X", null)))}";
    }

    /// <summary>The player: one mod, one folder of saved games, and the round of the dungeons.</summary>
    private sealed class Player
    {
        private readonly GameFiles _files;
        private readonly ModSet _mods;
        private readonly SaveFolder _saves;
        private readonly string _folder = TempCopies.Create("darklands-main-story-");
        private readonly HashSet<(int Field, int Floor, int X, int Y)> _been = [];
        private (int Field, int Floor, int X, int Y)? _going;
        private int _tries;

        public Player(GameFiles files)
        {
            var mod = SmallMapOnAMapTests.WriteMod(100, 200, places: """
                { "name": "Bald Hill", "kind": "sabbat-site", "x": 12, "y": 150 }, { "name": "Black Stone", "kind": "devils-stone", "x": 30, "y": 150 },
                { "name": "White Stone", "kind": "devils-stone", "x": 50, "y": 170 }, { "name": "Order House", "kind": "templar-fortress", "x": 20, "y": 180 },
                { "name": "The Keep", "kind": "last-castle", "x": 60, "y": 180 }
                """);
            _files = files;
            _mods = ModSet.Load([ModFolders.Read(mod)], game: GameData.For(files));
            Assert.True(_mods.Played.Count == 1, string.Join("\n", _mods.Log));
            Assert.True(_mods.Played[0].Maps[0].HasMainStory);
            _saves = new SaveFolder(_folder) { Mods = ModDungeonSaveTests.SaveMods(files, _mods) };
        }

        /// <summary>
        /// Plays from the arrival at <paramref name="place"/>, in a new game or in the one <paramref name="before"/> left, until the party is on the
        /// map again. <paramref name="lot"/> settles the answers.
        /// </summary>
        public Part Play(int card, int place, uint lot, GameState? before = null)
        {
            string? save = null;
            if (before is not null)
            {
                (before.CurrentLocation, before.MapPosition, before.CurrentCard) = (place, before.Locations[place].Position, card);
                save = _saves.Save(before, "on the way", true, true);
                Assert.Equal((place, card), _saves.Load(save, GameData.With(_files, _mods.Records).World).State is var s ? (s.CurrentLocation, s.CurrentCard) : default);
            }
            var host = new RcPlayTests.RcHost(["w:300"]);
            var game = new DarklandsGame(host, _files)
            {
                Seed = () => lot, PartyTicks = () => (ushort)lot, PlayOpening = false, ShowStartUp = false, Behaviour = OriginalBehaviour.Of(RulePreset.Fixed), Mods = _mods,
                SaveDirectory = _folder, StartWithSave = save,
                StartAt = save is not null ? null
                    : StartAt.FromScenario(new GameScenario { Title = "main story", Card = card, Map = "f-six:land", Place = place, Hour = 12, DayOfYear = 100 }),
            };
            game.Ui.KeyboardCardMenus = true;
            var log = new List<string>();
            game.Log = log.Add;
            var answers = new Random((int)lot);
            var part = new Part([], [], null!);
            TacticalBattle? on = null;
            var (frames, inBattle) = (0, 0);
            _been.Clear();
            // asked once a frame: the script itself has nothing to do
            host.Hold = () =>
            {
                if (game.Playing is not { } state)
                {
                    return false;
                }
                part = part with { State = state };
                if (part.Cards.Count == 0 || part.Cards[^1] != state.CurrentCard)
                {
                    part.Cards.Add(state.CurrentCard);
                }
                Heal(state);
                Assert.True(++frames < 60000, $"this part of the story does not end: {part}");
                if (part.Cards.Count > 1 && state.CurrentCard == Map)
                {
                    throw new Ended();
                }
                if (game.Fighting && game.Battles?.Current?.Tactics is { } battle)
                {
                    if (battle != on)
                    {
                        (on, inBattle) = (battle, 0);
                        part.Fields.Add(state.BattleOrders.BattlefieldType);
                        Arrived();
                    }
                    Fight(game, host, battle, inBattle++);
                }
                else if (frames % 12 == 0)
                {
                    // Space passes a card's text; Escape closes whatever else has opened
                    var lines = CardScreen.WordsOnTheMenu().Count;
                    host.Press(lines > 0 ? '1' + Answer(state.CurrentCard, lines, answers) : frames % 48 == 0 ? Keys.Escape : Keys.Space);
                }
                return true;
            };
            var end = Record.Exception(game.Run);
            Assert.True(end is Ended, $"{part}\n{end}\n{string.Join("\n", log)}");
            if (Environment.GetEnvironmentVariable("DARKLANDS_STORY_SHOTS") is { Length: > 0 } shots)
            {
                SmallMapOnAMapTests.Save(shots, $"3b-story-{card}", host.Shown!.Value.Pixels, host.Shown.Value.Palette);
            }
            return part;
        }

        // the line taken, from 0: in at the gates, the right name among the five on the stones, never back out of the castle (its last line),
        // else by lot
        private static int Answer(int card, int lines, Random answers) => card switch
        {
            FortressGate or CastleGate => 0,
            DarkStone => lines == 5 ? 2 : 0,
            > CastleGate and <= Baphomet => answers.Next(Math.Max(1, lines - 1)),
            _ => answers.Next(lines),
        };

        private static void Heal(GameState state)
        {
            foreach (var member in state.Party.Slots.Where(m => m.OccupiesSlot && m.Status == CharacterStatus.Able))
            {
                member[Core.Characters.Attribute.Endurance] = member.Maximum(Core.Characters.Attribute.Endurance);
                member[Core.Characters.Attribute.Strength] = member.Maximum(Core.Characters.Attribute.Strength);
            }
        }

        // one frame of a battle: whoever fights falls; then the party goes to the next spot, to the next floor, and out at last
        private void Fight(DarklandsGame game, RcPlayTests.RcHost host, TacticalBattle battle, int frame)
        {
            const int Walk = 60, LongEnough = 600;
            var hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            if ((bool)typeof(Presentation.Battles.BattleScreen).GetField("_messageWaiting", hidden)!.GetValue(game.Battles!.Current!)!)
            {
                host.Press(Keys.Space);
                return;
            }
            battle.PendingOrderMember = -1;
            if (battle.Paused)
            {
                battle.TogglePause();
            }
            if (frame % 40 == 39)
            {
                // the loot is left
                host.Press(Keys.Escape);
            }
            ModDungeonPlayTests.Strike(battle);
            // (no spot is heeded while somebody still fights)
            if (frame % Walk != Walk / 2 || battle.Battle.RealCombat && frame < LongEnough)
            {
                return;
            }
            ModDungeonPlayTests.Reveal(battle);
            var field = game.Playing!.BattleOrders.BattlefieldType is var type && type is >= FirstHall and <= LastHall or BaphometsField ? type : 0;
            var (floor, shown) = (battle.Levels.ShownIndex, battle.Levels.Shown);
            for (var k = 0; k < shown.GetByte(SpotCountAt); k++)
            {
                var at = SpotsAt + SpotSize * k;
                var (x, y) = (shown.GetWord(at) + shown.GetByte(at + 4) / 2, shown.GetWord(at + 2) + shown.GetByte(at + 5) / 2);
                if (shown.GetWord(at) > 0 && shown.GetWord(at + SpotKind) >= (int)TriggerHandler.Pit && !_been.Contains((field, floor, x, y)))
                {
                    _going = (field, floor, x, y);
                    if (++_tries == 3)
                    {
                        Arrived();
                    }
                    battle.PlaceParty(x, y, 0);
                    return;
                }
            }
            _been.Add((field, floor, -1, -1));
            var next = Enumerable.Range(0, battle.Levels.Count).FirstOrDefault(f => !_been.Contains((field, f, -1, -1)), -1);
            if (next >= 0)
            {
                ModDungeonSaveTests.GoTo(battle, next, new Core.Battles.MapPoint(400, 400));
            }
            else if (frame > LongEnough)
            {
                ModDungeonPlayTests.WalkOut(battle, frame);
            }
        }

        // the spot the party went to has led somewhere, or nowhere after three tries: it is not gone to again
        private void Arrived()
        {
            if (_going is { } spot)
            {
                _been.Add(spot);
            }
            (_going, _tries) = (null, 0);
        }
    }

    [Fact]
    public void TheWholeStoryIsPlayedInOneGameOnTheMap()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var player = new Player(files);

        // the night of the sabbat, through the summoning
        var night = player.Play(SabbatNight, Site, 26);
        Assert.Contains(Summoning, night.Cards);
        Assert.NotEmpty(night.Fields);

        // the fortress: under the dark stone, through its floors, to the demon prince, whose book tells of the castle; the fortress then
        // stands at a stone
        var state = night.State;
        Assert.Equal("f-six:land", state.Data.Map!.FullName);
        Assert.False(state.Events.FactAnywhere(1, 1));
        var fortress = player.Play(FortressGate, Fortress, 3, state);
        Assert.Contains(DemonPrince, fortress.Cards);
        Assert.Contains(0x5E, fortress.Fields);
        Assert.True(fortress.Cards.Distinct().Count() >= 15, fortress.ToString());
        state = fortress.State;
        Assert.True(state.Events.FactAnywhere(1, 1));
        Assert.Equal(Ordinary, state.Locations[Fortress].Icon);
        Assert.Single(new[] { Stone, SecondStone }, stone => (state.Locations[stone].Icon, state.Locations[stone].ArrivalCard) == (FortressIcon, FortressGate));

        // the castle: every hall, then Baphomet; the party wakes in a city of the map, whose cities think well of it
        foreach (var key in SixKeys)
        {
            Inventory.Add(state, 0, key);
        }
        var castle = player.Play(CastleGate, Castle, 1, state);
        Assert.Contains(Baphomet, castle.Cards);
        Assert.Superset(Enumerable.Range(FirstHall, LastHall - FirstHall + 1).Append(BaphometsField).ToHashSet(), castle.Fields.ToHashSet());
        state = castle.State;
        Assert.Equal("f-six:land", state.Data.Map!.FullName);
        Assert.InRange(LocationRules.NearestCity(state, state.MapPosition.X, state.MapPosition.Y), 0, 5);
        Assert.All(state.Locations.Take(6), city => Assert.True(city.Reputation > 0));
        // home never heard of it
        Assert.All(state.Lands.Of(null)!.Places.Take(Location.CityCount), city => Assert.Equal(0, city.Reputation));
    }
}
