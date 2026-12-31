using System.Collections.Immutable;
using System.Security.Cryptography;

namespace Darklands.Workshop.Maps;

/// <summary>
/// The contents of tiles the Workshop holds while a mod is open: each once, in a file named by its bytes, beside the Workshop's settings. So
/// the undo keeps hundreds of pictures without holding them in memory, two that are the same are one, and what was dropped in can be read
/// also when its file is gone meanwhile. The folder is this run's alone, and goes with it.
/// </summary>
// Not in the original: the Workshop's page of a map's tiles.
internal static class TileStore
{
    /// <summary>No file of a mod is held: by its path in the mod each has where its content is, or null when it is taken out.</summary>
    public static readonly ImmutableSortedDictionary<string, string?> None = ImmutableSortedDictionary.Create<string, string?>(StringComparer.OrdinalIgnoreCase);

    private static readonly Lock Gate = new();
    private static string? _folder;

    /// <summary>
    /// Keeps the content of a file, and returns where; null when there is no such file. The same bytes always give the same path, so two
    /// contents are compared by it.
    /// </summary>
    public static string? Keep(string file)
    {
        if (!File.Exists(file))
        {
            return null;
        }
        var bytes = File.ReadAllBytes(file);
        var name = Convert.ToHexString(SHA256.HashData(bytes)) + Path.GetExtension(file).ToLowerInvariant();
        lock (Gate)
        {
            var path = Path.Combine(Folder(), name);
            if (!File.Exists(path))
            {
                var part = path + ".part";
                File.WriteAllBytes(part, bytes);
                File.Move(part, path);
            }
            return path;
        }
    }

    /// <summary>
    /// The content <paramref name="kept"/> once more, for the one file of a mod it stands in for: the game's reader knows files by their
    /// paths, and the same picture in two places is two files, as it will be on the disk.
    /// </summary>
    /// <param name="kept">Where the content is (<see cref="Keep"/>).</param>
    /// <param name="file">The path in the mod.</param>
    public static string For(string kept, string file)
    {
        var name = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(file.ToUpperInvariant())))[..16];
        lock (Gate)
        {
            var path = Path.Combine(Folder(), name, Path.GetFileName(kept));
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.Copy(kept, path + ".part", overwrite: true);
                File.Move(path + ".part", path);
            }
            return path;
        }
    }

    /// <summary>This run's folder, made when the first content comes; those of runs that ended without clearing theirs go then.</summary>
    public static string Folder()
    {
        using var alone = Gate.EnterScope();
        if (_folder is not null && Directory.Exists(_folder))
        {
            return _folder;
        }
        var all = Path.Combine(WorkshopSettings.Folder, "tiles-held");
        if (Directory.Exists(all))
        {
            foreach (var old in Directory.GetDirectories(all).Where(d => !Runs(Path.GetFileName(d))))
            {
                TryDelete(old);
            }
        }
        var mine = Path.Combine(all, Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Directory.CreateDirectory(mine);
        if (_folder is null)
        {
            AppDomain.CurrentDomain.ProcessExit += (_, _) => TryDelete(_folder);
        }
        return _folder = mine;
    }

    // whether the program whose number a folder is named by still runs
    private static bool Runs(string number)
    {
        try
        {
            return int.TryParse(number, out var id) && System.Diagnostics.Process.GetProcessById(id) is { HasExited: false };
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private static void TryDelete(string? folder)
    {
        try
        {
            if (folder is not null && Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // (the next run tries again)
        }
    }
}
