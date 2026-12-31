using System.Text.RegularExpressions;
using Darklands.Content.Maps;
using Darklands.Platform;
using Darklands.Rendering;

namespace Darklands.Workshop.Maps;

/// <summary>What bringing pictures in, or taking them out, would change in a map's folder of tiles.</summary>
/// <param name="Files">The files by their names in the folder, each with the one its content is taken from; null: it is taken out.</param>
/// <param name="Label">What the step of the undo is called.</param>
/// <param name="Said">What was found, for the author.</param>
/// <param name="Refused">Why nothing can be changed, or null.</param>
// Not in the original: the Workshop's page of a map's tiles.
internal sealed record TileTake(IReadOnlyDictionary<string, string?> Files, string Label, string Said, string? Refused = null)
{
    /// <summary>Nothing is changed, and why.</summary>
    public static TileTake No(string why) => new(new Dictionary<string, string?>(), "", "", why);
}

/// <summary>
/// Which tile a picture is that is dropped on the page of a map's tiles: by its name, as a picture pack names them, by where it was dropped,
/// or by its size when it is a whole sheet. Every picture is copied as it is, under the name the game reads.
/// </summary>
// Not in the original: the Workshop's page of a map's tiles.
internal static partial class TileDrops
{
    /// <summary>
    /// The colour the lines of the sheet to draw on have, and nothing else should: a picture with it still has the lines.
    /// </summary>
    public const uint Guide = 0xFFFF01FE;

    // MAPICONS.PIC#r9c0.winter, without the folder a pack has it in
    [GeneratedRegex(@"^(?<sheet>MAPICONS|MAPICON2)\.PIC(#R(?<row>0|[1-9]\d?)C(?<column>0|[1-9]\d?))?(\.(?<step>[A-Z0-9]+))?$")]
    private static partial Regex Name();

    /// <summary>
    /// The name in the folder of one picture, or of a whole sheet (without a <paramref name="mask"/>), in a season ("": all the year).
    /// </summary>
    public static string NameOf(int code, int? mask, string step)
    {
        var name = mask is { } column ? MapIcons.Tile(code, column) : code < MapTileFiles.Sheet ? MapIcons.FirstSheet : MapIcons.SecondSheet;
        return $"{name.Replace('\\', '/')}{(step.Length > 0 ? "." : "")}{step}.png";
    }

