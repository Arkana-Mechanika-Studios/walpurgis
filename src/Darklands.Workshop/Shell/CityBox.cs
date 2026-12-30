using Avalonia.Controls;

namespace Darklands.Workshop.Shell;

/// <summary>
/// A list of the game's cities by name, in the order of their names (rough spot S8 of the 1.3 tutorial: the Try lists began at
/// city 0 and went by number, so every take started in the same city and a city was hard to find). The chosen city is read and
/// set by its number (<see cref="City"/>), whatever its place in the list.
/// </summary>
// Not in the original: the Workshop's Try panels.
internal sealed class CityBox : ComboBox
{
    private readonly List<(int Number, string Name)> _cities;

    /// <param name="cities">The cities by number: each its number and its name (an empty name is shown as "city n").</param>
    /// <param name="city">The city chosen first, by number (one not in the list: the first by name).</param>
    public CityBox(IEnumerable<(int Number, string Name)> cities, int city)
    {
        _cities = [.. cities
            .Select(c => (c.Number, Name: c.Name.Trim().Length > 0 ? c.Name.Trim() : $"city {c.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)}"))
            .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(c => c.Number)];
        ItemsSource = _cities.Select(c => c.Name).ToList();
        MinWidth = 170;
        MaxDropDownHeight = 420;
        City = city;
    }

    // drawn as the theme draws a ComboBox (a subclass would otherwise have no template)
    protected override Type StyleKeyOverride => typeof(ComboBox);

    /// <summary>The city chosen, by its number; setting a number not in the list chooses the first city by name.</summary>
    public int City
    {
        get => SelectedIndex >= 0 && SelectedIndex < _cities.Count ? _cities[SelectedIndex].Number : _cities.Count > 0 ? _cities[0].Number : 0;
        set => SelectedIndex = _cities.Count == 0 ? -1 : Math.Max(0, _cities.FindIndex(c => c.Number == value));
    }

    /// <summary>The cities in the order the list shows them, by number and name.</summary>
    public IReadOnlyList<(int Number, string Name)> Listed => _cities;

    /// <summary>The names in the order the list shows them (the tests).</summary>
    public IReadOnlyList<string> Names => [.. _cities.Select(c => c.Name)];
}
