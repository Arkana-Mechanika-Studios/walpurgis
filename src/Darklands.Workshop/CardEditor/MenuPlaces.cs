using Darklands.Content;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.CardEditor;

/// <summary>What the game shows on a menu's card: its message file, the picture it stands on, and the text block that holds the menu.</summary>
internal sealed record MenuFace(string File, string Picture, int Block = 0);

/// <summary>
/// One of the places whose menu takes a mod's line (a way in of docs/MODS.md "Attachments"), as the Workshop shows it.
/// </summary>
/// <param name="Way">The way in's name in mod.json (<see cref="WayIn"/>).</param>
/// <param name="Chip">Its name on a chip: "market".</param>
/// <param name="Words">Its name in a sentence: "the market".</param>
/// <param name="Day">The menu by day.</param>
/// <param name="Night">The menu by night (the day's when the game shows the same).</param>
/// <param name="Needs">What a city must have for the party to find the place there; 0: every city has it (or it is in the country).</param>
/// <param name="Note">What a modder should know about a line there, or null.</param>
/// <param name="DayNote">What more there is to know about a line shown by day, or null.</param>
/// <param name="NightNote">What more there is to know about a line shown at night, or null.</param>
internal sealed record MenuPlace(string Way, string Chip, string Words, MenuFace Day, MenuFace Night, CityContents Needs = 0, string? Note = null,
    string? DayNote = null, string? NightNote = null)
{
    /// <summary>The place is in the country, not in a city.</summary>
    public bool Country => Way is "villageSquare" or "castle" or "countryMonastery";
}

/// <summary>
/// The places whose menus take a mod's line, as the Workshop shows them: the chips of the two groups (in a city, in the country), what
/// to know about each, the menu to draw in the preview, and where a Try finds one. The game's own list is <see cref="WayIn.All"/>; a
/// test keeps the two alike and the faces as the cards' scripts show them.
/// </summary>
// Not in the original: the Workshop's card editor.
internal static class MenuPlaces
{
    // in a city whose people are in unrest, some of the streets roll for trouble as the party leaves them, whatever was chosen
    //   (StreetPolitics.AfterTheChoice and its like in the square, the market and the church district)
    private const string Unrest = "In a city in unrest, trouble may break out as the party leaves here and take it elsewhere instead of to your card. The line is there again when the party comes back.";

    private const string SomeCities = "Only some cities have one.";

