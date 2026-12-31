using System.Text.Json;
using Darklands.Core.Characters;
using Darklands.Core.Rules;

namespace Darklands.Simulation.Mods;

/// <content>The reading of a mod's <c>companions</c>, and of the effects <c>joinParty</c> and <c>leaveParty</c> (docs/MODS.md "Companions").</content>
public sealed partial class ModFolder
{
    /// <summary>The people the mod declares in its <c>companions</c>, in the order written.</summary>
    public IReadOnlyList<ModCompanion> Companions { get; private init; } = [];

    /// <summary>The most people one mod may declare.</summary>
    public const int MaxCompanions = 32;

    private const string CompanionExample = "{ \"anna\": { \"name\": \"Anna of the Mill\", \"shortName\": \"Anna\", \"woman\": true } }";

    private static readonly string[] CompanionKeys = ["name", "shortName", "woman", "figure", "age", "attributes", "skills", "//"];

    /// <summary>
    /// The most each attribute of a companion may be, in the order of <see cref="Core.Characters.Attribute"/>: what the best of the game's own characters
    /// can have when he is made. The maker sells an attribute up to 40; every term of five years then adds the most any occupation gives, until age
    /// takes it back. Divine Favor, which everybody begins with, is 99.
    /// </summary>
    public static IReadOnlyList<int> MostOfAnAttribute { get; } = [43, 43, 43, 46, 57, 54, 99];

    /// <summary>The most a skill of a companion may be, as in the game.</summary>
    public const int MostOfASkill = 99;

    /// <summary>
    /// The mod's <c>companions</c>, by id: who may join the party, with the name, the figure and what differs from a hired member of the game. A problem line for
    /// each one that cannot be used.
    /// </summary>
    private static Dictionary<string, ModCompanion> ReadCompanions(JsonElement root, string id, List<string> problems)
    {
        var companions = new Dictionary<string, ModCompanion>(StringComparer.Ordinal);
        if (!root.TryGetProperty("companions", out var declared))
        {
            return companions;
        }
        if (declared.ValueKind != JsonValueKind.Object)
        {
            problems.Add($"{id}: \"companions\" in {ManifestName} must be an object, e.g. {CompanionExample}");
            return companions;
        }
        foreach (var one in declared.EnumerateObject().Where(p => p.Name != "//"))
        {
            var where = $"{id}: companion \"{one.Name}\"";
            if (!StateValue.IsName(one.Name))
            {
                problems.Add($"{where}: an id is a letter, then letters and digits, at most {StateValue.MaxNameLength}");
            }
            else if (companions.Keys.Any(k => string.Equals(k, one.Name, StringComparison.OrdinalIgnoreCase)))
            {
                problems.Add($"{where} is declared twice (ids differ in more than capitals)");
            }
            else if (companions.Count == MaxCompanions)
            {
                problems.Add($"{id}: a mod declares at most {MaxCompanions} companions");
                break;
            }
            else if (ReadCompanion(one.Value, where, problems) is { } who)
            {
                companions[one.Name] = new ModCompanion(id, one.Name, who);
            }
        }
        return companions;
    }

    // one companion, or null with the problem said
    private static Companion? ReadCompanion(JsonElement e, string where, List<string> problems)
    {
        Companion? No(string why)
        {
            problems.Add($"{where}{why}");
            return null;
        }
        if (e.ValueKind != JsonValueKind.Object)
        {
            return No($" must be an object, e.g. {CompanionExample}");
        }
        if (e.EnumerateObject().Select(p => p.Name).FirstOrDefault(n => !CompanionKeys.Contains(n)) is { } unknown)
        {
            return No($" knows name, shortName, woman, figure, age, attributes and skills, not \"{unknown}\"");
        }
        if (!e.TryGetProperty("name", out var n))
        {
            return No(" needs a \"name\"");
        }
        if (CompanionName(n, e.TryGetProperty("shortName", out var s) ? s : null, out var problem) is not { } named)
        {
            return No($": {problem}");
        }
        var woman = false;
        if (e.TryGetProperty("woman", out var w))
        {
            if (w.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                return No(": \"woman\" must be true or false");
            }
            woman = w.ValueKind == JsonValueKind.True;
        }
        var figure = woman ? Core.Rules.Companions.Woman : Core.Rules.Companions.Man;
        if (e.TryGetProperty("figure", out _) && (Text(e, "figure") is not { } wanted || !Core.Rules.Companions.Figures.Contains(figure = wanted)))
        {
            return No($": \"figure\" is one of the game's figures of a party member: \"{Core.Rules.Companions.Man}\" (a man), \"{Core.Rules.Companions.Woman}\" (a woman), "
                + $"\"{Core.Rules.Companions.Scholar}\" (a scholar) or \"{Core.Rules.Companions.Cleric}\" (a cleric)");
        }
        var age = Core.Rules.Companions.DefaultAge;
        if (e.TryGetProperty("age", out var a) && (!WholeNumber(a, out age) || age < Core.Rules.Companions.LeastAge || age > Core.Rules.Companions.MostAge))
        {
            return No($": \"age\" is a whole number of years from {Core.Rules.Companions.LeastAge} to {Core.Rules.Companions.MostAge}");
        }
        if (Abilities(e, "attributes", CardMeasure.AttributeOf, Enum.GetNames<Core.Characters.Attribute>(), 1, i => MostOfAnAttribute[i]) is not { } attributes
            || Abilities(e, "skills", CardMeasure.SkillOf, Enum.GetNames<Skill>(), 0, _ => MostOfASkill) is not { } skills)
        {
            return null;
        }
        return named with { IsFemale = woman, Figure = figure, Age = age, Attributes = attributes, Skills = skills };

        // { "Strength": 35, "Healing": 40 }: by the game's names, each within what a character of the game can have
        Dictionary<int, int>? Abilities(JsonElement holder, string key, Func<string, int?> find, string[] names, int least, Func<int, int> most)
        {
            var given = new Dictionary<int, int>();
            if (!holder.TryGetProperty(key, out var list))
            {
                return given;
            }
            if (list.ValueKind != JsonValueKind.Object)
            {
                No($": \"{key}\" is an object of the game's {key} and their values, e.g. {{ \"{names[1]}\": 30 }}");
                return null;
            }
            foreach (var ability in list.EnumerateObject())
            {
                if (find(ability.Name) is not { } index)
                {
                    No($": \"{key}\": \"{ability.Name}\" is none of the game's {key}: {string.Join(", ", names)}");
                    return null;
                }
                if (!WholeNumber(ability.Value, out var value) || value < least || value > most(index))
                {
                    No($": \"{ability.Name}\" is a whole number from {least} to {most(index)}: a companion can be as able as a character of the game can be made, not more");
                    return null;
                }
                given[index] = value;
            }
            return given;
        }
    }

