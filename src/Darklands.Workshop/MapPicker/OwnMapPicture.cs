using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Darklands.Content.Formats.Graphics;
using Darklands.Content.Maps;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Cards;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.MapPicker;

/// <summary>
/// A picture of the modder's own for the travel map (docs/MODS.md "A picture of your own on the map"): chosen among the mod's pictures,
/// from the disk, or dropped on the form. The form of a new place and the mark of a card's spot on the map both use it.
/// </summary>
// Not in the original: the Workshop.
internal static class OwnMapPicture
{
    /// <summary>What to draw, in one line under the choice.</summary>
    public const string HowToDraw = "Best size: 16 by 12 pixels, one square of the map, on a transparent background. 32x24 or 64x48 shows finer drawing in a window; "
        + "anything up to 512x512 is made smaller to fit. Use plain shapes and strong colours: on the map it is tiny.";

    /// <summary>The file a picture's name stands for in the mod (there or not), or null: it is no name of this mod's.</summary>
    public static string? FileOf(string folder, string id, string name) => ModFileNames.Resolve(folder, id, name, ModFileNames.PictureExtensions, out _)?.Path;

    /// <summary>
    /// The picture of a file as the game draws it on the map, in the map's palette <paramref name="colours"/>; null when it cannot stand
    /// there or cannot be read. <paramref name="steady"/>: the colours no season changes, reckoned once for a palette.
    /// </summary>
    public static IndexedImage? Read(string file, uint[] colours, ref IReadOnlyList<byte>? steady)
    {
        if (MapPicture.Check(file, out _) is null)
        {
            return null;
        }
        try
        {
            var image = PngCodec.Read(file);
            var size = MapPicture.SizeOn(TileGeometry.Original, image.Width, image.Height);
            steady ??= MapPicture.SteadyColours(colours);
            return new IndexedImage(size.Width, size.Height, MapPicture.Reduce(image.Width, image.Height, image.Argb, size, colours, steady));
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Copies a PNG that can stand on the map into the mod's pictures folder and gives its name in mod.json, or why it cannot be used.</summary>
    public static (string? Name, string? Refused) Bring(string folder, string id, string file) =>
        string.Equals(Path.GetExtension(file), ".png", StringComparison.OrdinalIgnoreCase) && MapPicture.Check(file, out var why) is null
            ? (null, $"{Path.GetFileName(file)}: {why}.")
            : OwnPictures.Bring(folder, id, file);

    /// <summary>The pictures in the mod's pictures folder that can stand on the map (a card's large picture cannot), by the names mod.json writes.</summary>
    public static IReadOnlyList<(string Name, string File)> InMod(string folder, string id)
    {
        var pictures = Path.Combine(folder, "pictures");
        return Directory.Exists(pictures)
            ? [.. Directory.GetFiles(pictures, "*.png").Order(StringComparer.OrdinalIgnoreCase).Where(f => MapPicture.Check(f, out _) is not null).Select(f => ($"mod:{id}/pictures/{Path.GetFileName(f)}", f))]
            : [];
    }

    /// <summary>
    /// The choice: the mod's pictures as chips with <paramref name="current"/> lit, the button for one from the disk, and how to draw one.
    /// <paramref name="pick"/> gets a name, <paramref name="bring"/> a file to copy into the mod. A PNG dropped on it is brought too.
    /// </summary>
    public static Control Choice(string folder, string id, string? current, Action<string> pick, Action<string> bring)
    {
        var body = new StackPanel { Spacing = 6 };
        if (current is not null)
        {
            var why = "it names no picture of this mod";
            if (FileOf(folder, id, current) is not { } used || MapPicture.Check(used, out why) is null)
            {
                body.Children.Add(Words($"{current}: {why}. Until it can be used, the map shows the game's own.", 12.5, WorkshopTheme.Bad));
            }
        }
        var inMod = InMod(folder, id);
        if (inMod.Count > 0)
        {
            var chips = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var (name, file) in inMod)
            {
                chips.Children.Add(CardEditorView.PictureChip(Face(file), Path.GetFileName(file), $"Puts the mod's picture {Path.GetFileName(file)} on the map.",
                    string.Equals(name, current, StringComparison.OrdinalIgnoreCase), () => pick(name)));
            }
            body.Children.Add(chips);
        }
        var choose = WorkshopTheme.Outline(new TextBlock { Text = "Choose a picture from my disk…", FontSize = 13 });
        choose.HorizontalAlignment = HorizontalAlignment.Left;
        Tips.Set(choose, "Takes a PNG picture of yours from your disk, copies it into the mod's pictures folder and puts it on the map.");
        choose.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(choose)?.StorageProvider is { } storage && await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "A PNG picture", AllowMultiple = false, FileTypeFilter = [new FilePickerFileType("PNG pictures") { Patterns = ["*.png"] }],
            }) is [var file, ..] && file.TryGetLocalPath() is { } path)
            {
                bring(path);
            }
        };
        body.Children.Add(choose);
        body.Children.Add(Words((inMod.Count > 0 ? "Click a picture of the mod, or drop" : "Drop") + " a PNG file here. " + HowToDraw, 12.5, WorkshopTheme.Helper));
        TakeDrops(body, bring);
        return body;
    }

    /// <summary>A PNG file dropped on <paramref name="target"/> is brought into the mod.</summary>
    public static void TakeDrops(Control target, Action<string> bring)
    {
        DragDrop.SetAllowDrop(target, true);
        target.AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            if (e.DataTransfer.TryGetFiles()?.FirstOrDefault()?.TryGetLocalPath() is { } file)
            {
                e.Handled = true;
                bring(file);
            }
        });
    }

    /// <summary>The files and folders dropped on <paramref name="target"/>, all at once.</summary>
    public static void TakeAllDrops(Control target, Action<IReadOnlyList<string>> bring)
    {
        DragDrop.SetAllowDrop(target, true);
        target.AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            if (e.DataTransfer.TryGetFiles()?.Select(f => f.TryGetLocalPath()).OfType<string>().ToList() is { Count: > 0 } files)
            {
                e.Handled = true;
                bring(files);
            }
        });
    }

    // the picture, crisp, on the chip's own ground where it is see-through (the page's bitmaps have no see-through pixels)
    private static Control? Face(string file)
    {
        try
        {
            var image = PngCodec.Read(file);
            var ground = WorkshopTheme.Line2;
            uint Over(uint c)
            {
                var a = c >> 24;
                uint Mix(int shift, byte under) => ((c >> shift & 0xFF) * a + under * (255 - a)) / 255 << shift;
                return 0xFF000000u | Mix(16, ground.R) | Mix(8, ground.G) | Mix(0, ground.B);
            }
            var scale = Math.Min(80.0 / image.Width, 60.0 / image.Height);
            var shown = new Image { Source = Bitmap(new ArgbImage(image.Width, image.Height, [.. image.Argb.Select(Over)])), Width = image.Width * scale, Height = image.Height * scale };
            if (scale >= 1)
            {
                Avalonia.Media.RenderOptions.SetBitmapInterpolationMode(shown, BitmapInterpolationMode.None);
            }
            return shown;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
