using System.Text;
using System.Text.Json;
using Darklands.Localization;

namespace Darklands.Workshop.Text;

/// <summary>
/// The pack's files beside other programs: a translator may have a text file, the layouts or pack.json open in a text editor too. They are
/// read again when the window is come back to and before every Save. What was changed there alone is taken over; a text changed there and
/// here is asked about, and stays in its file as it is until then.
/// </summary>
// Not in the original: the Workshop.
public sealed partial class TextProject
{
    // what a thing's name begins with: a text of the game, another message of the pack (its file, its id and which of that id it is), a
    // text's place on a screen; and the two things there is one of
    private const string Text = "text:", Other = "other:", Place = "place:", Notes = "notes", Places = "places";

    // the layouts' file when it can be read, and when they were changed here
    private const string Sound = "", Changed = "changed";

    private OutsideChanges? _outsideChanges;

    private OutsideChanges Outside => _outsideChanges ??= new OutsideChanges(Held, Put);

    // the texts of the files as they were last read, by their names in the text folder
    private Dictionary<string, string> _fileTexts = new(StringComparer.Ordinal);

    // the same, each as it was when it last said anything
    private readonly Dictionary<string, string> _lastWords = new(StringComparer.Ordinal);
    private string _stamps = "";

    /// <summary>
    /// What was changed in the pack's files by another program and here too, in words, with the text where it is one of the game's.
    /// </summary>
    public IReadOnlyList<(TextEntry? Entry, string Words)> AskedAbout => [.. Outside.Asked().Select(name =>
        name.StartsWith(Text, StringComparison.Ordinal) && Find(name[Text.Length..]) is { } entry ? (entry, entry.Id) : ((TextEntry?)null, WordsOf(name))),
        .. ClosedAsked().Select(file => ((TextEntry?)null, InWords(file)))];

    /// <summary>
    /// Reads the files again when another program wrote one of them, and takes over what was changed there alone; returns how many things.
    /// </summary>
    public int TakeFromDisk()
    {
        var stamps = Stamps();
        if (stamps == _stamps)
        {
            return 0;
        }
        var taken = Outside.Look(ReadDisk());
        _stamps = stamps;
        return taken.Count;
    }

    /// <summary>The choice for all that is asked about: Save writes what is here, or it is taken as the files have it.</summary>
    public void Settle(bool mine)
    {
        var closed = ClosedAsked();
        Outside.Settle(mine);
        SettleClosed(closed, mine);
    }

    // the files are what is held
    private void NoteDisk()
    {
        _stamps = Stamps();
        Outside.Note(ReadDisk());
    }

    private IEnumerable<string> TextFiles() => Directory.Exists(TextFolder) ? Directory.EnumerateFiles(TextFolder, "*.ftl", SearchOption.AllDirectories) : [];

    // the pack's files by length and time
    private string Stamps() => string.Concat(TextFiles()
        .Append(Path.Combine(Folder, LanguagePack.ManifestName)).Append(Path.Combine(Folder, SlotLayouts.FileName)).Select(path => new FileInfo(path))
        .Where(file => file.Exists).Select(file => FormattableString.Invariant($"{file.FullName}|{file.Length}|{file.LastWriteTimeUtc.Ticks}\n")));

    // what the files say now. Throws when one of them is held by another program
    private Dictionary<string, string> ReadDisk()
    {
        var says = new Dictionary<string, string>(StringComparer.Ordinal);
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        _closed.Clear();
        _standsIn.Clear();
        foreach (var path in TextFiles().Order(StringComparer.Ordinal))
        {
            var file = NameOf(path);
            texts[file] = File.ReadAllText(path);
            var words = WordsOf(file, texts[file]);
            var messages = FtlSource.MessagesAndTerms(words);
            if (words != texts[file])
            {
                // (a file with a mistake says what it said last. But its terms are never changed here: those it has now count, as a choice
                // for what is here writes the file over)
                var now = FtlSource.MessagesAndTerms(texts[file]).Where(m => m.IsTerm).ToList();
                messages = [.. messages.Where(m => !now.Exists(n => n.Id == m.Id)), .. now];
            }
            foreach (var message in messages)
            {
                if (message.IsTerm)
                {
                    _terms[message.Id] = (file, message);
                }
                Say(says, file, message);
            }
        }
        SayGone(says, texts.Keys);
        _fileTexts = texts;
        if (ReadManifest() is { } style)
        {
            says[Notes] = style;
        }
        var layouts = SlotLayouts.Load(Folder, out var problem);
        says[Places] = problem ?? Sound;
        // (a file with a mistake says nothing of the places: they are as they were)
        AddPlaces(says, problem is null || _layouts is null ? layouts : _layouts);
        return says;
    }

    // a message of a file: one of the game's texts, or another
    private void Say(Dictionary<string, string> says, string file, FtlSource.Message message)
    {
        if (_byId.ContainsKey(message.Id) && says.TryAdd(Text + message.Id, message.Value))
        {
            _standsIn[Text + message.Id] = file;
        }
        else
        {
            AddOther(says, file, message.Id, message.Value);
        }
    }

    private string NameOf(string path) => Path.GetRelativePath(TextFolder, path).Replace('\\', '/');

