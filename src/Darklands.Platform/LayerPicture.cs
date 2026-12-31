namespace Darklands.Platform;

/// <summary>
/// A picture as large as its author made it, for the window's layer over the game's 320x200 picture: the name its drawing has on the screen,
/// its file, and which part of the file it is when the file is a sheet of many.
/// </summary>
/// <param name="Asset">The name (<see cref="ScreenOwners"/>).</param>
/// <param name="Path">The file.</param>
/// <param name="Part">The part of it, or null: the whole.</param>
// Not in the original: the mods' own pictures.
public readonly record struct LayerPicture(string Asset, string Path, SheetPart? Part = null)
{
    /// <summary>
    /// Whether the file is read only when the picture is first shown, not with the others at the start: a map's tiles are many, for every
    /// season, and the party may never come to that map.
    /// </summary>
    public bool WhenShown { get; init; }

    /// <summary>A whole file.</summary>
    public static implicit operator LayerPicture((string Asset, string Path) whole) => new(whole.Asset, whole.Path);

    /// <summary>A whole file.</summary>
    public static LayerPicture FromValueTuple((string Asset, string Path) whole) => whole;
}

/// <summary>One place of a sheet cut into equal ones: its column and row, and how many there are across and down.</summary>
// Not in the original: the 1.3 maps' own tiles.
public readonly record struct SheetPart(int Column, int Row, int Columns, int Rows)
{
    /// <summary>The place's rectangle on a sheet of this size.</summary>
    public (int X, int Y, int Width, int Height) On(int width, int height) =>
        (Column * (width / Columns), Row * (height / Rows), width / Columns, height / Rows);
}
