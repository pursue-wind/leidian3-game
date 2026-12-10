using System;
using System.Collections.Generic;
using Leidian.Numeric;

namespace Leidian.Meta
{
    public struct TargetConditionFlags
    {
        public bool IsElite;
        public bool IsBoss;
        public bool IsHealthy;    // e.g. HP >= 80%
        public bool IsControlled; // Freeze / Stun / Paralyze
    }

    /// <summary>
    /// Complete 36-affix catalog synced with Config/Datas/affixes.json (F5.1).
    /// Supports both static StatSheet modifiers and conditional More multipliers.
    /// </summary>
    public static class AffixCatalog
    {
        public static readonly AffixDef[] All = new AffixDef[]
        {
            // General (8)
            new AffixDef { Id = 1001, Code = "all_stats", Stat = StatId.HP, ModKind = ModKind.Flat, MinVal = 5f, MaxVal = 25f }, // Applied to all core stats via helper
            new AffixDef { Id = 1002, Code = "speed_flat", Stat = StatId.MoveSpeed, ModKind = ModKind.Flat, MinVal = 0.2f, MaxVal = 1.0f },
            new AffixDef { Id = 1003, Code = "resource_max", Stat = StatId.EnergyMax, ModKind = ModKind.Flat, MinVal = 10f, MaxVal = 50f },
            new AffixDef { Id = 1004, Code = "shield_max", Stat = StatId.ShieldMax, ModKind = ModKind.Flat, MinVal = 50f, MaxVal = 300f },
            new AffixDef { Id = 1005, Code = "move_speed_on_elite_kill", Stat = StatId.MoveSpeedOnEliteKill, ModKind = ModKind.Flat, MinVal = 0.1f, MaxVal = 0.3f },
            new AffixDef { Id = 1006, Code = "move_speed_pct", Stat = StatId.MoveSpeed, ModKind = ModKind.Inc, MinVal = 0.03f, MaxVal = 0.15f },
            new AffixDef { Id = 1007, Code = "dodge_cdr_on_kill", Stat = StatId.DodgeCdrOnKill, ModKind = ModKind.Flat, MinVal = 0.1f, MaxVal = 0.5f },
            new AffixDef { Id = 1008, Code = "ult_cdr_on_dodge_through", Stat = StatId.UltCdrOnDodgeThrough, ModKind = ModKind.Flat, MinVal = 0.5f, MaxVal = 2.0f },

            // Attack (13)
            new AffixDef { Id = 2001, Code = "dmg_pct", Stat = StatId.BaseDamage, ModKind = ModKind.Inc, MinVal = 0.05f, MaxVal = 0.25f },
            new AffixDef { Id = 2002, Code = "atk_speed_pct", Stat = StatId.AttackSpeed, ModKind = ModKind.Inc, MinVal = 0.04f, MaxVal = 0.20f },
            new AffixDef { Id = 2003, Code = "crit_rate", Stat = StatId.CritRate, ModKind = ModKind.Flat, MinVal = 0.02f, MaxVal = 0.12f },
            new AffixDef { Id = 2004, Code = "crit_dmg", Stat = StatId.CritDmg, ModKind = ModKind.Flat, MinVal = 0.10f, MaxVal = 0.50f },
            new AffixDef { Id = 2005, Code = "dmg_vs_elite", Stat = StatId.DmgVsElite, ModKind = ModKind.Flat, MinVal = 0.05f, MaxVal = 0.20f },
            new AffixDef { Id = 2006, Code = "dmg_vs_healthy", Stat = StatId.DmgVsHealthy, ModKind = ModKind.Flat, MinVal = 0.05f, MaxVal = 0.25f },
            new AffixDef { Id = 2007, Code = "dmg_vs_controlled", Stat = StatId.DmgVsControlled, ModKind = ModKind.Flat, MinVal = 0.06f, MaxVal = 0.25f },
            new AffixDef { Id = 2008, Code = "dmg_vs_boss", Stat = StatId.DmgVsBoss, ModKind = ModKind.Flat, MinVal = 0.05f, MaxVal = 0.20f },
            new AffixDef { Id = 2009, Code = "dmg_fire", Stat = StatId.DmgFire, ModKind = ModKind.Flat, MinVal = 0.05f, MaxVal = 0.25f },
            new AffixDef { Id = 2010, Code = "dmg_ice", Stat = StatId.DmgIce, ModKind = ModKind.Flat, MinVal = 0.05f, MaxVal = 0.25f },
            new AffixDef { Id = 2011, Code = "dmg_lightning", Stat = StatId.DmgLightning, ModKind = ModKind.Flat, MinVal = 0.05f, MaxVal = 0.25f },
            new AffixDef { Id = 2012, Code = "dmg_ray", Stat = StatId.DmgRay, ModKind = ModKind.Flat, MinVal = 0.05f, MaxVal = 0.25f },
            new AffixDef { Id = 2013, Code = "cc_duration", Stat = StatId.ControlDuration, ModKind = ModKind.Flat, MinVal = 0.05f, MaxVal = 0.25f },

            // Defense (8)
            new AffixDef { Id = 3001, Code = "hp_max", Stat = StatId.HP, ModKind = ModKind.Flat, MinVal = 100f, MaxVal = 600f },
            new AffixDef { Id = 3002, Code = "heal_on_kill", Stat = StatId.HealOnKill, ModKind = ModKind.Flat, MinVal = 10f, MaxVal = 60f },
            new AffixDef { Id = 3003, Code = "res_fire", Stat = StatId.ResFire, ModKind = ModKind.Flat, MinVal = 0.03f, MaxVal = 0.15f },
            new AffixDef { Id = 3004, Code = "res_ice", Stat = StatId.ResIce, ModKind = ModKind.Flat, MinVal = 0.03f, MaxVal = 0.15f },
            new AffixDef { Id = 3005, Code = "res_lightning", Stat = StatId.ResLightning, ModKind = ModKind.Flat, MinVal = 0.03f, MaxVal = 0.15f },
            new AffixDef { Id = 3006, Code = "res_ray", Stat = StatId.ResRay, ModKind = ModKind.Flat, MinVal = 0.03f, MaxVal = 0.15f },
            new AffixDef { Id = 3007, Code = "dmg_reduction", Stat = StatId.DmgReduction, ModKind = ModKind.Flat, MinVal = 0.02f, MaxVal = 0.10f },
            new AffixDef { Id = 3008, Code = "dodge_chance", Stat = StatId.DodgeChance, ModKind = ModKind.Flat, MinVal = 0.02f, MaxVal = 0.10f },

            // Resource (7)
            new AffixDef { Id = 4001, Code = "skill_level", Stat = StatId.SkillLevel, ModKind = ModKind.Flat, MinVal = 1f, MaxVal = 3f },
            new AffixDef { Id = 4002, Code = "energy_on_kill", Stat = StatId.EnergyOnKill, ModKind = ModKind.Flat, MinVal = 3f, MaxVal = 15f },
            new AffixDef { Id = 4003, Code = "energy_max", Stat = StatId.EnergyMax, ModKind = ModKind.Flat, MinVal = 15f, MaxVal = 60f },
            new AffixDef { Id = 4004, Code = "drone_energy_cost_red", Stat = StatId.DroneEnergyCostRed, ModKind = ModKind.Flat, MinVal = 0.05f, MaxVal = 0.25f },
            new AffixDef { Id = 4005, Code = "energy_regen_pct", Stat = StatId.EnergyRegen, ModKind = ModKind.Inc, MinVal = 0.05f, MaxVal = 0.25f },
            new AffixDef { Id = 4006, Code = "cdr_pct", Stat = StatId.Cooldown, ModKind = ModKind.Flat, MinVal = 0.03f, MaxVal = 0.15f },
            new AffixDef { Id = 4007, Code = "crit_restore_energy", Stat = StatId.CritRestoreEnergy, ModKind = ModKind.Flat, MinVal = 0.45f, MaxVal = 0.45f }
        };

