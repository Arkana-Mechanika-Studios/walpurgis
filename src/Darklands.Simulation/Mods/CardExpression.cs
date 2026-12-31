using System.Globalization;
using System.Text.RegularExpressions;
using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Rules;

namespace Darklands.Simulation.Mods;

/// <summary>
/// A mod card's small expression (docs/MODS.md "Expressions"): whole numbers and yes/no values, <c>+ - * / %</c>, comparisons,
/// <c>and or not</c>, and a fixed list of names that read the party and the world through the game's own rules
/// (<see cref="MemberRules"/>, <see cref="PartyQueries"/>, <see cref="Inventory"/>, <see cref="Saints"/>, <see cref="LocationRules"/>).
/// It also reads the mod's own declared state (<c>state.name</c>, <see cref="StateValue"/>), where its quests stand
/// (<c>quest.id.active</c>, <see cref="QuestDeclaration"/>) and a few of the game's place values,
/// read-only. It is parsed and type-checked when the mod loads (<see cref="Parse"/>), so a card never meets a wrong name in play.
/// </summary>
/// <remarks>
/// New code (a mod card, no original). An expression has no loops, no assignment and no random numbers: evaluating it draws nothing
/// and changes nothing the game saves or shows, so the Shift hint and the Workshop may evaluate it freely. (The party queries leave
/// their finding in <see cref="Party.Last"/>, the scratch every game query overwrites; it is not saved.) Numbers are 32-bit; a
/// division or remainder by 0 gives 0.
/// </remarks>
public sealed partial class CardExpression
{
    /// <summary>The longest expression text.</summary>
    public const int MaxLength = 200;

    /// <summary>The most parts (numbers, names, operators, calls) an expression may have.</summary>
    public const int MaxNodes = 64;

    private readonly Node _root;

    private CardExpression(string text, Node root, bool usesChosen, bool readsTheGame, IReadOnlyList<StateValue> readsState,
        IReadOnlyList<QuestDeclaration> readsQuests)
    {
        Text = text;
        _root = root;
        UsesChosen = usesChosen;
        IsConstant = !readsTheGame;
        ReadsState = readsState;
        ReadsQuests = readsQuests;
    }

    /// <summary>The mod's declared values it reads (<c>state.name</c>), each once: what the Workshop's Check lists as tested.</summary>
    public IReadOnlyList<StateValue> ReadsState { get; }

    /// <summary>The mod's quests it reads (<c>quest.id.active</c> …), each once (release 1.3 V6).</summary>
    public IReadOnlyList<QuestDeclaration> ReadsQuests { get; }

    /// <summary>The expression as the mod wrote it.</summary>
    public string Text { get; }

    /// <summary>Whether it gives a yes/no value (an <c>if</c>) rather than a number (a chance).</summary>
    public bool IsCondition => _root.Type == ValueType.Bool;

    /// <summary>Whether it reads <c>chosen</c> (the card must pick a member with <c>best</c> or <c>worst</c> somewhere).</summary>
    public bool UsesChosen { get; }

    /// <summary>Whether it reads nothing of the game (numbers only): its value is the same everywhere, <see cref="ConstantValue"/>.</summary>
    public bool IsConstant { get; }

    /// <summary>The value of a <see cref="IsConstant"/> expression (needs no game).</summary>
    public int ConstantValue => IsConstant ? _root.Evaluate(null!) : throw new InvalidOperationException("the expression reads the game");

    /// <summary>Whether it asks who has joined the party (<c>companion</c>).</summary>
    public bool AsksForCompanions { get; private init; }

    /// <summary>Whether it asks in which land the party is (<c>world</c>).</summary>
    public bool AsksForTheLand { get; private init; }

    /// <summary>Whether it names a land or a place on a map.</summary>
    public bool NamesALand { get; private init; }

    /// <summary>
    /// Whether it asks for the game's own lands and so cannot hold on a map: <c>world(home)</c>, alone or with more that must hold too
    /// (<c>and</c>). For the mod check: an expression with <c>or</c> or <c>not</c> is taken as one that may.
    /// </summary>
    public bool NeedsHome => AsksForTheLand && NeedHome().IsMatch(Text) && !MayHoldAnyway().IsMatch(Text);

    /// <summary>Whether it asks for a map and nothing else, so that it only fails in another land: <c>world(northland)</c>.</summary>
    public bool OnlyAsksForAMap => AsksForTheLand && !NeedHome().IsMatch(Text) && OnlyALand().IsMatch(Text);

    /// <summary>
    /// What it says wherever the party is in no place, or null when that depends on more than the place: <c>inCity</c> is no there,
    /// <c>not inCity</c> yes, <c>inCity and fame > 5</c> no, <c>inCity or fame > 5</c> one or the other. For the mod check, which needs no
    /// game.
    /// </summary>
    public bool? HoldsInTheOpenCountry => _root.InTheOpenCountry is { } value ? value != 0 : null;

    [GeneratedRegex(@"\bworld\s*\(\s*home\s*\)")]
    private static partial Regex NeedHome();

    [GeneratedRegex(@"\b(or|not)\b")]
    private static partial Regex MayHoldAnyway();

    [GeneratedRegex(@"^\s*world\s*\([^()]*\)\s*$")]
    private static partial Regex OnlyALand();

    /// <summary>The number it gives now (a condition gives 1 or 0).</summary>
    public int Number(CardContext c) => _root.Evaluate(c);

