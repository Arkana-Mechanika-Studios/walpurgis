namespace Darklands.Workshop.Maps;

/// <summary>
/// A map's land as its author's file has it, a letter a square: the rows as they are written, each with its own line end. It is never
/// changed; <see cref="With"/> gives another that shares every row that stayed the same, so a long undo history takes little room: the
/// steps hold rows only, never the whole text.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed class LandText
{
    // what .NET and the game's reader take for the end of a line ("\r\n" is one)
    private static readonly char[] LineEnds = ['\r', '\n', '\f', '\u0085', '\u2028', '\u2029'];

    private readonly string[] _rows;

    private LandText(string[] rows) => _rows = rows;

    /// <summary>The land in <paramref name="text"/>.</summary>
    public static LandText Of(string text)
    {
        var rows = new List<string>();
        for (var at = 0; at < text.Length;)
        {
            var end = text.IndexOfAny(LineEnds, at);
            var next = end < 0 ? text.Length : text[end] == '\r' && end + 1 < text.Length && text[end + 1] == '\n' ? end + 2 : end + 1;
            rows.Add(text[at..next]);
            at = next;
        }
        return new LandText([.. rows]);
    }

    // the text while somebody reads it: it is as large as the file, and every step of the undo has a land
    private readonly WeakReference<string?> _text = new(null);

    /// <summary>The whole file's text; put together again when nobody has held it for a while.</summary>
    public string Text
    {
        get
        {
            if (!_text.TryGetTarget(out var text))
            {
                _text.SetTarget(text = string.Concat(_rows));
            }
            return text;
        }
    }

    /// <summary>How many squares a row has: as many letters as the first line.</summary>
    public int Columns => _rows.Length == 0 ? 0 : _rows[0].AsSpan().IndexOfAny(LineEnds) is >= 0 and var end ? end : _rows[0].Length;

    /// <summary>A row's letters, with its line end.</summary>
    public string Row(int row) => _rows[row];

    /// <summary>The land with other letters in some rows; each must be as long as it was, line end and all.</summary>
    public LandText WithRows(IReadOnlyDictionary<int, char[]> letters)
    {
        string[]? rows = null;
        foreach (var (row, line) in letters.Where(l => !l.Value.AsSpan().SequenceEqual(_rows[l.Key])))
        {
            (rows ??= [.. _rows])[row] = new string(line);
        }
        return rows is null ? this : new LandText(rows);
    }

    /// <summary>The letter of a square, which must be one of the map's.</summary>
    public char this[int column, int row] => _rows[row][column];

    /// <summary>The land with other letters on some squares; the same object when none of them is another letter.</summary>
    public LandText With(IEnumerable<KeyValuePair<(int Column, int Row), char>> letters)
    {
        string[]? rows = null;
        foreach (var row in letters.Where(l => this[l.Key.Column, l.Key.Row] != l.Value).GroupBy(l => l.Key.Row))
        {
            var line = _rows[row.Key].ToCharArray();
            foreach (var ((column, _), letter) in row)
            {
                line[column] = letter;
            }
            (rows ??= [.. _rows])[row.Key] = new string(line);
        }
        return rows is null ? this : new LandText(rows);
    }

    /// <summary>The squares whose letter is not the same in another land of the same size; null when the sizes differ.</summary>
    public IReadOnlyList<(int Column, int Row)>? DifferentFrom(LandText other)
    {
        if (_rows.Length != other._rows.Length)
        {
            return null;
        }
        var different = new List<(int, int)>();
        for (var row = 0; row < _rows.Length; row++)
        {
            var (here, there) = (_rows[row], other._rows[row]);
            if (ReferenceEquals(here, there) || here == there)
            {
                continue;
            }
            if (here.Length != there.Length)
            {
                return null;
            }
            different.AddRange(Enumerable.Range(0, here.Length).Where(column => here[column] != there[column]).Select(column => (column, row)));
        }
        return different;
    }
}
