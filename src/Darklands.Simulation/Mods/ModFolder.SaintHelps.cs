using System.Globalization;
using System.Text.Json;
using Darklands.Content.Records;
using Darklands.Core.Rules;

namespace Darklands.Simulation.Mods;

/// <content>The reading of the effect <c>saintHelps</c> (docs/MODS.md "A saint's help").</content>
public sealed partial class ModFolder
{
    private sealed partial class CardReader
    {
        // one member: a saint helps the one who prays, not the whole party at once
        private static readonly WhoKind[] OneMember = [WhoKind.Leader, WhoKind.Member, WhoKind.Best, WhoKind.Worst, WhoKind.Chosen];

        /// <summary>
        /// <c>saintHelps</c>, with <c>to</c>: a saint by the id (the game's, or a played mod's), or a list of the blocks a new saint's <c>help</c> is written in.
        /// </summary>
        private CardAction? ReadSaintHelps(JsonElement effects, JsonElement value, string where, string at)
        {
            Shared.NewWords.Add("saintHelps");
            var to = CardWho.Leader;
            if (effects.TryGetProperty("to", out var w))
            {
                if (ReadWho(w, $"{where}: \"to\"", OneMember) is not { } named)
                {
                    return null;
                }
                to = named;
            }
            if (value.ValueKind != JsonValueKind.Array)
            {
                if (ReadId(value, "saint", SaintCount, at) is not { } saint)
                {
                    return null;
                }
                // (a new saint's own help has its notes with the saint)
                if (value.GetString()!.StartsWith("saint:", StringComparison.Ordinal))
                {
                    Note(GameSaintHelp.Of(saint));
                }
                return new CardAction.SaintHelps(saint, to);
            }
            var before = Problems.Count;
            var help = SaintHelpText.Read(value, mod, (block, problem) => Fail<CardAction>($"{at}, {block}: {problem}"));
            if (help is null || Problems.Count > before)
            {
                return null;
            }
            if (help.Count == 0)
            {
                return Fail<CardAction>($"{at} is a saint, as \"saint:41\", or a list of at least one block of help (docs/modding/SAINT-HELP.md)");
            }
            // a saint the help teaches by an id of the mod's own must be one the mod adds
            foreach (var taught in SaintHelpText.Taught(help).Where(t => !t.StartsWith("saint:", StringComparison.Ordinal)))
            {
                newRecordsNamed.Add(new NewRecordId("saint", taught));
            }
            Note(help);
            return new CardAction.HelpAsASaint(help, to, id => id.StartsWith("saint:", StringComparison.Ordinal)
                ? int.Parse(id.AsSpan(6), CultureInfo.InvariantCulture)
                : newRecordNumber?.Invoke("saint", id) ?? throw new InvalidOperationException($"no played mod adds the saint {id}"));

            // what does nothing under some of the rules
            void Note(IReadOnlyList<SaintHelpBlock> blocks) =>
                Shared.Notes.AddRange(SaintHelpText.Notes(blocks, "").Select(note => $"{_where}: {at}: {note}"));
        }
    }
}
