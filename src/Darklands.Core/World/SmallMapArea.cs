namespace Darklands.Core.World;

/// <summary>
/// Where the land of a mod's map lies on the small map of the party information screen (F6): a rectangle of the 320 by 200 screen, in the
/// middle of the frame the game's own small map has. A town's dot, the party's marker and the drawn land all take their places from here, and
/// so does a picture of the author's own, whose edges are the land's.
/// </summary>
/// <param name="Columns">How many squares the land is wide.</param>
/// <param name="Rows">How many rows it has.</param>
/// <param name="X">Its left edge on the screen.</param>
/// <param name="Y">Its upper edge.</param>
/// <param name="Width">Its width there.</param>
/// <param name="Height">Its height there.</param>
// Not in the original: the 1.3 mods' second map. The 1992 game has one picture of its one land.
public readonly record struct SmallMapArea(int Columns, int Rows, int X, int Y, int Width, int Height)
{
    /// <summary>The inside of the frame on the screen's picture.</summary>
    public const int FrameX = 197, FrameY = 76, FrameSide = 120;

    /// <summary>The size of the game's own land there: 327 squares by 931 rows. No land is drawn larger.</summary>
    public const int MostWidth = 116, MostHeight = 106;

    // the game's own land, whose proportions every other land is drawn in: a square is as wide there as about three rows are high
    private const double GameColumns = 327, GameRows = 931;

    /// <summary>The place of a land of that many squares and rows: as large as the frame allows, its proportions kept.</summary>
    public static SmallMapArea Of(int columns, int rows)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
        var (wide, high) = (columns * MostWidth / GameColumns, rows * MostHeight / GameRows);
        var larger = Math.Min(MostWidth / wide, MostHeight / high);
        var width = Math.Max(1, (int)Math.Round(wide * larger));
        var height = Math.Max(1, (int)Math.Round(high * larger));
        return new(columns, rows, FrameX + (FrameSide - width) / 2, FrameY + (FrameSide - height) / 2, width, height);
    }

    /// <summary>The dot of a square of the land. A square outside it (a voyage's end, a wrong save) gets the nearest dot of the rim.</summary>
    public (int X, int Y) DotOf(int column, int row) =>
        (X + Math.Clamp((int)((2L * column + 1) * Width / (2L * Columns)), 0, Width - 1), Y + Math.Clamp((int)((2L * row + 1) * Height / (2L * Rows)), 0, Height - 1));

    /// <summary>The squares under one dot, counted from the land's upper left corner: at least one each way. The ends are not part of them.</summary>
    public (int Column, int Row, int ColumnEnd, int RowEnd) SquaresUnder(int across, int down)
    {
        static (int From, int To) Under(int at, int dots, int squares)
        {
            var first = (int)((long)at * squares / dots);
            return (first, Math.Max(first + 1, (int)((at + 1L) * squares / dots)));
        }
        var (column, columnEnd) = Under(across, Width, Columns);
        var (row, rowEnd) = Under(down, Height, Rows);
        return (column, row, columnEnd, rowEnd);
    }
}