    /// <summary>What a file or folder dropped on the page would change.</summary>
    /// <param name="path">The file or folder.</param>
    /// <param name="on">The picture it was dropped on, or null: beside them.</param>
    /// <param name="chosen">The kind of land shown: a whole sheet without a name is the one this kind is on.</param>
    /// <param name="step">The season shown: a picture without a season in its name is for it.</param>
    /// <param name="have">The tiles the map has now, or null.</param>
    public static TileTake Bring(string path, (int Code, int Mask)? on, int chosen, string step, MapTileFiles? have)
    {
        if (Directory.Exists(path))
        {
            return Folder(path, have);
        }
        var file = Path.GetFileName(path);
        if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            return TileTake.No($"{file} is no PNG picture.");
        }
        (int Width, int Height) size;
        RgbaImage picture;
        try
        {
            picture = PngCodec.Read(path);
            size = (picture.Width, picture.Height);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return TileTake.No($"{file} cannot be read: {e.Message.TrimEnd('.')}.");
        }
        if (file.StartsWith("CHARICON.PIC", StringComparison.OrdinalIgnoreCase))
        {
            return TileTake.No($"{file} is by its name the party's figure, which is the same in every land. A picture pack can bring another.");
        }
        // (a sheet may be as small as 256x192, which one tile may be too: then what is on it tells)
        var isSheet = MapTileReader.Size(path, sheet: true, out _) is not null;
        if (HasLines(picture, isSheet ? MapTileFiles.Sheet : 1))
        {
            return TileTake.No($"{file} still has the lines of the sheet to draw on. Hide or delete the layer with the lines, and save it again.");
        }
        var named = Name().Match(file[..^4].ToUpperInvariant());
        var season = named.Groups["step"].Value.ToLowerInvariant();
        if (named.Success && (season.Length == 0 || MapTileFiles.Steps.Contains(season)))
        {
            // its own name says what it is, wherever it was dropped; the season too, or it is for the one shown
            season = season.Length > 0 ? season : step;
            var first = named.Groups["sheet"].Value == "MAPICONS" ? 0 : MapTileFiles.Sheet;
            if (!named.Groups["row"].Success)
            {
                return One(path, first, null, season, have, byName: true);
            }
            var (row, column) = (int.Parse(named.Groups["row"].Value, System.Globalization.CultureInfo.InvariantCulture),
                int.Parse(named.Groups["column"].Value, System.Globalization.CultureInfo.InvariantCulture));
            return row < MapTileFiles.Sheet && column < MapTileFiles.Sheet ? One(path, first + row, column, season, have, byName: true)
                : TileTake.No($"{file}: no tile has this name; its row and column go from 0 to 15.");
        }
        return on is var (code, mask) && !(isSheet && !IsOneTile(picture)) ? One(path, code, mask, step, have, byName: false)
            : isSheet ? One(path, chosen, null, step, have, byName: false)
            : TileTake.No($"{file} is {size.Width}x{size.Height}. Drop it on the one of the sixteen pictures it is for; "
                + "a whole sheet is 256x192, or two, three and up to sixteen times as large.");
    }

    /// <summary>
    /// Whether a picture still has lines of the sheet to draw on: their colour anywhere, however see-through the layer with them was, or,
    /// where they were drawn into the picture below, a thin edge round a whole tile that is pinker than what is beside it.
    /// </summary>
    /// <param name="picture">One tile, or a whole sheet.</param>
    /// <param name="across">How many tiles it has across and down.</param>
    internal static bool HasLines(RgbaImage picture, int across)
    {
        // (a program that reckons with the opacity may be a step or two beside the colour)
        static bool Line(uint c) => c == Guide
            || c >> 24 is > 0 and < 255 && Math.Abs((int)(c >> 16 & 255) - 0xFF) < 4 && (c >> 8 & 255) < 5 && Math.Abs((int)(c & 255) - 0xFE) < 4;
        if (picture.Argb.Any(Line))
        {
            return true;
        }
        var (width, height) = (picture.Width / across, picture.Height / across);
        // whether a pixel of the edge is the one inside it with a pink line drawn over that, half see-through or more: then it is nearer to
        // the line's colour by the same part in red, green and blue. (An edge that is only less green than the inside, black, white or clear,
        // is not)
        bool Drawn(uint edge, uint inside)
        {
            static (int Red, int Green, int Blue) Of(uint c) => c >> 24 == 0 ? (0, 0, 0) : ((int)(c >> 16 & 255), (int)(c >> 8 & 255), (int)(c & 255));
            var (at, under) = (Of(edge), Of(inside));
            static int Pink((int Red, int Green, int Blue) c) => Math.Min(c.Red, c.Blue) - c.Green;
            var pinker = Pink(at) - Pink(under);
            var part = pinker / (double)Math.Max(1, 254 - Pink(under));
            return edge >> 24 != 0 && pinker >= 48 && at.Red - under.Red >= part * (255 - under.Red) / 2 - 8 && at.Blue - under.Blue >= part * (255 - under.Blue) / 2 - 8
                && under.Green - at.Green >= part * under.Green / 2 - 8;
        }
        var step = Math.Max(1, width * 3 / 64);
        bool Edge(int left, int top)
        {
            // (the corners of the edge have no inside beside them; and in a few places a line of the diamond is beside it)
            var (pinker, all) = (0, 0);
            uint At(int x, int y) => picture.Argb[(top + y) * picture.Width + left + x];
            void Beside(int x, int y, int inX, int inY) => (pinker, all) = (pinker + (Drawn(At(x, y), At(inX, inY)) ? 1 : 0), all + 1);
            for (var x = step; x < width - step; x++)
            {
                Beside(x, 0, x, step);
                Beside(x, height - 1, x, height - 1 - step);
            }
            for (var y = step; y < height - step; y++)
            {
                Beside(0, y, step, y);
                Beside(width - 1, y, width - 1 - step, y);
            }
            return pinker * 10 >= all * 8;
        }
        return width > 2 * step && height > 2 * step && Enumerable.Range(0, across * across).Any(i => Edge(i % across * width, i / across * height));
    }

    // a picture that by its size may be a whole sheet or one large tile: one tile is clear at its corners and drawn where the tiles of a
    // sheet, which are clear at theirs, would meet
    private static bool IsOneTile(RgbaImage picture)
    {
        bool Drawn(int x, int y) => picture.Argb[y * picture.Width + x] >> 24 != 0;
        var (right, down) = (picture.Width - 1, picture.Height - 1);
        var meet = Enumerable.Range(1, MapTileFiles.Sheet - 1).SelectMany(column => Enumerable.Range(1, MapTileFiles.Sheet - 1)
            .Select(row => Drawn(picture.Width * column / MapTileFiles.Sheet, picture.Height * row / MapTileFiles.Sheet))).Count(drawn => drawn);
        return right < MapTileReader.MostSide && !Drawn(0, 0) && !Drawn(right, 0) && !Drawn(0, down) && !Drawn(right, down)
            && meet > MapTileFiles.Sheet;
    }

    /// <summary>What several files dropped together would change, in one step; when one of them cannot be taken, none is.</summary>
    public static TileTake BringAll(IReadOnlyList<string> paths, int chosen, string step, MapTileFiles? have)
    {
        var files = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in paths)
        {
            var take = Bring(path, null, chosen, step, have);
            if (take.Refused is { } why)
            {
                return TileTake.No($"None of the {Counted.Of(paths.Count, "file")} was taken. {why}");
            }
            foreach (var (name, from) in take.Files)
            {
                // (two packs may both turn with the game's colours)
                if (!files.TryAdd(name, from) && name != Manifest)
                {
                    return TileTake.No($"None of the {Counted.Of(paths.Count, "file")} was taken: two of them are the same picture, {name}."
                        + (step.Length == 0 ? "" : " One without a season in its name is for the season shown: choose Summer to bring in those of all the year."));
                }
            }
        }
        return new TileTake(files, $"{Counted.Of(files.Count, "tile")}", $"Took {Counted.Of(files.Count, "file")}, each for what its name says."
            + (step.Length > 0 && paths.Any(p => File.Exists(p) && !MapTileFiles.Steps.Any(s => p.EndsWith($".{s}.png", StringComparison.OrdinalIgnoreCase)))
                ? $" Those without a season in their names are for the one shown:{When(step)}." : ""));
    }

    private static TileTake One(string path, int code, int? mask, string step, MapTileFiles? have, bool byName)
    {
        if (MapTileReader.Size(path, sheet: mask is null, out var problem) is null)
        {
            return TileTake.No($"{Path.GetFileName(path)} cannot be used: {problem}.");
        }
        var to = NameOf(code, mask, step);
        if (Held(have, code, mask, step) is { } held)
        {
            if (Users(have!, held) > 1)
            {
                return TileTake.No($"{SharedWords(have!, held)} Give this one a file of its own in pack.json, or take its line out there.");
            }
            to = have!.NameOf(held);
        }
        var what = Words(code, mask);
        return new TileTake(new Dictionary<string, string?> { [to] = path }, what, $"{Path.GetFileName(path)} is now{(byName ? ", by its name," : "")} "
            + $"{what}{When(step)}.{Unseen(have, step)}");
    }

    /// <summary>One picture, or a whole sheet (without a <paramref name="mask"/>), taken out: what is under it is seen again.</summary>
    public static TileTake TakeOut(int code, int? mask, string step, MapTileFiles? have)
    {
        if (Held(have, code, mask, step) is not { } held)
        {
            return TileTake.No(mask is null ? "There is no sheet to take out." : "There is no picture of its own to take out.");
        }
        if (Users(have!, held) > 1)
        {
            return TileTake.No($"{SharedWords(have!, held)} Take its line out there.");
        }
        if (!have!.NameOf(held).Equals(NameOf(code, mask, step), StringComparison.OrdinalIgnoreCase))
        {
            return TileTake.No($"The folder's pack.json names {have.NameOf(held)} for this picture. Take its line out there.");
        }
        var what = Words(code, mask);
        return new TileTake(WithManifest(new Dictionary<string, string?> { [have.NameOf(held)] = null }, have), $"Take out {what}", $"Took out {what}{When(step)}.");
    }

    // with the last picture goes a pack.json that only says how the pictures turn: left there, it would hide every one that comes later for a
    // season
    private static Dictionary<string, string?> WithManifest(Dictionary<string, string?> files, MapTileFiles have)
    {
        if (have.ManifestOnlyTurns && have.Singles.Values.Concat(have.Sheets.Values).All(f => files.ContainsKey(have.NameOf(f))))
        {
            files[Manifest] = null;
        }
        return files;
    }

    /// <summary>All of a kind's own pictures taken out, for every season; its place on a sheet stays.</summary>
    public static TileTake TakeOutKind(TileKind kind, MapTileFiles? have)
    {
        var files = new Dictionary<string, string?>();
        foreach (var ((code, mask, step), _) in have?.Singles.Where(s => s.Key.Code == kind.Code) ?? [])
        {
            if (TakeOut(code, mask, step, have) is { Refused: { } why })
            {
                return TileTake.No(why);
            }
            files[have!.NameOf(have.Singles[(code, mask, step)])] = null;
        }
        return files.Count == 0 ? TileTake.No("It has no pictures of its own to take out.")
            : new TileTake(WithManifest(new(files), have!), $"Take out {kind.Words}", $"Took out {Counted.Of(files.Count, "picture")} of {kind.Words}.");
    }

    // a picture pack's folder: what of it is the land's, by the names the game reads; the rest stays where it is
    private static TileTake Folder(string path, MapTileFiles? have)
    {
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        // (its folder of pictures alone: the names begin a step above)
        if (Path.GetFileName(path).Equals("PICS", StringComparison.OrdinalIgnoreCase) && Path.GetDirectoryName(path) is { } above)
        {
            path = above;
        }
        var name = Path.GetFileName(path);
        var read = new MapFindings();
        var pictures = MapTileReader.ReadFolder(path, read);
        // (a picture that another program has open is there all the same, and one past the most looked at may be)
        var left = string.Join("; ", read.All.Where(MapTileReader.LeavesOut).Take(2).Select(f => f.Words));
        if (pictures is not { } found)
        {
            return TileTake.No(left.Length > 0 ? $"Nothing of {name} was taken: {left.TrimEnd('.')}."
                : $"{name} has no picture of a kind of land, by the names of a picture pack (PICS/MAPICONS.PIC#r9c0.png).");
        }
        var files = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (code, mask, step, from) in found.Singles.Select(s => (s.Key.Code, (int?)s.Key.Mask, s.Key.Step, s.Value))
            .Concat(found.Sheets.Select(s => (s.Key.Sheet * MapTileFiles.Sheet, (int?)null, s.Key.Step, s.Value))))
        {
            var take = One(from, code, mask, step, have, byName: true);
            if (take.Refused is { } why)
            {
                return TileTake.No(why);
            }
            files[take.Files.Keys.First()] = from;
        }
        var turns = "";
        if (found.FollowsPalette && have is null)
        {
            // (of its pack.json only this is the land's: the rest is about how a pack is drawn at home)
            files[Manifest] = Turning();
        }
        else if (have is not null && found.FollowsPalette != have.FollowsPalette)
        {
            turns = have.FollowsPalette ? " The map's tiles turn with the game's colours, and those of the folder were made with files for the seasons."
                : " The folder's pictures were made to turn with the game's colours, and the map's do not.";
        }
        var kinds = found.All.Select(p => p.Code).Distinct().Count();
        return new TileTake(files, $"Tiles from {name}", $"Took {Counted.Of(files.Count(f => f.Key != Manifest), "file")} from {name}: pictures for "
            + $"{Counted.Of(kinds, "kind")} of land.{turns}{(left.Length > 0 ? $" Not all of it: {left.TrimEnd('.')}." : "")}");
    }

    private const string Manifest = "pack.json";

    // the one line of a pack.json that says the pictures turn with the game's colours, in a file of the Workshop's own
    private static string Turning()
    {
        var file = Path.Combine(TileStore.Folder(), "turning.json");
        File.WriteAllText(file, """
            { "map": { "seasons": "palette" } }

            """);
        return file;
    }

    private static string? Held(MapTileFiles? have, int code, int? mask, string step) => mask is { } column
        ? have?.Singles.GetValueOrDefault((code, column, step)) : have?.Sheets.GetValueOrDefault((code / MapTileFiles.Sheet, step));

    private static int Users(MapTileFiles have, string file) => have.Singles.Values.Count(f => f == file) + have.Sheets.Values.Count(f => f == file);

    private static string SharedWords(MapTileFiles have, string file) =>
        $"The folder's pack.json gives {have.NameOf(file)} to {Users(have, file)} pictures.";

    private static string Words(int code, int? mask) => mask is { } column && TileKind.Of(code) is { } kind ? $"{kind.Words} ({kind.MaskWords(column)})"
        : mask is not null ? "a picture the game never shows" : $"the {(code < MapTileFiles.Sheet ? "first" : "second")} sheet";

    private static string When(string step) => step.Length == 0 ? "" : TileLook.Seasons.FirstOrDefault(s => s.Step == step).Words is { } season
        ? $" in {season.ToLowerInvariant()}" : $" in the step {step} of the autumn";

    private static string Unseen(MapTileFiles? have, string step) => have is { FollowsPalette: true } && step.Length > 0
        ? " It is never shown: the map's tiles turn with the game's colours." : "";
}
