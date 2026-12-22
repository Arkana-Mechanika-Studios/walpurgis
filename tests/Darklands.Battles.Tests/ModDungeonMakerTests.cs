using Darklands.Core.Battles;
using Darklands.Core.Battles.Dungeons;
using Darklands.Core.Battles.Generation;
using Darklands.Core.Randomness;
using Darklands.Presentation.Battles;
using Xunit.Abstractions;

namespace Darklands.Battles.Tests;

/// <summary>
/// A mod's dungeons as the maker builds them (docs/MODS.md "Dungeons"), without playing them: many seeds of each kind and size build, and
/// in each the party can walk out, come to the leader and come to the quest object, with no lock to pick on the way.
/// </summary>
public sealed class ModDungeonMakerTests(ITestOutputHelper output)
{
    private const int Seeds = 60;

    /// <summary>A builders' context over the game's files; the maker reads only its files.</summary>
    internal static BattlefieldContext Files(BattleAssets a) => new()
    {
        Enemies = a.Enemies, Items = a.Items, Tables = a.Tables, Maps = a.Maps, Random = new MscRandom(), LoreLevel = () => 0,
    };

    internal static DungeonPlan Plan(DungeonKind kind, DungeonSize size, int seed) => new()
    {
        Kind = kind, Size = size, Seed = seed, Foes = [new(4, 4, 2, 3), new(0x0B, 2, 1, 4), new(20, 3, 1, 2)], Leader = (2, 5),
        Loot = [(5, 1), (30, 1)], Object = DungeonPlan.HasChests(kind, size) ? (40, false) : (40, true),
    };

    public static TheoryData<DungeonKind, DungeonSize> KindsAndSizes()
    {
        var data = new TheoryData<DungeonKind, DungeonSize>();
        foreach (var kind in Enum.GetValues<DungeonKind>())
        {
            foreach (var size in Enum.GetValues<DungeonSize>())
            {
                data.Add(kind, size);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(KindsAndSizes))]
    public void EveryDungeonCanBeLeftAndItsLeaderAndObjectReached(DungeonKind kind, DungeonSize size)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var context = Files(new BattleAssets(files));
        var foes = new List<int>();
        for (var seed = 0; seed < Seeds; seed++)
        {
            var plan = Plan(kind, size, seed);
            var made = DungeonMaker.Make(plan, context);
            Assert.True(made is not null, $"seed {seed} was given up");
            var levels = made!.Field.Levels;
            var survey = new DungeonSurvey(levels, made.Field.StartLevel);
            Assert.True(survey.WayOut(made.Field.StartLevel), $"seed {seed}: no way out");
            Assert.True(plan.FitsSize(levels.Count));

            // the leader: one of his kind, alone of it, within reach, and he finds a place among the eight
            var kinds = made.Field.Forces.Kinds[made.LeaderLevel];
            var led = Assert.Single(made.Field.Forces.Groups.SelectMany((g, l) => g.Where(x => l == made.LeaderLevel && x.Kinds.Contains((sbyte)made.LeaderKind))));
            Assert.Equal(1, led.Counts[Array.IndexOf(led.Kinds, (sbyte)made.LeaderKind)]);
            Assert.True(survey.Reaches(made.LeaderLevel, new MapPoint(led.X, led.Y)), $"seed {seed}: the leader is out of reach");
            Assert.True(made.Field.Forces.Groups[made.LeaderLevel].Sum(g => g.Counts.Sum(n => n)) <= DungeonPlan.MaxTogether);

            // the object: in a chest within reach, unlocked, or on the leader
            var chest = levels.SelectMany((level, l) => survey.Chests(l).Select(c => (level, at: 0x300E + 0x2C * c.Chest)))
                .Where(c => Enumerable.Range(0, c.level.GetByte(c.at + 0x0B)).Any(i => c.level.GetWord(c.at + 0x14 + 6 * i) == 40)).ToList();
            Assert.True(chest.Any(c => c.level.GetByte(c.at + 8) == 0) || kinds[made.LeaderKind].Items.Any(i => i.Code == 40), $"seed {seed}: no object");

            for (var l = 0; l < levels.Count; l++)
            {
                Assert.True(made.Field.Forces.Kinds[l].Count <= 3);
                Assert.All(made.Field.Forces.Groups[l], g => Assert.True(survey.Reaches(l, new MapPoint(g.X, g.Y)) || new DungeonSurvey(levels, made.Field.StartLevel, true).Reaches(l, new MapPoint(g.X, g.Y))));
                // nothing left that ends the battle for a card of the game's own story
                Assert.All(Enumerable.Range(0, levels[l].GetByte(0x2184)).Where(k => levels[l].GetWord(0x2186 + 14 * k) > 0),
                    k => Assert.False(levels[l].GetWord(0x2186 + 14 * k + 6) is 5 or 7 or 8));
                Assert.Equal(new LevelExitCards(12, 12, 12, 12, 12), levels[l].ExitCards);
            }
            foes.Add(made.Foes);
        }
        output.WriteLine($"{kind} {size}: {foes.Min()} to {foes.Max()} foes");
    }

