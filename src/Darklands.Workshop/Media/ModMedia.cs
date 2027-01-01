using Darklands.Audio.Packs;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.MediaPage;

/// <summary>One of a mod's picture files and the cards that show it.</summary>
/// <param name="Name">Its public name, mod:&lt;id&gt;/&lt;path&gt;.</param>
/// <param name="Path">The file.</param>
/// <param name="Cards">The mod's cards that name it as their picture (and what goes with it there).</param>
public sealed record MediaPicture(string Name, string Path, IReadOnlyList<(int Card, ModPicture Use)> Cards)
{
    /// <summary>The mod's city states that put it behind a menu, by title (and what goes with it there).</summary>
    public IReadOnlyList<(string State, ModPicture Use)> States { get; init; } = [];

    /// <summary>The cards at the mod's borders that show it, in words ("the card at border 1 of The Northland").</summary>
    public IReadOnlyList<(string Border, ModPicture Use)> Borders { get; init; } = [];

    /// <summary>What it is on the travel map, in words ("the place Old Mill", "the mark of map event \"hermit\"").</summary>
    public IReadOnlyList<string> OnTheMap { get; init; } = [];

    /// <summary>A card, a city state or the travel map shows it.</summary>
    public bool IsUsed => Cards.Count + States.Count + Borders.Count + OnTheMap.Count > 0;

    /// <summary>It is shown on the travel map and nowhere else: a card picture's size and proportions are not asked of it.</summary>
    public bool OnlyOnTheMap => OnTheMap.Count > 0 && Cards.Count + States.Count + Borders.Count == 0;

    /// <summary>What goes with it where it is shown, or null: nothing shows it.</summary>
    public ModPicture? Use => Cards.Select(c => c.Use).Concat(States.Select(s => s.Use)).Concat(Borders.Select(b => b.Use)).FirstOrDefault();
}

/// <summary>One of a mod's sound files and where its cards play it.</summary>
/// <param name="Name">Its public name, mod:&lt;id&gt;/&lt;path&gt;.</param>
/// <param name="Path">The file.</param>
/// <param name="Uses">Where it plays, in words ("card 366's music", "card 366, page shrine").</param>
public sealed record MediaSound(string Name, string Path, IReadOnlyList<string> Uses);

/// <summary>
/// A mod's own pictures and sounds as the Workshop's Pictures and Sounds pages show them (release 1.3, beta): every picture and
/// sound file in the mod's folder, and the cards of its mod.json that use them; and the check of them (docs/MODS.md "Pictures",
/// "sound"): a file a card names must be there and usable, within the size limits (mod spec D10); its proportions and a MIDI
/// file's SoundFont are notes that do not stop packing.
/// </summary>
/// <remarks>Not in the original: the Workshop's media pages. It reads the mod's folder only; it never writes.</remarks>
public sealed class ModMedia
{
    /// <summary>The longest sound (mod spec D10).</summary>
    public static readonly TimeSpan MaxLength = TimeSpan.FromMinutes(30);

    /// <summary>A picture's proportions further than this from 16:10 (as a fraction) are a note.</summary>
    public const double ProportionTolerance = 0.03;

    private ModMedia(string folder, ModFolder mod, IReadOnlyList<MediaPicture> pictures, IReadOnlyList<MediaSound> sounds)
    {
        Folder = folder;
        Mod = mod;
        Pictures = pictures;
        Sounds = sounds;
    }

    /// <summary>The mod's folder.</summary>
    public string Folder { get; }

    /// <summary>The mod.json as the game reads it.</summary>
    public ModFolder Mod { get; }

    /// <summary>The mod's id: its folder's name.</summary>
    public string Id => Path.GetFileName(Path.TrimEndingDirectorySeparator(Folder));

    /// <summary>The picture files (PNG) in the mod's folder, in name order; those its cards name first among equals.</summary>
    public IReadOnlyList<MediaPicture> Pictures { get; }

    /// <summary>The sound files (OGG, WAV, MIDI) in the mod's folder and those its cards name, in name order.</summary>
    public IReadOnlyList<MediaSound> Sounds { get; }

