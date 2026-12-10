using System;
using System.Collections.Generic;
using Leidian.Core;
using Leidian.Numeric;

namespace Leidian.Meta
{
    public enum DroneAttackForm
    {
        None = 0,
        MegaPulse = 1,   // 巨脉冲
        Lightning = 2,   // 闪电
        FlameJet = 3,    // 火焰喷射
        IceOrb = 4       // 冰球
    }

    public enum WeaponSkillBranch
    {
        ArcBolt = 0,     // 电光弹 -> 电弧 / 电弧场 / 尖端放电
        TracerRound = 1, // 曳光弹 -> 爆炎弹 / 云爆弹 / 燃烧弹
        CryoRound = 2,   // 冻气弹 -> 冰锥 / 冰风暴 / 超导条件
        RayBeam = 3      // 射线   -> 激光 / 脉冲 / γ射线弹
    }

    public sealed class SkillNodeDef
    {
        public string Id;
        public string Branch;
        public int Tier;
        public string Name;
        public int MaxRank;
        public float PerRankValue;
        public StatId TargetStat;
        public ModKind ModKind;
        public string PrereqId;
        public bool IsSpecial;
        // Optional secondary stat (e.g. 钢铁之躯: +2% Armor & +1% DmgReduction per rank)
        public bool HasSecondaryStat;
        public StatId SecondaryStat;
        public ModKind SecondaryModKind;
        public float SecondaryPerRankValue;
    }

    /// <summary>
    /// Full M6 Skill Tree + Attribute Allocation runtime (F6.1-F6.5, Q8, Q17).
    /// </summary>
    public sealed class SkillTreeState
    {
        public const int SkillSourceId = 60000;
        public const int AttrSourceId = 61000;