    /// <summary>
    /// A leader who waits deep inside has nobody posted farther from the way in, and stands on its floor only when nobody is posted on
    /// another; one who waits anywhere is often nearer. The survey's walks are checked against ones measured another way.
    /// </summary>
    [Theory]
    [MemberData(nameof(KindsAndSizes))]
    public void ALeaderDeepInsideIsTheFarthestWalkAway(DungeonKind kind, DungeonSize size)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var context = Files(new BattleAssets(files));
        var (nearer, onFirstFloor) = (0, 0);
        for (var seed = 0; seed < Seeds; seed++)
        {
            // every post of the builder stays, so all the places he might have had are seen
            var plan = Plan(kind, size, seed) with { Guard = DungeonGuard.Many };
            var deep = DungeonMaker.Make(plan, context)!;
            var walks = Walks(deep, out var places);
            var his = walks(deep.LeaderLevel, deep.LeaderAt!.Value);
            var start = deep.Field.StartLevel;
            var elsewhere = places.Where(p => p.Level != start).ToList();
            Assert.Equal(elsewhere.Count > 0, deep.LeaderLevel != start);
            Assert.Equal((elsewhere.Count > 0 ? elsewhere : places).Max(p => p.Steps), his);
            onFirstFloor += deep.LeaderLevel == start ? 1 : 0;

            var anywhere = DungeonMaker.Make(plan with { LeaderWaits = LeaderPlace.Anywhere }, context)!;
            Assert.Equal(deep.BuilderSeed, anywhere.BuilderSeed);
            Assert.True(new DungeonSurvey(anywhere.Field.Levels, start).Reaches(anywhere.LeaderLevel, anywhere.LeaderAt!.Value));
            nearer += Walks(anywhere, out _)(anywhere.LeaderLevel, anywhere.LeaderAt!.Value) < his ? 1 : 0;
        }
        output.WriteLine($"{kind} {size}: {onFirstFloor} of {Seeds} deep leaders on the way in's floor; {nearer} nearer when anywhere");
        Assert.True(nearer > Seeds / 4);
        Assert.True(onFirstFloor == 0 || !DungeonPlan.HasChests(kind, size) || onFirstFloor < Seeds / 10);
    }

    /// <summary>The walk from the way in to a point of a built dungeon, and to every place the builder posted foes on.</summary>
    private static Func<int, MapPoint, int> Walks(MadeDungeon made, out List<(int Level, int Steps)> places)
    {
        var survey = new DungeonSurvey(made.Field.Levels, made.Field.StartLevel, throughLocks: true);
        // a walk is right when each cell but the first is one step from a neighbour as near, or at the foot of stairs
        for (var l = 0; l < made.Field.Levels.Count; l++)
        {
            Assert.All(survey.Cells(l), c => Assert.InRange(survey.Steps(l, At(c)), 0, 20000));
            foreach (var (x, y) in survey.Cells(l))
            {
                var here = survey.Steps(l, At((x, y)));
                foreach (var (n, side) in new[] { ((x + 1, y), 1), ((x, y + 1), 2) })
                {
                    // two cells with nothing between them are never more than a step apart
                    if (survey.Reaches(l, n.Item1, n.Item2) && !survey.IsWalled(l, (x, y), side)
                        && made.Field.Levels[l][x, y].Furniture == 0 && made.Field.Levels[l][n.Item1, n.Item2].Furniture == 0)
                    {
                        Assert.InRange(survey.Steps(l, At(n)) - here, -1, 1);
                    }
                }
            }
        }
        places = [.. made.Field.Forces.Groups.SelectMany((g, l) => g.Select(x => (l, survey.Steps(l, new MapPoint(x.X, x.Y)))))];
        return survey.Steps;

        static MapPoint At((int X, int Y) cell) => new(cell.X * 32 + 16, cell.Y * 16 + 8);
    }

    [Fact]
    public void TheSamePlanGivesTheSameDungeon()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var context = Files(new BattleAssets(files));
        var plan = Plan(DungeonKind.Castle, DungeonSize.Medium, 7);
        MadeDungeon a = DungeonMaker.Make(plan, context)!, b = DungeonMaker.Make(plan, context)!, c = DungeonMaker.Make(plan with { Seed = 8 }, context)!;
        Assert.Equal(a.BuilderSeed, b.BuilderSeed);
        Assert.All(a.Field.Levels.Zip(b.Field.Levels), p => Assert.Equal(p.First.Image, p.Second.Image));
        Assert.NotEqual(a.BuilderSeed, c.BuilderSeed);
    }
}
