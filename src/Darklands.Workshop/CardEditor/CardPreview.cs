using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Formats.Graphics;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;
using Darklands.Simulation.Mods;
using Darklands.Workshop.Cards;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// A page of a mod's card drawn as the game's card screen draws it (WORKSHOP-1 step 2: "page text with $-words previewed"): the
/// card read by the game's own mod reader with the editor's changes, its picture (the game's, or the mod's own made 320x200 as the
/// game makes it) and the page's text block laid out by the game's card text layout, its option lines shown. Each <c>$</c>-word the
/// editor knows is shown as an example (<see cref="CardWords.Variables"/>), so the lines break as they will in a game.
/// </summary>
// Not in the original: the Workshop's card editor.
internal sealed partial class CardPreview(string gameFolder)
{
    private CardRenderer? _renderer;
    private Palette256? _shared;
    private bool _noGame;

    /// <summary>
    /// The page drawn (null when it cannot be: the reason in <c>Words</c>), and what the picture shows in words. Never throws for a
    /// card the game cannot read yet: that is the reason. <paramref name="quests"/>: the mod's quests, whose own $-words have examples too.
    /// <paramref name="unsaved"/>: the texts of its maps not saved yet, by their paths, for a card that names a place there.
    /// </summary>
    public (ArgbImage? Image, string Words) Draw(string folder, string id, JsonObject? manifest, IReadOnlyList<JsonObject> cards, int number, string pageId,
        IReadOnlyList<QuestName>? quests = null, IReadOnlyDictionary<string, string>? unsaved = null)
    {
        if (Renderer() is not { } renderer)
        {
            return (null, "No game folder: the preview draws the card with your game's pictures and fonts.");
        }
        try
        {
            // the cards as the game reads them, the page's $-words put as their examples
            var shown = cards.Select(c => ModCard.Of(c).Number == number ? WithExamples(c, pageId, quests) : c.DeepClone()).ToList();
            var root = manifest is null ? new JsonObject { ["spec"] = 1, ["id"] = id, ["name"] = id, ["version"] = "1.0.0", ["engine"] = "*" } : (JsonObject)manifest.DeepClone();
            root["cards"] = new JsonArray([.. shown]);
            var mod = ModFolder.Parse(folder, id, root.ToJsonString(), unsaved: unsaved);
            if (mod.Cards.FirstOrDefault(c => c.Number == number) is not { } card)
            {
                var why = mod.Problems.FirstOrDefault(p => p.Contains($"card {number}", StringComparison.Ordinal)) ?? mod.Problems.FirstOrDefault() ?? "";
                return (null, "The game cannot read this card yet, so it cannot be drawn: " + Without(why, id));
            }
            var page = card.Pages.FirstOrDefault(p => p.Id == pageId);
            int? block = page is { Block: >= 0 } ? page.Block : null;
            var words = block is null ? "This page shows no text of its own: the picture stays as it was." : "As the game draws it; the $-words as examples.";
            // every option is drawn; in the game one whose condition fails is left out (rough spot 17 of the 1.3 dry run: two
            //   options of one text, each for its own case, looked like a mistake)
            if (page?.Options.Count(o => !o.Condition.IsNone) is > 0 and var conditional)
            {
                words += $" Every choice is shown here; in the game a choice whose condition fails is left out, or greyed when only the money is lacking ({conditional} of them have a condition).";
            }
            if (card.PictureFile is { } own && OwnPicture(own) is { } small)
            {
                return (renderer.ModCard(small, card.Texts, block, own.LightText), words);
            }
            var picture = card.PictureFile is { } fallback ? fallback.Fallback : card.Picture;
            return (renderer.GameCard(picture, card.Texts, block), words + (card.PictureFile is not null ? " (the mod's picture cannot be read: its fallback shown)" : ""));
        }
        catch (Exception e) when (e is IOException or InvalidDataException or PicDecodeException or ArgumentException or InvalidOperationException)
        {
            return (null, "The preview cannot be drawn: " + e.Message);
        }
    }

    /// <summary>
    /// A menu of the game as the player sees it (<paramref name="face"/>), with the mod's line <paramref name="line"/> at the end, drawn
    /// from the player's own files (null without them), and what the picture shows in words. Never throws. <paramref name="quests"/>: the mod's
    /// quests, whose own $-words the line may hold.
    /// </summary>
    public (ArgbImage? Image, string Words) DrawMenu(MenuFace face, string line, IReadOnlyList<QuestName>? quests = null)
    {
        if (Renderer() is not { } renderer)
        {
            return (null, "No game folder: the menu is drawn from your game's own files.");
        }
        try
        {
            return (renderer.Menu(face.Picture, face.File, face.Block, CardWords.WithExamples(line, quests), text => CardWords.WithExamples(text), out var pages),
                pages ? "Your line is the last. The menu is longer than the card, so the player reads it in pages; this is the last." : "Your line is the last. A choice the party cannot take now is left out or greyed in the game.");
        }
        catch (Exception e) when (e is IOException or InvalidDataException or PicDecodeException or ArgumentException or InvalidOperationException)
        {
            return (null, "The menu cannot be drawn: " + e.Message);
        }
    }