    // a companion's two names; without a short one, the first letters of the full name
    private static Companion? CompanionName(JsonElement name, JsonElement? shortName, out string? problem)
    {
        if (Content.Records.NewItems.Words(name, Core.Rules.Companions.MaxName, out problem) is not { } full)
        {
            problem = $"the name {problem}";
            return null;
        }
        if (shortName is not { } given)
        {
            return new Companion(full, full[..Math.Min(full.Length, Core.Rules.Companions.MaxShortName)].TrimEnd());
        }
        if (Content.Records.NewItems.Words(given, Core.Rules.Companions.MaxShortName, out problem) is not { } brief)
        {
            problem = $"\"shortName\" {problem}";
            return null;
        }
        return new Companion(full, brief);
    }

    /// <summary>
    /// What is wrong over all the cards, once they are read: somebody is sent away whom no card lets join (a name written in two ways), and what the author should know:
    /// one who never joins or never leaves, a full party nobody thought of.
    /// </summary>
    private static void CheckCompanions(string id, SharedReading read, IReadOnlyList<DataCardDefinition> cards, List<string> problems, List<string> warnings)
    {
        var joined = read.Joined.Select(j => j.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var (who, where) in read.SentAway.Where(s => !joined.Contains(s.Who) && !read.Companions.ContainsKey(s.Who)))
        {
            problems.Add($"{where} is neither one of the mod's \"companions\" nor the full name of anybody its cards let join (an id, a full name, or true for all of them)");
        }
        foreach (var never in read.Companions.Keys.Where(c => !joined.Contains(c)))
        {
            warnings.Add($"{id}: companion \"{never}\" never joins: no card names it with \"joinParty\"");
        }
        if (read.AsksForCompanions && joined.Count == 0 && read.Companions.Count == 0)
        {
            warnings.Add($"{id}: a condition asks for a \"companion\", and no card lets anybody join (\"joinParty\")");
        }
        foreach (var stays in read.Joined.Where(j => j.ForHours is null).Select(j => j.Id).Distinct(StringComparer.Ordinal)
            .Where(who => !read.SentAwayAll && read.SentAway.All(s => s.Who != who)))
        {
            warnings.Add($"{id}: companion \"{stays}\" never leaves: \"joinParty\" says no \"for\", and no card has \"leaveParty\"");
        }
        // an id written wrong joins as somebody of that name
        foreach (var typed in joined.Where(j => read.Companions.Count > 0 && !read.Companions.ContainsKey(j) && StateValue.IsName(j)))
        {
            warnings.Add($"{id}: \"{typed}\" joins the party as somebody of that name: it is none of the mod's \"companions\" ({string.Join(", ", read.Companions.Keys)})");
        }
        foreach (var card in cards)
        {
            static bool Joins(CardEffects effects) => effects.Actions.Any(a => a is CardAction.JoinParty);
            foreach (var page in card.Pages.Where(p => p.IfNoRoom is null && (Joins(p.Effects) ? p.Options.Count == 0 || p.Options.Any(o => o.IfNoRoom is null)
                : p.Options.Any(o => Joins(o.Effects) && o.IfNoRoom is null))))
            {
                warnings.Add($"{id}: card {card.Number}: page \"{page.Id}\": somebody joins the party, and nothing says where the page leads when all five places are taken: "
                    + "give it an \"ifNoRoom\"");
            }
        }
    }

