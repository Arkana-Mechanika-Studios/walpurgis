using System.Text.Json;
using Darklands.Core;
using Darklands.Core.World;

namespace Darklands.Simulation.Mods;

/// <summary>The details of a quest as mod.json writes them (docs/MODS.md "Quest details"): giver, destination, reward and deadline.</summary>
public sealed partial class ModFolder
{
    /// <summary>The keys of a quest in mod.json.</summary>
    private static readonly string[] QuestKeys = ["title", "journal", "giver", "destination", "reward", "expires", "//"];

    private sealed partial class CardReader
    {
        /// <summary>
        /// <paramref name="quest"/> with the details <paramref name="value"/> gives it, or null with the problem (in
        /// <see cref="Problems"/>, under the quest's own name).
        /// </summary>
        public QuestDeclaration? ReadQuestDetails(JsonElement value, QuestDeclaration quest, string where)
        {
            _where = where;
            if (value.TryGetProperty("giver", out var g))
            {
                if (ReadGiver(g) is not { } giver)
                {
                    return null;
                }
                quest = quest with { Giver = giver };
            }
            if (value.TryGetProperty("destination", out var d))
            {
                if (ReadDestination(d) is not { } destination)
                {
                    return null;
                }
                quest = quest with { Destination = destination };
            }
            if (value.TryGetProperty("reward", out var r))
            {
                if (ReadReward(r) is not { } reward)
                {
                    return null;
                }
                quest = quest with { Reward = reward };
            }
            if (value.TryGetProperty("expires", out var e))
            {
                if (ReadDeadline(e, "\"expires\"") is not { } hours)
                {
                    return null;
                }
                quest = quest with { DeadlineHours = hours };
            }
            return quest;
        }

        // { "name": "Brother Anselm" } or { "draw": "merchant" }
        private QuestGiver? ReadGiver(JsonElement value)
        {
            var kinds = string.Join(", ", QuestGiver.Lists.Keys);
            if (OnlyKey(value) is not ("name" or "draw") || value.EnumerateObject().Single().Value is not { ValueKind: JsonValueKind.String } text)
            {
                return Fail<QuestGiver>($"\"giver\" must be {{ \"name\": \"...\" }}, or {{ \"draw\": \"...\" }} with one of {kinds}");
            }
            var word = text.GetString()!;
            if (OnlyKey(value) == "draw")
            {
                return QuestGiver.Lists.ContainsKey(word) ? new QuestGiver(null, word)
                    : Fail<QuestGiver>($"\"giver\": \"draw\" must be one of {kinds}");
            }
            // a name goes into the card texts, so it holds only what their font shows; a translation of the mod may write any letters
            return word.Trim().Length is > 0 and <= QuestGiver.MaxNameLength && !word.Contains('$', StringComparison.Ordinal)
                && word.All(ch => !char.IsControl(ch)) && GameTextCodec.Decode(GameTextCodec.Encode(word)) == word
                ? new QuestGiver(word.Trim(), null)
                : Fail<QuestGiver>($"\"giver\": \"name\" must be a name of at most {QuestGiver.MaxNameLength} letters the game can show, without $");
        }

        // { "place": "city:12" } (or a mod's new place by its id, or "northland:isle", a place of a map), { "random": ["city", "village"],
        // "distance": "near" }, { "square": [152, 410] }, with "world": "northland" a square of a map, or { "random": "spot", "distance":
        // "near" }. Whether a square can be walked to is asked later, with the game's map (ModMapEvents.Check)
        private QuestDestination? ReadDestination(JsonElement value)
        {
            var kinds = string.Join(", ", QuestDestination.KindWords);
            var distances = string.Join(", ", QuestDestination.Bands.Keys);
            if (OnlyKey(value) == "place")
            {
                var place = value.GetProperty("place");
                return ReadPlace(place, "\"destination\": \"place\"") switch
                {
                    null => null,
                    { Map: not null } there => new QuestDestination(null, [], "any") { OnAMap = there.InItsLand },
                    { Index: CardPlace.Unnumbered or >= 0 } named => new QuestDestination(named.Index, [], "any"),
                    _ => Fail<QuestDestination>("\"destination\": \"place\" must be \"city:N\", \"place:N\", a mod's new place or a place of a map, not \"here\": the party is there already"),
                };
            }
            var withLand = value.ValueKind == JsonValueKind.Object && value.EnumerateObject().Count() == 2 && value.TryGetProperty("square", out _) && value.TryGetProperty("world", out _);
            if (OnlyKey(value) == "square" || withLand)
            {
                string? wrong = null;
                var map = withLand ? (Shared.Lands ?? LandWords.None(mod)).MapNamed(Text(value, "world") ?? "", out wrong) : null;
                if (wrong is not null)
                {
                    return Fail<QuestDestination>($"\"destination\": \"world\": {wrong}");
                }
                return ReadSquare(value.GetProperty("square")) is { } square ? new QuestDestination(null, [], "any") { Square = square, SquareMap = map }
                    : Fail<QuestDestination>("\"destination\": \"square\" must be a square of the travel map as [column, row], e.g. [152, 410]");
            }
            var spot = value.ValueKind == JsonValueKind.Object && value.TryGetProperty("random", out var word) && word.ValueKind == JsonValueKind.String
                && word.GetString() == "spot";
            if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty("random", out var random) || random.ValueKind != JsonValueKind.Array && !spot
                || value.EnumerateObject().Any(p => p.Name is not ("random" or "distance")))
            {
                return Fail<QuestDestination>("\"destination\" must be { \"place\": \"city:N\" }, or { \"random\": [ kinds ], \"distance\": \"near\" }"
                    + $" with kinds of {kinds} and a distance of {distances}, or {{ \"random\": \"spot\", \"distance\": \"near\" }}, or {{ \"square\": [column, row] }}");
            }
            var words = spot ? [] : random.EnumerateArray().Select(k => k.ValueKind == JsonValueKind.String ? k.GetString()! : "").ToList();
            if (!spot && (words.Count == 0 || words.Distinct().Count() != words.Count || !words.All(QuestDestination.KindWords.Contains)))
            {
                return Fail<QuestDestination>($"\"destination\": \"random\" must be a list of kinds of places, each once: {kinds}");
            }
            var distance = "any";
            if (value.TryGetProperty("distance", out var far))
            {
                distance = far.ValueKind == JsonValueKind.String ? far.GetString()! : "";
                if (!QuestDestination.Bands.ContainsKey(distance))
                {
                    return Fail<QuestDestination>($"\"destination\": \"distance\" must be one of {distances}");
                }
            }
            return new QuestDestination(null, words, distance) { RandomSpot = spot };
        }