    /// <summary>Whether a condition holds now (a number holds when it is not 0).</summary>
    public bool Holds(CardContext c) => _root.Evaluate(c) != 0;

    public override string ToString() => Text;

    /// <summary>
    /// Parses and type-checks <paramref name="text"/>, which must give a number (<paramref name="condition"/> false) or a yes/no
    /// value (true). Null with <paramref name="problem"/> (naming the column, from 1) when it cannot be used.
    /// </summary>
    /// <param name="state">The values the mod declared, by name (<c>state.name</c> reads them); null or empty: none.</param>
    /// <param name="quests">The quests the mod declared, by id (<c>quest.id.active</c> reads them); null or empty: none.</param>
    /// <param name="newPlace">The number of a mod's new place by its id (docs/MODS.md "New places"), or null when no played mod adds it.</param>
    /// <param name="companions">The people the mod declares (<c>companion(anna)</c> asks for them, <c>companion</c> for anybody); null: no mod asks.</param>
    /// <param name="lands">The maps the mod may name (<c>world(northland)</c>, <c>at(northland:isle)</c>); null: none.</param>
    public static CardExpression? Parse(string text, bool condition, out string? problem, IReadOnlyDictionary<string, StateValue>? state = null,
        IReadOnlyDictionary<string, QuestDeclaration>? quests = null, Func<string, int?>? newPlace = null, CompanionNames? companions = null,
        LandWords? lands = null)
    {
        problem = null;
        if (text.Length > MaxLength)
        {
            problem = $"an expression has at most {MaxLength} characters";
            return null;
        }
        try
        {
            var parser = new Parser(text, state ?? new Dictionary<string, StateValue>(), quests ?? new Dictionary<string, QuestDeclaration>(), newPlace, companions, lands);
            var root = parser.Whole();
            var wanted = condition ? ValueType.Bool : ValueType.Int;
            if (root.Type != wanted)
            {
                throw new ExpressionException(1, condition
                    ? "this must say yes or no, e.g. \"skill(leader, Religion) >= 30\""
                    : "this must give a number, e.g. \"skill(chosen, Religion) + 15\"");
            }
            return new CardExpression(text, root, parser.UsesChosen, parser.ReadsTheGame, parser.StateRead, parser.QuestsRead)
            {
                AsksForCompanions = parser.AsksForCompanions, AsksForTheLand = parser.AsksForTheLand, NamesALand = parser.NamesALand,
            };
        }
        catch (ExpressionException e)
        {
            problem = $"at column {e.Column}: {e.Message}";
            return null;
        }
    }

    // ---- the parts of an expression ------------------------------------------------------------------------------------------

    private enum ValueType
    {
        Int,
        Bool,
    }

    private sealed class ExpressionException(int column, string message) : Exception(message)
    {
        public int Column { get; } = column;
    }

    /// <summary>A part of a parsed expression: its type, fixed when parsed, and its value now.</summary>
    private abstract class Node(ValueType type)
    {
        public ValueType Type { get; } = type;

        public abstract int Evaluate(CardContext c);

        /// <summary>
        /// Its value wherever the party is in no place, or null when that is not always the same (<see cref="HoldsInTheOpenCountry"/>).
        /// </summary>
        public abstract int? InTheOpenCountry { get; }
    }

    private sealed class Constant(int value) : Node(ValueType.Int)
    {
        public override int Evaluate(CardContext c) => value;

        public override int? InTheOpenCountry => value;
    }

    /// <summary>
    /// A value computed from the game (a name or a call): the reader is chosen when parsed. <paramref name="inTheOpenCountry"/> is the value
    /// of one that asks for the place, where there is none.
    /// </summary>
    private sealed class Reader(ValueType type, Func<CardContext, int> read, int? inTheOpenCountry) : Node(type)
    {
        public override int Evaluate(CardContext c) => read(c);

        public override int? InTheOpenCountry => inTheOpenCountry;
    }

    private sealed class Negate(Node operand) : Node(ValueType.Int)
    {
        public override int Evaluate(CardContext c) => unchecked(-operand.Evaluate(c));

        public override int? InTheOpenCountry => unchecked(-operand.InTheOpenCountry);
    }

    private sealed class Not(Node operand) : Node(ValueType.Bool)
    {
        public override int Evaluate(CardContext c) => operand.Evaluate(c) == 0 ? 1 : 0;

        public override int? InTheOpenCountry => operand.InTheOpenCountry is { } value ? value == 0 ? 1 : 0 : null;
    }

    private sealed class Binary(string op, Node left, Node right, ValueType type) : Node(type)
    {
        public override int Evaluate(CardContext c)
        {
            // and / or ask the right side only when it can change the answer
            if (op == "and")
            {
                return left.Evaluate(c) != 0 && right.Evaluate(c) != 0 ? 1 : 0;
            }
            if (op == "or")
            {
                return left.Evaluate(c) != 0 || right.Evaluate(c) != 0 ? 1 : 0;
            }
            return Of(left.Evaluate(c), right.Evaluate(c));
        }

        /// <summary>One side can settle an <c>and</c> (no) or an <c>or</c> (yes) whatever the other says; all else needs both.</summary>
        public override int? InTheOpenCountry
        {
            get
            {
                var (a, b) = (left.InTheOpenCountry, right.InTheOpenCountry);
                return op switch
                {
                    "and" when a == 0 || b == 0 => 0,
                    "or" when a is not (null or 0) || b is not (null or 0) => 1,
                    _ when a is null || b is null => null,
                    "and" => 1,
                    "or" => 0,
                    _ => Of(a.Value, b.Value),
                };
            }
        }

