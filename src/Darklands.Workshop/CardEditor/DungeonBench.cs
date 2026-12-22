using Darklands.Content;
using Darklands.Content.Formats.Battles;
using Darklands.Content.Formats.Exe;
using Darklands.Content.Records;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Dungeons;
using Darklands.Core.Battles.Generation;
using Darklands.Core.Randomness;
using Darklands.Simulation.Mods;
using Darklands.Workshop.Cards;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.CardEditor;

/// <summary>One floor of an example as a plan: its picture, and what is on it in words.</summary>
internal sealed record DungeonFloor(ArgbImage Plan, string Words);

/// <summary>An example of a dungeon as built: its floors, the one the party enters first, and a sentence on the whole.</summary>
internal sealed record DungeonExample(IReadOnlyList<DungeonFloor> Floors, string Words);

/// <summary>
/// Builds examples of a mod's dungeons for the card editor with the game's own builders (<see cref="DungeonMaker"/>: the very rooms the
/// player gets for the example's number) and draws them as plans, and draws an enemy type's figure as the battle does. It reads the
/// player's own files with the mod's changes over them; nothing it draws is kept in the mod.
/// </summary>
// Not in the original: the Workshop's card editor.
internal sealed class DungeonBench(GameData game)
{
    /// <summary>The colours of a plan, shown in its key too.</summary>
    public const uint Floor = 0xFFB9AA8Du, Furniture = 0xFF8F8168u, Wall = 0xFF3B342Bu, Door = 0xFF8A4B20u, Stairs = 0xFF3F83C4u, Way = 0xFF2F9A4Au,
        Chest = 0xFFE0A71Eu, Foe = 0xFFC0392Bu, Leader = 0xFF7D1FA0u, Object = 0xFFFFFFFFu, Rock = 0xFF1B1D22u;

    /// <summary>The side of a cell of the plan, in pixels.</summary>
    private const int Cell = 9;

    private readonly Dictionary<int, ArgbImage?> _figures = [];
    private readonly Dictionary<(string Definition, int Example), DungeonExample?> _examples = [];
    private BattlefieldContext? _files;

    // what the builders read of the game's files
    private BattlefieldContext Files => _files ??= new BattlefieldContext
    {
        Enemies = game.Enemies, Items = game.World.ItemDefinitions, Tables = CombatTablesReader.Read(DarklandsExecutable.Load(game.Files)),
        Maps = PreparedMaps.Load(game.Files), Random = new MscRandom(), Behaviour = OriginalBehaviour.Faithful, LoreLevel = () => 0,
    };

    /// <summary>An example of the dungeon by its number, or null when the game finds no way to build it.</summary>
    public DungeonExample? Example(DataDungeon dungeon, int number)
    {
        var key = (dungeon.Definition, number);
        if (!_examples.TryGetValue(key, out var example))
        {
            // a number worked out from the party's skills in the game stands here for a middling one
            var plan = dungeon.Plan(number, 12, a => a.Highest ?? 3);
            _examples[key] = example = DungeonMaker.Make(plan, Files) is { } made ? Drawn(made, dungeon.Kind) : null;
        }
        return example;
    }

    private static DungeonExample Drawn(MadeDungeon made, DungeonKind kind)
    {
        var survey = new DungeonSurvey(made.Field.Levels, made.Field.StartLevel, throughLocks: true);
        // the floor the party enters first, then the others as the builder numbers them; a floor nobody can come to is not shown
        var levels = Enumerable.Range(0, made.Field.Levels.Count).Where(l => survey.Cells(l).Any()).OrderBy(l => l != made.Field.StartLevel).ToList();
        var word = kind == DungeonKind.Mine ? "Level" : "Floor";
        var floors = levels.Select((l, n) => new DungeonFloor(Plan(made, survey, l), $"{word} {CardWords.Number(n + 1)}{(n == 0 ? ", the way in" : "")}: {OnIt(made, survey, l)}")).ToList();
        var words = $"{Many(floors.Count, word.ToLowerInvariant())}, {Many(made.Foes, "foe")}, {(made.Chests == 0 ? "no chests" : Many(made.Chests, "chest"))}.";
        return new DungeonExample(floors, words);
    }