        // { "florins": [5, 10], "item": "item:58", "count": 1, "fame": 2, "reputation": [1, 3], "hidden": true }: any of them, one at least
        private QuestReward? ReadReward(JsonElement value)
        {
            const string where = "\"reward\"";
            if (value.ValueKind != JsonValueKind.Object || value.EnumerateObject().Any(p => p.Name is not ("florins" or "item" or "count" or "fame" or "reputation" or "hidden"))
                || !value.EnumerateObject().Any(p => p.Name is "florins" or "item" or "fame" or "reputation"))
            {
                return Fail<QuestReward>($"{where} must be an object of florins, item (with count), fame, reputation and hidden, with one of the first four at least");
            }
            var florins = ReadRange(value, "florins", QuestReward.MaxFlorins);
            var reputation = ReadRange(value, "reputation", QuestReward.MaxReputation);
            var fame = value.TryGetProperty("fame", out _) ? Whole(value, "fame", 0, 1, 5, where) : 0;
            var count = Whole(value, "count", 1, 1, MaxItemCount, where);
            int? item = null;
            var itemRead = true;
            if (value.TryGetProperty("item", out var i))
            {
                item = ReadId(i, "item", ItemCodes, $"{where}: \"item\"");
                itemRead = item is not null;
            }
            else if (value.TryGetProperty("count", out _))
            {
                return Fail<QuestReward>($"{where}: \"count\" goes with \"item\"");
            }
            var hidden = false;
            if (value.TryGetProperty("hidden", out var h))
            {
                if (h.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    return Fail<QuestReward>($"{where}: \"hidden\" must be true or false");
                }
                hidden = h.ValueKind == JsonValueKind.True;
            }
            return florins is null || reputation is null || fame is null || count is null || !itemRead ? null
                : new QuestReward(florins.Value, item, count.Value, fame.Value, reputation.Value, hidden);
        }

        // an amount of the reward, a whole number or [from, to]; (0, 0) when it is not there, null with the problem
        private (int From, int To)? ReadRange(JsonElement holder, string key, int most)
        {
            if (!holder.TryGetProperty(key, out var value))
            {
                return (0, 0);
            }
            var fromTo = value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().ToList() : [value, value];
            if (fromTo.Count == 2 && TryReadInt(fromTo[0], out var from) && TryReadInt(fromTo[1], out var to) && from >= 1 && from <= to && to <= most)
            {
                return (from, to);
            }
            Fail<QuestReward>($"\"reward\": \"{key}\" must be a whole number from 1 to {most}, or two of them, the smaller first: [5, 10]");
            return null;
        }

        /// <summary>A deadline, <c>{ "days": N }</c> or <c>{ "hours": N }</c>, at most a year: its hours, or null with the problem.</summary>
        private int? ReadDeadline(JsonElement time, string where)
        {
            long? count = OnlyKey(time) switch
            {
                "days" when TryReadInt(time.GetProperty("days"), out var days) => days * 24L,
                "hours" when TryReadInt(time.GetProperty("hours"), out var hours) => hours,
                _ => null,
            };
            return count is >= 1 and <= QuestDeclaration.MaxDeadlineHours ? (int)count
                : FailNumber($"{where} must be {{ \"days\": N }} (1 to 365) or {{ \"hours\": N }} (1 to {QuestDeclaration.MaxDeadlineHours})");
        }

        // the one key of an object with exactly one, else null
        private static string? OnlyKey(JsonElement value) =>
            value.ValueKind == JsonValueKind.Object && value.EnumerateObject().ToList() is [var only] ? only.Name : null;
    }
}
