using System.Text.Json.Nodes;
using Avalonia.Controls;
using Darklands.Content.Maps;
using Darklands.Presentation.Graphics;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Maps;

/// <summary>A condition a panel of the page of maps shows as phrases (<see cref="MapsPage.ConditionOf"/>).</summary>
/// <param name="Now">The condition as the mod holds it at the moment, or null: there is none yet.</param>
/// <param name="Add">What the button says that adds the first one ("Only once…").</param>
/// <param name="Tip">What the condition does.</param>
/// <param name="Write">Puts the changed condition in place (null: taken out), and says why it was refused, or null.</param>
/// <param name="Say">Says why a condition cannot be begun ("The mod declares no quest yet …").</param>
internal sealed record ConditionAsked(Func<JsonNode?> Now, string Add, string Tip, Func<JsonNode?, string?> Write, Action<string> Say);

/// <content>
/// What the page changes of the mod's story: the cards on coming to a place, when the ships sail, the game's quests on the map; the author's
/// own small map; and the Try that comes by ship from home.
/// </content>
// Not in the original: the Workshop's page of maps.
internal sealed partial class MapsPage
{
    /// <summary>
    /// The card editor's phrases for a condition, set by the shell. Null (a test of the page alone): only its text is shown.
    /// </summary>
    public Func<ConditionAsked, Control>? ConditionOf { get; set; }

    /// <summary>Opens a card of the mod in the card editor.</summary>
    public Action<int>? OpenCard { get; set; }

    /// <summary>Writes to the status bar.</summary>
    internal void Say(string words) => _say(words);

    /// <summary>The mod's story was changed, or not (<paramref name="refused"/> says why): the page is shown again.</summary>
    internal void StoryChanged(string? refused) => EditStory(refused);

    /// <summary>One change of the mod's story from the panel. Returns why it was refused, or null.</summary>
    internal string? EditStory(Func<JsonObject, StoryEdit> edit, int? followCard = null)
    {
        var refused = _project.EditStory(edit, followCard);
        EditStory(refused);
        return refused;
    }

    // ---- the cards on coming to a place ----

    // the word a list of places has for it; one without a code gets one as it is used
    private string WordOf(OwnSpot spot) => spot.Id is { Length: > 0 } id ? $"{_drawn!.Id}:{id}" : PlaceLand.WithoutCode(_drawn!.Id, spot.Number);

    /// <summary>
    /// Shows card <paramref name="card"/> on coming to a town or place, after the cards already there. Returns why not, or null.
    /// </summary>
    internal string? AddArrival(OwnSpot spot, int card)
    {
        var refused = _project.WithCode(WordOf(spot), at => _project.EditStory(s => StoryWays.AddArrival(s, card, at), card));
        EditStory(refused);
        return refused;
    }

    /// <summary>
    /// A new card shown on coming to a town or place, all in one step; it is opened in the card editor. Returns its number, 0 when refused.
    /// </summary>
    internal int MakeArrivalCard(OwnSpot spot)
    {
        var number = _project.FreeCardNumber();
        var label = $"New card {number.ToString(System.Globalization.CultureInfo.InvariantCulture)} on coming to {spot.Name}";
        var refused = _project.Together(label,
            () => _project.AddCard(CardEdits.NewCard(number, CardWords.TravelMap), label),
            () => _project.WithCode(WordOf(spot), at => _project.EditStory(s => StoryWays.AddArrival(s, number, at))));
        EditStory(refused);
        if (refused is not null)
        {
            return 0;
        }
        OpenCard?.Invoke(number);
        return number;
    }

    // ---- by ship from home ----

    /// <summary>
    /// Starts the game at the docks of a harbour at home from which ships sail to this map, the passage open. Returns what happened, in
    /// words.
    /// </summary>
    internal string TryCrossing(int home)
    {
        if (TryWhyNot is { } why)
        {
            return why;
        }
        var (scenario, said) = CrossingScenario(home);
        return $"{_tryer(() => scenario)}{said}";
    }