    /// <summary>
    /// What the readers of one mod share: the people its cards may let join, and what the cards said about them, to be looked over once all are read;
    /// the words an older program does not know; notes for the author.
    /// </summary>
    private sealed class SharedReading
    {
        /// <summary>The mod's <c>companions</c>, by id.</summary>
        public IReadOnlyDictionary<string, ModCompanion> Companions { get; init; } = new Dictionary<string, ModCompanion>();

        /// <summary>The lands and the places on maps the cards may name.</summary>
        public LandWords? Lands { get; init; }

        /// <summary>Whom the cards let join, by id or full name, and for how long.</summary>
        public List<(string Id, int? ForHours)> Joined { get; } = [];

        /// <summary>Whom the cards send away by name, and where they say so.</summary>
        public List<(string Who, string Where)> SentAway { get; } = [];

        /// <summary>Whether a card sends everybody away.</summary>
        public bool SentAwayAll { get; set; }

        /// <summary>Whether a condition asks for a companion.</summary>
        public bool AsksForCompanions { get; set; }

        /// <summary>The words used that the program knows from <see cref="ModOrder.FirstSpec1Release"/> on (<see cref="CheckEngine"/>).</summary>
        public SortedSet<string> NewWords { get; } = new(StringComparer.Ordinal);

        /// <summary>What the author should know, one line each.</summary>
        public List<string> Notes { get; } = [];
    }

    /// <summary>
    /// The mod says which program it is made for (<c>engine</c>). One that uses words an older program does not know should not let that program try: it
    /// would refuse the mod for a mistake that is none, instead of saying that it is too old.
    /// </summary>
    private static void CheckEngine(string id, ModInfo info, SharedReading read, List<string> warnings)
    {
        string[] older = ["0.9.0", "1.0.0", "1.1.0", "1.2.0", "1.2.9", "1.3.0-0", "1.3.0-rc1", "1.3.0-rc2"];
        if (info.Spec > 0 && read.NewWords.Count > 0 && older.Any(v => info.Engine.Holds(Content.SemanticVersion.Parse(v))))
        {
            warnings.Add($"{id}: \"engine\" is \"{info.Engine}\", which lets older programs try the mod; they do not know {string.Join(", ", read.NewWords)}: "
                + $"write \">={ModOrder.FirstSpec1Release} <2.0.0\"");
        }
    }

    private sealed partial class CardReader
    {
        /// <summary>What this mod's readers share.</summary>
        public SharedReading Shared { get; init; } = new();

        // whom a condition may ask for
        private CompanionNames Companions => new(mod, Shared.Companions.Keys.ToList());

        /// <summary><c>joinParty</c>, with <c>shortName</c> and <c>for</c>: a companion of the mod by the id, or somebody by the full name.</summary>
        private CardAction? ReadJoinParty(JsonElement effects, JsonElement value, string where, string at)
        {
            Shared.NewWords.Add("joinParty");
            int? hours = null;
            if (effects.TryGetProperty("for", out var time) && (hours = ReadDeadline(time, $"{where}: \"for\"")) is null)
            {
                return null;
            }
            if (value.ValueKind == JsonValueKind.String && Shared.Companions.TryGetValue(value.GetString()!, out var declared))
            {
                if (effects.TryGetProperty("shortName", out _))
                {
                    return Fail<CardAction>($"{where}: \"shortName\" goes with a full name; the companion \"{declared.Id}\" has it in the mod's \"companions\"");
                }
                Shared.Joined.Add((declared.Id, hours));
                return new CardAction.JoinParty(declared, hours);
            }
            if (CompanionName(value, effects.TryGetProperty("shortName", out var s) ? s : null, out var problem) is not { } named)
            {
                return Fail<CardAction>($"{at} is the id of one of the mod's \"companions\", or somebody's full name: {problem}");
            }
            Shared.Joined.Add((named.Name, hours));
            return new CardAction.JoinParty(new ModCompanion(mod, named.Name, named), hours);
        }

        /// <summary><c>leaveParty</c>, with <c>quietly</c>: a companion of the mod by the id or the full name, or everybody its cards let join (true).</summary>
        private CardAction? ReadLeaveParty(JsonElement effects, JsonElement value, string where, string at)
        {
            Shared.NewWords.Add("leaveParty");
            var quietly = false;
            if (effects.TryGetProperty("quietly", out var q))
            {
                if (q.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    return Fail<CardAction>($"{where}: \"quietly\" must be true or false");
                }
                quietly = q.ValueKind == JsonValueKind.True;
            }
            if (value.ValueKind == JsonValueKind.True)
            {
                Shared.SentAwayAll = true;
                return new CardAction.LeaveParty(mod, null, quietly);
            }
            if (value.ValueKind != JsonValueKind.String || value.GetString() is not { Length: > 0 } who)
            {
                return Fail<CardAction>($"{at} is one of the mod's companions by the id or the full name, or true: everybody the mod's cards let join");
            }
            Shared.SentAway.Add((who, $"{_where}: {at}: \"{who}\""));
            return new CardAction.LeaveParty(mod, who, quietly);
        }
    }
}
