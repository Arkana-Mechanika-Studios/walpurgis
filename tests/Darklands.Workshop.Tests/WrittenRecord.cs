using System.Text.Json;
using System.Text.Json.Nodes;

namespace Darklands.Workshop.Tests;

/// <summary>
/// What a record file the Workshop saved says of one thing, whatever lines it is written on: a file with comments of its author keeps
/// his layout, so the tests ask for the words and their values, not for the line.
/// </summary>
internal static class WrittenRecord
{
    /// <summary>The entry <paramref name="id"/> ("my-mod:my-item") of the file's <paramref name="text"/>.</summary>
    public static JsonObject Of(string text, string id) =>
        JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })![id]!.AsObject();
}
