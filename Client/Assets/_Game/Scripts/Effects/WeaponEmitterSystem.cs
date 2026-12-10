using System;
using Leidian.Core;
using Leidian.Numeric;

namespace Leidian.Effects
{
    public enum EmitterType
    {
        TeslaCoil = 0,            // 特斯拉线圈：穿透闪电
        FaradayCage = 1,          // 法拉第笼：球状闪电
        Flamethrower = 2,         // 火焰喷射器：持续焚烧火焰
        RotaryDetonation = 3,     // 旋转爆震：命中爆炸火焰弹
        SuperconductOverload = 4, // 超导过载：冻气，冻结时枪械额外增伤
        NitrogenCompress = 5,     // 氮气压缩：冷冻弹，减速并概率冻结
        OverloadResonator = 6,    // 过载谐振腔：持续激光，射线+火焰双伤
        PulseCoordinator = 7      // 脉冲协调器：穿透脉冲，伤害逐级减半(100%->50%->25%)
    }

    public sealed class EmitterProfile
    {
        public EmitterType Type;
        public string Name;
        public ElementType PrimaryElement;
        public ElementType SecondaryElement; // Non-Physical for OverloadResonator (Ray + Fire)
        public float SecondaryRatio;
        public bool Pierces;
        public float PierceDecayFactor;      // 0.5 for PulseCoordinator
        public float AoeRadius;
        public float FreezeChance;
        public float FrozenBonusMore;        // SuperconductOverload bonus vs frozen enemies
        public float BurnDpsRatio;
    }

    public struct EmitterHitOutcome
    {
        public float PrimaryMultiplier;
        public float SecondaryFireMultiplier;
        public bool TriggerAoeExplosion;
        public float AoeRadius;
        public bool AppliedFreeze;
        public bool AppliedBurn;
        public bool AppliedSlow;
    }

    /// <summary>
    /// Implements all 8 elemental weapon emitter behaviors from design doc (F5.7).
    /// </summary>
    public static class WeaponEmitterSystem
    {
        private static readonly EmitterProfile[] _profiles = new EmitterProfile[]
        {
            new EmitterProfile { Type = EmitterType.TeslaCoil, Name = "特斯拉线圈", PrimaryElement = ElementType.Lightning, SecondaryElement = ElementType.Physical, Pierces = true },
            new EmitterProfile { Type = EmitterType.FaradayCage, Name = "法拉第笼", PrimaryElement = ElementType.Lightning, SecondaryElement = ElementType.Physical, AoeRadius = 1.8f },
            new EmitterProfile { Type = EmitterType.Flamethrower, Name = "火焰喷射器", PrimaryElement = ElementType.Fire, SecondaryElement = ElementType.Physical, Pierces = true, AoeRadius = 1.2f, BurnDpsRatio = 0.25f },
            new EmitterProfile { Type = EmitterType.RotaryDetonation, Name = "旋转爆震", PrimaryElement = ElementType.Fire, SecondaryElement = ElementType.Physical, AoeRadius = 2.4f, BurnDpsRatio = 0.15f },
            new EmitterProfile { Type = EmitterType.SuperconductOverload, Name = "超导过载", PrimaryElement = ElementType.Ice, SecondaryElement = ElementType.Physical, Pierces = true, AoeRadius = 1.4f, FreezeChance = 0.20f, FrozenBonusMore = 0.45f },
            new EmitterProfile { Type = EmitterType.NitrogenCompress, Name = "氮气压缩", PrimaryElement = ElementType.Ice, SecondaryElement = ElementType.Physical, AoeRadius = 1.0f, FreezeChance = 0.35f },
            new EmitterProfile { Type = EmitterType.OverloadResonator, Name = "过载谐振腔", PrimaryElement = ElementType.Ray, SecondaryElement = ElementType.Fire, SecondaryRatio = 0.35f, Pierces = true, AoeRadius = 0.4f, BurnDpsRatio = 0.10f },
            new EmitterProfile { Type = EmitterType.PulseCoordinator, Name = "脉冲协调器", PrimaryElement = ElementType.Ray, SecondaryElement = ElementType.Physical, Pierces = true, PierceDecayFactor = 0.50f }
        };

        public static EmitterProfile GetProfile(EmitterType type)
        {
            return _profiles[(int)type];
        }

        /// <summary>
        /// Evaluates damage scaling and status procs for the N-th pierced target (0-based).
        /// </summary>
        public static EmitterHitOutcome EvaluateHit(EmitterType type, int pierceIndex, bool targetIsFrozen, IRandom rng)
        {
            EmitterProfile p = GetProfile(type);
            float mult = 1.0f;

            // PulseCoordinator: 1st hit = 100%, 2nd = 50%, 3rd = 25%...
            if (p.PierceDecayFactor > 0f && pierceIndex > 0)
            {
                mult = (float)Math.Pow(1.0 - p.PierceDecayFactor, pierceIndex);
            }

            // SuperconductOverload: extra damage to frozen targets
            if (p.FrozenBonusMore > 0f && targetIsFrozen)
            {
                mult *= (1.0f + p.FrozenBonusMore);
            }

            bool froze = p.FreezeChance > 0f && rng != null && rng.Chance(p.FreezeChance);
            bool burned = p.BurnDpsRatio > 0f;
            bool slowed = p.PrimaryElement == ElementType.Ice;

            return new EmitterHitOutcome
            {
                PrimaryMultiplier = mult,
                SecondaryFireMultiplier = p.SecondaryElement == ElementType.Fire ? mult * p.SecondaryRatio : 0f,
                TriggerAoeExplosion = p.AoeRadius > 0f && !p.Pierces,
                AoeRadius = p.AoeRadius,
                AppliedFreeze = froze,
                AppliedBurn = burned,
                AppliedSlow = slowed
            };
        }
    }
}