        // a sum, a product or a comparison of two numbers
        private int Of(int a, int b) =>
            unchecked(op switch
            {
                "+" => a + b,
                "-" => a - b,
                "*" => a * b,
                "/" => b == 0 || a == int.MinValue && b == -1 ? 0 : a / b,
                "%" => b == 0 || b == -1 ? 0 : a % b,
                "<" => a < b ? 1 : 0,
                "<=" => a <= b ? 1 : 0,
                ">" => a > b ? 1 : 0,
                ">=" => a >= b ? 1 : 0,
                "==" => a == b ? 1 : 0,
                _ => a != b ? 1 : 0,
            });
    }

    // ---- the parser ----------------------------------------------------------------------------------------------------------

    /// <summary>
    /// A recursive-descent parser of the grammar in docs/MODS.md "Expressions" (or, and, not, a comparison, sums, products, a
    /// minus sign, then a number, a name, a call or brackets). Each part is checked for its type as it is read.
    /// </summary>
    private sealed class Parser(string text, IReadOnlyDictionary<string, StateValue> state, IReadOnlyDictionary<string, QuestDeclaration> quests,
        Func<string, int?>? newPlace, CompanionNames? companions, LandWords? lands)
    {
        private int _at;
        private int _nodes;

        public bool UsesChosen { get; private set; }

        /// <summary>Whether <c>companion</c> was met.</summary>
        public bool AsksForCompanions { get; private set; }

        /// <summary>Whether <c>world</c> was met.</summary>
        public bool AsksForTheLand { get; private set; }

        /// <summary>Whether a land or a place on a map was named.</summary>
        public bool NamesALand { get; private set; }

        /// <summary>Whether a name or a call reading the game was met (else the expression is numbers only).</summary>
        public bool ReadsTheGame { get; private set; }

        public Node Whole()
        {
            var node = Or();
            Skip();
            if (_at < text.Length)
            {
                throw Error($"\"{text[_at]}\" is not expected here");
            }
            return node;
        }

        private Node Or()
        {
            var node = And();
            while (Word("or"))
            {
                node = Logical("or", node, And());
            }
            return node;
        }

        private Node And()
        {
            var node = NotPart();
            while (Word("and"))
            {
                node = Logical("and", node, NotPart());
            }
            return node;
        }

        private Node NotPart()
        {
            var column = Column;
            if (Word("not"))
            {
                var operand = NotPart();
                Expect(operand, ValueType.Bool, column, "\"not\" goes before a yes/no value");
                return Count(new Not(operand));
            }
            return Comparison();
        }

        private Node Comparison()
        {
            var left = Sum();
            foreach (var op in new[] { "<=", ">=", "==", "!=", "<", ">" })
            {
                var column = Column;
                if (Symbol(op))
                {
                    var right = Sum();
                    Expect(left, ValueType.Int, column, $"\"{op}\" compares two numbers");
                    Expect(right, ValueType.Int, column, $"\"{op}\" compares two numbers");
                    return Count(new Binary(op, left, right, ValueType.Bool));
                }
            }
            return left;
        }

        private Node Sum()
        {
            var node = Product();
            while (true)
            {
                var column = Column;
                var op = Symbol("+") ? "+" : Symbol("-") ? "-" : null;
                if (op is null)
                {
                    return node;
                }
                node = Arithmetic(op, node, Product(), column);
            }
        }

        private Node Product()
        {
            var node = Unary();
            while (true)
            {
                var column = Column;
                var op = Symbol("*") ? "*" : Symbol("/") ? "/" : Symbol("%") ? "%" : null;
                if (op is null)
                {
                    return node;
                }
                node = Arithmetic(op, node, Unary(), column);
            }
        }

        private Node Unary()
        {
            var column = Column;
            if (Symbol("-"))
            {
                var operand = Unary();
                Expect(operand, ValueType.Int, column, "\"-\" goes before a number");
                return Count(new Negate(operand));
            }
            return Atom();
        }

        private Node Atom()
        {
            Skip();
            var column = Column;
            if (_at >= text.Length)
            {
                throw Error("the expression ends too soon");
            }
            if (Symbol("("))
            {
                var inner = Or();
                if (!Symbol(")"))
                {
                    throw Error("a \")\" is missing", column);
                }
                return inner;
            }
            if (char.IsAsciiDigit(text[_at]))
            {
                var start = _at;
                while (_at < text.Length && char.IsAsciiDigit(text[_at]))
                {
                    _at++;
                }
                if (!int.TryParse(text.AsSpan(start, _at - start), NumberStyles.None, CultureInfo.InvariantCulture, out var value))
                {
                    throw Error("a number is at most 2147483647", column);
                }
                return Count(new Constant(value));
            }
            var name = Name() ?? throw Error($"\"{text[_at]}\" is not expected here", column);
            if (name == "state" && _at < text.Length && text[_at] == '.')
            {
                _at++;
                return Count(StateValueRead(column));
            }
            if (name == "quest" && _at < text.Length && text[_at] == '.')
            {
                _at++;
                return Count(QuestRead(column));
            }
            if (Symbol("("))
            {
                return Count(Call(name, column));
            }
            return Count(NameValue(name, column));
        }

        // ---- the mod's own state ---------------------------------------------------------------------------------------------

        private readonly List<StateValue> _stateRead = [];

        /// <summary>The declared values read so far, each once.</summary>
        public IReadOnlyList<StateValue> StateRead => _stateRead;

        /// <summary>
        /// <c>state.name</c>: a value the mod declared (a flag gives yes/no, a counter or a date a number). A value per place reads
        /// here (on the road, the nearest city), or the place in brackets: <c>state.blessed(city:41)</c>.
        /// </summary>
        private Reader StateValueRead(int column)
        {
            var name = Name();
            if (name is null || !state.TryGetValue(name, out var value))
            {
                throw Error(state.Count == 0
                    ? "\"state.\" reads a value the mod declares in its \"state\", and this mod declares none"
                    : $"\"state.{name}\" is not declared in the mod's \"state\" ({string.Join(", ", state.Keys)})", column);
            }
            CardPlace? at = null;
            if (Symbol("("))
            {
                if (!value.PerPlace)
                {
                    throw Error($"\"state.{name}\" is one value for the whole game: it takes no place", column);
                }
                at = Place();
                if (!Symbol(")"))
                {
                    throw Error("a \")\" is missing", column);
                }
            }
            if (!_stateRead.Contains(value))
            {
                _stateRead.Add(value);
            }
            return value.Kind == StateKind.Flag ? Bool(c => value.Read(c, at) != 0) : Int(c => value.Read(c, at));
        }

        // ---- the mod's quests (release 1.3 V6) -------------------------------------------------------------------------------

        private readonly List<QuestDeclaration> _questsRead = [];

        /// <summary>The quests read so far, each once.</summary>
        public IReadOnlyList<QuestDeclaration> QuestsRead => _questsRead;

        /// <summary>The words after <c>quest.id.</c>: where the quest stands (yes/no), or the days left before its deadline (a number).</summary>
        private static readonly string[] QuestWords = ["started", "active", "done", "failed", "expired", "daysLeft", "atDestination", "atGiver"];

        /// <summary>
        /// <c>quest.id.word</c>: where a quest the mod declared stands. <c>started</c> (it was started, whatever came after),
        /// <c>active</c>, <c>done</c>, <c>failed</c> and <c>expired</c> say yes or no; <c>daysLeft</c> is the days before its deadline
        /// while it is active (0 otherwise); <c>atDestination</c> and <c>atGiver</c> say whether the party is in the place the quest leads
        /// to, or was given in (in it, not on the road near it).
        /// </summary>
        private Reader QuestRead(int column)
        {
            var id = Name();
            if (id is null || !quests.TryGetValue(id, out var quest))
            {
                throw Error(quests.Count == 0
                    ? "\"quest.\" reads a quest the mod declares in its \"quests\", and this mod declares none"
                    : $"\"quest.{id}\" is not declared in the mod's \"quests\" ({string.Join(", ", quests.Keys)})", column);
            }
            var word = Symbol(".") ? Name() : null;
            if (!_questsRead.Contains(quest))
            {
                _questsRead.Add(quest);
            }
            return word switch
            {
                "started" => Bool(c => quest.Status(c) != QuestStatus.NotStarted),
                "active" => Bool(c => quest.Status(c) == QuestStatus.Active),
                "done" => Bool(c => quest.Status(c) == QuestStatus.Done),
                "failed" => Bool(c => quest.Status(c) == QuestStatus.Failed),
                "expired" => Bool(c => quest.Status(c) == QuestStatus.Expired),
                "daysLeft" => Int(quest.DaysLeft),
                "atDestination" => quest.Destination is null
                    ? throw Error($"\"quest.{id}.atDestination\" needs a \"destination\" in the quest \"{id}\"", column)
                    : Bool(c => QuestDetails.AtDestination(c.State, quest.Progress(c)), inTheOpenCountry: 0),
                "atGiver" => !quest.HasDetails
                    ? throw Error($"\"quest.{id}.atGiver\" needs a \"giver\", a \"destination\" or a \"reward\" in the quest \"{id}\": only then is the place remembered", column)
                    : Bool(c => QuestDetails.AtGiver(c.State, quest.Progress(c)), inTheOpenCountry: 0),
                _ => throw Error($"\"quest.{id}\" is followed by a dot and one of {string.Join(", ", QuestWords)}, e.g. quest.{id}.active", column),
            };
        }

        // ---- names and calls -------------------------------------------------------------------------------------------------

        /// <summary>A name standing alone: the party's and the world's values.</summary>
        private Reader NameValue(string name, int column) => name switch
        {
            "size" => Int(c => PartyQueries.PresentCount(c.State)),
            "fame" => Int(c => c.State.Party.Fame),
            "money" => Int(c => (int)Math.Min(int.MaxValue, c.State.Party.Purse.TotalPfennigs)),
            "hour" => Int(c => c.State.Date.Hour),
            "day" => Int(c => c.State.Date.Day),
            "month" => Int(c => c.State.Date.Month),
            "year" => Int(c => c.State.Date.Year),
            "night" => Bool(c => !c.IsDaylight),
            "difficulty" => Int(c => (int)c.State.Difficulty),
            "reputation" => Int(c => LocationRules.Reputation(c.State, CardPlace.Here.Location(c))),
            "standingBand" => Int(c => LocationRules.Query(c.State, CardPlace.Here.Location(c), PlaceQuery.StandingBand)),
            "today" => Int(c => ModStates.DayNumber(c.State.Date)),
            // the party's lore level, 1..10, as the game's cards size their bands with it (party-lore-rating; release 1.3 V5)
            "lore" => Int(c => c.PartyLoreLevel()),
            // the game's own place values, read-only (the user's choice, 2026-12-12): only in a city, else 0 or no
            "inCity" => Bool(c => c.State.InCity, inTheOpenCountry: 0),
            "citySize" => Int(c => c.State.InCity ? LocationRules.Query(c.State, c.State.CurrentLocation, PlaceQuery.CitySize) : 0, inTheOpenCountry: 0),
            "festival" => Bool(c => c.State.InCity && LocationRules.Query(c.State, c.State.CurrentLocation, PlaceQuery.Festival) != 0, inTheOpenCountry: 0),
            // anybody a card of the mod let join is alive and with the party (docs/MODS.md "Companions")
            "companion" => CompanionHere(null, column),
            "true" => Bool(_ => true, inTheOpenCountry: 1),
            "false" => Bool(_ => false, inTheOpenCountry: 0),
            "state" => throw Error("\"state\" is followed by a dot and a declared name, e.g. state.visits", column),
            "quest" => throw Error("\"quest\" is followed by a dot, a declared quest and what to read, e.g. quest.pilgrimage.active", column),
            _ when Functions.Contains(name) => throw Error($"\"{name}\" needs its values in brackets, e.g. {Example(name)}", column),
            _ => throw Error($"\"{name}\" is not a name an expression knows ({string.Join(", ", Names)}, or one of {string.Join(", ", Functions)})", column),
        };

        private static readonly string[] Names =
        [
            "size", "fame", "money", "hour", "day", "month", "year", "night", "difficulty", "reputation", "standingBand", "today", "lore",
            "inCity", "citySize", "festival", "companion", "true", "false", "state.<name>", "quest.<id>.<active|done|...>",
        ];

        private static readonly string[] Functions =
        [
            "skill", "attr", "attrMax", "able", "female", "has", "count", "knows",
            "maxSkill", "minSkill", "avgSkill", "maxAttr", "minAttr", "avgAttr",
            "reputation", "standingBand", "at", "world", "hasBuilding", "companion", "min", "max", "clamp", "abs",
        ];

        /// <summary>The <c>place-query</c> codes an expression reads (<see cref="LocationRules.Query"/>, the original's numbering).</summary>
        private static class PlaceQuery
        {
            public const int StandingBand = 1;
            public const int CitySize = 2;
            public const int Festival = 35;
        }

        /// <summary>
        /// The buildings <c>hasBuilding(...)</c> names, with the game's <c>place-query</c> code of each (the city's building bits,
        /// <see cref="Core.World.CityContents"/>; the two bits whose meaning is not known are left out).
        /// </summary>
        private static readonly Dictionary<string, int> Buildings = new(StringComparer.Ordinal)
        {
            ["Fortress"] = 15,
            ["Docks"] = 18,
            ["Slums"] = 20,
            ["Mint"] = 23,
            ["TownHall"] = 24,
            ["Barracks"] = 26,
            ["University"] = 27,
            ["Monastery"] = 28,
            ["Cathedral"] = 29,
            ["Pawnshop"] = 31,
        };

        private string Example(string name) => name switch
        {
            "skill" => "skill(leader, Religion)",
            "attr" or "attrMax" => $"{name}(chosen, Strength)",
            "able" or "female" => $"{name}(chosen)",
            "has" or "count" => $"{name}(anyone, item:58)",
            "knows" => "knows(leader, saint:22)",
            "maxSkill" or "minSkill" or "avgSkill" => $"{name}(Religion)",
            "maxAttr" or "minAttr" or "avgAttr" => $"{name}(Agility)",
            "reputation" => "reputation(city:3)",
            "standingBand" => "standingBand(city:3)",
            "at" => "at(city:3)",
            "hasBuilding" => "hasBuilding(Cathedral)",
            "companion" => companions?.Ids.Count > 0 ? $"companion({companions.Ids[0]})" : "companion(anna)",
            "clamp" => "clamp(1, 99, skill(leader, Healing))",
            "abs" => "abs(reputation)",
            _ => $"{name}(fame, 10)",
        };

        /// <summary>A call: one of <see cref="Functions"/>, its arguments read by kind.</summary>
        private Reader Call(string name, int column)
        {
            Reader result;
            switch (name)
            {
                case "skill":
                {
                    var (who, skill) = (Member(), Comma(SkillName));
                    result = Int(c => who.Pick(c) is { } m ? MemberRules.Skill(c.State, m, skill) : 0);
                    break;
                }
                case "attr":
                case "attrMax":
                {
                    var (who, attribute) = (Member(), Comma(AttributeName));
                    result = name == "attr"
                        ? Int(c => who.Pick(c) is { } m ? MemberRules.Attribute(c.State, m, attribute) : 0)
                        : Int(c => who.Pick(c) is { } m ? MemberRules.AttributeMaximum(c.State, m, attribute) : 0);
                    break;
                }
                case "able":
                {
                    var who = Member();
                    result = Bool(c => who.Pick(c) is { } m && c.State.Party.Slots[m].Status == CharacterStatus.Able);
                    break;
                }
                case "female":
                {
                    var who = Member();
                    result = Bool(c => who.Pick(c) is { } m && c.State.Party.Slots[m].IsFemale);
                    break;
                }
                case "has":
                case "count":
                {
                    var who = Member(allowAnyone: true);
                    var code = Comma(() => Id("item", ModFolder.ItemCodes));
                    int Carried(CardContext c) => who.Members(c).Select(m => Inventory.Count(c.State, m, code)).DefaultIfEmpty(0).Max();
                    result = name == "has" ? Bool(c => Carried(c) > 0) : Int(Carried);
                    break;
                }
                case "knows":
                {
                    var who = Member(allowAnyone: true);
                    var saint = Comma(() => Id("saint", ModFolder.SaintCount));
                    result = Bool(c => who.Members(c).Any(m => Saints.Knows(c.State, m, saint)));
                    break;
                }
                case "maxSkill":
                case "minSkill":
                case "avgSkill":
                {
                    var skill = SkillName();
                    result = name switch
                    {
                        "maxSkill" => Int(c => PartyQueries.MaxSkill(c.State, skill)),
                        "minSkill" => Int(c => NobodyAble(c) ? 0 : PartyQueries.MinSkill(c.State, skill)),
                        _ => Int(c => PartyQueries.AverageSkill(c.State, skill)),
                    };
                    break;
                }
                case "maxAttr":
                case "minAttr":
                case "avgAttr":
                {
                    var attribute = AttributeName();
                    result = name switch
                    {
                        "maxAttr" => Int(c => PartyQueries.MaxAttribute(c.State, attribute)),
                        "minAttr" => Int(c => NobodyAble(c) ? 0 : PartyQueries.MinAttribute(c.State, attribute)),
                        _ => Int(c => PartyQueries.AverageAttribute(c.State, attribute)),
                    };
                    break;
                }
                case "reputation":
                {
                    var place = Place();
                    result = Int(c => place.IsElsewhere(c) ? place.InItsLand.Reputation(c.State) : LocationRules.Reputation(c.State, place.Location(c)));
                    break;
                }
                case "standingBand":
                {
                    var place = Place();
                    result = Int(c => place.IsElsewhere(c) ? LocationRules.ReputationBand(place.InItsLand.Reputation(c.State))
                        : LocationRules.Query(c.State, place.Location(c), PlaceQuery.StandingBand));
                    break;
                }
                case "at":
                {
                    // whether "here" (what $PlaceName, reputation and a value per place read) is that place: the city, village or
                    // other place the party is in, and on the road the nearest city
                    // (for the mod check a no in the open country: on the road near that place a card may mean to lead the party in)
                    var place = Place();
                    result = Bool(c => !place.IsElsewhere(c) && place.Location(c) == CardPlace.Here.Location(c), inTheOpenCountry: 0);
                    break;
                }
                case "world":
                {
                    // the land the party is in: "home", or a mod's map
                    var at = Column;
                    var word = NameWithColons();
                    string? problem = "a land is needed here: home, or a map of the mod";
                    var land = word.Length > 0 ? (lands ?? LandWords.None("")).MapNamed(word, out problem) : null;
                    if (problem is not null)
                    {
                        throw Error(problem, at);
                    }
                    (AsksForTheLand, NamesALand) = (true, true);
                    result = Bool(c => c.State.Data?.Map?.FullName == land);
                    break;
                }
                case "hasBuilding":
                {
                    var at = Column;
                    var building = Name();
                    if (building is null || !Buildings.TryGetValue(building, out var code))
                    {
                        throw Error($"one of the buildings is needed here: {string.Join(", ", Buildings.Keys)}", at);
                    }
                    // the city the party is in; elsewhere no building (the game's city record is then another city's)
                    result = Bool(c => c.State.InCity && LocationRules.Query(c.State, c.State.CurrentLocation, code) != 0, inTheOpenCountry: 0);
                    break;
                }
                case "companion":
                {
                    var at = Column;
                    var who = Name();
                    if (who is null || companions?.Ids.Contains(who) != true)
                    {
                        throw Error(companions?.Ids.Count > 0 ? $"one of the mod's \"companions\" is needed here: {string.Join(", ", companions.Ids)}"
                            : "\"companion(...)\" asks for one of the mod's \"companions\", and this mod declares none; \"companion\" alone asks for anybody its cards let join", at);
                    }
                    result = CompanionHere(who, column);
                    break;
                }
                case "abs":
                {
                    var v = Number();
                    static int Size(int value) => (int)Math.Min(Math.Abs((long)value), int.MaxValue);
                    result = Int(c => Size(v.Evaluate(c)), v.InTheOpenCountry is { } outside ? Size(outside) : null);
                    break;
                }
                case "min":
                case "max":
                {
                    var (a, b) = (Number(), Comma(Number));
                    Func<int, int, int> choose = name == "min" ? Math.Min : Math.Max;
                    result = Int(c => choose(a.Evaluate(c), b.Evaluate(c)),
                        a.InTheOpenCountry is { } first && b.InTheOpenCountry is { } second ? choose(first, second) : null);
                    break;
                }
                case "clamp":
                {
                    var (low, high, v) = (Number(), Comma(Number), Comma(Number));
                    static int Within(int low, int high, int value) => Math.Max(low, Math.Min(high, value));
                    result = Int(c => Within(low.Evaluate(c), high.Evaluate(c), v.Evaluate(c)),
                        (low.InTheOpenCountry, high.InTheOpenCountry, v.InTheOpenCountry) is ({ } least, { } most, { } outside) ? Within(least, most, outside) : null);
                    break;
                }
                default:
                    throw Error($"\"{name}\" is not a function an expression knows ({string.Join(", ", Functions)})", column);
            }
            if (!Symbol(")"))
            {
                throw Error($"\"{name}\" has too many values, or a \")\" is missing", column);
            }
            return result;
        }

        /// <summary>Whether a companion of the mod is alive and with the party: the one named, or anybody a card of the mod let join (null).</summary>
        private Reader CompanionHere(string? who, int column)
        {
            var owner = companions?.Mod ?? throw Error("\"companion\" is known to a mod's cards only", column);
            AsksForCompanions = true;
            return Bool(c => ModCompanions.AreWithTheParty(c.State, owner, who));
        }

        /// <summary>Nobody is able: the game's "lowest" queries give 199 then, which a mod reads as 0.</summary>
        private static bool NobodyAble(CardContext c) => c.State.Party.Slots.All(m => m.Status != CharacterStatus.Able);

        /// <summary>A comma, then the next argument.</summary>
        private T Comma<T>(Func<T> next)
        {
            if (!Symbol(","))
            {
                throw Error("a \",\" and another value are missing");
            }
            return next();
        }

        /// <summary>An argument that is a number.</summary>
        private Node Number()
        {
            var column = Column;
            var node = Or();
            Expect(node, ValueType.Int, column, "a number is needed here");
            return node;
        }

        /// <summary>
        /// A member argument: <c>leader</c>, <c>chosen</c>, <c>member(n)</c>, <c>best(Skill)</c>, <c>worst(Attribute)</c>; and
        /// <c>anyone</c> where every present member is asked (has, count, knows).
        /// </summary>
        private ExpressionMember Member(bool allowAnyone = false)
        {
            var column = Column;
            var word = Name() ?? throw Error("a member is needed here: leader, chosen, member(1) to member(5), best(Skill) or worst(Skill)", column);
            switch (word)
            {
                case "leader":
                    return new ExpressionMember(CardWho.Leader);
                case "chosen":
                    UsesChosen = true;
                    return new ExpressionMember(CardWho.Chosen);
                case "anyone" when allowAnyone:
                    return new ExpressionMember(CardWho.Anyone);
                case "member":
                {
                    Need("(");
                    var n = Column;
                    if (Atom() is not Constant k || k.Evaluate(null!) is not (>= 1 and <= Party.MaxMembers) || !Symbol(")"))
                    {
                        throw Error("member(n) takes a member's number, 1 to 5", n);
                    }
                    return new ExpressionMember(new CardWho(WhoKind.Member, k.Evaluate(null!) - 1));
                }
                case "best":
                case "worst":
                {
                    Need("(");
                    var measure = Measure();
                    Need(")");
                    return new ExpressionMember(new CardWho(word == "best" ? WhoKind.Best : WhoKind.Worst, 0, measure));
                }
                default:
                    throw Error($"\"{word}\" is not a member: leader, chosen, member(1) to member(5), best(Skill) or worst(Skill)"
                        + (allowAnyone ? ", or anyone" : ""), column);
            }
        }

        private int SkillName()
        {
            var column = Column;
            var word = Name();
            return word is not null && CardMeasure.SkillOf(word) is { } skill
                ? skill
                : throw Error($"\"{word}\" is not a skill ({string.Join(", ", Enum.GetNames<Skill>())})", column);
        }

        private int AttributeName()
        {
            var column = Column;
            var word = Name();
            return word is not null && CardMeasure.AttributeOf(word) is { } attribute
                ? attribute
                : throw Error($"\"{word}\" is not an attribute ({string.Join(", ", Enum.GetNames<Core.Characters.Attribute>())})", column);
        }

        private CardMeasure Measure()
        {
            var column = Column;
            var word = Name();
            return word is not null && CardMeasure.Of(word) is { } measure
                ? measure
                : throw Error($"\"{word}\" is not a skill or an attribute", column);
        }

        /// <summary>A game record's id in the expression: <c>item:58</c>, <c>saint:22</c>.</summary>
        private int Id(string kind, int count)
        {
            var column = Column;
            if (Name() != kind || !Symbol(":") || _at >= text.Length || !char.IsAsciiDigit(text[_at]) || Atom() is not Constant k
                || k.Evaluate(null!) >= count)
            {
                throw Error($"one of the game's {kind}s is needed here, {kind}:0 to {kind}:{count - 1}", column);
            }
            return k.Evaluate(null!);
        }

        /// <summary>
        /// A place for <c>reputation(...)</c>, <c>standingBand(...)</c> and <c>at(...)</c>: <c>here</c>, <c>city:N</c>, <c>place:N</c>, a
        /// mod's new place by its id (<c>old-mill:mill</c>), or a place of a map (<c>northland:isle</c>).
        /// </summary>
        private CardPlace Place()
        {
            var column = Column;
            var start = _at;
            if (NameWithColons() is { Length: > 0 } word && word.Split(':')[0] is not ("city" or "place") && lands is not null)
            {
                var onAMap = lands.PlaceNamed(word, out var problem);
                if (problem is not null)
                {
                    throw Error(problem, column);
                }
                if (onAMap is not null)
                {
                    NamesALand = true;
                    return onAMap;
                }
            }
            _at = start;
            if (NewPlaceId() is { } id)
            {
                return newPlace?.Invoke(id) is { } number ? new CardPlace(number) { NewPlaceId = id } : throw Error($"no played mod adds the place \"{id}\"", column);
            }
            var kind = Name();
            if (kind == "here")
            {
                return CardPlace.Here;
            }
            if (kind is "city" or "place" && Symbol(":") && _at < text.Length && char.IsAsciiDigit(text[_at]) && Atom() is Constant k
                && k.Evaluate(null!) < (kind == "city" ? Core.World.Location.CityCount : CardPlace.PlaceCount))
            {
                return new CardPlace(k.Evaluate(null!));
            }
            throw Error($"a place is needed here: here, city:0 to city:{Core.World.Location.CityCount - 1}, place:0 to place:{CardPlace.PlaceCount - 1}, "
                    + "a mod's new place by its id, or a place of a map (northland:isle)", column);
        }

        // the small letters, digits, "-" and ":" that are next, taken: the name of a land or of a place, "" when there is none
        private string NameWithColons()
        {
            Skip();
            var start = _at;
            while (_at < text.Length && (char.IsAsciiLetterLower(text[_at]) || char.IsAsciiDigit(text[_at]) || text[_at] is '-' or ':'))
            {
                _at++;
            }
            return text[start.._at];
        }

        // a mod's id, a colon and a place's name, taken when they are next; null, and nothing taken, for the game's places
        private string? NewPlaceId()
        {
            Skip();
            var start = _at;
            var id = NameWithColons();
            var end = _at;
            _at = start;
            var colon = id.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0 || id[..colon] is "city" or "place" || !Content.Records.NewItems.IsPlainName(id[(colon + 1)..]))
            {
                return null;
            }
            _at = end;
            return id;
        }