    // what is on a floor: its foes, the leader, its chests, the object
    private static string OnIt(MadeDungeon made, DungeonSurvey survey, int level)
    {
        var here = level == made.LeaderLevel;
        var foes = made.Field.Forces.Groups[level].Sum(g => g.Counts.Sum(n => n)) - (here ? 1 : 0);
        var parts = new List<string>();
        if (here)
        {
            parts.Add(level == made.ObjectLevel && made.ObjectChest < 0 ? "the leader with the object" : "the leader");
        }
        if (foes > 0)
        {
            parts.Add(Many(foes, "foe"));
        }
        if (survey.Chests(level).Count is > 0 and var chests)
        {
            parts.Add(Many(chests, "chest") + (level == made.ObjectLevel && made.ObjectChest >= 0 ? $", the object in {(chests == 1 ? "it" : "one")}" : ""));
        }
        return parts.Count == 0 ? "nobody" : string.Join(", ", parts);
    }

    private static string Many(int n, string word) => $"{CardWords.Number(n)} {word}{(n == 1 ? "" : "s")}";

    // ---- the plan of a floor ----

    // the cells the party can come to, their walls and doors, and a mark for each thing of interest
    private static ArgbImage Plan(MadeDungeon made, DungeonSurvey survey, int number)
    {
        var level = made.Field.Levels[number];
        var cells = survey.Cells(number).ToHashSet();
        int left = cells.Min(c => c.X) - 1, top = cells.Min(c => c.Y) - 1;
        int width = (cells.Max(c => c.X) - left + 2) * Cell, height = (cells.Max(c => c.Y) - top + 2) * Cell;
        var pixels = new uint[width * height];
        Array.Fill(pixels, Rock);

        void Box(int x, int y, int w, int h, uint colour)
        {
            for (var py = Math.Max(0, y); py < Math.Min(height, y + h); py++)
            {
                for (var px = Math.Max(0, x); px < Math.Min(width, x + w); px++)
                {
                    pixels[py * width + px] = colour;
                }
            }
        }
        // a side of a cell (0 north, 1 east, 2 south, 3 west), so many pixels thick
        void Side((int X, int Y) cell, int side, int thick, uint colour)
        {
            int x = (cell.X - left) * Cell, y = (cell.Y - top) * Cell;
            _ = side switch
            {
                0 => Line(x, y, Cell, thick),
                1 => Line(x + Cell - thick, y, thick, Cell),
                2 => Line(x, y + Cell - thick, Cell, thick),
                _ => Line(x, y, thick, Cell),
            };
            bool Line(int lx, int ly, int w, int h)
            {
                Box(lx, ly, w, h, colour);
                return true;
            }
        }
        // a disc in the middle of a cell, with a rim
        void Disc((int X, int Y) cell, int radius, uint colour, uint rim)
        {
            int cx = (cell.X - left) * Cell + Cell / 2, cy = (cell.Y - top) * Cell + Cell / 2;
            for (var dy = -radius; dy <= radius; dy++)
            {
                for (var dx = -radius; dx <= radius; dx++)
                {
                    var far = dx * dx + dy * dy;
                    if (far <= radius * radius + 1)
                    {
                        Box(cx + dx, cy + dy, 1, 1, far > (radius - 1) * (radius - 1) + 1 ? rim : colour);
                    }
                }
            }
        }
        void Mark((int X, int Y) cell, uint colour, int inset = 1)
        {
            int x = (cell.X - left) * Cell, y = (cell.Y - top) * Cell;
            Box(x + inset, y + inset, Cell - 2 * inset, Cell - 2 * inset, Wall);
            Box(x + inset + 1, y + inset + 1, Cell - 2 * inset - 2, Cell - 2 * inset - 2, colour);
        }

        // the floors first, furniture beside them too (the party goes round it), then the walls
        foreach (var (x, y) in cells)
        {
            Box((x - left) * Cell, (y - top) * Cell, Cell, Cell, Floor);
            foreach (var (nx, ny) in new[] { (x, y - 1), (x + 1, y), (x, y + 1), (x - 1, y) })
            {
                if (nx is >= 0 and < BattlefieldLevel.Size && ny is >= 0 and < BattlefieldLevel.Size && !cells.Contains((nx, ny)) && level[nx, ny] is { IsVoid: false, Furniture: > 0 })
                {
                    Box((nx - left) * Cell, (ny - top) * Cell, Cell, Cell, Furniture);
                }
            }
        }
        foreach (var cell in cells)
        {
            for (var side = 0; side < 4; side++)
            {
                if (survey.IsWalled(number, cell, side))
                {
                    Side(cell, side, 1, Wall);
                }
            }
        }
        foreach (var (cell, side) in survey.Doors(number).Where(d => cells.Contains(d.Cell)))
        {
            Side(cell, side, 3, Door);
        }
        foreach (var stairs in survey.Stairs(number))
        {
            Mark(stairs, Stairs);
        }
        foreach (var (chest, _) in survey.Chests(number))
        {
            var at = survey.ChestCell(number, chest);
            var holds = number == made.ObjectLevel && chest == made.ObjectChest;
            Mark(at, Chest, holds ? 0 : 1);
            if (holds)
            {
                Mark(at, Object, 2);
            }
        }
        if (number == made.Field.StartLevel)
        {
            Disc((level.PartyStart.Column, level.PartyStart.Row), 5, Way, Object);
        }
        foreach (var group in made.Field.Forces.Groups[number])
        {
            // more foes together, a larger mark
            Disc((new MapPoint(group.X, group.Y).Column, new MapPoint(group.X, group.Y).Row), 2 + Math.Min(3, (group.Counts.Sum(n => n) + 1) / 2), Foe, Wall);
        }
        if (number == made.LeaderLevel && made.LeaderAt is { } leader)
        {
            Disc((leader.Column, leader.Row), 6, Leader, Chest);
        }
        return new ArgbImage(width, height, pixels);
    }

