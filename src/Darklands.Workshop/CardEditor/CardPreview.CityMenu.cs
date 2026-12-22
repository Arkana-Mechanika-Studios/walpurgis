using System.Text.Json.Nodes;
using Darklands.Cards;
using Darklands.Content.Formats.Graphics;
using Darklands.Simulation.Mods;
using Darklands.Workshop.Cards;

namespace Darklands.Workshop.CardEditor;

/// <content>The game's menus as a city state changes them (docs/MODS.md "City states"), for the City states page.</content>
internal sealed partial class CardPreview
{
    /// <summary>
    /// A menu of the game with the picture and the words <paramref name="menu"/> (an entry of a state's <c>menus</c>, or null) gives it, every
    /// line of <paramref name="lines"/> drawn and where each is, or why it cannot be drawn. Never throws.
    /// </summary>
    /// <param name="folder">The mod's folder.</param>
    /// <param name="face">The menu.</param>
    /// <param name="menu">What the state changes on it, or null.</param>
    /// <param name="lines">The menu's lines (<see cref="CityMenuLines"/>).</param>
    public (MenuDrawing? Drawing, string Why) DrawCityMenu(string folder, MenuFace face, JsonObject? menu, IReadOnlyList<CityMenuLine> lines)
    {
        if (Renderer() is not { } renderer)
        {
            return (null, "No game folder: the menu is drawn from your game's own files. Its lines are listed below.");
        }
        try
        {
            var picture = face.Picture;
            Pic? own = null;
            if (CardPhrases.Str(menu?["picture"]) is { } name && name.StartsWith("mod:", StringComparison.Ordinal))
            {
                // the mod's own; when its file cannot be read, the game's picture named for that
                own = OwnMenuPicture(folder, name, CardPhrases.Str(menu!["smallPicture"]));
                picture = own is null && menu["pictureFallback"] is { } fallback ? GamePictureName(fallback) ?? "" : "";
            }
            else if (menu?["picture"] is { } game)
            {
                picture = GamePictureName(game) ?? face.Picture;
            }
            return (renderer.CityMenu(face.File, face.Block, picture, own, CardPhrases.Bool(menu?["lightText"]),
                CardPhrases.Str(menu?["text"]) is { } opening ? CardWords.WithExamples(opening) : null,
                [.. lines.SelectMany(l => l.Lines)], MenuWords), "");
        }
        catch (Exception e) when (e is IOException or InvalidDataException or PicDecodeException or ArgumentException or InvalidOperationException)
        {
            return (null, "The menu cannot be drawn: " + e.Message);
        }
    }

    // what the game's menus use and the editor's list of $-words leaves out (the names a city gives its places, mostly): the Workshop's own examples
    private static readonly (string Word, string Example)[] MenuNames =
    [
        ("$cathedral", "Cathedral"), ("$cityBarracks", "Barracks"), ("$citySquare", "Great Square"), ("$councilHall", "Council House"),
        ("$fortress", "Old Fortress"), ("$hospital", "Hospital"), ("$imperialMint", "Mint"), ("$marketplace", "Corn Market"),
        ("$monastery", "Abbey"), ("$pawnshop", "Pawnshop"), ("$slum", "Poor Quarter"), ("$university", "Old College"),
        ("$CityLordTitle", "the city's lord"), ("$Money2", "3 groschen"), ("$Money3", "3 groschen"), ("$Money4", "3 groschen"), ("$Money5", "3 groschen"),
        // (where the boats of the docks go)
        ("$NamedOneName", "Ulm"), ("$NamedTwoName", "Regensburg"), ("$NamedThreeName", "Passau"), ("$NamedFourName", "Mainz"), ("$NamedFiveName", "Speyer"),
    ];

    /// <summary>A menu's text with an example in place of each <c>$</c>-word.</summary>
    internal static string MenuWords(string text) =>
        MenuNames.Aggregate(CardWords.WithExamples(text), (now, name) => now.Replace(name.Word, name.Example, StringComparison.Ordinal));

    // a picture of the mod by the name mod.json writes, made as the game makes it; null if its file is missing or unreadable
    private Pic? OwnMenuPicture(string folder, string name, string? small)
    {
        string FileOf(string written) => Path.Combine(folder, "pictures", written[(written.LastIndexOf('/') + 1)..]);
        var file = FileOf(name);
        return File.Exists(file) ? OwnPicture(new ModPicture(Path.GetFileName(file), file, small is null ? null : FileOf(small), "", false)) : null;
    }
}
