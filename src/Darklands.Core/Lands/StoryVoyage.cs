namespace Darklands.Core.Lands;

/// <summary>A voyage a mod's card orders (<c>sail</c>): where it leads, or why no ship can go there.</summary>
/// <param name="City">The name of the town it leads to, as its land has it.</param>
/// <param name="Passage">The passage; null: the land cannot be made.</param>
/// <param name="Fault">Why not, for the log.</param>
// Not in the original: the 1.3 mods' second map.
public sealed record StoryVoyage(string City, Crossing? Passage, Exception? Fault = null);
