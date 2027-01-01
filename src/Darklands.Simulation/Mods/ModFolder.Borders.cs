using Darklands.Cards;
using Darklands.Content.Maps;
using Darklands.Simulation.Maps;

namespace Darklands.Simulation.Mods;

/// <content>What the files of a mod's maps say of their borders (docs/MODS.md "Borders between the lands"), put together with the
/// mod.</content>
public sealed partial class ModFolder
{
    /// <summary>The borders of the mod's own maps with other lands, in the order of the maps and of their files.</summary>
    public IReadOnlyList<LandBorder> Borders { get; private init; } = [];

    /// <summary>
    /// The borders of the maps that were read, each with its other land looked up, its pictures found and its words looked through. What is
    /// wrong is said of the map it belongs to, as the reader of the map says the rest.
    /// </summary>
    private static List<LandBorder> ReadBorders(string id, string folder, IReadOnlyList<ModMap> maps, CardReader conditions, List<string> problems,
        List<(string Map, MapFinding Finding)> findings)
    {
        var read = new List<LandBorder>();
        var lands = conditions.Shared.Lands ?? LandWords.None(id);
        foreach (var map in maps)
        {
            foreach (var (border, number) in map.Borders.Select((b, i) => (b, i + 1)))
            {
                conditions.Shared.NewWords.Add("the borders of a map");
                void Wrong(string why)
                {
                    var finding = new MapFinding($"border {number}: {why}", IsProblem: true, Square: (border.X, border.Y));
                    problems.Add($"{id}: map \"{map.Id}\": {finding.Words}");
                    findings.Add((map.Id, finding));
                }
                if (border.ToLand is { } land && lands.MapNamed(land, out var unknown) is null)
                {
                    Wrong($"\"to\": {unknown}");
                    continue;
                }
                ModPicture? mark = null;
                if (border.Mark is { } named && (mark = MapPictureOf(folder, id, named, out var noPicture)) is null)
                {
                    Wrong($"\"mark\": {noPicture}");
                }
                read.Add(new LandBorder(id,
                    new(map.FullName, border.X, border.Y, CardOf(folder, id, border.Card, "card", Wrong), ModTextKeys.Border(id, map.Id, border.X, border.Y, back: false)),
                    new(border.ToLand, border.ToX, border.ToY, CardOf(folder, id, border.CardBack, "cardBack", Wrong),
                        ModTextKeys.Border(id, map.Id, border.X, border.Y, back: true)),
                    border.HasMark) { MarkPicture = mark, Number = number });
            }
        }
        return read;
    }

    private static BorderCard CardOf(string folder, string id, ModMapBorderCard card, string key, Action<string> wrong)
    {
        string? Words(string? text, string word)
        {
            if (text is not null && CardReader.WhyNotShown(text) is { } why)
            {
                wrong($"\"{key}\": \"{word}\": {why}");
                return null;
            }
            return text;
        }
        var (text, cross, stay) = (Words(card.Text, "text"), Words(card.Cross, "cross"), Words(card.Stay, "stay"));
        var picture = card.Picture;
        ModPicture? file = null;
        if (ModFileNames.IsModName(picture))
        {
            if (ModFileNames.Resolve(folder, id, picture!, ModFileNames.PictureExtensions, out var problem) is var (name, path))
            {
                (picture, file) = (name, new ModPicture(name, path, null, "", card.LightText));
            }
            else
            {
                wrong($"\"{key}\": \"picture\": {problem}");
            }
        }
        else if (int.TryParse(picture, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number))
        {
            picture = PictureNames.Of(number);
            if (string.IsNullOrEmpty(picture))
            {
                wrong($"\"{key}\": \"picture\": the game has no picture {number}");
            }
        }
        return new BorderCard(text, cross, stay, string.IsNullOrEmpty(picture) ? null : picture) { PictureFile = file };
    }
}