    /// <summary>The scenario of <see cref="TryCrossing"/> (the tests read it too), and what it cannot do, in words after the rest.</summary>
    internal (Simulation.GameScenario Scenario, string Said) CrossingScenario(int home)
    {
        // of several ways to open the passage the first the Try can make true
        var ways = StoryWays.PassagesTo(_project.Story, _drawn!.Id, _project.Id).Select(p => p.Passage["if"]).ToList();
        var way = ways.FirstOrDefault(w => w is null || RecordsTry.CanHold(w)) ?? ways.FirstOrDefault();
        return (RecordsTry.FromHome(_drawn, home, HomeName(home), way, Time, _project.Id), way is null || RecordsTry.CanHold(way) ? ""
            : " Your condition for the ships asks for more than a yes-or-no value or a quest, which the Try cannot set: the ship is there only if it holds as the game starts.");
    }

    // ---- the small map ----

    private SmallMapPreview? _smallMaps;

    /// <summary>Draws the small map (F6) in the colours of the player's copy of the game; null when its picture cannot be read.</summary>
    internal SmallMapPreview? SmallMaps => _smallMaps ??= SmallMapPreview.From(_project.Game.Files);

    /// <summary>How large the game takes a town to be: its own size, or that of the game's town it is like.</summary>
    internal int SizeOf(OwnSpot town) => CardPhrases.Int(town.Json["size"])
        ?? (CardPhrases.Int(town.Json["like"]) is int like && like >= 0 && like < Core.World.Location.CityCount ? HomeLocations[like].Size : 0);

    private IReadOnlyList<Core.World.Location>? _homeLocations;

    private IReadOnlyList<Core.World.Location> HomeLocations => _homeLocations ??= _project.Game.World.CreateLocations();

    /// <summary>
    /// Takes a PNG of the author's as the map's small map: copied into the map's folder (a name another picture there has gets a number) and
    /// named in its file. Returns why it cannot be used, or null. Taken back, the file copied stays in the folder.
    /// </summary>
    internal string? BringSmallMap(string file)
    {
        if (_drawn is not { } map)
        {
            return "There is no map.";
        }
        var (name, refused) = CopyToMap(map.Draft.Folder, file);
        if (name is null)
        {
            _say(refused!);
            return refused;
        }
        return Edit(m => MapEdits.SmallMap(m, name));
    }

    private static (string? Name, string? Refused) CopyToMap(string folder, string file)
    {
        var name = Path.GetFileName(file);
        if (!string.Equals(Path.GetExtension(file), ".png", StringComparison.OrdinalIgnoreCase))
        {
            return (null, $"{name}: only a PNG picture can be used.");
        }
        try
        {
            if (ModMapReader.SmallMapSize(file, out var why) is null)
            {
                return (null, $"{name} cannot be used: {why}.");
            }
            if (Darklands.Rendering.PngCodec.WhyNot(file) is { } damaged)
            {
                return (null, $"{name} cannot be used: {damaged}.");
            }
            var target = Path.Combine(folder, name);
            for (var n = 2; File.Exists(target) && !SameFile(file, target); n++)
            {
                target = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(file)}-{n.ToString(System.Globalization.CultureInfo.InvariantCulture)}.png");
            }
            if (!File.Exists(target))
            {
                File.Copy(file, target);
            }
            return (Path.GetFileName(target), null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return (null, $"{name} cannot be copied into the map's folder: {e.Message}");
        }
    }

    private static bool SameFile(string a, string b) => new FileInfo(a).Length == new FileInfo(b).Length && File.ReadAllBytes(a).AsSpan().SequenceEqual(File.ReadAllBytes(b));

    /// <summary>Writes the sheet to draw a small map on. Returns why it could not be written, or null.</summary>
    internal string? SaveSheet(string path)
    {
        if (_drawn?.Land is not { } land)
        {
            return "The land cannot be read.";
        }
        try
        {
            var sheet = SmallMapPreview.Sheet(land);
            PngWriter.Write(sheet.Pixels, sheet.Width, sheet.Height, path);
            _say($"Saved {Path.GetFileName(path)}: draw on it, then choose it as your own picture.");
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _say($"{Path.GetFileName(path)} cannot be written: {e.Message}");
            return e.Message;
        }
    }
}