        private static readonly Dictionary<int, AffixDef> _byId = BuildMap();

        private static Dictionary<int, AffixDef> BuildMap()
        {
            Dictionary<int, AffixDef> m = new Dictionary<int, AffixDef>(All.Length);
            for (int i = 0; i < All.Length; i++) m[All[i].Id] = All[i];
            return m;
        }

        public static AffixDef GetById(int id)
        {
            AffixDef def;
            return _byId.TryGetValue(id, out def) ? def : null;
        }

        public static void ApplyAffixInstance(StatSheet stats, AffixInstance inst, int sourceId, float effMult = 1.0f)
        {
            float val = inst.Value * (inst.IsAncientBoosted ? (1.0f + inst.AncientBonusFactor) : 1.0f) * effMult;
            if (inst.AffixId == 1001) // +X全属性
            {
                stats.AddModifier(new StatModifier(sourceId, StatId.HP, ModKind.Flat, val * 5f));
                stats.AddModifier(new StatModifier(sourceId, StatId.Armor, ModKind.Flat, val));
                stats.AddModifier(new StatModifier(sourceId, StatId.BaseDamage, ModKind.Flat, val));
                stats.AddModifier(new StatModifier(sourceId, StatId.ShieldMax, ModKind.Flat, val * 2f));
                return;
            }
            stats.AddModifier(new StatModifier(sourceId, inst.Stat, inst.ModKind, val));
        }

        /// <summary>
        /// Evaluates conditional More damage multipliers (Elite / Healthy / Controlled / Boss) (F5.1).
        /// </summary>
        public static float ComputeConditionalMoreMultiplier(StatSheet stats, TargetConditionFlags flags)
        {
            float prod = 1.0f;
            if (flags.IsElite) prod *= (1.0f + Math.Max(0f, stats.GetValue(StatId.DmgVsElite)));
            if (flags.IsHealthy) prod *= (1.0f + Math.Max(0f, stats.GetValue(StatId.DmgVsHealthy)));
            if (flags.IsControlled) prod *= (1.0f + Math.Max(0f, stats.GetValue(StatId.DmgVsControlled)));
            if (flags.IsBoss) prod *= (1.0f + Math.Max(0f, stats.GetValue(StatId.DmgVsBoss)));
            return prod;
        }
    }
}