    // ---- an enemy's figure ----

    /// <summary>An enemy type as it walks towards the viewer in a battle, on <paramref name="ground"/>; null when the game's files hold no such figure.</summary>
    public ArgbImage? Figure(int type, uint ground)
    {
        if (_figures.TryGetValue(type, out var known))
        {
            return known;
        }
        ArgbImage? image = null;
        if (type >= 0 && type < game.Enemies.Types.Count)
        {
            var sheet = EnemySheets.FirstTemplate(game.Enemies, type);
            var animation = RecordsProject.FigureAnimations(game, [sheet]).Where(a => a.Name.StartsWith("WK", StringComparison.Ordinal)).Select(a => a.Game).FirstOrDefault();
            image = animation is null ? null : Standing(animation, RecordsProject.TemplatePalette(game, sheet), ground);
        }
        return _figures[type] = image;
    }

    // the first frame of the walk towards the viewer, in the battle's colours
    private static ArgbImage Standing(CombatAnimation animation, byte[] palette, uint ground)
    {
        const int towardsTheViewer = 4;
        var grid = FigureGrid.Of(animation);
        var indices = grid.Indices();
        var pixels = new uint[grid.CellWidth * grid.CellHeight];
        for (var y = 0; y < grid.CellHeight; y++)
        {
            for (var x = 0; x < grid.CellWidth; x++)
            {
                var index = indices[(towardsTheViewer * grid.CellHeight + y) * grid.Width + x];
                pixels[y * grid.CellWidth + x] = index == 0 ? ground : 0xFF000000u | (uint)palette[3 * index] << 16 | (uint)palette[3 * index + 1] << 8 | palette[3 * index + 2];
            }
        }
        return new ArgbImage(grid.CellWidth, grid.CellHeight, pixels);
    }
}