    /// <summary>Reads a mod folder: its files and its mod.json.</summary>
    public static ModMedia Read(string folder)
    {
        var mod = ModFolder.From(ModFolders.Read(folder));
        var id = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));
        string NameOf(string path) => ModFileNames.Prefix + id + "/" + Path.GetRelativePath(folder, path).Replace('\\', '/');
        var files = Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).ToList() : [];

        // the pictures: every PNG of the folder, and any a card names that is not there (the check says so)
        var uses = mod.Cards.Where(c => c.PictureFile is not null).Select(c => (c.Number, Use: c.PictureFile!)).ToList();
        var stateUses = mod.CityStates.SelectMany(s => s.Pictures.DistinctBy(p => p.Name).Select(p => (s.Title, Use: p))).ToList();
        var mapUses = mod.Places.Where(p => p.PictureFile is not null).Select(p => (Use: $"the place {p.Name}", p.PictureFile!.Path))
            .Concat(mod.MapEvents.Where(e => e.MarkPicture is not null).Select(e => (Use: $"the mark of map event \"{e.Id}\"", e.MarkPicture!.Path)))
            .Concat(mod.Borders.Where(b => b.MarkPicture is not null).Select(b => (Use: $"the mark of {BorderWords(b)}", b.MarkPicture!.Path))).ToList();
        string BorderWords(Darklands.Simulation.Maps.LandBorder border) => $"border {border.Number} of {mod.Maps.First(m => m.FullName == border.Here.Land).Name}";
        var borderUses = mod.Borders.SelectMany(b => b.Ways.Where(w => w.From.Card.PictureFile is not null).Select(w => (Use: $"the card at {BorderWords(b)}", File: w.From.Card.PictureFile!))).ToList();
        // the tiles and the small map of the mod's maps, finished or not, are not the cards' pictures: the page of maps shows them, and the
        // map's check judges them
        var smallMaps = mod.PicturesOfMaps.Values.Select(m => m.SmallMap).OfType<string>().Select(Path.GetFullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var tiles = mod.PicturesOfMaps.Values.Select(m => m.Tiles?.Folder).OfType<string>().Select(t => Path.GetFullPath(t) + Path.DirectorySeparatorChar).ToList();
        var picturePaths = files.Where(f => ModFileNames.PictureExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .Where(f => !smallMaps.Contains(Path.GetFullPath(f)) && !tiles.Any(t => Path.GetFullPath(f).StartsWith(t, StringComparison.OrdinalIgnoreCase)))
            .Concat(uses.Select(u => u.Use).Concat(stateUses.Select(u => u.Use)).SelectMany(u => new[] { u.Path, u.SmallPath }).OfType<string>())
            .Concat(mapUses.Select(u => u.Path)).Concat(borderUses.Select(u => u.File.Path))
            .Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p, StringComparer.OrdinalIgnoreCase);
        var pictures = picturePaths.Select(p => new MediaPicture(NameOf(p), p,
            uses.Where(u => string.Equals(Path.GetFullPath(u.Use.Path), p, StringComparison.OrdinalIgnoreCase)).Select(u => (u.Number, u.Use)).ToList())
        {
            States = [.. stateUses.Where(u => string.Equals(Path.GetFullPath(u.Use.Path), p, StringComparison.OrdinalIgnoreCase)).Select(u => (u.Title, u.Use))],
            Borders = [.. borderUses.Where(u => string.Equals(Path.GetFullPath(u.File.Path), p, StringComparison.OrdinalIgnoreCase)).Select(u => (u.Use, u.File))],
            OnTheMap = [.. mapUses.Where(u => string.Equals(Path.GetFullPath(u.Path), p, StringComparison.OrdinalIgnoreCase)).Select(u => u.Use)],
        }).ToList();

        // the sounds: the files of the folder, and the music and sounds the cards name
        var soundUses = new List<(string Path, string Use)>();
        foreach (var card in mod.Cards)
        {
            if (card.MusicPath is { } music)
            {
                soundUses.Add((music, $"card {card.Number}'s music"));
            }
            foreach (var page in card.Pages)
            {
                if (page.Effects.Sound is { } sound)
                {
                    soundUses.Add((sound, $"card {card.Number}, page \"{page.Id}\""));
                }
                foreach (var (option, i) in page.Options.Select((o, i) => (o, i)))
                {
                    if (option.Effects.Sound is { } chosen)
                    {
                        soundUses.Add((chosen, $"card {card.Number}, page \"{page.Id}\", option {i + 1}"));
                    }
                }
            }
        }
        var soundPaths = files.Where(f => ModFileNames.MusicExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .Concat(soundUses.Select(u => u.Path))
            .Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p, StringComparer.OrdinalIgnoreCase);
        var sounds = soundPaths.Select(p => new MediaSound(NameOf(p), p,
            soundUses.Where(u => string.Equals(Path.GetFullPath(u.Path), p, StringComparison.OrdinalIgnoreCase)).Select(u => u.Use).ToList())).ToList();
        return new ModMedia(folder, mod, pictures, sounds);
    }

    /// <summary>
    /// The check of the media the mod's cards use: problems (a file missing, not a PNG, interlaced, too large; a hand-made picture
    /// not 320x200; a sound missing, too large or too long), which stop packing, and notes (a picture far from 16:10; a MIDI file,
    /// which needs the player's SoundFont; a file no card uses), which do not.
    /// </summary>
    public (IReadOnlyList<RecordFinding> Problems, IReadOnlyList<RecordFinding> Notes) Check()
    {
        var problems = new List<RecordFinding>();
        var notes = new List<RecordFinding>();
        foreach (var picture in Pictures)
        {
            var (p, n) = CheckPicture(picture);
            problems.AddRange(p);
            notes.AddRange(n);
        }
        foreach (var sound in Sounds)
        {
            var (p, n) = CheckSound(sound);
            problems.AddRange(p);
            notes.AddRange(n);
        }
        return (problems, notes);
    }

    // where the picture is shown with white words, or with black ones
    private static List<string> WithWords(MediaPicture picture, bool white) =>
    [
        .. picture.Cards.Where(c => c.Use.LightText == white).Select(c => $"card {c.Card}"), .. picture.States.Where(s => s.Use.LightText == white).Select(s => $"city state \"{s.State}\""),
        .. picture.Borders.Where(b => b.Use.LightText == white).Select(b => b.Border),
    ];

    /// <summary>
    /// Whether more than half of the picture where the words stand (right of the party's column, down to two thirds) has a brightness (0 to
    /// 255) as asked: too light for white words, or too dark for black ones.
    /// </summary>
    private static bool MostBehindTheWords(RgbaImage image, Func<uint, bool> asked)
    {
        var (found, all) = (0, 0);
        for (var y = 0; y < image.Height * 2 / 3; y++)
        {
            for (var x = image.Width * 3 / 16; x < image.Width; x++)
            {
                var p = image.Argb[(y * image.Width) + x];
                all++;
                found += asked(((299 * (p >> 16 & 0xFF)) + (587 * (p >> 8 & 0xFF)) + (114 * (p & 0xFF))) / 1000) ? 1 : 0;
            }
        }
        return found * 2 > all;
    }

    /// <summary>The check of one picture (see <see cref="Check"/>).</summary>
    public (IReadOnlyList<RecordFinding> Problems, IReadOnlyList<RecordFinding> Notes) CheckPicture(MediaPicture picture)
    {
        var problems = new List<RecordFinding>();
        var notes = new List<RecordFinding>();
        var used = picture.IsUsed;
        var where = string.Join(", ", picture.Cards.Select(c => $"card {c.Card}").Concat(picture.States.Select(s => $"city state \"{s.State}\"")).Concat(picture.Borders.Select(b => b.Border))
            .Concat(picture.OnTheMap));
        string? why;
        if ((picture.OnTheMap.Count > 0 ? MapPicture.Check(picture.Path, out why) : ModPictures.Check(picture.Path, out why)) is not { } size)
        {
            // a file no card uses is only a note, even when it could not be shown
            (used ? problems : notes).Add(new RecordFinding(picture.Name, where, why ?? "cannot be read"));
        }
        else
        {
            var proportion = (double)size.Width / size.Height;
            if (picture.OnlyOnTheMap)
            {
                // a small picture on the map: a card picture's proportions are not asked of it
            }
            else if (Math.Abs(proportion / 1.6 - 1) > ProportionTolerance)
            {
                notes.Add(new RecordFinding(picture.Name, where,
                    $"{size.Width}x{size.Height} is not 16:10 (as 1280x800): the game stretches it over the card, so it will look {(proportion > 1.6 ? "squeezed" : "stretched")} sideways"));
            }
            else if (size is not (PictureReducer.Width * 4, PictureReducer.Height * 4) && size.Width % PictureReducer.Width != 0)
            {
                notes.Add(new RecordFinding(picture.Name, where, $"{size.Width}x{size.Height}: 1280x800 (four times 320x200) is the advised size"));
            }
            try
            {
                // read once, as the game reads it: a broken file is found here rather than in play
                var image = PngCodec.Read(picture.Path);
                if (WithWords(picture, white: false) is { Count: > 0 } black && MostBehindTheWords(image, brightness => brightness < 48))
                {
                    notes.Add(new RecordFinding(picture.Name, string.Join(", ", black),
                        "black words are hard to read on this dark picture, with lines or choices too; \"lightText\": true gives white words"));
                }
                if (WithWords(picture, white: true) is { Count: > 0 } white && MostBehindTheWords(image, brightness => brightness >= 160))
                {
                    notes.Add(new RecordFinding(picture.Name, string.Join(", ", white),
                        "white words (\"lightText\") are hard to read on this light picture until the lines or choices come, when the game darkens it; take \"lightText\" away for black words"));
                }
                if (picture.OnTheMap.Count > 0 && image.Argb.All(c => c >> 24 >= 0x80))
                {
                    notes.Add(new RecordFinding(picture.Name, where, "nothing of it is transparent, so on the travel map it covers its whole square as a block; give it a transparent background"));
                }
            }
            catch (Exception e) when (e is InvalidDataException or IOException)
            {
                (used ? problems : notes).Add(new RecordFinding(picture.Name, where, e.Message));
            }
        }
        foreach (var small in picture.Cards.Select(c => c.Use).Concat(picture.States.Select(s => s.Use)).Select(u => u.SmallPath).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var smallSize = ModPictures.Check(small, out var smallWhy);
            if (smallSize != (PictureReducer.Width, PictureReducer.Height))
            {
                problems.Add(new RecordFinding(picture.Name, where,
                    $"its smallPicture {Path.GetFileName(small)} {(smallSize is { } s ? $"is {s.Width}x{s.Height}, not 320x200" : smallWhy)}"));
            }
        }
        if (!used && !Mod.Cards.Select(c => c.PictureFile).OfType<ModPicture>().Concat(Mod.CityStates.SelectMany(s => s.Pictures))
            .Any(p => p.SmallPath is { } s && string.Equals(Path.GetFullPath(s), picture.Path, StringComparison.OrdinalIgnoreCase)))
        {
            notes.Add(new RecordFinding(picture.Name, "", "nothing in the mod shows it"));
        }
        return (problems, notes);
    }

    /// <summary>The check of one sound (see <see cref="Check"/>).</summary>
    public (IReadOnlyList<RecordFinding> Problems, IReadOnlyList<RecordFinding> Notes) CheckSound(MediaSound sound)
    {
        var problems = new List<RecordFinding>();
        var notes = new List<RecordFinding>();
        var used = sound.Uses.Count > 0;
        var where = string.Join(", ", sound.Uses);
        if (!File.Exists(sound.Path))
        {
            problems.Add(new RecordFinding(sound.Name, where, "the file is not there"));
            return (problems, notes);
        }
        if (new FileInfo(sound.Path).Length > AudioPack.MaxModSoundBytes)
        {
            (used ? problems : notes).Add(new RecordFinding(sound.Name, where, "larger than 200 MB"));
        }
        else if (Path.GetExtension(sound.Path).ToLowerInvariant() is ".mid" or ".midi")
        {
            notes.Add(new RecordFinding(sound.Name, where, "a MIDI file plays only with the player's SoundFont (without one the game's own music plays)"));
        }
        else
        {
            try
            {
                var clip = AudioClip.Load(sound.Path, 8000);
                if (TimeSpan.FromSeconds((double)clip.Frames / clip.SampleRate) > MaxLength)
                {
                    (used ? problems : notes).Add(new RecordFinding(sound.Name, where, "longer than 30 minutes"));
                }
            }
            catch (Exception e) when (e is InvalidDataException or IOException)
            {
                (used ? problems : notes).Add(new RecordFinding(sound.Name, where, e.Message));
            }
        }
        if (!used)
        {
            notes.Add(new RecordFinding(sound.Name, "", "no card of the mod plays it"));
        }
        return (problems, notes);
    }

    /// <summary>How long a sound is, or null when it cannot be read (a MIDI file is rendered only in the game).</summary>
    public static TimeSpan? Length(string path)
    {
        try
        {
            if (Path.GetExtension(path).ToLowerInvariant() is ".mid" or ".midi")
            {
                return null;
            }
            var clip = AudioClip.Load(path, 8000);
            return TimeSpan.FromSeconds((double)clip.Frames / clip.SampleRate);
        }
        catch (Exception e) when (e is InvalidDataException or IOException)
        {
            return null;
        }
    }

    /// <summary>The line a card needs in mod.json to show a picture.</summary>
    public static string PictureLine(string name) => $"\"picture\": \"{name}\"";

    /// <summary>The lines a card needs in mod.json to play a sound: as its music, or once from a page's or an option's "do".</summary>
    public static (string Music, string Effect) SoundLines(string name) => ($"\"music\": \"{name}\"", $"\"do\": {{ \"sound\": \"{name}\" }}");
}
