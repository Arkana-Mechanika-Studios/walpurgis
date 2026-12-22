using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Darklands.Core.Battles.Dungeons;

namespace Darklands.Simulation.Mods;

public sealed partial class ModFolder
{
    private sealed partial class CardReader
    {
        private static readonly string[] DungeonKeys = ["kind", "size", "example", "foes", "guard", "leader", "usualLoot", "loot", "object", "newEachTime"];

        /// <summary>
        /// A dungeon page's <c>dungeon</c> (docs/MODS.md "Dungeons"): <c>"kind"</c> (<c>"castle"</c> or <c>"mine"</c>), <c>"size"</c>, 1 to
        /// 6 sorts of <c>"foes"</c> written as a battle's, and what may be left out: <c>"guard"</c>, <c>"leader"</c>, <c>"usualLoot"</c>,
        /// <c>"loot"</c>, <c>"object"</c>, <c>"example"</c> and <c>"newEachTime"</c>.
        /// </summary>
        private DataDungeon? ReadDungeon(JsonElement value, string where)
        {
            if (value.ValueKind != JsonValueKind.Object)
            {
                return Fail<DataDungeon>($"{where} must be an object with \"kind\" and \"foes\"");
            }
            if (value.TryGetProperty(DataDungeon.MapKey, out _) || Text(value, "kind") == DataDungeon.DrawnKind)
            {
                return Fail<DataDungeon>($"{where}: a dungeon drawn by hand is for a later version of the game; \"kind\" is \"castle\" or \"mine\"");
            }
            foreach (var property in value.EnumerateObject())
            {
                if (!DungeonKeys.Contains(property.Name))
                {
                    return Fail<DataDungeon>($"{where} knows {string.Join(", ", DungeonKeys.Select(k => $"\"{k}\""))}, not \"{property.Name}\"");
                }
            }
            if (Word<DungeonKind>(value, "kind", null, where) is not { } kind || Word<DungeonSize>(value, "size", DungeonSize.Small, where) is not { } size
                || Word<DungeonGuard>(value, "guard", DungeonGuard.Some, where) is not { } guard
                || YesNo(value, "usualLoot", true, where) is not { } usualLoot || YesNo(value, "newEachTime", false, where) is not { } newEachTime
                || ReadDungeonFoes(value, where) is not { } foes || ReadDungeonLoot(value, where) is not { } loot)
            {
                return null;
            }
            int? example = null;
            if (value.TryGetProperty("example", out _) && (example = Whole(value, "example", 0, 0, DataDungeon.MaxExample, where)) is null)
            {
                return null;
            }
            (int, BattleAmount)? leader = null;
            var waits = LeaderPlace.Deep;
            if (value.TryGetProperty("leader", out var leaderValue))
            {
                var at = $"{where}, \"leader\"";
                if (!OnlyKeys(leaderValue, at, "enemy", "quality", "waits") || !leaderValue.TryGetProperty("enemy", out var enemy))
                {
                    return Fail<DataDungeon>($"{at} needs \"enemy\" (\"enemy:7\"), and may have \"quality\" and \"waits\"");
                }
                var type = ReadId(enemy, "enemy", EnemyTypes, $"{at}: \"enemy\"");
                var quality = leaderValue.TryGetProperty("quality", out var q) ? ReadAmount(q, 1, DataBattle.MaxQuality, $"{at}: \"quality\"") : BattleAmount.Number(1);
                if (type is null || quality is null || Word<LeaderPlace>(leaderValue, "waits", LeaderPlace.Deep, at) is not { } place)
                {
                    return null;
                }
                (leader, waits) = ((type.Value, quality), place);
            }
            (int, bool)? quest = null;
            if (value.TryGetProperty("object", out var objectValue))
            {
                var at = $"{where}, \"object\"";
                if (!OnlyKeys(objectValue, at, "item", "in") || !objectValue.TryGetProperty("item", out var item))
                {
                    return Fail<DataDungeon>($"{at} needs \"item\" (\"item:58\"), and may have \"in\"");
                }
                var place = objectValue.TryGetProperty("in", out _) ? Text(objectValue, "in") : "chest";
                if (place is not ("chest" or "leader"))
                {
                    return Fail<DataDungeon>($"{at}: \"in\" must be \"chest\" (the deepest one) or \"leader\" (he carries it)");
                }
                if (ReadId(item, "item", ItemCodes, $"{at}: \"item\"") is not { } code)
                {
                    return null;
                }
                quest = (code, place == "leader");
            }
            if (quest is (_, true) && leader is null)
            {
                return Fail<DataDungeon>($"{where}: the object is the leader's to carry, and the dungeon has no \"leader\"");
            }
            if (!DungeonPlan.HasChests(kind, size))
            {
                if (quest is (_, false))
                {
                    return Fail<DataDungeon>($"{where}: a small mine has no chests: let the leader carry the object (\"in\": \"leader\"), or take a larger mine");
                }
                if (loot.Count > MaxLeaderLoot || loot.Count > 0 && leader is null)
                {
                    return Fail<DataDungeon>($"{where}: a small mine has no chests: its \"loot\" is the leader's, {MaxLeaderLoot} things at most");
                }
            }
            return new DataDungeon(kind, size, foes)
            {
                Example = example, Guard = guard, Leader = leader, LeaderWaits = waits, UsualLoot = usualLoot, Loot = loot, Object = quest, NewEachTime = newEachTime,
                Definition = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))))[..16],
            };
        }

        /// <summary>How many of the author's things a leader carries beside his own.</summary>
        private const int MaxLeaderLoot = 3;

        /// <summary>The sorts of foe, written as a battle's groups; each is a group of 1 to 8.</summary>
        private List<BattleFoe>? ReadDungeonFoes(JsonElement value, string where)
        {
            if (!value.TryGetProperty("foes", out var list) || list.ValueKind != JsonValueKind.Array || list.GetArrayLength() is 0 or > DungeonPlan.MaxFoeSorts)
            {
                return Fail<List<BattleFoe>>($"{where}: \"foes\" must be a list of 1 to {DungeonPlan.MaxFoeSorts} sorts of foe");
            }
            var foes = new List<BattleFoe>();
            foreach (var foe in list.EnumerateArray())
            {
                var at = $"{where}, foes {foes.Count + 1}";
                if (!OnlyKeys(foe, at, "enemy", "count", "quality") || !foe.TryGetProperty("enemy", out var enemy) || !foe.TryGetProperty("count", out var countValue))
                {
                    return Fail<List<BattleFoe>>($"{at} needs \"enemy\" (\"enemy:7\") and \"count\" (how many stand together), and may have \"quality\"");
                }
                var type = ReadId(enemy, "enemy", EnemyTypes, $"{at}: \"enemy\"");
                var count = ReadAmount(countValue, 1, DungeonPlan.MaxTogether, $"{at}: \"count\"");
                var quality = foe.TryGetProperty("quality", out var q) ? ReadAmount(q, 1, DataBattle.MaxQuality, $"{at}: \"quality\"") : BattleAmount.Number(1);
                if (type is null || count is null || quality is null)
                {
                    return null;
                }
                foes.Add(new BattleFoe(type.Value, quality, count));
            }
            return foes;
        }

        private List<(int Item, int Count)>? ReadDungeonLoot(JsonElement value, string where)
        {
            var loot = new List<(int, int)>();
            if (!value.TryGetProperty("loot", out var list))
            {
                return loot;
            }
            if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() > DungeonPlan.MaxLoot)
            {
                return Fail<List<(int, int)>>($"{where}: \"loot\" must be a list of at most {DungeonPlan.MaxLoot} items");
            }
            foreach (var thing in list.EnumerateArray())
            {
                var at = $"{where}, loot {loot.Count + 1}";
                if (!OnlyKeys(thing, at, "item", "count") || !thing.TryGetProperty("item", out var item))
                {
                    return Fail<List<(int, int)>>($"{at} needs \"item\" (\"item:58\"), and may have \"count\"");
                }
                var code = ReadId(item, "item", ItemCodes, $"{at}: \"item\"");
                var count = Whole(thing, "count", 1, 1, MaxItemCount, at);
                if (code is null || count is null)
                {
                    return null;
                }
                loot.Add((code.Value, count.Value));
            }
            return loot;
        }

        /// <summary>Whether a value is an object with none but these keys (a problem names the first other one).</summary>
        private bool OnlyKeys(JsonElement value, string where, params string[] keys)
        {
            if (value.ValueKind != JsonValueKind.Object)
            {
                return false;
            }
            var other = value.EnumerateObject().Select(p => p.Name).FirstOrDefault(n => !keys.Contains(n));
            if (other is not null)
            {
                Problems.Add($"{_where}: {where} knows {string.Join(", ", keys.Select(k => $"\"{k}\""))}, not \"{other}\"");
            }
            return other is null;
        }

        /// <summary>One of an enumeration's words, in small letters; <paramref name="otherwise"/> when left out (null: it must be there).</summary>
        private T? Word<T>(JsonElement value, string key, T? otherwise, string where) where T : struct, Enum
        {
            if (!value.TryGetProperty(key, out var word) && otherwise is not null)
            {
                return otherwise;
            }
            foreach (var one in Enum.GetValues<T>())
            {
                if (word.ValueKind == JsonValueKind.String && word.GetString() == one.ToString().ToLowerInvariant())
                {
                    return one;
                }
            }
            Problems.Add($"{_where}: {where}: \"{key}\" must be {string.Join(" or ", Enum.GetNames<T>().Select(n => $"\"{n.ToLowerInvariant()}\""))}");
            return null;
        }

        private bool? YesNo(JsonElement value, string key, bool otherwise, string where)
        {
            if (!value.TryGetProperty(key, out var said))
            {
                return otherwise;
            }
            if (said.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                return said.ValueKind == JsonValueKind.True;
            }
            Problems.Add($"{_where}: {where}: \"{key}\" must be true or false");
            return null;
        }
    }
}
