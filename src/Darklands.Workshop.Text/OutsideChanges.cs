namespace Darklands.Workshop.Text;

/// <summary>
/// What another program changes in files that are open in the Workshop too, thing by thing: each thing the files say has a name and its
/// words. What was changed there alone is taken over; what was changed there and here is asked about, and is not written until it is settled.
/// </summary>
/// <param name="held">The things as the Workshop holds them now.</param>
/// <param name="put">Puts a thing in place as the files have it (null: they have it no more).</param>
// Not in the original: the Workshop.
internal sealed class OutsideChanges(Func<IReadOnlyDictionary<string, string>> held, Action<string, string?> put)
{
    // the things as the files said them when they were last read or written, and as they say them now. They differ only in what is asked
    // about, or was until it was made the same here
    private readonly Dictionary<string, string> _was = new(StringComparer.Ordinal);
    private Dictionary<string, string> _now = new(StringComparer.Ordinal);

    /// <summary>The files are what is held: just opened, or just written, but for the things asked about.</summary>
    public void Note(IReadOnlyDictionary<string, string> now)
    {
        var asked = Asked();
        foreach (var name in _was.Keys.Union(now.Keys).Except(asked).ToList())
        {
            Set(_was, name, now.GetValueOrDefault(name));
        }
        _now = new Dictionary<string, string>(now, StringComparer.Ordinal);
    }

    /// <summary>The files were read again: takes over what was changed there alone, and returns its names.</summary>
    public IReadOnlyList<string> Look(IReadOnlyDictionary<string, string> now)
    {
        _now = new Dictionary<string, string>(now, StringComparer.Ordinal);
        var (mine, taken) = (held(), new List<string>());
        foreach (var name in _was.Keys.Union(_now.Keys).ToList())
        {
            var (was, there, here) = (_was.GetValueOrDefault(name), _now.GetValueOrDefault(name), mine.GetValueOrDefault(name));
            if (was == there || here != was && here != there)
            {
                continue;
            }
            Set(_was, name, there);
            if (here != there)
            {
                put(name, there);
                taken.Add(name);
            }
        }
        return taken;
    }

    /// <summary>The names of the things changed there and here.</summary>
    public IReadOnlyList<string> Asked()
    {
        var changed = _was.Keys.Union(_now.Keys).Where(name => _was.GetValueOrDefault(name) != _now.GetValueOrDefault(name)).ToList();
        if (changed.Count == 0)
        {
            return [];
        }
        var mine = held();
        return [.. changed.Where(name => mine.GetValueOrDefault(name) is var here && here != _was.GetValueOrDefault(name) && here != _now.GetValueOrDefault(name))];
    }

    /// <summary>The files were read once more, and nothing is taken over of them yet (<see cref="Take"/>).</summary>
    public void Read(IReadOnlyDictionary<string, string> now) => _now = new Dictionary<string, string>(now, StringComparer.Ordinal);

    /// <summary>The names of all things, here and in the files.</summary>
    public IReadOnlyList<string> Names() => [.. held().Keys.Union(_now.Keys)];

    /// <summary>The names of the things that are otherwise here than in the files.</summary>
    public IReadOnlyList<string> Unwritten()
    {
        var mine = held();
        return [.. mine.Keys.Union(_now.Keys).Where(name => mine.GetValueOrDefault(name) != _now.GetValueOrDefault(name))];
    }

    /// <summary>Puts these things in place as the files have them, whatever they are here.</summary>
    public void Take(IEnumerable<string> names)
    {
        foreach (var name in names)
        {
            Set(_was, name, _now.GetValueOrDefault(name));
            put(name, _now.GetValueOrDefault(name));
        }
    }

    /// <summary>What a thing says in the files as they were last read, or null.</summary>
    public string? InFiles(string name) => _now.GetValueOrDefault(name);

    /// <summary>What is to be written: what is held, and what is asked about as the files have it.</summary>
    public IReadOnlyDictionary<string, string> ToWrite()
    {
        var write = new Dictionary<string, string>(held(), StringComparer.Ordinal);
        foreach (var name in Asked())
        {
            Set(write, name, _now.GetValueOrDefault(name));
        }
        return write;
    }

    /// <summary>The choice for all that is asked about: as it is here, or as the files have it.</summary>
    public void Settle(bool mine)
    {
        foreach (var name in Asked())
        {
            Set(_was, name, _now.GetValueOrDefault(name));
            if (!mine)
            {
                put(name, _now.GetValueOrDefault(name));
            }
        }
    }

    private static void Set(Dictionary<string, string> things, string name, string? words)
    {
        if (words is null)
        {
            things.Remove(name);
        }
        else
        {
            things[name] = words;
        }
    }
}
