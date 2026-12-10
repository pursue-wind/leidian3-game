using System;
using System.Collections.Generic;
using Leidian.Config;
using Leidian.Core;
using Leidian.Numeric;

namespace Leidian.Meta
{
    public enum EquipSlot
    {
        Hull = 0,          // 机体
        Weapon = 1,        // 武器
        Thruster = 2,      // 机动
        Reactor = 3,       // 反应堆
        Drone = 4,         // 浮游炮 (3主+3备)
        FlightControl = 5  // 飞控
    }

    public enum EquipQuality
    {
        Broken = 0,            // 残缺: 1基础词条 / -50%效能 / 不可强化
        Common = 1,            // 普通: 1基础词条
        Rare = 2,              // 稀有: 2基础词条
        Legendary = 3,         // 传说: 3基础词条 / 1威能
        Mythic = 4,            // 神话: 4基础词条 / 1威能
        AncientLegendary = 5,  // 太古传说: 4基础词条 / 1威能 / 随机1-3词条 +50%效能
        AncientMythic = 6      // 太古神话: 4基础词条 / 1威能 / 随机1-3词条 +100%效能
    }

    public sealed class AffixDef
    {
        public int Id;
        public string Code;
        public StatId Stat;
        public ModKind ModKind;
        public float MinVal;
        public float MaxVal;
    }

    public sealed class AffixInstance
    {
        public int AffixId;
        public StatId Stat;
        public ModKind ModKind;
        public float Value;
        public bool IsAncientBoosted;
        public float AncientBonusFactor; // 0.5 for AncientLegendary, 1.0 for AncientMythic
    }

    /// <summary>
    /// Equipment runtime model supporting F4.1-F4.6, F7.1-F7.7.
    /// </summary>
    public sealed class EquipmentItem
    {
        public long Uid;
        public int ConfigId;
        public string Name;
        public EquipSlot Slot;
        public EquipQuality Quality;
        public int EnhanceLevel;       // 0..15
        public int Durability;
        public int MaxDurability;
        public StatId PrimaryStat;
        public float PrimaryBaseValue;
        public List<AffixInstance> Affixes = new List<AffixInstance>(5);
        public int PowerId;            // 0 if none
        public bool HasIllegalModSlot; // Max 1 (F7.4)
        public bool IsLocked;

        public bool IsMythicTier
        {
            get { return Quality == EquipQuality.Mythic || Quality == EquipQuality.AncientMythic; }
        }

        public bool CanEnhance
        {
            get { return Quality != EquipQuality.Broken && EnhanceLevel < GlobalConfig.Default.maxEnhanceLevel; }
        }

        public bool CanCopyPower
        {
            get { return !IsMythicTier && PowerId != 0; }
        }

        public float GetEffectiveMultiplier(GlobalConfig cfg = null)
        {
            if (cfg == null) cfg = GlobalConfig.Default;
            float mult = 1.0f;
            if (Quality == EquipQuality.Broken)
            {
                mult *= cfg.brokenQualityEfficiency;
            }
            if (Durability <= 0)
            {
                mult *= cfg.zeroDurabilityEfficiency;
            }
            return mult;
        }

        public float GetEnhanceScale()
        {
            // Linear+curve scale matching equip_rules.json (up to +150% at +15)
            float[] table = new float[]
            {
                0.00f, 0.05f, 0.10f, 0.16f, 0.22f, 0.30f,
                0.38f, 0.46f, 0.55f, 0.65f, 0.76f,
                0.88f, 1.00f, 1.15f, 1.32f, 1.50f
            };
            int lv = EnhanceLevel;
            if (lv < 0) lv = 0;
            if (lv >= table.Length) lv = table.Length - 1;
            return 1.0f + table[lv];
        }

        public void ApplyTo(StatSheet stats, int sourceId, GlobalConfig cfg = null)
        {
            float eff = GetEffectiveMultiplier(cfg);
            float enhanceScale = GetEnhanceScale();

            // Primary stat
            if (PrimaryBaseValue > 0f)
            {
                stats.AddModifier(new StatModifier(sourceId, PrimaryStat, ModKind.Flat, PrimaryBaseValue * enhanceScale * eff));
            }

            // Affixes
            for (int i = 0; i < Affixes.Count; i++)
            {
                AffixInstance a = Affixes[i];
                float v = a.Value * (a.IsAncientBoosted ? (1.0f + a.AncientBonusFactor) : 1.0f) * eff;
                stats.AddModifier(new StatModifier(sourceId, a.Stat, a.ModKind, v));
            }
        }
    }

    public static class EquipmentRules
    {
        public static int GetBaseAffixCount(EquipQuality quality)
        {
            switch (quality)
            {
                case EquipQuality.Broken: return 1;
                case EquipQuality.Common: return 1;
                case EquipQuality.Rare: return 2;
                case EquipQuality.Legendary: return 3;
                case EquipQuality.Mythic: return 4;
                case EquipQuality.AncientLegendary: return 4;
                case EquipQuality.AncientMythic: return 4;
                default: return 1;
            }
        }

        public static bool HasPower(EquipQuality quality)
        {
            return (int)quality >= (int)EquipQuality.Legendary;
        }

        public static float GetEnhanceMaterialMultiplier(EquipQuality quality)
        {
            return (int)quality >= (int)EquipQuality.Legendary ? 2.0f : 1.0f;
        }

        public static float GetReforgeCostMultiplier(EquipQuality quality)
        {
            if (quality == EquipQuality.Mythic || quality == EquipQuality.AncientMythic) return 2.0f;
            if (quality == EquipQuality.Legendary || quality == EquipQuality.AncientLegendary) return 1.5f;
            return 1.0f;
        }

