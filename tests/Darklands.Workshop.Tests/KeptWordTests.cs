using Darklands.Content;
using Darklands.Simulation.Mods;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The word "game" is kept for the game's own cards (<c>game:cityGate</c>): no mod may have it as its id. The Workshop says so before a
/// folder is made, and proposes another; the game leaves such a mod out, and the others play.
/// </summary>
public sealed class KeptWordTests
{
    private const string Card = """ "cards": [{ "number": 366, "savesAs": 2, "pages": [{ "id": "a", "text": "A.", "next": 12 }] }] """;

    /// <summary>
    /// A mod's proposed id takes "-mod" where the word alone may not be one; a name that only holds the word is left alone.
    /// </summary>
    [Theory]
    [InlineData("Game", "game-mod")]
    [InlineData(" GAME! ", "game-mod")]
    [InlineData("City", "city-mod")]
    [InlineData("The Game", "the-game")]
    [InlineData("Games", "games")]
    public void TheFormProposesAnother(string name, string id)
    {
        Assert.Equal(id, NewModDialog.ProposedId(name));
        Assert.Null(NewModDialog.Refusal(name, id, Path.Combine(Path.GetTempPath(), "dl-no-such-mods-folder")));
    }

    /// <summary>Who types the word is told, and nothing is written; in capitals it is no id at all, as any other.</summary>
    [Fact]
    public void TheWorkshopMakesNoSuchMod()
    {
        var root = Directory.CreateTempSubdirectory("dl-kept-word").FullName;
        Assert.Equal("The word \"game\" is kept for the game itself, so no mod may have it as its id: choose another, as game-mod.", NewModDialog.Refusal("Game", "game", root));
        Assert.Contains("cannot be an id", NewModDialog.Refusal("Game", "Game", root), StringComparison.Ordinal);
        var refused = Assert.Throws<IOException>(() => RecordsProject.Create(Path.Combine(root, "game"), "Game", null!));
        Assert.Contains("kept for the game itself", refused.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFileSystemEntries(root));
        Directory.Delete(root);
    }

    /// <summary>The game says why, and plays the others. An older mod.json has no id: its folder's name counts, in any capitals.</summary>
    [Theory]
    [InlineData("game", """{ "spec": 1, "id": "game", "name": "G", "version": "1.0.0", "kinds": ["cards"], """)]
    [InlineData("game", """{ "name": "G", "version": "1", """)]
    [InlineData("Game", """{ "name": "G", "version": "1", """)]
    public void TheGameLeavesSuchAModOut(string id, string start)
    {
        var mod = new ModManifest("x", id, start + Card + " }", null);
        var other = new ModManifest("x", "game-mod", """{ "name": "Other", "version": "1", """ + Card.Replace("366", "367", StringComparison.Ordinal) + " }", null);
        foreach (var mods in new[] { new[] { mod, other }, [other, mod] })
        {
            var (results, _) = ModCheck.Run(mods, null);
            Assert.True(results.Single(r => r.Mod.Source.Id == "game-mod").Played);
            var left = results.Single(r => r.Mod.Source.Id == id);
            Assert.False(left.Played);
            Assert.Contains(left.Problems, p => p == $"{id}: the word \"game\" is kept for the game itself, so no mod may have it as its id; give the mod's folder "
                + "and its \"id\" another name, as \"game-mod\"");
        }
    }
}
