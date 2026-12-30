using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Darklands.Workshop.Shell;

/// <summary>
/// Fits a line of the mod window, its header or the head of the problems panel, into its width, so that nothing in it ever lies over anything
/// else: when there is no room for all, the path ("Mods › My mod › Maps") loses its last words and then goes, and after it the least needed
/// words go, one group at a time; the buttons keep their pictures and tips to the end.
/// </summary>
// Not in the original: the Workshop's mod window.
internal sealed class HeaderFit
{
    /// <summary>The least the path is cut to, and the least one of its words: with less, it is left out.</summary>
    private const double LeastPath = 90, LeastWord = 44;

    private readonly Control _bar;
    private readonly StackPanel? _path;
    private readonly IReadOnlyList<Control> _always;
    private readonly IReadOnlyList<IReadOnlyList<Control>> _dropped;
    private bool _fitting;

    /// <summary>
    /// Watches <paramref name="bar"/>, which holds the parts <paramref name="always"/> side by side and among them <paramref name="path"/>
    /// (null: the line has none);
    /// <paramref name="dropped"/> are the words that go when there is too little room, the first group first.
    /// </summary>
    public HeaderFit(Control bar, StackPanel? path, IReadOnlyList<Control> always, IReadOnlyList<IReadOnlyList<Control>> dropped)
    {
        (_bar, _path, _always, _dropped) = (bar, path, always, dropped);
        bar.SizeChanged += (_, _) => Fit();
        foreach (var part in always)
        {
            part.SizeChanged += (_, _) => Fit();
        }
    }

    /// <summary>How many of the groups of words are left out now.</summary>
    public int Dropped { get; private set; }

    /// <summary>Fits the line again: the path has other words.</summary>
    public void Fit()
    {
        if (_fitting || _bar.Bounds.Width <= 0)
        {
            return;
        }
        _fitting = true;
        try
        {
            for (Dropped = 0; ; Dropped++)
            {
                for (var i = 0; i < _dropped.Count; i++)
                {
                    foreach (var words in _dropped[i])
                    {
                        words.IsVisible = i >= Dropped;
                    }
                }
                var room = _bar.Bounds.Width - _always.Sum(Natural);
                if (room >= 0 || Dropped == _dropped.Count)
                {
                    if (_path is null)
                    {
                        return;
                    }
                    var forPath = room - _path.Margin.Left - _path.Margin.Right;
                    _path.IsVisible = forPath >= LeastPath;
                    _path.MaxWidth = Math.Max(LeastPath, forPath);
                    Cut(_path, _path.MaxWidth);
                    return;
                }
            }
        }
        finally
        {
            _fitting = false;
        }
    }

    // the path's words as far as they have room: the first one that has not enough ends in an ellipsis, the rest and their arrows go
    private static void Cut(StackPanel path, double room)
    {
        var left = room;
        for (var i = 0; i < path.Children.Count; i++)
        {
            var part = path.Children[i];
            (part.IsVisible, part.MaxWidth) = (true, double.PositiveInfinity);
            var (width, space) = (Natural(part), i == 0 ? 0 : path.Spacing);
            left -= space;
            if (left >= width)
            {
                left -= width;
                continue;
            }
            // (an arrow, or a word of which too little is left, goes with the arrow before it)
            var cut = part is TextBlock && left >= LeastWord;
            if (part is TextBlock word && cut)
            {
                (word.TextTrimming, word.MaxWidth) = (Avalonia.Media.TextTrimming.CharacterEllipsis, left);
            }
            foreach (var rest in path.Children.Skip(cut ? i + 1 : part is TextBlock ? Math.Max(1, i - 1) : i))
            {
                rest.IsVisible = false;
            }
            return;
        }
    }

    // the width a part would take with all the room there is, its margins with it
    private static double Natural(Control part)
    {
        foreach (var inside in part.GetSelfAndVisualDescendants().OfType<Layoutable>())
        {
            inside.InvalidateMeasure();
        }
        part.Measure(Size.Infinity);
        return part.DesiredSize.Width;
    }
}