        public static readonly SkillNodeDef[] PassiveNodes = new SkillNodeDef[]
        {
            // Survival (7 nodes, Tier 1-4)
            new SkillNodeDef { Id = "surv_1_hp", Branch = "Survival", Tier = 1, Name = "生命强化", MaxRank = 5, PerRankValue = 0.10f, TargetStat = StatId.HP, ModKind = ModKind.Inc, PrereqId = "" },
            new SkillNodeDef { Id = "surv_1_shield", Branch = "Survival", Tier = 1, Name = "护盾充能", MaxRank = 5, PerRankValue = 0.10f, TargetStat = StatId.TrueShield, ModKind = ModKind.Inc, PrereqId = "" },
            new SkillNodeDef { Id = "surv_2_steel", Branch = "Survival", Tier = 2, Name = "钢铁之躯", MaxRank = 5, PerRankValue = 0.02f, TargetStat = StatId.Armor, ModKind = ModKind.Inc, PrereqId = "surv_1_hp", HasSecondaryStat = true, SecondaryStat = StatId.DmgReduction, SecondaryModKind = ModKind.Flat, SecondaryPerRankValue = 0.01f },
            new SkillNodeDef { Id = "surv_2_repair", Branch = "Survival", Tier = 2, Name = "紧急修复", MaxRank = 1, PerRankValue = 0.01f, IsSpecial = true, PrereqId = "surv_1_shield" },
            new SkillNodeDef { Id = "surv_3_resonance", Branch = "Survival", Tier = 3, Name = "护盾共鸣", MaxRank = 1, PerRankValue = 0.05f, IsSpecial = true, PrereqId = "surv_2_repair" },
            new SkillNodeDef { Id = "surv_3_undying", Branch = "Survival", Tier = 3, Name = "不屈意志", MaxRank = 1, PerRankValue = 0.10f, IsSpecial = true, PrereqId = "surv_2_steel" },
            new SkillNodeDef { Id = "surv_4_nirvana", Branch = "Survival", Tier = 4, Name = "涅槃重生", MaxRank = 1, PerRankValue = 0.50f, IsSpecial = true, PrereqId = "surv_3_undying" },

            // Mobility (7 nodes, Tier 1-4)
            new SkillNodeDef { Id = "mob_1_agile", Branch = "Mobility", Tier = 1, Name = "灵活机动", MaxRank = 5, PerRankValue = 0.02f, TargetStat = StatId.MoveSpeed, ModKind = ModKind.Inc, PrereqId = "" },
            new SkillNodeDef { Id = "mob_1_super", Branch = "Mobility", Tier = 1, Name = "超机动", MaxRank = 5, PerRankValue = 0.02f, TargetStat = StatId.ManeuverSpeed, ModKind = ModKind.Inc, PrereqId = "" },
            new SkillNodeDef { Id = "mob_2_decoy", Branch = "Mobility", Tier = 2, Name = "全息诱饵", MaxRank = 3, PerRankValue = 1.0f, IsSpecial = true, PrereqId = "mob_1_agile" },
            new SkillNodeDef { Id = "mob_2_charge", Branch = "Mobility", Tier = 2, Name = "机动充能", MaxRank = 3, PerRankValue = 0.05f, IsSpecial = true, PrereqId = "mob_1_super" },
            new SkillNodeDef { Id = "mob_3_quantum", Branch = "Mobility", Tier = 3, Name = "量子跃迁", MaxRank = 1, PerRankValue = 2.0f, IsSpecial = true, PrereqId = "mob_2_decoy" },
            new SkillNodeDef { Id = "mob_3_overload", Branch = "Mobility", Tier = 3, Name = "超载引擎", MaxRank = 1, PerRankValue = 0.15f, TargetStat = StatId.ManeuverSpeed, ModKind = ModKind.Inc, PrereqId = "mob_2_charge" },
            new SkillNodeDef { Id = "mob_4_rift", Branch = "Mobility", Tier = 4, Name = "时空穿梭", MaxRank = 1, PerRankValue = 2.0f, IsSpecial = true, PrereqId = "mob_3_quantum" },

            // Attack (7 nodes, Tier 1-4)
            new SkillNodeDef { Id = "atk_1_crit", Branch = "Attack", Tier = 1, Name = "精准打击", MaxRank = 5, PerRankValue = 0.02f, TargetStat = StatId.CritRate, ModKind = ModKind.Flat, PrereqId = "" },
            new SkillNodeDef { Id = "atk_1_weak", Branch = "Attack", Tier = 1, Name = "弱点洞悉", MaxRank = 5, PerRankValue = 0.04f, TargetStat = StatId.CritDmg, ModKind = ModKind.Flat, PrereqId = "" },
            new SkillNodeDef { Id = "atk_2_break", Branch = "Attack", Tier = 2, Name = "战损专家", MaxRank = 5, PerRankValue = 0.04f, TargetStat = StatId.BreakDmg, ModKind = ModKind.Flat, PrereqId = "atk_1_crit" },
            new SkillNodeDef { Id = "atk_2_air", Branch = "Attack", Tier = 2, Name = "空战专家", MaxRank = 5, PerRankValue = 0.05f, TargetStat = StatId.SuppressDmg, ModKind = ModKind.Inc, PrereqId = "atk_1_weak" },
            new SkillNodeDef { Id = "atk_3_combo", Branch = "Attack", Tier = 3, Name = "致命连击", MaxRank = 1, PerRankValue = 0.02f, IsSpecial = true, PrereqId = "atk_2_break" },
            new SkillNodeDef { Id = "atk_3_pierce", Branch = "Attack", Tier = 3, Name = "破甲弹幕", MaxRank = 5, PerRankValue = 0.04f, TargetStat = StatId.ArmorPen, ModKind = ModKind.Flat, PrereqId = "atk_2_air" },
            new SkillNodeDef { Id = "atk_4_execute", Branch = "Attack", Tier = 4, Name = "湮灭裁决", MaxRank = 1, PerRankValue = 0.15f, IsSpecial = true, PrereqId = "atk_3_combo" },

            // Element (9 nodes, Tier 1-4)
            new SkillNodeDef { Id = "ele_1_affinity", Branch = "Element", Tier = 1, Name = "元素亲和", MaxRank = 5, PerRankValue = 0.02f, IsSpecial = true, PrereqId = "" },
            new SkillNodeDef { Id = "ele_1_harmony", Branch = "Element", Tier = 1, Name = "能量调和", MaxRank = 5, PerRankValue = 0.02f, IsSpecial = true, PrereqId = "" },
            new SkillNodeDef { Id = "ele_2_fire", Branch = "Element", Tier = 2, Name = "火焰专精", MaxRank = 5, PerRankValue = 0.04f, TargetStat = StatId.DmgFire, ModKind = ModKind.Inc, PrereqId = "ele_1_affinity" },
            new SkillNodeDef { Id = "ele_2_ice", Branch = "Element", Tier = 2, Name = "冰霜专精", MaxRank = 5, PerRankValue = 0.04f, TargetStat = StatId.DmgIce, ModKind = ModKind.Inc, PrereqId = "ele_1_affinity" },
            new SkillNodeDef { Id = "ele_2_lightning", Branch = "Element", Tier = 2, Name = "闪电专精", MaxRank = 5, PerRankValue = 0.04f, TargetStat = StatId.DmgLightning, ModKind = ModKind.Inc, PrereqId = "ele_1_affinity" },
            new SkillNodeDef { Id = "ele_2_ray", Branch = "Element", Tier = 2, Name = "射线专精", MaxRank = 5, PerRankValue = 0.04f, TargetStat = StatId.DmgRay, ModKind = ModKind.Inc, PrereqId = "ele_1_affinity" },
            new SkillNodeDef { Id = "ele_3_chain", Branch = "Element", Tier = 3, Name = "链式反应", MaxRank = 1, PerRankValue = 0.80f, IsSpecial = true, PrereqId = "ele_2_lightning" },
            new SkillNodeDef { Id = "ele_3_sync", Branch = "Element", Tier = 3, Name = "同频协调器", MaxRank = 1, PerRankValue = 0.01f, IsSpecial = true, PrereqId = "ele_2_ray" },
            new SkillNodeDef { Id = "ele_4_annihilate", Branch = "Element", Tier = 4, Name = "元素湮灭", MaxRank = 1, PerRankValue = 0.05f, IsSpecial = true, PrereqId = "ele_3_chain" }
        };