        /// <summary>
        /// Generates a valid EquipmentItem with non-duplicate affixes and Ancient boosts (F4.2 / F4.3).
        /// </summary>
        public static EquipmentItem Generate(
            long uid,
            EquipSlot slot,
            EquipQuality quality,
            int stageLevel,
            IList<AffixDef> pool,
            int powerId,
            IRandom rng)
        {
            EquipmentItem item = new EquipmentItem
            {
                Uid = uid,
                ConfigId = 1000 + (int)slot,
                Name = slot.ToString() + "_Lv" + stageLevel,
                Slot = slot,
                Quality = quality,
                EnhanceLevel = 0,
                MaxDurability = 100,
                Durability = 100,
                PrimaryStat = GetDefaultPrimaryStat(slot),
                PrimaryBaseValue = 20f * (1f + stageLevel * 0.15f),
                PowerId = HasPower(quality) ? powerId : 0
            };

            int need = GetBaseAffixCount(quality);
            List<int> available = new List<int>(pool.Count);
            for (int i = 0; i < pool.Count; i++) available.Add(i);

            float levelScale = 1.0f + (stageLevel - 1) * 0.02f;
            for (int k = 0; k < need && available.Count > 0; k++)
            {
                int pickIdx = rng.NextInt(0, available.Count);
                AffixDef def = pool[available[pickIdx]];
                available.RemoveAt(pickIdx);

                float rolled = def.MinVal + (def.MaxVal - def.MinVal) * rng.NextFloat();
                if (def.ModKind == ModKind.Flat && def.Stat != StatId.CritRate && def.Stat != StatId.CritDmg && def.Stat != StatId.DodgeChance && def.Stat != StatId.DmgReduction && def.Stat != StatId.Cooldown)
                {
                    rolled *= levelScale;
                }

                item.Affixes.Add(new AffixInstance
                {
                    AffixId = def.Id,
                    Stat = def.Stat,
                    ModKind = def.ModKind,
                    Value = rolled
                });
            }

            // Ancient random 1-3 boosted affixes (+50% for Legendary, +100% for Mythic)
            if (quality == EquipQuality.AncientLegendary || quality == EquipQuality.AncientMythic)
            {
                float bonus = quality == EquipQuality.AncientMythic ? 1.0f : 0.5f;
                int boostCount = rng.NextInt(1, Math.Min(3, item.Affixes.Count) + 1);
                List<int> idxs = new List<int>();
                for (int i = 0; i < item.Affixes.Count; i++) idxs.Add(i);
                for (int b = 0; b < boostCount && idxs.Count > 0; b++)
                {
                    int p = rng.NextInt(0, idxs.Count);
                    AffixInstance a = item.Affixes[idxs[p]];
                    a.IsAncientBoosted = true;
                    a.AncientBonusFactor = bonus;
                    idxs.RemoveAt(p);
                }
            }

            return item;
        }

        private static StatId GetDefaultPrimaryStat(EquipSlot slot)
        {
            switch (slot)
            {
                case EquipSlot.Hull: return StatId.HP;
                case EquipSlot.Weapon: return StatId.BaseDamage;
                case EquipSlot.Thruster: return StatId.MoveSpeed;
                case EquipSlot.Reactor: return StatId.EnergyRegen;
                case EquipSlot.Drone: return StatId.CritRate;
                case EquipSlot.FlightControl: return StatId.BaseDamage;
                default: return StatId.HP;
            }
        }
    }

    /// <summary>
    /// Fighter loadout: 5 core slots + 3 main drones + 3 reserve drones (F4.1 / Q11).
    /// </summary>
    public sealed class EquipmentLoadout
    {
        public EquipmentItem Hull;
        public EquipmentItem Weapon;
        public EquipmentItem Thruster;
        public EquipmentItem Reactor;
        public EquipmentItem FlightControl;
        public readonly EquipmentItem[] MainDrones = new EquipmentItem[3];
        public readonly EquipmentItem[] ReserveDrones = new EquipmentItem[3];

        public const int SourceBase = 10000;

        public void RebuildStats(StatSheet stats, GlobalConfig cfg = null)
        {
            for (int i = 0; i < 11; i++)
            {
                stats.RemoveSource(SourceBase + i);
            }
            ApplyIfPresent(Hull, stats, SourceBase + 0, cfg);
            ApplyIfPresent(Weapon, stats, SourceBase + 1, cfg);
            ApplyIfPresent(Thruster, stats, SourceBase + 2, cfg);
            ApplyIfPresent(Reactor, stats, SourceBase + 3, cfg);
            ApplyIfPresent(FlightControl, stats, SourceBase + 4, cfg);
            for (int i = 0; i < 3; i++) ApplyIfPresent(MainDrones[i], stats, SourceBase + 5 + i, cfg);
            for (int i = 0; i < 3; i++) ApplyIfPresent(ReserveDrones[i], stats, SourceBase + 8 + i, cfg);
        }

        public int CountActiveDrones(bool ultimateActive)
        {
            int count = 0;
            for (int i = 0; i < 3; i++)
            {
                if (MainDrones[i] != null) count++;
            }
            if (ultimateActive)
            {
                for (int i = 0; i < 3; i++)
                {
                    if (ReserveDrones[i] != null) count++;
                }
            }
            return count;
        }

        private static void ApplyIfPresent(EquipmentItem item, StatSheet stats, int sourceId, GlobalConfig cfg)
        {
            if (item != null) item.ApplyTo(stats, sourceId, cfg);
        }
    }
}
