using System;
using System.Collections.Generic;
using Leidian.Config;
using Leidian.Core;
using Leidian.Numeric;

namespace Leidian.Effects
{
    public enum TriggerType
    {
        OnEquip = 0,
        OnStatCalc = 1,
        OnNormalAttack = 2,
        OnBulletHit = 3,
        OnCrit = 4,
        OnElementalHit = 5,
        OnLightningHit = 6,
        OnChainLightning = 7,
        OnKill = 8,
        OnDodge = 9,
        OnUltimateStart = 10,
        OnFirstHitInUltimate = 11,
        OnShieldBreak = 12,
        OnLethalDamage = 13,
        OnBurnEnd = 14,
        OnDroneAttack = 15
    }

    public struct EffectEvent
    {
        public TriggerType Trigger;
        public int SourceEntityId;
        public int TargetEntityId;
        public float Value;
        public float SecondaryValue;
        public ElementType Element;
        public bool TargetIsBroken;
        public bool Handled;
    }

    public delegate bool EffectCondition(ref EffectEvent evt, IRandom rng);
    public delegate void EffectAction(ref EffectEvent evt, EffectRuntime runtime);

    public sealed class EffectRule
    {
        public int Id;
        public string Code;
        public TriggerType Trigger;
        public EffectCondition Condition;
        public EffectAction Action;
        public float CooldownSec;
        public float LastFiredTime;
    }

    /// <summary>
    /// Unified Trigger -> Condition -> Action engine for affixes, powers, skills, and buffs (F5.5).
    /// Enforces a hard chain depth cap (default 5) to prevent infinite trigger loops.
    /// </summary>
    public sealed class EffectRuntime
    {
        private readonly Dictionary<TriggerType, List<EffectRule>> _rulesByTrigger = new Dictionary<TriggerType, List<EffectRule>>();
        private readonly IRandom _rng;
        private readonly int _maxChainDepth;
        private int _currentDepth;
        private float _nowSec;

        public int TotalFiredCount { get; private set; }
        public int ChainCapHits { get; private set; }
        public float CurrentTimeSec { get { return _nowSec; } }

        public EffectRuntime(IRandom rng, GlobalConfig cfg = null)
        {
            _rng = rng ?? new XorShift64Random(12345UL);
            _maxChainDepth = (cfg ?? GlobalConfig.Default).maxEffectChainDepth;
        }

        public void SetTime(float nowSec)
        {
            _nowSec = nowSec;
        }

        public void Register(EffectRule rule)
        {
            if (rule == null || rule.Action == null) return;
            List<EffectRule> list;
            if (!_rulesByTrigger.TryGetValue(rule.Trigger, out list))
            {
                list = new List<EffectRule>(8);
                _rulesByTrigger[rule.Trigger] = list;
            }
            rule.LastFiredTime = -9999f;
            list.Add(rule);
        }

        public void UnregisterById(int id)
        {
            foreach (KeyValuePair<TriggerType, List<EffectRule>> kv in _rulesByTrigger)
            {
                List<EffectRule> list = kv.Value;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    if (list[i].Id == id) list.RemoveAt(i);
                }
            }
        }

        public void Clear()
        {
            _rulesByTrigger.Clear();
            _currentDepth = 0;
        }

        public void Dispatch(ref EffectEvent evt)
        {
            if (_currentDepth >= _maxChainDepth)
            {
                ChainCapHits++;
                return;
            }

            List<EffectRule> list;
            if (!_rulesByTrigger.TryGetValue(evt.Trigger, out list) || list.Count == 0) return;

            _currentDepth++;
            try
            {
                for (int i = 0; i < list.Count; i++)
                {
                    EffectRule rule = list[i];
                    if (rule.CooldownSec > 0f && (_nowSec - rule.LastFiredTime) < rule.CooldownSec)
                    {
                        continue;
                    }
                    if (rule.Condition != null && !rule.Condition(ref evt, _rng))
                    {
                        continue;
                    }
                    rule.LastFiredTime = _nowSec;
                    TotalFiredCount++;
                    rule.Action(ref evt, this);
                }
            }
            finally
            {
                _currentDepth--;
            }
        }
    }

    public struct FighterSnapshot
    {
        public float TimeSec;
        public float PosX;
        public float PosY;
        public float CurrentHp;
        public float CurrentShield;
    }

    /// <summary>
    /// Ring buffer storing fighter state snapshots every 0.1s for up to 2.0s for the Black Hole
    /// dungeon power "时空回溯" (F5.4).
    /// </summary>
    public sealed class TimeRewindBuffer
    {
        private readonly FighterSnapshot[] _ring;
        private readonly float _sampleInterval;
        private readonly float _maxWindowSec;
        private int _head;
        private int _count;
        private float _lastSampleTime = -999f;

        public TimeRewindBuffer(float maxWindowSec = 2.0f, float sampleIntervalSec = 0.1f)
        {
            _maxWindowSec = maxWindowSec;
            _sampleInterval = sampleIntervalSec > 0.01f ? sampleIntervalSec : 0.1f;
            int cap = (int)Math.Ceiling(_maxWindowSec / _sampleInterval) + 2;
            _ring = new FighterSnapshot[cap];
        }

        public void Clear()
        {
            _head = 0;
            _count = 0;
            _lastSampleTime = -999f;
        }

        public void RecordIfDue(FighterSnapshot snap)
        {
            if (_count > 0 && (snap.TimeSec - _lastSampleTime) < _sampleInterval * 0.99f)
            {
                return;
            }
            _ring[_head] = snap;
            _head = (_head + 1) % _ring.Length;
            if (_count < _ring.Length) _count++;
            _lastSampleTime = snap.TimeSec;
        }

        /// <summary>
        /// Computes rewind seconds proportional to remaining energy ratio (clamped to maxWindowSec)
        /// and returns the closest recorded snapshot.
        /// </summary>
        public bool TryRewind(float nowSec, float energyRatio, out FighterSnapshot target, out float actualRewindSec)
        {
            target = default(FighterSnapshot);
            actualRewindSec = 0f;
            if (_count == 0 || energyRatio <= 0f) return false;

            float clampedRatio = energyRatio > 1f ? 1f : energyRatio;
            actualRewindSec = clampedRatio * _maxWindowSec;
            float desiredTime = nowSec - actualRewindSec;

            FighterSnapshot best = _ring[(_head - 1 + _ring.Length) % _ring.Length];
            float bestDiff = Math.Abs(best.TimeSec - desiredTime);

            for (int i = 0; i < _count; i++)
            {
                int idx = (_head - 1 - i + _ring.Length * 2) % _ring.Length;
                FighterSnapshot s = _ring[idx];
                float diff = Math.Abs(s.TimeSec - desiredTime);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    best = s;
                }
            }
            target = best;
            return true;
        }
    }
}