        // ---- the small pieces ------------------------------------------------------------------------------------------------

        private Reader Int(Func<CardContext, int> read, int? inTheOpenCountry = null)
        {
            ReadsTheGame = true;
            return new(ValueType.Int, read, inTheOpenCountry);
        }

        private Reader Bool(Func<CardContext, bool> read, int? inTheOpenCountry = null)
        {
            ReadsTheGame = true;
            return new(ValueType.Bool, c => read(c) ? 1 : 0, inTheOpenCountry);
        }

        private Node Arithmetic(string op, Node left, Node right, int column)
        {
            Expect(left, ValueType.Int, column, $"\"{op}\" works on numbers");
            Expect(right, ValueType.Int, column, $"\"{op}\" works on numbers");
            return Count(new Binary(op, left, right, ValueType.Int));
        }

        private Node Logical(string op, Node left, Node right)
        {
            Expect(left, ValueType.Bool, Column, $"\"{op}\" joins yes/no values");
            Expect(right, ValueType.Bool, Column, $"\"{op}\" joins yes/no values");
            return Count(new Binary(op, left, right, ValueType.Bool));
        }

        private T Count<T>(T node) where T : Node
        {
            if (++_nodes > MaxNodes)
            {
                throw Error($"an expression has at most {MaxNodes} parts");
            }
            return node;
        }