    // every term the files had since the pack was opened, as it last stood, and its file
    private readonly Dictionary<string, (string File, FtlSource.Message Term)> _terms = new(StringComparer.Ordinal);

    // A term taken out of the files by hand that a text written here names still is put back, with those it names itself: without it the text
    //   would show no word there. (One that only texts of the files name is gone: that is their author's doing)
    private void BringBackTerms()
    {
        if (_terms.Count == 0)
        {
            return;
        }
        var (asked, held) = (Outside.Asked().ToHashSet(StringComparer.Ordinal), Held());
        bool IsAText(string name) => name.StartsWith(Text, StringComparison.Ordinal) || name.StartsWith(Other, StringComparison.Ordinal);
        var named = new Queue<string>(Outside.Unwritten().Where(name => IsAText(name) && !asked.Contains(name)).Select(held.GetValueOrDefault).OfType<string>()
            .SelectMany(FtlSource.TermsIn));
        while (named.TryDequeue(out var id))
        {
            if (!_others.Exists(o => o.Message.Id == id) && _terms.TryGetValue(id, out var known))
            {
                _others.Add((known.File, known.Term));
                foreach (var other in FtlSource.TermsIn(known.Term.Value))
                {
                    named.Enqueue(other);
                }
            }
        }
    }

    private static void AddOther(Dictionary<string, string> says, string file, string id, string value)
    {
        var name = $"{Other}{file}\n{id}\n";
        var number = 1;
        while (!says.TryAdd(name + number.ToString(System.Globalization.CultureInfo.InvariantCulture), value))
        {
            number++;
        }
    }

    private static void AddPlaces(Dictionary<string, string> says, Dictionary<string, Dictionary<string, SlotLayout>> layouts)
    {
        foreach (var (screen, slots) in layouts)
        {
            foreach (var (slot, layout) in slots.Where(s => !s.Value.IsOriginal))
            {
                says[$"{Place}{screen}\n{slot}"] = JsonSerializer.Serialize(layout);
            }
        }
    }

    // the same things as they are held here
    private Dictionary<string, string> Held()
    {
        var says = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in Entries.Where(e => e.Translation is not null))
        {
            says[Text + entry.Id] = entry.Translation!;
        }
        foreach (var (file, message) in _others)
        {
            AddOther(says, file, message.Id, message.Value);
        }
        if (Style is { } style)
        {
            says[Notes] = style;
        }
        AddPlaces(says, Layouts);
        says[Places] = _layoutsEdited ? Changed : LayoutsProblem ?? Sound;
        return says;
    }

    // a thing put in place as the files have it
    private void Put(string name, string? words)
    {
        if (name.StartsWith(Text, StringComparison.Ordinal))
        {
            var entry = _byId[name[Text.Length..]];
            (entry.Translation, entry.Problems) = (words, []);
        }
        else if (name.StartsWith(Other, StringComparison.Ordinal))
        {
            var parts = name[Other.Length..].Split('\n');
            var number = int.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture);
            var at = _others.Select((o, i) => (o, i)).Where(o => o.o.File == parts[0] && o.o.Message.Id == parts[1]).Select(o => o.i).Skip(number - 1).DefaultIfEmpty(-1).First();
            var message = words is null ? null : new FtlSource.Message(parts[1], 0, FtlSource.Variables(words)) { Value = words };
            if (message is null)
            {
                if (at >= 0)
                {
                    _others.RemoveAt(at);
                }
            }
            else if (at >= 0)
            {
                _others[at] = (parts[0], message);
            }
            else
            {
                _others.Add((parts[0], message));
            }
        }
        else if (name.StartsWith(Place, StringComparison.Ordinal))
        {
            var parts = name[Place.Length..].Split('\n');
            if (words is null)
            {
                Layouts.GetValueOrDefault(parts[0])?.Remove(parts[1]);
                return;
            }
            if (!Layouts.TryGetValue(parts[0], out var slots))
            {
                Layouts[parts[0]] = slots = new Dictionary<string, SlotLayout>(StringComparer.Ordinal);
            }
            slots[parts[1]] = JsonSerializer.Deserialize<SlotLayout>(words)!;
        }
        else if (name == Notes)
        {
            (_style, _styleRead, _styleChanged) = (words, true, false);
        }
        else
        {
            // the layouts' file as a whole: with a mistake in it now, or mended
            _layouts = LoadLayouts();
            _layoutsEdited = false;
        }
    }

    // a thing in words
    private static string WordsOf(string name)
    {
        var parts = name[(name.IndexOf(':', StringComparison.Ordinal) + 1)..].Split('\n');
        return name == Notes ? "the notes for translators" : name == Places ? $"the places of the texts ({SlotLayouts.FileName} cannot be read as it is now)"
            : name.StartsWith(Place, StringComparison.Ordinal) ? $"the place of a text on {parts[0]}"
            : name.StartsWith(Other + VariablesFile, StringComparison.Ordinal) && parts[1].StartsWith(LanguagePack.VariablePrefix, StringComparison.Ordinal)
                ? $"the variable ${parts[1][LanguagePack.VariablePrefix.Length..]}"
            : parts.Length > 1 ? $"{(parts[1].StartsWith('-') ? "the term " : "")}{parts[1]} in {parts[0]}" : name;
    }
}
