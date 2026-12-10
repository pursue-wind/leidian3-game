using System.Collections.Generic;

namespace Leidian.Config
{
    public sealed class UnlockEntry
    {
        public string Id;
        public string Name;
        public string Category;
        public int UnlockLevel;

        public UnlockEntry(string id, string name, string category, int unlockLevel)
        {
            Id = id;
            Name = name;
            Category = category;
            UnlockLevel = unlockLevel;
        }
    }

    /// <summary>
    /// Synced with Config/Datas/unlock_rules.json (F3.7).
    /// Player level = highest cleared mainline stage (Q5).
    /// </summary>
    public static class UnlockTable
    {
        public static readonly UnlockEntry[] Entries = new UnlockEntry[]
        {
            new UnlockEntry("skill_dash", "加速冲刺", "Skill", 5),
            new UnlockEntry("sys_enhance", "装备强化", "System", 10),
            new UnlockEntry("skill_drone", "浮游炮攻击", "Skill", 15),
            new UnlockEntry("sys_decompose", "装备分解", "System", 20),
            new UnlockEntry("dungeon_lightning_storm", "副本：闪电风暴", "Dungeon", 20),
            new UnlockEntry("skill_ultimate", "终极技能", "Skill", 25),
            new UnlockEntry("sys_reforge", "性能提升", "System", 30),
            new UnlockEntry("sys_power_copy", "威能复刻", "System", 40),
            new UnlockEntry("dungeon_asteroid_belt", "副本：陨石带", "Dungeon", 40),
            new UnlockEntry("sys_craft", "装备合成", "System", 50),
            new UnlockEntry("sys_illegal_mod", "非法改装", "System", 60),
            new UnlockEntry("dungeon_hive", "副本：巨蠹蜂巢", "Dungeon", 60),
            new UnlockEntry("sys_develop", "装备开发", "System", 70),
            new UnlockEntry("sys_endless", "无尽模式", "System", 80),
            new UnlockEntry("dungeon_death_star", "副本：死星", "Dungeon", 80),
            new UnlockEntry("dungeon_black_hole", "副本：黑洞表面", "Dungeon", 100)
        };

        private static readonly Dictionary<string, UnlockEntry> _map = BuildMap();

        private static Dictionary<string, UnlockEntry> BuildMap()
        {
            Dictionary<string, UnlockEntry> d = new Dictionary<string, UnlockEntry>();
            for (int i = 0; i < Entries.Length; i++)
            {
                d[Entries[i].Id] = Entries[i];
            }
            return d;
        }

        public static bool IsUnlocked(string featureId, int playerLevel)
        {
            UnlockEntry entry;
            if (!_map.TryGetValue(featureId, out entry)) return false;
            return playerLevel >= entry.UnlockLevel;
        }

        public static int GetRequiredLevel(string featureId)
        {
            UnlockEntry entry;
            return _map.TryGetValue(featureId, out entry) ? entry.UnlockLevel : int.MaxValue;
        }
    }
}
