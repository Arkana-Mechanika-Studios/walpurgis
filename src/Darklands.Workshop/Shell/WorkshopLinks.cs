namespace Darklands.Workshop.Shell;

/// <summary>
/// The web pages the Workshop's help buttons open ("Modding guide" in the … menu, the card editor's "Show me how"). They point at the
/// Workshop guide (docs/workshop, written for the storyboard editor), not at docs/MODS.md, which is the format's reference and
/// describes the older editor. Kept in one place so a page that moves is changed once.
/// </summary>
// Not in the original: the Workshop's help links.
internal static class WorkshopLinks
{
    /// <summary>The Workshop guide's front page, as published on the repository's master branch.</summary>
    public const string Guide = Darklands.Platform.ProjectLinks.Repository + "/blob/master/docs/workshop/README.md";

    /// <summary>The guide's chapter on a card's storyboard (what the card editor's "Show me how" opens).</summary>
    public const string StoryboardGuide = Darklands.Platform.ProjectLinks.Repository + "/blob/master/docs/workshop/05-storyboard.md";

    /// <summary>The guide's chapter on the Story map (what the map's own help opens).</summary>
    public const string StoryMapGuide = Darklands.Platform.ProjectLinks.Repository + "/blob/master/docs/workshop/04-story-map.md";

    /// <summary>The format's reference for a mod's encounters on the road, which the road page's help opens.</summary>
    public const string EncountersReference = Darklands.Platform.ProjectLinks.Repository + "/blob/master/docs/MODS.md#encounters";

    /// <summary>The format's reference for a mod's spots on the travel map.</summary>
    public const string MapEventsReference = Darklands.Platform.ProjectLinks.Repository + "/blob/master/docs/MODS.md#map-events";

    /// <summary>The format's reference for a map of the mod's own, its land drawn in letters.</summary>
    public const string MapsReference = Darklands.Platform.ProjectLinks.Repository + "/blob/master/docs/MODS.md#a-map-of-your-own";

    /// <summary>The format's reference for a mod's cards that start by themselves on a date.</summary>
    public const string EventsReference = Darklands.Platform.ProjectLinks.Repository + "/blob/master/docs/MODS.md#events-on-a-date";

    /// <summary>The format's reference for the states a mod gives cities and villages.</summary>
    public const string CityStatesReference = Darklands.Platform.ProjectLinks.Repository + "/blob/master/docs/MODS.md#city-states";

    /// <summary>The format's reference for a mod's lines on the game's menus (attachments).</summary>
    public const string LinesReference = Darklands.Platform.ProjectLinks.Repository + "/blob/master/docs/MODS.md#attachments";
}
