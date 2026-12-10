using System;
using Leidian.Config;

namespace Leidian.Numeric
{
    /// <summary>
    /// Combat Power formula (F2.6 / Q16): Power = round(sqrt(ExpectedDPS * EHP) * scale).
    /// Mirrored identically in Go server (Server/internal/player/power.go).
    /// </summary>
    public static class PowerCalculator
    {
        public static int ComputePower(StatSheet stats, GlobalConfig cfg = null)
        {
            if (cfg == null) cfg = GlobalConfig.Default;

            double baseDmg = Math.Max(1.0, stats.GetValue(StatId.BaseDamage));
            double atkSpeed = Math.Max(0.1, stats.GetValue(StatId.AttackSpeed));
            double critRate = Math.Min(1.0, Math.Max(0.0, stats.GetValue(StatId.CritRate)));
            double critMult = cfg.critBaseMultiplier + Math.Max(0.0, stats.GetValue(StatId.CritDmg));
            double critExpect = 1.0 + critRate * (critMult - 1.0);

            // Average elemental bonus
            double elemAvg = (
                Math.Max(0.0, stats.GetValue(StatId.DmgFire)) +
                Math.Max(0.0, stats.GetValue(StatId.DmgIce)) +
                Math.Max(0.0, stats.GetValue(StatId.DmgLightning)) +
                Math.Max(0.0, stats.GetValue(StatId.DmgRay))
            ) * 0.25;

            double expectedDps = baseDmg * atkSpeed * critExpect * (1.0 + elemAvg);

            double hp = Math.Max(1.0, stats.GetValue(StatId.HP));
            double shield = Math.Max(0.0, stats.GetValue(StatId.ShieldMax) + stats.GetValue(StatId.TrueShield));
            double armor = Math.Max(0.0, stats.GetValue(StatId.Armor));
            double armorRed = Math.Min(armor / (armor + 100.0), cfg.armorReductionCap);
            double dmgRed = Math.Min(0.75, Math.Max(0.0, stats.GetValue(StatId.DmgReduction)));
            double dodge = Math.Min(0.60, Math.Max(0.0, stats.GetValue(StatId.DodgeChance)));

            double mitigator = (1.0 - armorRed) * (1.0 - dmgRed) * (1.0 - dodge);
            if (mitigator < 0.05) mitigator = 0.05;
            double ehp = (hp + shield) / mitigator;

            double power = Math.Sqrt(expectedDps * ehp) * cfg.powerFormulaScale;
            return (int)Math.Round(power);
        }
    }
}
