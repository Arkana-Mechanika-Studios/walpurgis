namespace Darklands.Content;

/// <summary>
/// The player's Darklands folder. Names are looked up without regard to case, as DOS did,
/// and may contain a sub-folder ("PICS\STARTSCR.PIC").
/// </summary>
public sealed class GameFiles
{
    private readonly string _root;

    public GameFiles(string root)
    {
        if (!Directory.Exists(root))
        {
            throw new DirectoryNotFoundException($"Darklands folder not found: {root}");
        }
        _root = root;
    }

    public string Root => _root;

    /// <summary>
    /// The same folder for one game alone: the files and their records are the same, what is replaced in the folder (now or later)
    /// included, but the mods installed on the view (<see cref="GameData.Use"/>) and what is replaced in the view itself are this
    /// game's only. Several games, or a game and an editor, may so read one folder at the same time.
    /// </summary>
    // Not in the original: the 1.3 mods.
    public GameFiles ForOneGame()
    {
        var view = new GameFiles(_root) { _folder = this };
        GameData.Share(this, view);
        lock (_views)
        {
            _views.RemoveAll(v => !v.TryGetTarget(out _));
            _views.Add(new(view));
        }
        return view;
    }

    /// <summary>True when the folder looks like a Darklands installation.</summary>
    public static bool IsGameFolder(string path) =>
        Directory.Exists(path) && Directory.EnumerateFiles(path).Any(f => string.Equals(Path.GetFileName(f), "DARKLAND.EXE", StringComparison.OrdinalIgnoreCase));

    private readonly Dictionary<string, byte[]> _replaced = new(StringComparer.OrdinalIgnoreCase);

    // the folder this is one game's view of (null: the folder itself), and the views given out that are still in use
    private GameFiles? _folder;
    private readonly List<WeakReference<GameFiles>> _views = [];

    // what stands in for a file: this view's own, else the folder's
    private byte[]? Replaced(string name) => _replaced.TryGetValue(name, out var bytes) ? bytes : _folder?.Replaced(name);

    public bool Exists(string name) => Replaced(name) is not null || Find(name) is not null;

    public byte[] Read(string name) =>
        Replaced(name) is { } bytes
            ? bytes
            : File.ReadAllBytes(Find(name) ?? throw new FileNotFoundException($"Game file not found: {name}"));

    /// <summary>
    /// Makes every later <see cref="Read"/> / <see cref="Exists"/> of <paramref name="name"/> see <paramref name="contents"/> instead of the
    /// file (the folder itself is not touched).
    /// </summary>
    public void Replace(string name, byte[] contents)
    {
        _replaced[name] = contents;
        ForgetRecords();
    }

    // the records already read from this folder, or from a view of it, may hold the file's old bytes: the data layer reads them again
    private void ForgetRecords()
    {
        GameData.Forget(this);
        List<WeakReference<GameFiles>> views;
        lock (_views)
        {
            views = [.. _views];
        }
        foreach (var one in views)
        {
            if (one.TryGetTarget(out var view))
            {
                view.ForgetRecords();
            }
        }
    }

    /// <summary>
    /// The player's override of CONFIG.DRK's four words (card number, port, IRQ, DMA), applied as if the file held them: a null
    /// field keeps the file's own word (without the file: the usual Sound Blaster 220h, IRQ 7, DMA 1, card 0).
    /// Whatever the game reads CONFIG.DRK for (the driver's letter, the resources it starts the driver with) then follows.
    /// </summary>
    // orig: R000+0x0114 (0E76:0114) draft - fread(DS:A86E, 8, 1, f): card, port, IRQ, DMA as four little-endian words.
    public void OverrideConfig(int? card, int? port, int? irq, int? dma)
    {
        byte[] bytes;
        if (Exists("CONFIG.DRK"))
        {
            bytes = [.. Read("CONFIG.DRK")];
            if (bytes.Length < 8)
            {
                Array.Resize(ref bytes, 8);
            }
        }
        else
        {
            bytes = [0, 0, 0x20, 0x02, 7, 0, 1, 0];
        }
        void Set(int index, int? value)
        {
            if (value is { } word)
            {
                bytes[index * 2] = (byte)word;
                bytes[index * 2 + 1] = (byte)(word >> 8);
            }
        }
        Set(0, card);
        Set(1, port);
        Set(2, irq);
        Set(3, dma);
        Replace("CONFIG.DRK", bytes);
    }

    /// <summary>The names of the files of a sub-folder matching a DOS pattern ("F??STAT.PIC"), in name order.</summary>
    public IReadOnlyList<string> List(string folder, string pattern)
    {
        var directory = string.IsNullOrEmpty(folder) ? _root : FindFolder(folder);
        return directory is null
            ? []
            : [.. Directory.EnumerateFiles(directory, pattern).Select(Path.GetFileName).OfType<string>().Order(StringComparer.OrdinalIgnoreCase)];
    }

    private string? FindFolder(string name) =>
        Directory.EnumerateDirectories(_root).FirstOrDefault(d => string.Equals(Path.GetFileName(d), name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The full path of a game file, or null.</summary>
    public string? Find(string name)
    {
        var current = _root;
        foreach (var part in name.Split('\\', '/'))
        {
            var exact = Path.Combine(current, part);
            if (File.Exists(exact) || Directory.Exists(exact))
            {
                current = exact;
                continue;
            }
            var match = Directory.EnumerateFileSystemEntries(current)
                .FirstOrDefault(e => string.Equals(Path.GetFileName(e), part, StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                return null;
            }
            current = match;
        }
        return File.Exists(current) ? current : null;
    }
}
