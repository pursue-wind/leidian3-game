using System;
using Leidian.Core;
using Leidian.Numeric;

namespace Leidian.Effects
{
    public enum DroneMorphMode
    {
        Standard = 0,
        MeteorShield = 1, // 真实全息 / 恒星级小行星：化身陨石挡弹，禁用普攻
        Blade = 2,        // 纳米战甲 / 蜂后体质：化身刀锋，禁用远程普攻
        MiniHiveDrones = 3, // 蜂巢思维：分裂为2无人机，上限6，继承55%
        ChargedLaser = 4  // 死星-蓄力重击：蓄力3秒发射236%射线激光，CD3秒
    }

    /// <summary>
    /// Mutable combat-time power state operated on by registered power rules (F5.2, F5.3, F5.4, F5.6).
    /// Allows deterministic testing of all 30 powers without Unity MonoBehaviour dependencies.
    /// </summary>
    public sealed class PowerCombatState
    {
        public StatSheet Stats;
        public DroneMorphMode DroneMode = DroneMorphMode.Standard;
        public int ActiveDroneCount = 3;
        public int SplitMiniDroneCount = 0;
        public float MiniDroneInheritRatio = 1.0f;
        public float DroneChargeTimeMultiplier = 1.0f;
        public float DroneDamageBonus = 0.0f;
        public bool DroneAutoAim = false;
        public bool DroneSequentialFire = false;
        public bool DroneConvertFire = false;
        public float DroneBonusFireDmg = 0.0f;
        public float DroneMeteorHpMultiplier = 1.0f;

        public bool AllShieldsAreTrueShield = false;
        public float TrueShieldBonusPct = 0.0f;

        // Weapon / crit / dodge / ult trackers
        public int BrokenCritCounter = 0;
        public bool NextAttackGuaranteedCritAndSuppress = false;
        public float NextAttackSuppressBonus = 0.0f;
        public bool DodgeReplacedWithBlink = false;
        public float DodgeCooldownAddSec = 0.0f;
        public bool SpawnDecoyOnDodge = false;
        public bool HasTimeRewind = false;

        // Telemetry counters for combat feedback & verification tests
        public int BurnAppliedCount;
        public int BreakAppliedCount;
        public int StunAppliedCount;
        public int ExplosionTriggeredCount;
        public float LastExplosionDamage;
        public int ChainLightningBounces;
        public float LastChainDamageMult;
        public int StaticFieldBoltsSpawned;
        public int SlingshotDroneLaunches;
        public int GravityPullCount;
        public int DecoySpawnCount;
        public int ChargedLaserFires;
        public bool LastAttackWasMjolnirChain;
    }

    /// <summary>
    /// Registers all 30 Legendary / Mythic / Dungeon / Mythic-Equip powers onto an EffectRuntime.
    /// IDs match Config/Datas/powers.json (5001..5030).
    /// </summary>
    public static class PowerRegistry
    {
        public const int SourcePowerBase = 50000;

