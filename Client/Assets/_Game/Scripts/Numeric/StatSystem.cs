using System;
using System.Collections.Generic;

namespace Leidian.Numeric
{
    public enum ElementType
    {
        Physical = 0,
        Fire = 1,
        Ice = 2,
        Lightning = 3,
        Ray = 4
    }

    public enum ModKind
    {
        Flat = 0,
        Inc = 1,
        More = 2
    }

    /// <summary>
    /// Full stat set from design doc (18 core stats + affix-derived stats).
    /// </summary>
    public enum StatId
    {
        HP = 0,
        Armor = 1,
        ResFire = 2,
        ResIce = 3,
        ResLightning = 4,
        ResRay = 5,
        DmgReduction = 6,
        BaseDamage = 7,
        MoveSpeed = 8,
        ManeuverSpeed = 9,
        CritRate = 10,
        CritDmg = 11,
        BreakRate = 12,
        BreakDmg = 13,
        SuppressRate = 14,
        SuppressDmg = 15,
        Cooldown = 16,
        DmgFire = 17,
        DmgIce = 18,
        DmgLightning = 19,
        DmgRay = 20,

        // Derived / equipment / resource stats
        AttackSpeed = 21,
        ShieldMax = 22,
        TrueShield = 23,
        EnergyMax = 24,
        EnergyRegen = 25,
        UltRegen = 26,
        HpRegen = 27,
        DodgeChance = 28,
        ControlDuration = 29,
        ArmorPen = 30,
        DmgVsElite = 31,
        DmgVsHealthy = 32,
        DmgVsControlled = 33,
        DmgVsBoss = 34,
        DroneEnergyCostRed = 35,
        HealOnKill = 36,
        EnergyOnKill = 37,
        MoveSpeedOnEliteKill = 38,
        DodgeCdrOnKill = 39,
        UltCdrOnDodgeThrough = 40,
        SkillLevel = 41,
        CritRestoreEnergy = 42,

        Count = 43
    }

    public struct StatModifier
    {
        public int SourceId;
        public StatId Stat;
        public ModKind Kind;
        public float Value;

        public StatModifier(int sourceId, StatId stat, ModKind kind, float value)
        {
            SourceId = sourceId;
            Stat = stat;
            Kind = kind;
            Value = value;
        }
    }

    /// <summary>
    /// Single stat with Flat + Inc (additive) + More (multiplicative).
    /// Recomputes from modifier list on dirty to guarantee zero float drift across 10k+ add/remove ops (F2.1).
    /// </summary>
    public sealed class Stat
    {
        private float _baseValue;
        private readonly List<StatModifier> _mods = new List<StatModifier>(8);
        private bool _dirty = true;
        private float _cachedValue;
        private float _cachedIncSum;
        private float _cachedMoreProduct = 1.0f;

        public Stat(float baseValue)
        {
            _baseValue = baseValue;
        }

        public float BaseValue
        {
            get { return _baseValue; }
            set
            {
                _baseValue = value;
                _dirty = true;
            }
        }

        public float Value
        {
            get
            {
                if (_dirty) Recalc();
                return _cachedValue;
            }
        }

        public float IncSum
        {
            get
            {
                if (_dirty) Recalc();
                return _cachedIncSum;
            }
        }

        public float MoreProduct
        {
            get
            {
                if (_dirty) Recalc();
                return _cachedMoreProduct;
            }
        }

        public void AddModifier(StatModifier mod)
        {
            _mods.Add(mod);
            _dirty = true;
        }

        public int RemoveBySource(int sourceId)
        {
            int removed = 0;
            for (int i = _mods.Count - 1; i >= 0; i--)
            {
                if (_mods[i].SourceId == sourceId)
                {
                    _mods.RemoveAt(i);
                    removed++;
                }
            }
            if (removed > 0) _dirty = true;
            return removed;
        }

        public void ClearModifiers()
        {
            if (_mods.Count > 0)
            {
                _mods.Clear();
                _dirty = true;
            }
        }

