using System.Text;
using System.Text.RegularExpressions;

namespace Darklands.Workshop.Text;

/// <summary>One term of a pack's glossary: the English term, its translation, a note.</summary>
public sealed record GlossaryTerm(string Term, string Translation, string Note);

/// <summary>
/// A pack's glossary (W-0 + E-text): the translators' agreed terms (saints, places, items, trade words), kept as <c>glossary.tsv</c>
/// in the pack's folder (term, translation, note; one a line, tab-separated). The game does not read it. The editor lists the terms
/// a text's English holds, and notes a translation that does not use a term's agreed words.
/// </summary>
// Not in the original: the 1.1 Workshop.
public sealed class Glossary
{
    /// <summary>The glossary's file name in a pack's folder.</summary>
    public const string FileName = "glossary.tsv";

    private readonly List<GlossaryTerm> _terms;

    // what another program changes in the file: each term by its English words, case ignored
    private readonly OutsideChanges _outside;

    private Glossary(List<GlossaryTerm> terms)
    {
        _terms = terms;
        _outside = new OutsideChanges(() => Things(_terms), (name, line) =>
        {
            Remove(name);
            if (line is not null)
            {
                _terms.Add(TermOf(line)!);
            }
        });
        _outside.Note(Things(terms));
    }

    // the terms by their names, each as its line in the file (of two of one name the last counts, as Set has it)
    private static Dictionary<string, string> Things(IEnumerable<GlossaryTerm> terms)
    {
        var things = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var term in terms)
        {
            things[term.Term.ToUpperInvariant()] = Line(term);
        }
        return things;
    }

    public IReadOnlyList<GlossaryTerm> Terms => _terms;

    /// <summary>The glossary of the pack in <paramref name="folder"/> (none: empty).</summary>
    public static Glossary Load(string folder)
    {
        return new Glossary(Read(folder));
    }

    private static List<GlossaryTerm> Read(string folder)
    {
        var path = Path.Combine(folder, FileName);
        return File.Exists(path) ? [.. File.ReadAllLines(path, Encoding.UTF8).Select(TermOf).OfType<GlossaryTerm>()] : [];
    }

    // a line of the file, or null: a comment, or no term
    private static GlossaryTerm? TermOf(string line)
    {
        var parts = line.Split('\t');
        return line.StartsWith('#') || parts[0].Trim().Length == 0 ? null
            : new GlossaryTerm(parts[0].Trim(), parts.Length > 1 ? parts[1].Trim() : "", parts.Length > 2 ? parts[2].Trim() : "");
    }

    private static string Line(GlossaryTerm term) => $"{Clean(term.Term)}\t{Clean(term.Translation)}\t{Clean(term.Note)}";

    /// <summary>
    /// Reads the file again: a term changed there alone is taken over (returns how many); one changed there and here is asked about.
    /// </summary>
    public int TakeFromDisk(string folder) => _outside.Look(Things(Read(folder))).Count;

    /// <summary>The terms changed in the file by another program and here too: the file keeps its own until it is settled.</summary>
    public IReadOnlyList<string> AskedAbout => [.. _outside.Asked().Select(name =>
        "the glossary's " + (_terms.FirstOrDefault(t => t.Term.ToUpperInvariant() == name)?.Term ?? name.ToLowerInvariant()))];

    /// <summary>The choice for the terms asked about: as they are here, or as the file has them.</summary>
    public void Settle(bool mine) => _outside.Settle(mine);

    /// <summary>Adds or replaces <paramref name="term"/> (by its English term, case ignored).</summary>
    public void Set(GlossaryTerm term)
    {
        ArgumentNullException.ThrowIfNull(term);
        _terms.RemoveAll(t => string.Equals(t.Term, term.Term, StringComparison.OrdinalIgnoreCase));
        if (term.Term.Trim().Length > 0)
        {
            _terms.Add(term);
        }
    }

    /// <summary>Removes the term <paramref name="term"/> (case ignored).</summary>
    public void Remove(string term) => _terms.RemoveAll(t => string.Equals(t.Term, term, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Writes the glossary to the pack in <paramref name="folder"/>, unless its file says the same already. What another program changed
    /// meanwhile is read first.
    /// </summary>
    public void Save(string folder)
    {
        TakeFromDisk(folder);
        var write = _outside.ToWrite();
        var there = Things(Read(folder));
        if (File.Exists(Path.Combine(folder, FileName)) && there.Count == write.Count && there.All(t => write.GetValueOrDefault(t.Key) == t.Value))
        {
            return;
        }
        var text = new StringBuilder("# term\ttranslation\tnote (Walpurgis Workshop's glossary; the game does not read it)\n");
        foreach (var (_, line) in write.OrderBy(t => t.Key, StringComparer.Ordinal))
        {
            text.Append(line).Append('\n');
        }
        File.WriteAllText(Path.Combine(folder, FileName), text.ToString(), new UTF8Encoding(false));
        _outside.Note(write);
    }

    /// <summary>The terms <paramref name="english"/> holds (as whole words, case ignored).</summary>
    public IReadOnlyList<GlossaryTerm> In(string english) =>
        [.. _terms.Where(t => Regex.IsMatch(english ?? "", @"(?<![\p{L}\p{N}])" + Regex.Escape(t.Term) + @"(?![\p{L}\p{N}])", RegexOptions.IgnoreCase))];

    /// <summary>The terms of <paramref name="english"/> whose agreed translation <paramref name="translation"/> does not use.</summary>
    public IReadOnlyList<GlossaryTerm> Missed(string english, string translation) =>
        [.. In(english).Where(t => t.Translation.Length > 0 && (translation ?? "").IndexOf(t.Translation, StringComparison.OrdinalIgnoreCase) < 0)];

    private static string Clean(string s) => (s ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
}