        public static bool RegisterPower(int powerId, EffectRuntime runtime, PowerCombatState state)
        {
            if (runtime == null || state == null) return false;

            switch (powerId)
            {
                // 5001: 超载充能 (机体神话) - 所有护盾视为真护盾，真护盾+50%
                case 5001:
                    state.AllShieldsAreTrueShield = true;
                    state.TrueShieldBonusPct += 0.50f;
                    if (state.Stats != null)
                    {
                        float shield = state.Stats.GetValue(StatId.ShieldMax);
                        state.Stats.AddModifier(new StatModifier(SourcePowerBase + 1, StatId.TrueShield, ModKind.Flat, shield));
                        state.Stats.AddModifier(new StatModifier(SourcePowerBase + 1, StatId.TrueShield, ModKind.Inc, 0.50f));
                    }
                    return true;

                // 5002: 全方位压制 (武器传说) - 对战损目标暴击5次后，下次必暴且压制，压制伤害+200%
                case 5002:
                    runtime.Register(new EffectRule
                    {
                        Id = 5002,
                        Code = "all_round_suppress",
                        Trigger = TriggerType.OnCrit,
                        Condition = (ref EffectEvent e, IRandom _) => e.TargetIsBroken,
                        Action = (ref EffectEvent e, EffectRuntime _) =>
                        {
                            state.BrokenCritCounter++;
                            if (state.BrokenCritCounter >= 5)
                            {
                                state.BrokenCritCounter = 0;
                                state.NextAttackGuaranteedCritAndSuppress = true;
                                state.NextAttackSuppressBonus = 2.00f;
                            }
                        }
                    });
                    return true;

                // 5003: 易燃 (武器传说) - 暴击10%几率点燃，额外30%燃烧伤害
                case 5003:
                    runtime.Register(new EffectRule
                    {
                        Id = 5003,
                        Code = "flammable",
                        Trigger = TriggerType.OnCrit,
                        Condition = (ref EffectEvent e, IRandom rng) => rng.Chance(0.10f),
                        Action = (ref EffectEvent e, EffectRuntime _) =>
                        {
                            state.BurnAppliedCount++;
                            e.SecondaryValue += e.Value * 0.30f;
                        }
                    });
                    return true;

                // 5004: 裂变效应 (武器传说) - 闪电5目标弹跳，每次+5%伤害
                case 5004:
                    runtime.Register(new EffectRule
                    {
                        Id = 5004,
                        Code = "fission_effect",
                        Trigger = TriggerType.OnLightningHit,
                        Action = (ref EffectEvent e, EffectRuntime _) =>
                        {
                            state.ChainLightningBounces = 5;
                            state.LastChainDamageMult = 1.0f + 5 * 0.05f;
                        }
                    });
                    return true;

                // 5005: 行政官的命令 (机动传说) - 暴击率提高 = 移速加成的40%
                case 5005:
                    if (state.Stats != null)
                    {
                        float msInc = state.Stats.GetStat(StatId.MoveSpeed).IncSum;
                        state.Stats.AddModifier(new StatModifier(SourcePowerBase + 5, StatId.CritRate, ModKind.Flat, msInc * 0.40f));
                    }
                    return true;

                // 5006: 时空折跃 (机动神话) - 闪避变瞬移，+25%移速3s，CD+10s
                case 5006:
                    state.DodgeReplacedWithBlink = true;
                    state.DodgeCooldownAddSec += 10.0f;
                    return true;

                // 5007: 全息诱饵 (机动神话) - 闪避留下全息投影3s后爆炸
                case 5007:
                    state.SpawnDecoyOnDodge = true;
                    runtime.Register(new EffectRule
                    {
                        Id = 5007,
                        Code = "holo_decoy",
                        Trigger = TriggerType.OnDodge,
                        Action = (ref EffectEvent e, EffectRuntime _) =>
                        {
                            state.DecoySpawnCount++;
                            state.ExplosionTriggeredCount++;
                        }
                    });
                    return true;

                // 5008: 过载引擎 (反应堆神话) - 终极技能开启时，浮游炮充能-50%，能量回复+15%
                case 5008:
                    runtime.Register(new EffectRule
                    {
                        Id = 5008,
                        Code = "overload_engine",
                        Trigger = TriggerType.OnUltimateStart,
                        Action = (ref EffectEvent e, EffectRuntime _) =>
                        {
                            state.DroneChargeTimeMultiplier *= 0.50f;
                            if (state.Stats != null)
                            {
                                state.Stats.AddModifier(new StatModifier(SourcePowerBase + 8, StatId.EnergyRegen, ModKind.Inc, 0.15f));
                            }
                        }
                    });
                    return true;

                // 5009: 充能协议 (浮游炮传说) - 充能3s发射强力子弹 +30%伤害 CD3s
                case 5009:
                    runtime.Register(new EffectRule
                    {
                        Id = 5009,
                        Code = "charge_protocol",
                        Trigger = TriggerType.OnDroneAttack,
                        CooldownSec = 3.0f,
                        Action = (ref EffectEvent e, EffectRuntime _) => { e.Value *= 1.30f; }
                    });
                    return true;

                // 5010: 追踪协议 (浮游炮传说) - 自动索敌，每个浮游炮 +5%暴击率
                case 5010:
                    state.DroneAutoAim = true;
                    if (state.Stats != null)
                    {
                        state.Stats.AddModifier(new StatModifier(SourcePowerBase + 10, StatId.CritRate, ModKind.Flat, state.ActiveDroneCount * 0.05f));
                    }
                    return true;

                // 5011: 蜂巢思维 (巨蠹蜂巢副本威能 / Q9) - 分裂为2无人机，上限6，继承55%属性
                case 5011:
                    state.DroneMode = DroneMorphMode.MiniHiveDrones;
                    state.SplitMiniDroneCount = Math.Min(6, state.ActiveDroneCount * 2);
                    state.MiniDroneInheritRatio = 0.55f;
                    return true;

                // 5012: 真实全息 (浮游炮神话) - 化身陨石阻挡弹幕
                case 5012:
                    state.DroneMode = DroneMorphMode.MeteorShield;
                    return true;

                // 5013: 王牌ACE (飞控传说) - 元素伤害15%几率施加战损
                case 5013:
                    runtime.Register(new EffectRule
                    {
                        Id = 5013,
                        Code = "ace_pilot",
                        Trigger = TriggerType.OnElementalHit,
                        Condition = (ref EffectEvent e, IRandom rng) => e.Element != ElementType.Physical && rng.Chance(0.15f),
                        Action = (ref EffectEvent e, EffectRuntime _) => { state.BreakAppliedCount++; }
                    });
                    return true;

                // 5014: 定时炸弹 (飞控传说) - 燃烧结束爆炸
                case 5014:
                    runtime.Register(new EffectRule
                    {
                        Id = 5014,
                        Code = "time_bomb",
                        Trigger = TriggerType.OnBurnEnd,
                        Action = (ref EffectEvent e, EffectRuntime _) =>
                        {
                            state.ExplosionTriggeredCount++;
                            state.LastExplosionDamage = e.Value * 1.20f;
                        }
                    });
                    return true;

                // 5015: 加特林协议 (飞控传说) - 浮游炮依次射击 +20%伤害
                case 5015:
                    state.DroneSequentialFire = true;
                    state.DroneDamageBonus += 0.20f;
                    return true;

                // 5016: 燃烧模块 (飞控传说) - 浮游炮转火焰伤害，额外+60%火焰伤害
                case 5016:
                    state.DroneConvertFire = true;
                    state.DroneBonusFireDmg += 0.60f;
                    return true;

                // 5017: 强力闪电 (飞控传说) - 连锁闪电25%几率200%伤害
                case 5017:
                    runtime.Register(new EffectRule
                    {
                        Id = 5017,
                        Code = "strong_lightning",
                        Trigger = TriggerType.OnChainLightning,
                        Condition = (ref EffectEvent e, IRandom rng) => rng.Chance(0.25f),
                        Action = (ref EffectEvent e, EffectRuntime _) =>
                        {
                            e.Value *= 2.0f;
                            state.LastChainDamageMult = 2.0f;
                        }
                    });
                    return true;

                // 5018: 引力效应 (飞控传说) - 命中拉近附近敌人后结算伤害
                case 5018:
                    runtime.Register(new EffectRule
                    {
                        Id = 5018,
                        Code = "gravity_effect",
                        Trigger = TriggerType.OnBulletHit,
                        Action = (ref EffectEvent e, EffectRuntime _) => { state.GravityPullCount++; }
                    });
                    return true;

                // 5019: 协同作战 (飞控传说) - 浮游炮预充能，充能时间-20%
                case 5019:
                    state.DroneChargeTimeMultiplier *= 0.80f;
                    return true;

                // 5020: 眩晕导体 (飞控神话) - 45%额外弹跳5目标，眩晕3秒，对眩晕+40%
                case 5020:
                    runtime.Register(new EffectRule
                    {
                        Id = 5020,
                        Code = "stun_conductor",
                        Trigger = TriggerType.OnChainLightning,
                        Condition = (ref EffectEvent e, IRandom rng) => rng.Chance(0.45f),
                        Action = (ref EffectEvent e, EffectRuntime _) =>
                        {
                            state.ChainLightningBounces += 5;
                            state.StunAppliedCount++;
                            e.Value *= 1.40f;
                        }
                    });
                    return true;

                // 5021: 纳米战甲 (飞控神话) - 化身刀锋，禁用普攻，+120%暴击伤害
                case 5021:
                    state.DroneMode = DroneMorphMode.Blade;
                    if (state.Stats != null)
                    {
                        state.Stats.AddModifier(new StatModifier(SourcePowerBase + 21, StatId.CritDmg, ModKind.Flat, 1.20f));
                    }
                    return true;

                // 5022: 引力弹弓 (陨石带副本 / 飞控神话 Q10) - 终极技能开启向前弹出造成200%物理伤害
                case 5022:
                    runtime.Register(new EffectRule
                    {
                        Id = 5022,
                        Code = "gravity_slingshot",
                        Trigger = TriggerType.OnUltimateStart,
                        Action = (ref EffectEvent e, EffectRuntime _) =>
                        {
                            state.SlingshotDroneLaunches += state.ActiveDroneCount;
                            e.Value = 2.00f;
                        }
                    });
                    return true;

                // 5023: 超新星爆发 (飞控神话) - 护盾破碎造成500%真护盾爆炸伤害
                case 5023:
                    runtime.Register(new EffectRule
                    {
                        Id = 5023,
                        Code = "supernova_burst",
                        Trigger = TriggerType.OnShieldBreak,
                        Action = (ref EffectEvent e, EffectRuntime _) =>
                        {
                            state.ExplosionTriggeredCount++;
                            state.LastExplosionDamage = e.Value * 5.00f;
                        }
                    });
                    return true;

                // 5024: 静电力场 (闪电风暴副本) - 终极技能下首次命中引发5道150%闪电
                case 5024:
                    runtime.Register(new EffectRule
                    {
                        Id = 5024,
                        Code = "static_field",
                        Trigger = TriggerType.OnFirstHitInUltimate,
                        Action = (ref EffectEvent e, EffectRuntime _) =>
                        {
                            state.StaticFieldBoltsSpawned += 5;
                            e.SecondaryValue += e.Value * 1.50f * 5;
                        }
                    });
                    return true;

                // 5025: 蓄力重击 (死星副本) - 蓄力3秒发射236%射线激光，CD3秒
                case 5025:
                    state.DroneMode = DroneMorphMode.ChargedLaser;
                    runtime.Register(new EffectRule
                    {
                        Id = 5025,
                        Code = "charged_heavy_beam",
                        Trigger = TriggerType.OnDroneAttack,
                        CooldownSec = 3.0f,
                        Action = (ref EffectEvent e, EffectRuntime _) =>
                        {
                            state.ChargedLaserFires++;
                            e.Element = ElementType.Ray;
                            e.Value *= 2.36f;
                        }
                    });
                    return true;

                // 5026: 时空回溯 (黑洞表面副本)
                case 5026:
                    state.HasTimeRewind = true;
                    return true;

                // 5027: 神话装备-雷神之锤 - 普攻发射连锁闪电，最多5目标
                case 5027:
                    runtime.Register(new EffectRule
                    {
                        Id = 5027,
                        Code = "mjolnir_chain",
                        Trigger = TriggerType.OnNormalAttack,
                        Action = (ref EffectEvent e, EffectRuntime _) =>
                        {
                            state.LastAttackWasMjolnirChain = true;
                            state.ChainLightningBounces = Math.Min(5, Math.Max(1, (int)e.SecondaryValue));
                        }
                    });
                    return true;

                // 5028: 神话装备-恒星级小行星 - 陨石形态，1000%生命上限，可挡弹
                case 5028:
                    state.DroneMode = DroneMorphMode.MeteorShield;
                    state.DroneMeteorHpMultiplier = 10.0f;
                    return true;

                // 5029: 神话装备-蜂后体质 - 失去远程攻击，化身刀锋
                case 5029:
                    state.DroneMode = DroneMorphMode.Blade;
                    return true;

                // 5030: 神话装备-歼灭者·改 - 大量属性加成，浮游炮编号依次攻击
                case 5030:
                    state.DroneSequentialFire = true;
                    state.DroneDamageBonus += 0.45f;
                    if (state.Stats != null)
                    {
                        state.Stats.AddModifier(new StatModifier(SourcePowerBase + 30, StatId.BaseDamage, ModKind.Inc, 0.30f));
                        state.Stats.AddModifier(new StatModifier(SourcePowerBase + 30, StatId.CritDmg, ModKind.Flat, 0.35f));
                    }
                    return true;

                default:
                    return false;
            }
        }
    }
}