    /// <summary>The places, in the order of the chips.</summary>
    public static readonly IReadOnlyList<MenuPlace> All =
    [
        new("cityGate", "gate", "the city gate", new("$CityG01", "aproch1"), new("$CityG00", "aproch1")),
        new("mainStreet", "main street", "the main street", new("$MainS01", "main-st"), new("$MainS02", "xnmain"), Note: Unrest),
        new("sideStreet", "side street", "the side street", new("$SideS00", "xsid"), new("$SideS01", "xms043"), DayNote: Unrest,
            NightNote: "At night thieves may stop the party first as it leaves; your card then follows."),
        new("citySquare", "city square", "the city square", new("$citys00", "xtown"), new("$citys01", "xtown"), Note: Unrest),
        new("marketplace", "market", "the market", new("$Marke00", "xthanks"), new("$Marke01", "xnmain"), DayNote: Unrest,
            NightNote: "At night the market is shut and watched: your line stands among ways to sneak in."),
        new("inn", "inn", "the inn", new("$Urban00", "xms107"), new("$Urban01", "xms110")),
        new("church", "church", "the church", new("$CityC00", "xchurch"), new("$CityC01", "xnchrch")),
        new("churchDistrict", "church district", "the church district", new("$Churc00", "xdchurch"), new("$Churc00", "xdchrch2", 1), Note: Unrest),
        new("businessDistrict", "business district", "the business district", new("$Busin00", "xthanks"), new("$Busin00", "xnmain")),
        new("militaryQuarter", "arms makers", "the arms makers' quarter", new("$MilCr00", "xarmor"), new("$MilCr00", "xarmor")),
        new("craftsQuarter", "crafts", "the crafts quarter", new("$CivCr00", "xside"), new("$CivCr00", "xside")),
        new("grove", "grove", "the city's grove", new("$CityG05", "xgrove1"), new("$CityG06", "xgrove27")),
        new("docks", "docks", "the docks", new("$Docks00", "dockday"), new("$Docks01", "xdock", 1), CityContents.Docks,
            SomeCities + " By day an hour passes each time the party comes back to this menu."),
        new("fortress", "fortress", "the city's fortress", new("$CityF00", "xms006"), new("$CityF01", "xms037"), CityContents.Fortress, SomeCities),
        new("townHall", "town hall", "the town hall", new("$Counc00", "xms047"), new("$Counc00", "xms047"), CityContents.TownHall, SomeCities + " It is shut at night."),
        new("university", "university", "the university", new("$Unive00", "xms060"), new("$Unive00", "xms060", 1), CityContents.University, SomeCities),
        new("cityMonastery", "city monastery", "the city's monastery", new("$CityM00", "xdamonk"), new("$CityM01", "xnmonk"), CityContents.Monastery,
            SomeCities + " The monks may turn the party away before the menu."),
        new("slums", "slums", "the slums", new("$SlumD00", "xms043"), new("$SlumD00", "xms043"), CityContents.Slums, SomeCities),
        new("villageSquare", "village square", "the village square", new("$Villa01", "village"), new("$Villa01", "village")),
        new("castle", "castle", "a castle's gate", new("$Count00", "xkeep", 10), new("$Count00", "xkeep", 10),
            Note: "Every castle of the map has this menu. Its text changes as the talk goes on; your line shows each time."),
        new("countryMonastery", "monastery", "a country monastery's gate", new("$Count03", "xfortmon"), new("$Count03", "xfortmon"),
            Note: "Every monastery outside the cities has this menu. Its text changes as the talk goes on; your line shows each time."),
    ];

    /// <summary>The place of a way in, or null for a name the game does not know.</summary>
    public static MenuPlace? Of(string? way) => All.FirstOrDefault(p => p.Way == way);

    /// <summary>What to know about a line at <paramref name="place"/> shown by <paramref name="when"/> (day, night or any), or null.</summary>
    public static string? NoteOf(MenuPlace place, string when)
    {
        string?[] notes = [place.Note, when == "night" ? null : place.DayNote, when == "day" ? null : place.NightNote];
        return notes.Any(n => n is not null) ? string.Join(" ", notes.OfType<string>()) : null;
    }

    /// <summary>
    /// The times of day a line at <paramref name="way"/> may have, in words: only what the place offers (the town hall is shut at
    /// night; the village square's line shows at all hours, mod.json's "day").
    /// </summary>
    public static IReadOnlyList<(string When, string Words)> Times(WayIn? way) => way?.Hours switch
    {
        WayHours.Always => [("day", "by day and night")],
        WayHours.DayOnly => [("day", "by day")],
        _ => [("day", "by day"), ("night", "by night"), ("any", "at any time")],
    };

    /// <summary>
    /// Where a Try of a line at <paramref name="place"/> starts: <paramref name="near"/> when the place is there (a city with such a
    /// building), else the nearest place that has it: a castle, a monastery or a village for the country's menus.
    /// </summary>
    public static int WhereToTry(MenuPlace place, int near, WorldData world)
    {
        var places = world.CreateLocations();
        // (the numbers a mod's map has no place for lie far off it)
        bool Has(Location l) => l.X < ClosedPlace.X && place.Country ? l.ArrivalCard == WayIn.Named(place.Way)!.DayCard
            : l.Index < Location.CityCount && (place.Needs == 0 || ((CityContents)world.LoadCity(l.Index).Contents & place.Needs) != 0);
        if (near < 0 || near >= places.Count || Has(places[near]))
        {
            return near;
        }
        var from = places[near];
        return places.Where(Has).OrderBy(l => LocationRules.Distance(l.X, l.Y, from.X, from.Y)).ThenBy(l => l.Index).FirstOrDefault()?.Index ?? near;
    }
}
