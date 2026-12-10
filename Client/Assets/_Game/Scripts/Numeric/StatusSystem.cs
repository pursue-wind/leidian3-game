using System;
using System.Collections.Generic;
using Leidian.Config;

namespace Leidian.Numeric
{
    public enum StatusType
    {
        Broken = 0,     // 战损
        Burn = 1,       // 燃烧
        Freeze = 2,     // 冰冻
        Stun = 3,       // 眩晕
        Paralyze = 4,   // 麻痹
        Prism = 5       // 棱镜
    }

    public sealed class StatusInstance
    {
        public StatusType Type;
        public float RemainingSec;
        public int Stacks;
        public int MaxStacks;
        public float DamageMultiplier;
        public float DotDps;
    }

    /// <summary>
    /// Tracks active combat statuses on an entity with duration, stacking, control extension, and expire hooks (F2.4).
    /// </summary>
    public sealed class StatusContainer
    {
        private readonly Dictionary<StatusType, StatusInstance> _active = new Dictionary<StatusType, StatusInstance>();
        private readonly HashSet<StatusType> _immunities = new HashSet<StatusType>();
        private readonly List<StatusType> _expiredBuffer = new List<StatusType>(6);

        public event Action<StatusType> OnStatusApplied;
        public event Action<StatusType> OnStatusExpired;

        public void SetImmune(StatusType type, bool immune)
        {
            if (immune) _immunities.Add(type);
            else _immunities.Remove(type);
        }

        public bool IsImmune(StatusType type)
        {
            return _immunities.Contains(type);
        }

        public bool HasStatus(StatusType type)
        {
            return _active.ContainsKey(type);
        }

        public bool IsControlled()
        {
            return HasStatus(StatusType.Freeze) || HasStatus(StatusType.Stun) || HasStatus(StatusType.Paralyze);
        }

        public StatusInstance GetStatus(StatusType type)
        {
            StatusInstance inst;
            return _active.TryGetValue(type, out inst) ? inst : null;
        }

        public bool Apply(StatusType type, float baseDurationSec, float controlDurationBonus, float customMultiplier = -1f, float dotDps = 0f, int maxStacks = 1)
        {
            if (_immunities.Contains(type)) return false;

            float duration = baseDurationSec;
            if (IsControlStatus(type) && controlDurationBonus > 0f)
            {
                duration *= (1.0f + controlDurationBonus);
            }

            float mult = customMultiplier > 0f ? customMultiplier : GlobalConfig.Default.defaultStateMultiplier;
            StatusInstance inst;
            if (_active.TryGetValue(type, out inst))
            {
                inst.RemainingSec = Math.Max(inst.RemainingSec, duration);
                if (inst.Stacks < inst.MaxStacks) inst.Stacks++;
                if (dotDps > inst.DotDps) inst.DotDps = dotDps;
                if (mult > inst.DamageMultiplier) inst.DamageMultiplier = mult;
            }
            else
            {
                inst = new StatusInstance
                {
                    Type = type,
                    RemainingSec = duration,
                    Stacks = 1,
                    MaxStacks = Math.Max(1, maxStacks),
                    DamageMultiplier = mult,
                    DotDps = dotDps
                };
                _active[type] = inst;
            }

            if (OnStatusApplied != null) OnStatusApplied(type);
            return true;
        }

        public float Tick(float dt)
        {
            if (dt <= 0f || _active.Count == 0) return 0f;
            float totalDotDamage = 0f;
            _expiredBuffer.Clear();

            foreach (KeyValuePair<StatusType, StatusInstance> kv in _active)
            {
                StatusInstance inst = kv.Value;
                if (inst.DotDps > 0f)
                {
                    totalDotDamage += inst.DotDps * inst.Stacks * dt;
                }
                inst.RemainingSec -= dt;
                if (inst.RemainingSec <= 0f)
                {
                    _expiredBuffer.Add(kv.Key);
                }
            }

            for (int i = 0; i < _expiredBuffer.Count; i++)
            {
                StatusType st = _expiredBuffer[i];
                _active.Remove(st);
                if (OnStatusExpired != null) OnStatusExpired(st);
            }

            return totalDotDamage;
        }

        /// <summary>
        /// Computes combined multiplicative state damage factor for non-Broken statuses (Burn/Freeze/Stun/Paralyze/Prism).
        /// </summary>
        public float GetNonBrokenStateMultiplier()
        {
            float product = 1.0f;
            foreach (KeyValuePair<StatusType, StatusInstance> kv in _active)
            {
                if (kv.Key == StatusType.Broken) continue;
                product *= kv.Value.DamageMultiplier;
            }
            return product;
        }

        public static bool IsControlStatus(StatusType type)
        {
            return type == StatusType.Freeze || type == StatusType.Stun || type == StatusType.Paralyze;
        }

        public int ActiveCount { get { return _active.Count; } }
    }
}