        private static readonly Dictionary<string, SkillNodeDef> _nodeMap = BuildNodeMap();

        private static Dictionary<string, SkillNodeDef> BuildNodeMap()
        {
            Dictionary<string, SkillNodeDef> m = new Dictionary<string, SkillNodeDef>(PassiveNodes.Length);
            for (int i = 0; i < PassiveNodes.Length; i++) m[PassiveNodes[i].Id] = PassiveNodes[i];
            return m;
        }

        public int AvailableSkillPoints;
        public int AvailableAttributePoints;
        public DroneAttackForm SelectedDroneForm = DroneAttackForm.None; // Mutually exclusive (Q8 / F6.3)

        private readonly Dictionary<string, int> _ranks = new Dictionary<string, int>();
        private readonly Dictionary<StatId, int> _attrAlloc = new Dictionary<StatId, int>();

        // Runtime combat trackers for special keystones
        private float _undyingCooldownUntil = -999f;
        private readonly Dictionary<int, int> _annihilationMarks = new Dictionary<int, int>();
        private int _lastSyncTargetId = -1;
        private int _syncStacks = 0;
        private readonly Dictionary<ElementType, float> _recentElements = new Dictionary<ElementType, float>();

        public void ConsumeSkillBook(int skillPts, int attrPts)
        {
            AvailableSkillPoints += Math.Max(0, skillPts);
            AvailableAttributePoints += Math.Max(0, attrPts);
        }

        public int GetRank(string nodeId)
        {
            int r;
            return _ranks.TryGetValue(nodeId, out r) ? r : 0;
        }

        public bool CanAllocateNode(string nodeId)
        {
            SkillNodeDef def;
            if (!_nodeMap.TryGetValue(nodeId, out def)) return false;
            if (AvailableSkillPoints <= 0) return false;
            int cur = GetRank(nodeId);
            if (cur >= def.MaxRank) return false;
            if (!string.IsNullOrEmpty(def.PrereqId) && GetRank(def.PrereqId) <= 0) return false;
            return true;
        }

        public bool TryAllocateNode(string nodeId)
        {
            if (!CanAllocateNode(nodeId)) return false;
            AvailableSkillPoints--;
            _ranks[nodeId] = GetRank(nodeId) + 1;
            return true;
        }

        public void SelectDroneForm(DroneAttackForm form)
        {
            SelectedDroneForm = form;
        }

        public bool TryAllocateAttribute(StatId stat, int points = 1)
        {
            if (points <= 0 || AvailableAttributePoints < points) return false;
            AvailableAttributePoints -= points;
            int cur;
            _attrAlloc.TryGetValue(stat, out cur);
            _attrAlloc[stat] = cur + points;
            return true;
        }

        public int ResetAttributes()
        {
            int refunded = 0;
            foreach (KeyValuePair<StatId, int> kv in _attrAlloc) refunded += kv.Value;
            _attrAlloc.Clear();
            AvailableAttributePoints += refunded;
            return refunded;
        }