        private void Recalc()
        {
            double flat = 0.0;
            double inc = 0.0;
            double more = 1.0;

            for (int i = 0; i < _mods.Count; i++)
            {
                StatModifier m = _mods[i];
                switch (m.Kind)
                {
                    case ModKind.Flat:
                        flat += m.Value;
                        break;
                    case ModKind.Inc:
                        inc += m.Value;
                        break;
                    case ModKind.More:
                        more *= (1.0 + m.Value);
                        break;
                }
            }

            _cachedIncSum = (float)inc;
            _cachedMoreProduct = (float)more;
            _cachedValue = (float)((_baseValue + flat) * (1.0 + inc) * more);
            _dirty = false;
        }
    }

    public sealed class StatSheet
    {
        private readonly Stat[] _stats = new Stat[(int)StatId.Count];
        public const int UltimateSourceId = 999001;

        public StatSheet()
        {
            for (int i = 0; i < _stats.Length; i++)
            {
                _stats[i] = new Stat(0f);
            }
            // Sensible default fighter baseline
            SetBase(StatId.HP, 1000f);
            SetBase(StatId.Armor, 50f);
            SetBase(StatId.BaseDamage, 100f);
            SetBase(StatId.MoveSpeed, 6.0f);
            SetBase(StatId.ManeuverSpeed, 12.0f);
            SetBase(StatId.AttackSpeed, 1.0f);
            SetBase(StatId.CritRate, 0.05f);
            SetBase(StatId.CritDmg, 0.0f);       // Bonus above 1.5x base
            SetBase(StatId.SuppressRate, 0.03f); // Design doc default 3%
            SetBase(StatId.EnergyMax, 100f);
            SetBase(StatId.EnergyRegen, 10f);
            SetBase(StatId.UltRegen, 1.0f);
        }

        public void SetBase(StatId id, float value)
        {
            _stats[(int)id].BaseValue = value;
        }

        public Stat GetStat(StatId id)
        {
            return _stats[(int)id];
        }

        public float GetValue(StatId id)
        {
            return _stats[(int)id].Value;
        }

        public void AddModifier(StatModifier mod)
        {
            _stats[(int)mod.Stat].AddModifier(mod);
        }

        public void RemoveSource(int sourceId)
        {
            for (int i = 0; i < _stats.Length; i++)
            {
                _stats[i].RemoveBySource(sourceId);
            }
        }

        /// <summary>
        /// Ultimate skill: +100% all core combat stats via More modifier (F1.6).
        /// </summary>
        public void ApplyUltimateBuff(float bonusMultiplier)
        {
            RemoveUltimateBuff();
            StatId[] affected = new StatId[]
            {
                StatId.HP, StatId.Armor, StatId.BaseDamage, StatId.MoveSpeed,
                StatId.ManeuverSpeed, StatId.AttackSpeed, StatId.ShieldMax,
                StatId.EnergyRegen, StatId.CritRate, StatId.SuppressDmg
            };
            for (int i = 0; i < affected.Length; i++)
            {
                AddModifier(new StatModifier(UltimateSourceId, affected[i], ModKind.More, bonusMultiplier));
            }
        }

        public void RemoveUltimateBuff()
        {
            RemoveSource(UltimateSourceId);
        }

        public float GetElementResist(ElementType element)
        {
            switch (element)
            {
                case ElementType.Fire: return GetValue(StatId.ResFire);
                case ElementType.Ice: return GetValue(StatId.ResIce);
                case ElementType.Lightning: return GetValue(StatId.ResLightning);
                case ElementType.Ray: return GetValue(StatId.ResRay);
                default: return 0f;
            }
        }

        public float GetElementIncBonus(ElementType element)
        {
            switch (element)
            {
                case ElementType.Fire: return GetStat(StatId.DmgFire).IncSum + GetValue(StatId.DmgFire);
                case ElementType.Ice: return GetStat(StatId.DmgIce).IncSum + GetValue(StatId.DmgIce);
                case ElementType.Lightning: return GetStat(StatId.DmgLightning).IncSum + GetValue(StatId.DmgLightning);
                case ElementType.Ray: return GetStat(StatId.DmgRay).IncSum + GetValue(StatId.DmgRay);
                default: return 0f;
            }
        }
    }
}