        private void Expect(Node node, ValueType type, int column, string message)
        {
            if (node.Type != type)
            {
                throw new ExpressionException(column, message);
            }
        }

        private int Column => _at + 1;

        private ExpressionException Error(string message, int? column = null) => new(column ?? Column, message);

        private void Skip()
        {
            while (_at < text.Length && text[_at] == ' ')
            {
                _at++;
            }
        }

        /// <summary>The next name (letters and digits, starting with a letter), or null.</summary>
        private string? Name()
        {
            Skip();
            if (_at >= text.Length || !char.IsAsciiLetter(text[_at]))
            {
                return null;
            }
            var start = _at;
            while (_at < text.Length && char.IsAsciiLetterOrDigit(text[_at]))
            {
                _at++;
            }
            return text[start.._at];
        }

        /// <summary>The word <paramref name="word"/> next (a whole name), taken if it is there.</summary>
        private bool Word(string word)
        {
            Skip();
            var end = _at + word.Length;
            if (end <= text.Length && string.CompareOrdinal(text, _at, word, 0, word.Length) == 0
                && (end == text.Length || !char.IsAsciiLetterOrDigit(text[end])))
            {
                _at = end;
                return true;
            }
            return false;
        }

        /// <summary>The symbol <paramref name="symbol"/> next, taken if it is there ("&lt;" is not taken from "&lt;=").</summary>
        private bool Symbol(string symbol)
        {
            Skip();
            if (_at + symbol.Length > text.Length || string.CompareOrdinal(text, _at, symbol, 0, symbol.Length) != 0)
            {
                return false;
            }
            if (symbol is "<" or ">" && _at + 1 < text.Length && text[_at + 1] == '=')
            {
                return false;
            }
            _at += symbol.Length;
            return true;
        }

        private void Need(string symbol)
        {
            if (!Symbol(symbol))
            {
                throw Error($"a \"{symbol}\" is missing");
            }
        }
    }

    /// <summary>A member argument of an expression: one <see cref="CardWho"/>, picked without changing the card's chosen member.</summary>
    private sealed class ExpressionMember(CardWho who)
    {
        /// <summary>The one member it means now, or null (absent, or nobody able for best and worst).</summary>
        public int? Pick(CardContext c) => who.Members(c, choose: false) is [var m, ..] ? m : null;

        /// <summary>Every member it means now (all present members for anyone).</summary>
        public IReadOnlyList<int> Members(CardContext c) => who.Members(c, choose: false);
    }
}