        public void ApplyTo(StatSheet stats)
        {
            stats.RemoveSource(SkillSourceId);
            stats.RemoveSource(AttrSourceId);

            // 1. Passive skill nodes
            foreach (KeyValuePair<string, int> kv in _ranks)
            {
                if (kv.Value <= 0) continue;
                SkillNodeDef def = _nodeMap[kv.Key];
                int rank = kv.Value;

                if (def.Id == "ele_1_affinity")
                {
                    float bonus = rank * def.PerRankValue;
                    stats.AddModifier(new StatModifier(SkillSourceId, StatId.DmgFire, ModKind.Inc, bonus));
                    stats.AddModifier(new StatModifier(SkillSourceId, StatId.DmgIce, ModKind.Inc, bonus));
                    stats.AddModifier(new StatModifier(SkillSourceId, StatId.DmgLightning, ModKind.Inc, bonus));
                    stats.AddModifier(new StatModifier(SkillSourceId, StatId.DmgRay, ModKind.Inc, bonus));
                }
                else if (def.Id == "ele_1_harmony")
                {
                    float bonus = rank * def.PerRankValue;
                    stats.AddModifier(new StatModifier(SkillSourceId, StatId.ResFire, ModKind.Flat, bonus));
                    stats.AddModifier(new StatModifier(SkillSourceId, StatId.ResIce, ModKind.Flat, bonus));
                    stats.AddModifier(new StatModifier(SkillSourceId, StatId.ResLightning, ModKind.Flat, bonus));
                    stats.AddModifier(new StatModifier(SkillSourceId, StatId.ResRay, ModKind.Flat, bonus));
                }
                else if (!def.IsSpecial)
                {
                    stats.AddModifier(new StatModifier(SkillSourceId, def.TargetStat, def.ModKind, rank * def.PerRankValue));
                    if (def.HasSecondaryStat)
                    {
                        stats.AddModifier(new StatModifier(SkillSourceId, def.SecondaryStat, def.SecondaryModKind, rank * def.SecondaryPerRankValue));
                    }
                }
            }

            // 2. Attribute allocations (F6.5)
            foreach (KeyValuePair<StatId, int> kv in _attrAlloc)
            {
                float perPoint = kv.Key == StatId.HP ? 25f : (kv.Key == StatId.BaseDamage ? 5f : (kv.Key == StatId.Armor ? 4f : 0.005f));
                stats.AddModifier(new StatModifier(AttrSourceId, kv.Key, ModKind.Flat, kv.Value * perPoint));
            }
        }

        // --- Special Keystone Combat Helpers (F6.4) ---

        /// <summary>
        /// 不屈意志: On lethal damage, 10% chance to survive at 1 HP + 2s invincibility, CD 120s.
        /// </summary>
        public bool TryTriggerUndyingWill(float nowSec, IRandom rng)
        {
            if (GetRank("surv_3_undying") <= 0) return false;
            if (nowSec < _undyingCooldownUntil) return false;
            if (rng != null && rng.Chance(0.10f))
            {
                _undyingCooldownUntil = nowSec + 120.0f;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 湮灭裁决: Mark crit target; at 5 marks detonate for 15% target max HP, execute if target HP < 15% max HP.
        /// </summary>
        public float RecordCritForAnnihilation(int targetId, float targetCurrentHp, float targetMaxHp, out bool executed)
        {
            executed = false;
            if (GetRank("atk_4_execute") <= 0) return 0f;

            int stacks;
            _annihilationMarks.TryGetValue(targetId, out stacks);
            stacks++;
            if (stacks < 5)
            {
                _annihilationMarks[targetId] = stacks;
                return 0f;
            }
            _annihilationMarks[targetId] = 0;

            if (targetMaxHp > 0f && (targetCurrentHp / targetMaxHp) < 0.15f)
            {
                executed = true;
                return targetCurrentHp;
            }
            return targetMaxHp * 0.15f;
        }

        /// <summary>
        /// 同频协调器: Hitting the same target stacks +1% damage up to 10 stacks (+10%).
        /// </summary>
        public float RecordSameTargetHit(int targetId)
        {
            if (GetRank("ele_3_sync") <= 0) return 0f;
            if (targetId == _lastSyncTargetId)
            {
                if (_syncStacks < 10) _syncStacks++;
            }
            else
            {
                _lastSyncTargetId = targetId;
                _syncStacks = 1;
            }
            return _syncStacks * 0.01f;
        }

        /// <summary>
        /// 元素湮灭: Each distinct elemental damage applied within last 5s grants +5% damage.
        /// </summary>
        public float RecordElementApplied(ElementType elem, float nowSec)
        {
            if (GetRank("ele_4_annihilate") <= 0 || elem == ElementType.Physical) return 0f;
            _recentElements[elem] = nowSec + 5.0f;
            int activeCount = 0;
            foreach (KeyValuePair<ElementType, float> kv in _recentElements)
            {
                if (kv.Value >= nowSec) activeCount++;
            }
            return activeCount * 0.05f;
        }

        /// <summary>
        /// 链式反应: On crit, conduct elemental damage to up to 3 extra targets (80% base, -30% per hop).
        /// </summary>
        public float[] ComputeChainReactionMultipliers()
        {
            if (GetRank("ele_3_chain") <= 0) return new float[0];
            return new float[] { 0.80f, 0.80f * 0.70f, 0.80f * 0.70f * 0.70f };
        }
    }
}