    /// <summary>Whether a game folder is there to draw the game's pictures from.</summary>
    public bool HasGame => Renderer() is not null;

    /// <summary>
    /// The picture of a card as the game draws it (the whole 320x200 picture, scaled to <paramref name="width"/>): one of the game's
    /// drawn from the player's own files, or the mod's own made as the game makes it; when the mod's file cannot be read, its
    /// fallback. Null when there is none, or no game folder to draw from. Never throws.
    /// </summary>
    public ArgbImage? CardPicture(string folder, JsonObject card, int width)
    {
        try
        {
            var picture = card["picture"];
            if (picture is JsonValue v && v.TryGetValue<string>(out var text) && text.StartsWith("mod:", StringComparison.Ordinal))
            {
                var file = Path.Combine(folder, "pictures", text[(text.LastIndexOf('/') + 1)..]);
                var small = card["smallPicture"] is JsonValue s && s.TryGetValue<string>(out var hand) && hand.StartsWith("mod:", StringComparison.Ordinal)
                    ? Path.Combine(folder, "pictures", hand[(hand.LastIndexOf('/') + 1)..]) : null;
                return OwnPictureFile(file, small, width) ?? GamePicture(card["pictureFallback"], width);
            }
            return GamePicture(picture, width);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or PicDecodeException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>One of the game's pictures, by its number or its file name (as mod.json writes it), scaled to <paramref name="width"/>.</summary>
    public ArgbImage? GamePicture(JsonNode? picture, int width)
    {
        var name = GamePictureName(picture);
        return name is null ? null : Renderer()?.Picture320(name, width);
    }

    // the file name of one of the game's pictures, written as its number or its name; null for anything else
    private static string? GamePictureName(JsonNode? picture) => picture switch
    {
        JsonValue v when v.TryGetValue<int>(out var n) => n >= 0 && n < Darklands.Cards.PictureNames.All.Length ? Darklands.Cards.PictureNames.All[n] : null,
        JsonValue v when v.TryGetValue<string>(out var s) => s,
        _ => null,
    };

    /// <summary>A picture file of the mod (and its hand-made small version, if any) made 320x200 as the game makes it, scaled; null if unreadable.</summary>
    public ArgbImage? OwnPictureFile(string path, string? smallPath, int width)
    {
        if (Renderer() is not { } renderer || !File.Exists(path))
        {
            return null;
        }
        var key = (path, smallPath, File.GetLastWriteTimeUtc(path), width);
        if (_own.TryGetValue(key, out var known))
        {
            return known;
        }
        ArgbImage? image = null;
        try
        {
            if (OwnPicture(new ModPicture(Path.GetFileName(path), path, smallPath, "", false)) is { } pic)
            {
                image = renderer.Picture320(pic, width);
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or PicDecodeException or ArgumentException or InvalidOperationException)
        {
            image = null;
        }
        _own[key] = image;
        return image;
    }

    private readonly Dictionary<(string, string?, DateTime, int), ArgbImage?> _own = [];

    // the game's renderer over the player's own files, or null without a game folder
    private CardRenderer? Renderer()
    {
        if (_renderer is null && !_noGame)
        {
            if (GameFiles.IsGameFolder(gameFolder))
            {
                _renderer = new CardRenderer(new GameFiles(gameFolder));
            }
            else
            {
                _noGame = true;
            }
        }
        return _renderer;
    }

    // the mod's picture made 320x200 as the game makes it (its hand-made small picture if it has one), or null if unreadable
    private Pic? OwnPicture(ModPicture picture)
    {
        var source = picture.SmallPath is { } hand && File.Exists(hand) ? hand : picture.Path;
        if (ModPictures.Check(source, out _) is null)
        {
            return null;
        }
        var image = PngCodec.Read(source);
        if (_shared is null)
        {
            var assets = new GameAssets(new GameFiles(gameFolder));
            _shared = assets.PictureExists(ModPictures.SharedColorsPicture) ? assets.Picture(ModPictures.SharedColorsPicture).Palette : null;
        }
        return ModPictures.ToPic(picture.Name, PictureReducer.Reduce(image.Width, image.Height, image.Argb), _shared);
    }

    // the card with the page's text and option lines' $-words put as their examples
    private static JsonObject WithExamples(JsonObject card, string pageId, IReadOnlyList<QuestName>? quests)
    {
        var copy = (JsonObject)card.DeepClone();
        foreach (var page in (copy["pages"] as JsonArray ?? []).OfType<JsonObject>().Where(p => CardWords.Plain(p["id"]) == pageId))
        {
            if (page["text"] is JsonValue t && t.TryGetValue<string>(out var text))
            {
                page["text"] = CardWords.WithExamples(text, quests);
            }
            foreach (var option in (page["options"] as JsonArray ?? []).OfType<JsonObject>())
            {
                if (option["text"] is JsonValue o && o.TryGetValue<string>(out var line))
                {
                    option["text"] = CardWords.WithExamples(line, quests);
                }
            }
        }
        return copy;
    }

    private static string Without(string problem, string id) => problem.StartsWith(id + ": ", StringComparison.Ordinal) ? problem[(id.Length + 2)..] : problem;
}
