using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Localization;

namespace Darklands.Workshop.Text;

/// <content>
/// The pack's files that cannot be written as they are now: one with a line that belongs to no text (a forgotten <c>=</c>, a second line that
/// is not indented), one another program took away, a pack.json with a mistake. The Workshop knows only what it can read of such a file, so
/// it leaves it as it is ("closed"), and says so. Something changed here that belongs into it is asked about, and only by that choice is the
/// file written over. All other files are saved meanwhile.
/// </content>
public sealed partial class TextProject
{
    private const string ManifestFile = LanguagePack.ManifestName;

    private const string Gone = "is not there any more";

    // the closed files (a file of texts by its name in the text folder, and pack.json): what is the matter with each, in words
    private readonly Dictionary<string, string> _closed = new(StringComparer.Ordinal);

    // the files to write over all the same, with the text each had when that was chosen (null: none): changed since, it is asked about again
    private readonly Dictionary<string, string?> _writeOver = new(StringComparer.Ordinal);

    // the file each text stands in now
    private readonly Dictionary<string, string> _standsIn = new(StringComparer.Ordinal);

    // pack.json as it was when it could last be read
    private string _manifest = "{}";

    /// <summary>
    /// The files that are left as they are, as not all of them can be read now, in words: "text/de/exe.ftl, which has a line that belongs to
    /// no text (line 12: “…”)".
    /// </summary>
    public IReadOnlyList<string> LeftAlone => [.. _closed.Keys.Select(InWords)];

    private string InWords(string file) =>
        $"{(file == ManifestFile ? file : Path.Combine(LanguagePack.TextFolder(Language), file).Replace('\\', '/'))}, which {_closed[file]}";

    private void Close(string file, string why, string? text)
    {
        if (!_writeOver.TryGetValue(file, out var chosen) || chosen != text)
        {
            _writeOver.Remove(file);
            _closed[file] = why;
        }
    }

    // what a file of texts says, as its text is now; what it said last while it cannot be read
    private string WordsOf(string file, string text)
    {
        // (one that is empty all at once is being written just now)
        if (string.IsNullOrWhiteSpace(text))
        {
            return _lastWords[file] = _lastWords.GetValueOrDefault(file, "");
        }
        if (FtlSource.Unread(text) is not var (line, words))
        {
            return _lastWords[file] = text;
        }
        var shown = words.Length > 40 ? words[..40] + "…" : words;
        Close(file, string.Create(CultureInfo.InvariantCulture, $"has a line that belongs to no text (line {line}: “{shown}”)"), text);
        // (as the pack was opened with it: what can be read of it)
        return _lastWords.TryGetValue(file, out var last) ? last : _lastWords[file] = text;
    }

    // A file of texts that is gone: its texts are not taken out with it before the translator said so. Those that stand in another file now
    //   were moved there
    private void SayGone(Dictionary<string, string> says, IReadOnlyCollection<string> there)
    {
        foreach (var file in _lastWords.Keys.Except(there).ToList())
        {
            var missing = FtlSource.MessagesAndTerms(_lastWords[file]).Where(m => !says.ContainsKey(Text + m.Id)
                && !says.Keys.Any(name => name.StartsWith(Other, StringComparison.Ordinal) && name.Split('\n')[1] == m.Id)).ToList();
            if (missing.Count == 0)
            {
                _lastWords.Remove(file);
                continue;
            }
            Close(file, Gone, null);
            missing.ForEach(m => Say(says, file, m));
        }
    }

    // reads pack.json. Its notes for translators are as they were while it cannot be read (one that is gone is written anew at the next Save)
    private string? ReadManifest()
    {
        var path = Path.Combine(Folder, ManifestFile);
        if (File.Exists(path))
        {
            var text = File.ReadAllText(path);
            try
            {
                if (KeptJson.Parse(text) is JsonObject read)
                {
                    // (a word written twice is only found when the object is looked at)
                    _ = read.Count;
                    _manifest = text;
                }
                else
                {
                    Close(ManifestFile, "holds no pack: what is in it must stand between { and }", text);
                }
            }
            catch (JsonException e)
            {
                Close(ManifestFile, e.Message, text);
            }
            catch (ArgumentException)
            {
                Close(ManifestFile, "has a word twice", text);
            }
        }
        return (KeptJson.Parse(_manifest) as JsonObject)?["style"] is JsonValue value && value.TryGetValue<string>(out var style)
            && !string.IsNullOrWhiteSpace(style) ? style : null;
    }

    // the file a thing is written into: the closed one it stands in, or its own
    private string? FileOf(string name) =>
        name.StartsWith(Text, StringComparison.Ordinal)
            ? _standsIn.TryGetValue(name, out var file) && _closed.ContainsKey(file) ? file : _byId[name[Text.Length..]].Template.File
        : name.StartsWith(Other, StringComparison.Ordinal) ? name[Other.Length..name.IndexOf('\n', StringComparison.Ordinal)]
        : name == Notes ? ManifestFile : null;

    private bool IsClosed(string name) => _closed.Count > 0 && FileOf(name) is { } file && _closed.ContainsKey(file);

    // the closed files to ask about: something changed here belongs into them, or they are gone
    private List<string> ClosedAsked()
    {
        if (_closed.Count == 0)
        {
            return [];
        }
        var changed = Outside.Unwritten().Select(FileOf).ToHashSet();
        return [.. _closed.Where(c => c.Value == Gone || changed.Contains(c.Key)).Select(c => c.Key)];
    }

    // the choice for closed files: written over at the next Save, or taken as they can be read now
    private void SettleClosed(IReadOnlyList<string> files, bool mine)
    {
        if (mine)
        {
            foreach (var file in files)
            {
                var path = Path.Combine(file == ManifestFile ? Folder : TextFolder, file);
                _writeOver[file] = File.Exists(path) ? File.ReadAllText(path) : null;
                _closed.Remove(file);
            }
            return;
        }
        HashSet<string> Things() => [.. Outside.Names().Where(name => FileOf(name) is { } file && files.Contains(file))];
        var theirs = Things();
        foreach (var file in files.Where(f => f != ManifestFile))
        {
            if (_fileTexts.TryGetValue(file, out var text))
            {
                _lastWords[file] = text;
            }
            else
            {
                _lastWords.Remove(file);
            }
        }
        Outside.Read(ReadDisk());
        theirs.UnionWith(Things());
        Outside.Take(theirs);
    }
}
