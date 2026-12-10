using System;
using Leidian.Config;
using Leidian.Core;

namespace Leidian.Numeric
{
    public struct AttackContext
    {
        public float WeaponDamage;
        public float SkillCoef;
        public float ElementCoef;
        public ElementType Element;

        public float IncSum;                // Additive Inc sum (e.g. 0.30 for +30%)
        public float MoreProduct;           // Multiplicative More product (e.g. 1.155)
        public float BreakBonus;            // Extra break multiplier above 1.2 (e.g. +0.20 => 1.4)
        public float CritRate;              // [0, 1]
        public float CritDmgBonus;          // Bonus above 1.5x base (e.g. 0.0 => 1.5x, 0.5 => 2.0x)
        public float DirectAmp;             // Direct final damage amp (e.g. 0.30 => *1.3)

        // Suppress inputs
        public float MaxHP;
        public float TrueShield;
        public float SuppressRate;          // Default 0.03
        public float SuppressSkillCoef;     // e.g. 2.0 for 200%
        public float SuppressIncBonus;      // e.g. 0.30 for +30%
        public bool ForceCrit;
        public bool ForceSuppress;
        public float ArmorPen;              // [0, 1] ignores target armor fraction
    }

    public struct DefenseContext
    {
        public float Armor;
        public float ArmorK;                // Stage-scaled K in Armor/(Armor+K) (Q3)
        public float ElementResist;         // [0, 0.75]
        public float OtherReductionProduct; // Π(1 - otherRed), e.g. 0.88 for 12% reduction
        public bool IsBroken;
        public float StateMultiplier;       // >= 1.0 (from Burn/Freeze/Stun/Paralyze/Prism)
    }

    public struct DamageResult
    {
        public float FinalDamage;
        public float NormalPart;
        public float SuppressPart;
        public bool IsCrit;
        public bool IsSuppress;
        public ElementType Element;
    }

    /// <summary>
    /// Full combat damage calculator implementing F2.2, F2.3, F2.5 and Q1-Q4.
    /// </summary>
    public static class DamageCalculator
    {
        public static DamageResult Compute(AttackContext a, DefenseContext d, IRandom rng, GlobalConfig cfg = null, bool expectedMode = false)
        {
            if (cfg == null) cfg = GlobalConfig.Default;

            float elemCoef = a.Element != ElementType.Physical ? (a.ElementCoef > 0f ? a.ElementCoef : 1f) : 1f;
            float baseDmg = a.WeaponDamage * a.SkillCoef * elemCoef;

            float inc = 1.0f + a.IncSum;
            float more = a.MoreProduct > 0f ? a.MoreProduct : 1.0f;
            float brk = d.IsBroken ? (cfg.breakBaseMultiplier + a.BreakBonus) : 1.0f;
            float state = d.StateMultiplier > 0f ? d.StateMultiplier : 1.0f;

            float clampedCritRate = Clamp01(a.CritRate);
            float critFullMult = cfg.critBaseMultiplier + a.CritDmgBonus;
            bool isCrit = false;
            float critFactor;
            if (expectedMode)
            {
                critFactor = 1.0f + clampedCritRate * (critFullMult - 1.0f);
                isCrit = clampedCritRate > 0f;
            }
            else
            {
                isCrit = a.ForceCrit || (rng != null && rng.Chance(clampedCritRate));
                critFactor = isCrit ? critFullMult : 1.0f;
            }

            float normalRaw = baseDmg * inc * more * brk * state * critFactor;

            // Suppress calculation (F2.3)
            float suppressRaw = 0f;
            bool isSuppress = false;
            float effectiveArmor = Math.Max(0f, d.Armor * (1.0f - Clamp01(a.ArmorPen)));
            if (a.SuppressSkillCoef > 0f)
            {
                if (expectedMode)
                {
                    float sr = Clamp01(a.SuppressRate);
                    if (sr > 0f)
                    {
                        isSuppress = true;
                        suppressRaw = ComputeSuppressRaw(a.MaxHP, a.TrueShield, a.SuppressSkillCoef, a.SuppressIncBonus, effectiveArmor, cfg.suppressArmorDivisor) * sr;
                    }
                }
                else
                {
                    isSuppress = a.ForceSuppress || (rng != null && rng.Chance(a.SuppressRate));
                    if (isSuppress)
                    {
                        suppressRaw = ComputeSuppressRaw(a.MaxHP, a.TrueShield, a.SuppressSkillCoef, a.SuppressIncBonus, effectiveArmor, cfg.suppressArmorDivisor);
                    }
                }
            }

            // Defense chain (F2.5 & Q2 & Q3)
            float armorK = d.ArmorK > 0f ? d.ArmorK : 50.0f;
            float armorRed = Math.Min(effectiveArmor / (effectiveArmor + armorK), cfg.armorReductionCap);
            float resistRed = Math.Min(Math.Max(0f, d.ElementResist), cfg.resistReductionCap);
            float otherProd = d.OtherReductionProduct > 0f ? d.OtherReductionProduct : 1.0f;

            // Q2: Suppress already includes 1/(1+Armor/50), so only normalRaw multiplies (1 - armorRed)
            float afterArmor = normalRaw * (1.0f - armorRed) + suppressRaw;
            float finalDmg = afterArmor * (1.0f - resistRed) * otherProd * (1.0f + a.DirectAmp);

            return new DamageResult
            {
                FinalDamage = Math.Max(0f, finalDmg),
                NormalPart = normalRaw,
                SuppressPart = suppressRaw,
                IsCrit = isCrit,
                IsSuppress = isSuppress,
                Element = a.Element
            };
        }

        public static float ComputeSuppressRaw(float maxHp, float trueShield, float skillSuppressCoef, float suppressIncBonus, float targetArmor, float divisor = 50.0f)
        {
            return (maxHp + trueShield) * skillSuppressCoef * (1.0f + suppressIncBonus) / (1.0f + Math.Max(0f, targetArmor) / divisor);
        }

        /// <summary>
        /// Exact reproduction of the design document worked example (Page 9):
        /// (1000 * 1.3 * 1.155 * 1.4 * 1.25 + 200) * 0.7 * 0.9 * 0.88 ≈ 1905.
        /// Used as a regression verification checkpoint (F2.2).
        /// </summary>
        public static float ComputeLegacyDocFormula(
            float baseDamage,
            float incSum,
            float moreProduct,
            float breakMultiplier,
            float critRate,
            float critMultiplier,
            float flatSuppressDamage,
            float armorReduction,
            float resistReduction,
            float otherReduction)
        {
            float critExpected = 1.0f + critRate * (critMultiplier - 1.0f);
            float normal = baseDamage * (1.0f + incSum) * moreProduct * breakMultiplier * critExpected;
            float total = normal + flatSuppressDamage;
            return total * (1.0f - armorReduction) * (1.0f - resistReduction) * (1.0f - otherReduction);
        }

        private static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }
    }
}
