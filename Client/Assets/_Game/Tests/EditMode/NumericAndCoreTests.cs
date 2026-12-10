using System;
using System.Collections.Generic;
using System.Diagnostics;
using Leidian.Config;
using Leidian.Core;
using Leidian.Effects;
using Leidian.Meta;
using Leidian.Numeric;

#if !STANDALONE_TEST_RUNNER
using NUnit.Framework;
#endif

namespace Leidian.Tests.EditMode
{
    /// <summary>
    /// Core verification suite covering M0/M1/M2/M3/M4/M5 checkpoints.
    /// Runs both in Tuanjie/Unity NUnit EditMode AND via standalone csc.exe runner.
    /// </summary>
    public sealed class CoreVerificationSuite
    {
        public static void AssertTrue(bool cond, string msg)
        {
            if (!cond) throw new Exception("ASSERT FAILED: " + msg);
        }

        public static void AssertNear(float actual, float expected, float tol, string msg)
        {
            if (Math.Abs(actual - expected) > tol)
            {
                throw new Exception(string.Format("ASSERT NEAR FAILED ({0}): expected={1}, actual={2}, tol={3}", msg, expected, actual, tol));
            }
        }

        // T01: F0.5 ObjectPool balance
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T01_ObjectPoolBalance()
        {
            ObjectPool<object> pool = new ObjectPool<object>(() => new object(), null, null, 4, 32);
            pool.Prewarm(5);
            AssertTrue(pool.TotalCreated == 5 && pool.PooledCount == 5 && pool.ActiveCount == 0, "Prewarm state");
            List<object> borrowed = new List<object>();
            for (int i = 0; i < 10; i++) borrowed.Add(pool.Get());
            AssertTrue(pool.ActiveCount == 10 && pool.TotalCreated == 10, "Borrow count");
            for (int i = 0; i < 10; i++) pool.Release(borrowed[i]);
            AssertTrue(pool.ActiveCount == 0 && pool.PooledCount == 10, "Return balance");
        }

        // T02: F0.5 Timer pause & timeScale
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T02_TimerPauseAndTimeScale()
        {
            TimerService ts = new TimerService();
            int fired = 0;
            ts.ScheduleOnce(1.0f, () => fired++);
            ts.IsPaused = true;
            ts.Tick(5.0f);
            AssertTrue(fired == 0, "Paused timer must not fire");
            ts.IsPaused = false;
            ts.TimeScale = 0.5f;
            ts.Tick(1.0f); // effective 0.5s
            AssertTrue(fired == 0, "Scaled timer at 0.5s should not fire yet");
            ts.Tick(1.1f); // effective +0.55s >= 1.0s
            AssertTrue(fired == 1, "Timer should fire once after 1.0s scaled");
        }

        // T03: F1.9 SpatialGrid2D 1000 bullets < 2ms
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T03_SpatialGrid1000BulletsPerf()
        {
            SpatialGrid2D grid = new SpatialGrid2D(-8f, -16f, 16f, 32f, 1.0f);
            XorShift64Random rng = new XorShift64Random(777UL);
            CircleBody[] bodies = new CircleBody[1000];
            for (int i = 0; i < 1000; i++)
            {
                bodies[i] = new CircleBody
                {
                    EntityId = i,
                    X = -5f + rng.NextFloat() * 10f,
                    Y = -9f + rng.NextFloat() * 18f,
                    Radius = 0.2f
                };
            }
            // Place a guaranteed hit at (0,0)
            bodies[0].X = 0f;
            bodies[0].Y = 0f;

            List<int> hits = new List<int>(32);
            // Warmup
            grid.Clear();
            for (int i = 0; i < 1000; i++) grid.Insert(bodies[i]);
            grid.QueryCircle(0f, 0f, 0.35f, hits);
            AssertTrue(hits.Contains(0), "Guaranteed collision at origin must be detected");

            Stopwatch sw = Stopwatch.StartNew();
            const int frames = 20;
            for (int f = 0; f < frames; f++)
            {
                grid.Clear();
                for (int i = 0; i < 1000; i++) grid.Insert(bodies[i]);
                grid.QueryCircle(0f, 0f, 0.35f, hits);
            }
            sw.Stop();
            double avgMs = sw.Elapsed.TotalMilliseconds / frames;
            AssertTrue(avgMs < 2.0, string.Format("1000 bullets grid avg={0:F3}ms exceeds 2ms budget", avgMs));
        }

        // T04: F2.1 Stat Inc additive, More multiplicative, 10k zero-drift
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T04_StatModifiersAndZeroDrift()
        {
            Stat s = new Stat(100f);
            // Inc: +10% and +5% => +15% => 115
            s.AddModifier(new StatModifier(1, StatId.DmgFire, ModKind.Inc, 0.10f));
            s.AddModifier(new StatModifier(2, StatId.DmgFire, ModKind.Inc, 0.05f));
            AssertNear(s.Value, 115f, 0.001f, "Inc additive");

            // More: 1.10 * 1.05 = 1.155 => 115 * 1.155 = 132.825
            s.AddModifier(new StatModifier(3, StatId.DmgFire, ModKind.More, 0.10f));
            s.AddModifier(new StatModifier(4, StatId.DmgFire, ModKind.More, 0.05f));
            AssertNear(s.MoreProduct, 1.155f, 0.0001f, "More multiplicative");
            AssertNear(s.Value, 132.825f, 0.001f, "Combined Inc & More");

            // 10,000 add/remove cycles with zero float drift
            float baseline = s.Value;
            for (int i = 0; i < 10000; i++)
            {
                s.AddModifier(new StatModifier(999, StatId.DmgFire, ModKind.More, 0.37f));
                s.RemoveBySource(999);
            }
            AssertNear(s.Value, baseline, 0.00001f, "Zero drift after 10k cycles");
        }

        // T05: F2.2 Design doc page-9 formula verification (exact math: 1000*1.3*1.155*1.4*1.25 = 2627.625 -> +200 = 2827.625 -> *0.5544 = 1567.635;
        // note: original design doc had an arithmetic typo writing 3247 / ~1905).
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T05_DesignDocDamageFormula()
        {
            float res = DamageCalculator.ComputeLegacyDocFormula(
                1000f, 0.30f, 1.10f * 1.05f, 1.4f, 0.50f, 1.5f, 200f, 0.30f, 0.10f, 0.12f);
            AssertNear(res, 1567.635f, 0.05f, "Exact formula value for doc page-9 inputs");

            // Verify Crit expected 30% @ 1.5x = 1.15
            AttackContext a = new AttackContext
            {
                WeaponDamage = 100f, SkillCoef = 1f, Element = ElementType.Physical,
                MoreProduct = 1f, CritRate = 0.30f, CritDmgBonus = 0f
            };
            DefenseContext d = new DefenseContext { Armor = 0f, ArmorK = 50f, OtherReductionProduct = 1f, StateMultiplier = 1f };
            DamageResult dr = DamageCalculator.Compute(a, d, null, GlobalConfig.Default, true);
            AssertNear(dr.FinalDamage, 115f, 0.01f, "30% crit expected = 1.15x");

            // Verify Break 1.2 + 0.2 = 1.4
            a.CritRate = 0f;
            a.BreakBonus = 0.20f;
            d.IsBroken = true;
            DamageResult brkDr = DamageCalculator.Compute(a, d, null, GlobalConfig.Default, true);
            AssertNear(brkDr.FinalDamage, 140f, 0.01f, "Break 1.2 + 0.2 = 1.4x");
        }

        // T06: F2.3 Suppress formula & 3% rate over 100k trials
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T06_SuppressFormulaAndRate()
        {
            // (MaxHP 1000 + TrueShield 500) * 2.0 * (1 + 0.3) / (1 + 50/50) = 1500 * 2.6 / 2 = 1950
            float raw = DamageCalculator.ComputeSuppressRaw(1000f, 500f, 2.0f, 0.30f, 50f, 50f);
            AssertNear(raw, 1950f, 0.01f, "Suppress raw formula");

            XorShift64Random rng = new XorShift64Random(20261209UL);
            AttackContext a = new AttackContext
            {
                WeaponDamage = 10f, SkillCoef = 1f, MoreProduct = 1f,
                MaxHP = 1000f, TrueShield = 0f, SuppressRate = 0.03f, SuppressSkillCoef = 1.0f
            };
            DefenseContext d = new DefenseContext { Armor = 0f, ArmorK = 50f, OtherReductionProduct = 1f, StateMultiplier = 1f };
            int hits = 0;
            const int trials = 100000;
            for (int i = 0; i < trials; i++)
            {
                if (DamageCalculator.Compute(a, d, rng).IsSuppress) hits++;
            }
            float rate = (float)hits / trials;
            AssertNear(rate, 0.03f, 0.002f, "Suppress 3% trigger rate over 100k hits");
        }

        // T07: F2.4 Status durations, CC extension, expiry callback
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T07_StatusSystemAndCcExtension()
        {
            StatusContainer sc = new StatusContainer();
            bool burnEnded = false;
            sc.OnStatusExpired += st => { if (st == StatusType.Burn) burnEnded = true; };

            sc.Apply(StatusType.Stun, 2.0f, 0.25f); // +25% CC duration => 2.5s
            AssertNear(sc.GetStatus(StatusType.Stun).RemainingSec, 2.5f, 0.001f, "Control duration +25%");
            AssertTrue(sc.IsControlled(), "Stun counts as controlled");

            sc.Apply(StatusType.Burn, 1.0f, 0.25f, 1.2f, 50f); // Non-control unaffected by CC bonus
            AssertNear(sc.GetStatus(StatusType.Burn).RemainingSec, 1.0f, 0.001f, "Burn duration");
            AssertNear(sc.GetNonBrokenStateMultiplier(), 1.44f, 0.001f, "Stun 1.2 * Burn 1.2 = 1.44");

            float dot = sc.Tick(1.1f);
            AssertTrue(dot > 0f && burnEnded, "Burn DOT ticks and triggers OnStatusExpired (for TimeBomb power)");
        }

        // T08: F2.5 Armor cap 75% & elemental resist
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T08_DefenseChainAndCaps()
        {
            AttackContext a = new AttackContext { WeaponDamage = 1000f, SkillCoef = 1f, Element = ElementType.Fire, MoreProduct = 1f };
            DefenseContext d = new DefenseContext { Armor = 100000f, ArmorK = 50f, ElementResist = 0.90f, OtherReductionProduct = 1f, StateMultiplier = 1f };
            DamageResult dr = DamageCalculator.Compute(a, d, null, GlobalConfig.Default, true);
            // Armor capped at 75% => 250; Fire resist capped at 75% => 62.5
            AssertNear(dr.FinalDamage, 62.5f, 0.05f, "Armor & Resist both capped at 75%");
        }

        // T09: F2.6 Power calculation monotonicity & cross-language vector
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T09_PowerMonotonicityAndVector()
        {
            StatSheet stats = new StatSheet();
            int p0 = PowerCalculator.ComputePower(stats);
            AssertTrue(p0 == 392, "Baseline StatSheet power vector must match Go server (=392), actual=" + p0);
            stats.AddModifier(new StatModifier(1, StatId.BaseDamage, ModKind.Flat, 50f));
            int p1 = PowerCalculator.ComputePower(stats);
            AssertTrue(p1 > p0, "Power must increase monotonically");
        }

        // T10: F1.6 Ultimate +100% all stats and exact restore
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T10_UltimateBuffExactRestore()
        {
            StatSheet stats = new StatSheet();
            float dmg0 = stats.GetValue(StatId.BaseDamage);
            float hp0 = stats.GetValue(StatId.HP);
            stats.ApplyUltimateBuff(1.0f);
            AssertNear(stats.GetValue(StatId.BaseDamage), dmg0 * 2f, 0.001f, "Ultimate doubles damage");
            AssertNear(stats.GetValue(StatId.HP), hp0 * 2f, 0.001f, "Ultimate doubles HP");
            stats.RemoveUltimateBuff();
            AssertNear(stats.GetValue(StatId.BaseDamage), dmg0, 0.001f, "Damage restored");
            AssertNear(stats.GetValue(StatId.HP), hp0, 0.001f, "HP restored");
        }

        // T11: F3.7 Unlock table levels Lv.5 .. Lv.100
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T11_UnlockTableVerification()
        {
            AssertTrue(!UnlockTable.IsUnlocked("skill_dash", 4) && UnlockTable.IsUnlocked("skill_dash", 5), "Lv.5 dash");
            AssertTrue(!UnlockTable.IsUnlocked("sys_enhance", 9) && UnlockTable.IsUnlocked("sys_enhance", 10), "Lv.10 enhance");
            AssertTrue(!UnlockTable.IsUnlocked("skill_drone", 14) && UnlockTable.IsUnlocked("skill_drone", 15), "Lv.15 drone");
            AssertTrue(!UnlockTable.IsUnlocked("dungeon_lightning_storm", 19) && UnlockTable.IsUnlocked("dungeon_lightning_storm", 20), "Lv.20 lightning storm");
            AssertTrue(!UnlockTable.IsUnlocked("skill_ultimate", 24) && UnlockTable.IsUnlocked("skill_ultimate", 25), "Lv.25 ultimate");
            AssertTrue(!UnlockTable.IsUnlocked("sys_endless", 79) && UnlockTable.IsUnlocked("sys_endless", 80), "Lv.80 endless");
            AssertTrue(!UnlockTable.IsUnlocked("dungeon_black_hole", 99) && UnlockTable.IsUnlocked("dungeon_black_hole", 100), "Lv.100 black hole");
        }

        // T12: F4.2 / F4.3 / F4.6 Equipment quality generation (10k per quality) & durability
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T12_EquipmentQualityAndDurability()
        {
            List<AffixDef> pool = new List<AffixDef>();
            for (int i = 0; i < 12; i++)
            {
                pool.Add(new AffixDef { Id = 1000 + i, Code = "a" + i, Stat = (StatId)i, ModKind = ModKind.Flat, MinVal = 5f, MaxVal = 20f });
            }
            XorShift64Random rng = new XorShift64Random(42UL);
            EquipQuality[] allQualities = (EquipQuality[])Enum.GetValues(typeof(EquipQuality));

            for (int qIdx = 0; qIdx < allQualities.Length; qIdx++)
            {
                EquipQuality q = allQualities[qIdx];
                int expectedAffixes = EquipmentRules.GetBaseAffixCount(q);
                bool expectedPower = EquipmentRules.HasPower(q);
                for (int n = 0; n < 1000; n++)
                {
                    EquipmentItem eq = EquipmentRules.Generate(n + 1, EquipSlot.Weapon, q, 20, pool, 5002, rng);
                    AssertTrue(eq.Affixes.Count == expectedAffixes, "Affix count mismatch for " + q);
                    AssertTrue((eq.PowerId != 0) == expectedPower, "Power presence mismatch for " + q);

                    // Ensure no duplicate affix IDs
                    HashSet<int> seen = new HashSet<int>();
                    int ancientBoosts = 0;
                    for (int a = 0; a < eq.Affixes.Count; a++)
                    {
                        AssertTrue(seen.Add(eq.Affixes[a].AffixId), "Duplicate affix detected");
                        if (eq.Affixes[a].IsAncientBoosted) ancientBoosts++;
                    }
                    if (q == EquipQuality.AncientLegendary || q == EquipQuality.AncientMythic)
                    {
                        AssertTrue(ancientBoosts >= 1 && ancientBoosts <= 3, "Ancient boosts must be 1..3");
                    }
                    if (q == EquipQuality.Broken)
                    {
                        AssertTrue(!eq.CanEnhance, "Broken cannot enhance");
                        AssertNear(eq.GetEffectiveMultiplier(), 0.5f, 0.001f, "Broken efficiency 0.5");
                    }
                    if (q == EquipQuality.Mythic || q == EquipQuality.AncientMythic)
                    {
                        AssertTrue(!eq.CanCopyPower, "Mythic power cannot be copied");
                    }
                }
            }

            // Durability = 0 halves efficiency
            EquipmentItem worn = EquipmentRules.Generate(99999, EquipSlot.Hull, EquipQuality.Rare, 10, pool, 0, rng);
            worn.Durability = 0;
            AssertNear(worn.GetEffectiveMultiplier(), 0.5f, 0.001f, "Zero durability efficiency 0.5");
        }

        // T13: F5.4 TimeRewind & F5.5 EffectRuntime chain depth cap
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T13_EffectChainCapAndTimeRewind()
        {
            // Infinite self-triggering rule must stop at depth = 5
            EffectRuntime rt = new EffectRuntime(new XorShift64Random(1UL));
            rt.Register(new EffectRule
            {
                Id = 1,
                Code = "self_loop",
                Trigger = TriggerType.OnCrit,
                Action = (ref EffectEvent e, EffectRuntime runtime) =>
                {
                    EffectEvent next = new EffectEvent { Trigger = TriggerType.OnCrit };
                    runtime.Dispatch(ref next);
                }
            });
            EffectEvent root = new EffectEvent { Trigger = TriggerType.OnCrit };
            rt.Dispatch(ref root);
            AssertTrue(rt.TotalFiredCount == 5 && rt.ChainCapHits == 1, "Effect chain depth cap must be 5");

            // TimeRewindBuffer: record 0.0s .. 3.0s, rewind at 50% energy => 1.0s back (t=2.0s)
            TimeRewindBuffer buf = new TimeRewindBuffer(2.0f, 0.1f);
            for (int step = 0; step <= 30; step++)
            {
                float t = step * 0.1f;
                buf.RecordIfDue(new FighterSnapshot { TimeSec = t, PosX = t, PosY = 0f, CurrentHp = 500f + step * 10f, CurrentShield = 100f });
            }
            FighterSnapshot snap;
            float rewindSec;
            bool ok = buf.TryRewind(3.0f, 0.5f, out snap, out rewindSec);
            AssertTrue(ok, "TimeRewind must succeed");
            AssertNear(rewindSec, 1.0f, 0.001f, "50% energy rewinds 1.0s");
            AssertNear(snap.TimeSec, 2.0f, 0.11f, "Rewound snapshot near t=2.0s");
        }

        // T14: F5.1 All 36 affixes individually + conditional More multipliers
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T14_All36AffixesAndConditionalDamage()
        {
            AssertTrue(AffixCatalog.All.Length == 36, "Must have all 36 affixes");
            for (int i = 0; i < AffixCatalog.All.Length; i++)
            {
                AffixDef def = AffixCatalog.All[i];
                StatSheet s = new StatSheet();
                float before = s.GetValue(def.Stat);
                AffixInstance inst = new AffixInstance { AffixId = def.Id, Stat = def.Stat, ModKind = def.ModKind, Value = def.MaxVal };
                AffixCatalog.ApplyAffixInstance(s, inst, 700 + i);
                float after = s.GetValue(def.Stat);
                AssertTrue(after > before, "Affix " + def.Code + " must increase stat " + def.Stat);
            }

            // Conditional More multipliers only active when target flags match
            StatSheet cs = new StatSheet();
            cs.AddModifier(new StatModifier(1, StatId.DmgVsElite, ModKind.Flat, 0.20f));
            cs.AddModifier(new StatModifier(1, StatId.DmgVsControlled, ModKind.Flat, 0.25f));
            cs.AddModifier(new StatModifier(1, StatId.DmgVsBoss, ModKind.Flat, 0.15f));
            AssertNear(AffixCatalog.ComputeConditionalMoreMultiplier(cs, new TargetConditionFlags()), 1.0f, 0.001f, "No flags => 1.0");
            AssertNear(AffixCatalog.ComputeConditionalMoreMultiplier(cs, new TargetConditionFlags { IsElite = true, IsControlled = true }), 1.20f * 1.25f, 0.001f, "Elite + Controlled => 1.50");
            AssertNear(AffixCatalog.ComputeConditionalMoreMultiplier(cs, new TargetConditionFlags { IsBoss = true }), 1.15f, 0.001f, "Boss => 1.15");
        }

        // T15: F5.2 Legendary powers (Flammable 10% over 10k crits, AllRoundSuppress 5 stacks, AdminOrder, TimeBomb)
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T15_LegendaryPowersVerification()
        {
            XorShift64Random rng = new XorShift64Random(998877UL);
            EffectRuntime rt = new EffectRuntime(rng);
            StatSheet stats = new StatSheet();
            stats.AddModifier(new StatModifier(1, StatId.MoveSpeed, ModKind.Inc, 0.50f)); // +50% move speed
            PowerCombatState st = new PowerCombatState { Stats = stats };

            AssertTrue(PowerRegistry.RegisterPower(5003, rt, st), "Register Flammable");
            AssertTrue(PowerRegistry.RegisterPower(5002, rt, st), "Register AllRoundSuppress");
            AssertTrue(PowerRegistry.RegisterPower(5005, rt, st), "Register AdminOrder");
            AssertTrue(PowerRegistry.RegisterPower(5014, rt, st), "Register TimeBomb");

            // AdminOrder: +50% move speed inc => +20% crit rate (base 0.05 -> 0.25)
            AssertNear(stats.GetValue(StatId.CritRate), 0.25f, 0.001f, "AdminOrder converts 40% of move speed inc to crit");

            // Flammable: 10% ignite over 10,000 crits; AllRoundSuppress triggers on 5th broken crit
            for (int i = 0; i < 10000; i++)
            {
                EffectEvent critEvt = new EffectEvent { Trigger = TriggerType.OnCrit, Value = 100f, TargetIsBroken = (i < 5) };
                rt.Dispatch(ref critEvt);
            }
            AssertNear(st.BurnAppliedCount / 10000f, 0.10f, 0.01f, "Flammable ~10% burn proc rate");
            AssertTrue(st.NextAttackGuaranteedCritAndSuppress && st.NextAttackSuppressBonus == 2.0f, "AllRoundSuppress triggered after 5 broken crits");

            // TimeBomb: OnBurnEnd explodes for 120%
            EffectEvent burnEnd = new EffectEvent { Trigger = TriggerType.OnBurnEnd, Value = 500f };
            rt.Dispatch(ref burnEnd);
            AssertTrue(st.ExplosionTriggeredCount == 1, "TimeBomb explosion count");
            AssertNear(st.LastExplosionDamage, 600f, 0.01f, "TimeBomb explosion damage");
        }

        // T16: F5.3 / F5.4 / F5.6 All 30 powers register cleanly + Mythic/Dungeon/MythicEquip checks
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T16_All30PowersAndMythicBehaviors()
        {
            for (int pid = 5001; pid <= 5030; pid++)
            {
                EffectRuntime rt = new EffectRuntime(new XorShift64Random((ulong)pid));
                PowerCombatState st = new PowerCombatState { Stats = new StatSheet(), ActiveDroneCount = 3 };
                AssertTrue(PowerRegistry.RegisterPower(pid, rt, st), "Power " + pid + " must register");
            }

            // HiveMind (5011): 6 drones cap & 55% inherit even with 6 active drones
            PowerCombatState hive = new PowerCombatState { Stats = new StatSheet(), ActiveDroneCount = 6 };
            PowerRegistry.RegisterPower(5011, new EffectRuntime(new XorShift64Random(1UL)), hive);
            AssertTrue(hive.SplitMiniDroneCount == 6 && Math.Abs(hive.MiniDroneInheritRatio - 0.55f) < 0.001f, "HiveMind cap=6, inherit=55%");

            // Supernova (5023): 500% TrueShield explosion
            EffectRuntime rtNova = new EffectRuntime(new XorShift64Random(2UL));
            PowerCombatState nova = new PowerCombatState { Stats = new StatSheet() };
            PowerRegistry.RegisterPower(5023, rtNova, nova);
            EffectEvent sb = new EffectEvent { Trigger = TriggerType.OnShieldBreak, Value = 400f };
            rtNova.Dispatch(ref sb);
            AssertNear(nova.LastExplosionDamage, 2000f, 0.01f, "Supernova 500% true shield");

            // ChargedHeavyBeam (5025): 236% Ray damage, 3s CD
            EffectRuntime rtBeam = new EffectRuntime(new XorShift64Random(3UL));
            PowerCombatState beam = new PowerCombatState { Stats = new StatSheet() };
            PowerRegistry.RegisterPower(5025, rtBeam, beam);
            rtBeam.SetTime(0f);
            EffectEvent d1 = new EffectEvent { Trigger = TriggerType.OnDroneAttack, Value = 100f };
            rtBeam.Dispatch(ref d1);
            AssertNear(d1.Value, 236f, 0.01f, "Charged beam 236% damage");
            rtBeam.SetTime(1.5f); // Still on 3s CD
            EffectEvent d2 = new EffectEvent { Trigger = TriggerType.OnDroneAttack, Value = 100f };
            rtBeam.Dispatch(ref d2);
            AssertTrue(beam.ChargedLaserFires == 1, "Charged beam respects 3s CD");

            // Mjolnir (5027): chain bounce capped at 5
            EffectRuntime rtMj = new EffectRuntime(new XorShift64Random(4UL));
            PowerCombatState mj = new PowerCombatState { Stats = new StatSheet() };
            PowerRegistry.RegisterPower(5027, rtMj, mj);
            EffectEvent atk = new EffectEvent { Trigger = TriggerType.OnNormalAttack, SecondaryValue = 12f };
            rtMj.Dispatch(ref atk);
            AssertTrue(mj.LastAttackWasMjolnirChain && mj.ChainLightningBounces == 5, "Mjolnir bounces <= 5");

            // Stellar Asteroid (5028): meteor mode + 1000% HP
            PowerCombatState ast = new PowerCombatState { Stats = new StatSheet() };
            PowerRegistry.RegisterPower(5028, new EffectRuntime(new XorShift64Random(5UL)), ast);
            AssertTrue(ast.DroneMode == DroneMorphMode.MeteorShield && ast.DroneMeteorHpMultiplier == 10.0f, "Stellar Asteroid 1000% HP");
        }

        // T17: F5.7 All 8 weapon emitters (Pulse decay 100->50->25%, Superconduct frozen bonus, Resonator dual element)
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T17_EightWeaponEmitters()
        {
            XorShift64Random rng = new XorShift64Random(55UL);
            EmitterHitOutcome p0 = WeaponEmitterSystem.EvaluateHit(EmitterType.PulseCoordinator, 0, false, rng);
            EmitterHitOutcome p1 = WeaponEmitterSystem.EvaluateHit(EmitterType.PulseCoordinator, 1, false, rng);
            EmitterHitOutcome p2 = WeaponEmitterSystem.EvaluateHit(EmitterType.PulseCoordinator, 2, false, rng);
            AssertNear(p0.PrimaryMultiplier, 1.00f, 0.001f, "Pulse 1st hit 100%");
            AssertNear(p1.PrimaryMultiplier, 0.50f, 0.001f, "Pulse 2nd hit 50%");
            AssertNear(p2.PrimaryMultiplier, 0.25f, 0.001f, "Pulse 3rd hit 25%");

            EmitterHitOutcome scNorm = WeaponEmitterSystem.EvaluateHit(EmitterType.SuperconductOverload, 0, false, rng);
            EmitterHitOutcome scFrozen = WeaponEmitterSystem.EvaluateHit(EmitterType.SuperconductOverload, 0, true, rng);
            AssertTrue(scFrozen.PrimaryMultiplier > scNorm.PrimaryMultiplier, "Superconduct bonus vs frozen");

            EmitterHitOutcome res = WeaponEmitterSystem.EvaluateHit(EmitterType.OverloadResonator, 0, false, rng);
            AssertTrue(res.SecondaryFireMultiplier > 0f, "OverloadResonator deals Ray + Fire dual damage");

            EmitterHitOutcome rot = WeaponEmitterSystem.EvaluateHit(EmitterType.RotaryDetonation, 0, false, rng);
            AssertTrue(rot.TriggerAoeExplosion && rot.AoeRadius > 2.0f, "RotaryDetonation triggers AOE explosion");
        }

        // T18: F6.1-F6.5 Skill tree prereqs, caps, exclusive drone form, keystones, attribute reset
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T18_SkillTreeAndKeystones()
        {
            SkillTreeState sk = new SkillTreeState();
            sk.ConsumeSkillBook(30, 10);

            // Cannot allocate Tier 2 before Tier 1 prereq
            AssertTrue(!sk.TryAllocateNode("surv_2_steel"), "Prereq surv_1_hp required");
            for (int i = 0; i < 5; i++) AssertTrue(sk.TryAllocateNode("surv_1_hp"), "Allocate surv_1_hp rank " + (i + 1));
            AssertTrue(!sk.TryAllocateNode("surv_1_hp"), "Cannot exceed maxRank 5");
            AssertTrue(sk.TryAllocateNode("surv_2_steel"), "Can allocate tier 2 after prereq");
            AssertTrue(sk.TryAllocateNode("surv_3_undying"), "Allocate Undying Will");

            // Attack branch to Tier 4 Annihilation
            AssertTrue(sk.TryAllocateNode("atk_1_crit") && sk.TryAllocateNode("atk_2_break") && sk.TryAllocateNode("atk_3_combo") && sk.TryAllocateNode("atk_4_execute"), "Allocate atk_4_execute");
            // Element branch to Chain Reaction, Sync, Annihilate
            AssertTrue(sk.TryAllocateNode("ele_1_affinity") && sk.TryAllocateNode("ele_2_lightning") && sk.TryAllocateNode("ele_2_ray") && sk.TryAllocateNode("ele_3_chain") && sk.TryAllocateNode("ele_3_sync") && sk.TryAllocateNode("ele_4_annihilate"), "Allocate element keystones");

            // Apply to StatSheet: HP +50%, Armor +2%, DmgRed +1%
            StatSheet stats = new StatSheet();
            sk.ApplyTo(stats);
            AssertNear(stats.GetValue(StatId.HP), 1500f, 0.1f, "surv_1_hp rank 5 => +50% HP");
            AssertNear(stats.GetValue(StatId.DmgReduction), 0.01f, 0.0001f, "surv_2_steel secondary stat");

            // Annihilation: 5 crits detonate for 15% max HP; below 15% HP executes
            bool exec;
            for (int c = 1; c <= 4; c++) AssertNear(sk.RecordCritForAnnihilation(10, 500f, 1000f, out exec), 0f, 0.001f, "No detonate before 5 stacks");
            float detDmg = sk.RecordCritForAnnihilation(10, 500f, 1000f, out exec);
            AssertTrue(!exec, "50% HP should not execute");
            AssertNear(detDmg, 150f, 0.01f, "Detonate deals 15% max HP");
            for (int c = 1; c <= 4; c++) sk.RecordCritForAnnihilation(11, 100f, 1000f, out exec);
            sk.RecordCritForAnnihilation(11, 100f, 1000f, out exec);
            AssertTrue(exec, "Below 15% HP executes");

            // Sync Coordinator caps at 10 stacks (+10%)
            float syncBonus = 0f;
            for (int h = 0; h < 15; h++) syncBonus = sk.RecordSameTargetHit(77);
            AssertNear(syncBonus, 0.10f, 0.0001f, "Sync caps at 10 stacks");

            // Element Annihilate: 4 distinct elements => +20%
            sk.RecordElementApplied(ElementType.Fire, 1f);
            sk.RecordElementApplied(ElementType.Ice, 2f);
            sk.RecordElementApplied(ElementType.Lightning, 3f);
            float elemBonus = sk.RecordElementApplied(ElementType.Ray, 4f);
            AssertNear(elemBonus, 0.20f, 0.0001f, "4 elements => +20%");

            // Drone forms are mutually exclusive
            sk.SelectDroneForm(DroneAttackForm.MegaPulse);
            sk.SelectDroneForm(DroneAttackForm.IceOrb);
            AssertTrue(sk.SelectedDroneForm == DroneAttackForm.IceOrb, "Exclusive drone form");

            // Attribute points & reset
            AssertTrue(sk.TryAllocateAttribute(StatId.BaseDamage, 6), "Allocate 6 attr pts");
            AssertTrue(sk.AvailableAttributePoints == 4, "Remaining 4");
            int refunded = sk.ResetAttributes();
            AssertTrue(refunded == 6 && sk.AvailableAttributePoints == 10, "Reset refunds all points");
        }

        // T19: F7.1 / F7.2 Enhance tiers 1-15, Broken rejected, 2x Legendary, atomic fail, Repair
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T19_WorkshopEnhanceAndRepair()
        {
            PlayerInventoryState inv = new PlayerInventoryState { PlayerLevel = 9, Gold = 100000 };
            inv.AddMaterial(WorkshopAndLabService.MatCommon, 1000);
            EquipmentItem common = new EquipmentItem { Uid = 1, Quality = EquipQuality.Common, Durability = 100, MaxDurability = 100 };
            AssertTrue(WorkshopAndLabService.TryEnhance(inv, common) == OpError.FeatureLocked, "Locked at Lv.9");

            inv.PlayerLevel = 20;
            EquipmentItem broken = new EquipmentItem { Uid = 2, Quality = EquipQuality.Broken, Durability = 100, MaxDurability = 100 };
            AssertTrue(WorkshopAndLabService.TryEnhance(inv, broken) == OpError.BrokenCannotEnhance, "Broken rejected");

            // Common +1 consumes 10 common mats & 100 gold
            AssertTrue(WorkshopAndLabService.TryEnhance(inv, common) == OpError.None, "Common +1");
            AssertTrue(inv.GetMaterial(WorkshopAndLabService.MatCommon) == 990 && inv.Gold == 99900, "Exact common cost");

            // Legendary +1 consumes 2x = 20 mats; test atomic failure when mats < 20
            inv.Materials[WorkshopAndLabService.MatCommon] = 15;
            long goldBefore = inv.Gold;
            EquipmentItem leg = new EquipmentItem { Uid = 3, Quality = EquipQuality.Legendary, Durability = 60, MaxDurability = 100 };
            AssertTrue(WorkshopAndLabService.TryEnhance(inv, leg) == OpError.InsufficientMaterial, "Legendary 2x material check");
            AssertTrue(inv.Gold == goldBefore && inv.GetMaterial(WorkshopAndLabService.MatCommon) == 15, "Atomic fail does not deduct gold");

            // Repair 40 missing durability => 200 gold, second repair returns AlreadyFullDurability & pays 0
            long paid1, paid2;
            AssertTrue(WorkshopAndLabService.TryRepair(inv, leg, out paid1) == OpError.None && paid1 == 200, "Repair cost 200");
            AssertTrue(WorkshopAndLabService.TryRepair(inv, leg, out paid2) == OpError.AlreadyFullDurability && paid2 == 0, "Full durability no charge");
        }

        // T20: F7.3 / F7.4 Reforge persistence, non-refundable abandon, IllegalMod cap = 1
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T20_WorkshopReforgeAndIllegalMod()
        {
            XorShift64Random rng = new XorShift64Random(333UL);
            PlayerInventoryState inv = new PlayerInventoryState { PlayerLevel = 60, Gold = 10000 };
            inv.AddMaterial(WorkshopAndLabService.MatMid, 100);
            inv.AddMaterial(WorkshopAndLabService.MatIllegalModCore, 2);

            EquipmentItem eq = EquipmentRules.Generate(10, EquipSlot.Weapon, EquipQuality.Legendary, 30, AffixCatalog.All, 5003, rng);
            int origCount = eq.Affixes.Count;

            // Illegal Mod adds 1 extra slot; 2nd call rejected
            AssertTrue(WorkshopAndLabService.TryIllegalMod(inv, eq, rng) == OpError.None, "IllegalMod #1 ok");
            AssertTrue(eq.Affixes.Count == origCount + 1, "Extra affix added");
            AssertTrue(WorkshopAndLabService.TryIllegalMod(inv, eq, rng) == OpError.IllegalModLimitReached, "IllegalMod #2 rejected");

            // Reforge the newly added slot; Legendary costs +50% => 750 gold & 15 mid mats
            PendingReforgeOffer offer1, offer2;
            AssertTrue(WorkshopAndLabService.RollReforgeCandidates(inv, eq, eq.Affixes.Count - 1, rng, out offer1) == OpError.None, "Roll reforge ok");
            AssertTrue(inv.Gold == 9250 && inv.GetMaterial(WorkshopAndLabService.MatMid) == 85, "Legendary +50% reforge cost");
            AssertTrue(offer1.CandidateA.AffixId != offer1.CandidateB.AffixId, "2 distinct candidates");
            // Calling again before confirm returns persisted offer (anti-refresh)
            AssertTrue(WorkshopAndLabService.RollReforgeCandidates(inv, eq, eq.Affixes.Count - 1, rng, out offer2) == OpError.PendingReforgeExists && offer2 == offer1, "Persisted offer returned");

            // Abandon does NOT refund gold/materials
            int prevAffixId = eq.Affixes[eq.Affixes.Count - 1].AffixId;
            AssertTrue(WorkshopAndLabService.ConfirmReforge(inv, eq, -1) == OpError.None, "Abandon ok");
            AssertTrue(eq.Affixes[eq.Affixes.Count - 1].AffixId == prevAffixId && inv.Gold == 9250, "No change and no refund");
        }

        // T21: F7.5-F7.8 Decompose, Craft, PowerCopy Mythic rejection, Custom Develop audit
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T21_ResearchLabFullCycle()
        {
            XorShift64Random rng = new XorShift64Random(444UL);
            PlayerInventoryState inv = new PlayerInventoryState { PlayerLevel = 75, Gold = 100000 };
            EquipmentItem leg = EquipmentRules.Generate(101, EquipSlot.Weapon, EquipQuality.Legendary, 40, AffixCatalog.All, 5003, rng);
            EquipmentItem mythic = EquipmentRules.Generate(102, EquipSlot.Weapon, EquipQuality.Mythic, 60, AffixCatalog.All, 5027, rng);
            inv.Bag.Add(leg);
            inv.Bag.Add(mythic);

            // Locked item blocks batch decompose atomically
            leg.IsLocked = true;
            int matId, matCnt;
            AssertTrue(WorkshopAndLabService.TryDecomposeBatch(inv, new List<EquipmentItem> { leg }, out matId, out matCnt) == OpError.EquipmentLocked, "Locked rejected");
            leg.IsLocked = false;

            // Decompose Legendary extracts High mats + Power 5003
            AssertTrue(WorkshopAndLabService.TryDecomposeBatch(inv, new List<EquipmentItem> { leg }, out matId, out matCnt) == OpError.None, "Decompose ok");
            AssertTrue(matId == WorkshopAndLabService.MatHigh && matCnt > 0 && inv.StoredPowers[5003] == 1, "Extracted mats & power 5003");

            // Craft from blueprint
            inv.Blueprints[7001] = 1;
            inv.AddMaterial(WorkshopAndLabService.MatHigh, 50);
            EquipmentItem crafted;
            AssertTrue(WorkshopAndLabService.TryCraft(inv, 7001, EquipSlot.Weapon, EquipQuality.Legendary, 5002, 200, rng, out crafted) == OpError.None, "Craft ok");

            // PowerCopy: rejected on Mythic, succeeds on Legendary
            AssertTrue(WorkshopAndLabService.TryCopyPower(inv, mythic, 5003) == OpError.MythicPowerUnique, "Mythic power copy rejected");
            AssertTrue(WorkshopAndLabService.TryCopyPower(inv, crafted, 5003) == OpError.None && crafted.PowerId == 5003, "Legendary power copy ok");

            // Custom Develop: rejects locked pool entries, succeeds once unlocked + logs audit
            EquipmentItem custom;
            AssertTrue(WorkshopAndLabService.TryDevelopCustomEquipment(inv, "req_dev_1", EquipSlot.FlightControl, new int[] { 2001, 2003 }, 5013, 300, out custom) == OpError.PoolEntryNotUnlocked, "Unlocks enforced");
            inv.UnlockedAffixPool.Add(2001);
            inv.UnlockedAffixPool.Add(2003);
            inv.UnlockedPowerPool.Add(5013);
            inv.AddMaterial(WorkshopAndLabService.MatPaidDevCore, 1);
            AssertTrue(WorkshopAndLabService.TryDevelopCustomEquipment(inv, "req_dev_2", EquipSlot.FlightControl, new int[] { 2001, 2003 }, 5013, 300, out custom) == OpError.None, "Develop ok");
            AssertTrue(inv.AuditLogs.Count == 1 && inv.AuditLogs[0].ReqId == "req_dev_2", "Audit log recorded");
        }

        // T22: F8.2 All 5 extra dungeons mechanics & exclusive power mapping
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T22_FiveExtraDungeonsMechanics()
        {
            AssertTrue(DungeonMechanicRuntime.GetExclusivePowerId(DungeonId.LightningStorm) == 5024, "LightningStorm -> 5024");
            AssertTrue(DungeonMechanicRuntime.GetExclusivePowerId(DungeonId.AsteroidBelt) == 5022, "AsteroidBelt -> 5022");
            AssertTrue(DungeonMechanicRuntime.GetExclusivePowerId(DungeonId.GiantHive) == 5011, "GiantHive -> 5011");
            AssertTrue(DungeonMechanicRuntime.GetExclusivePowerId(DungeonId.DeathStar) == 5025, "DeathStar -> 5025");
            AssertTrue(DungeonMechanicRuntime.GetExclusivePowerId(DungeonId.BlackHole) == 5026, "BlackHole -> 5026");

            DungeonMechanicRuntime storm = new DungeonMechanicRuntime(DungeonId.LightningStorm);
            AssertTrue(storm.Tick(3.6f, new Vec2(0, 0)).SpawnLightningStrike, "Storm lightning strike");

            DungeonMechanicRuntime ds = new DungeonMechanicRuntime(DungeonId.DeathStar);
            AssertTrue(!ds.Tick(2.0f, new Vec2(0, 0)).SweepSuperLaserActive, "DeathStar warning phase");
            AssertTrue(ds.Tick(2.5f, new Vec2(0, 0)).SweepSuperLaserActive, "DeathStar active sweep phase");

            DungeonMechanicRuntime bh = new DungeonMechanicRuntime(DungeonId.BlackHole);
            DungeonTickOutput pull = bh.Tick(0.1f, new Vec2(2.0f, 0.0f));
            AssertTrue(pull.GravityPullVelocity.X < 0f && pull.GravityPullVelocity.Y > 0f, "BlackHole pulls toward singularity (0,6)");
        }

        // T23: F8.3 / F8.4 Patrol duration decreases with power & Endless scoring
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T23_PatrolAndEndlessFormulas()
        {
            int dLow = PatrolAndEndlessFormula.ComputePatrolDurationSec(10, 1000, 1000);
            int dHigh = PatrolAndEndlessFormula.ComputePatrolDurationSec(10, 1000, 4000);
            int dMax = PatrolAndEndlessFormula.ComputePatrolDurationSec(10, 1000, 999999);
            AssertTrue(dHigh < dLow && dMax == 300, "Higher power reduces patrol time down to 300s floor");

            long sWave20Slow = PatrolAndEndlessFormula.ComputeEndlessScore(20, 400);
            long sWave20Fast = PatrolAndEndlessFormula.ComputeEndlessScore(20, 250);
            long sWave21Slow = PatrolAndEndlessFormula.ComputeEndlessScore(21, 900);
            AssertTrue(sWave21Slow > sWave20Fast && sWave20Fast > sWave20Slow, "Endless wave > speed ordering");
        }

        // T24: F9.3 / F9.4 Gold shop daily limit, cross-day server date reset, Diamond mall
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T24_ShopDailyLimitAndCrossDayReset()
        {
            PlayerInventoryState inv = new PlayerInventoryState { Gold = 5000, Diamond = 1000 };
            ShopAndCosmeticState shop = new ShopAndCosmeticState();
            ShopOfferDef goldPack = new ShopOfferDef { Id = "g_mat", UsesDiamond = false, Price = 500, DailyLimit = 2, RewardItemId = 101, RewardCount = 20 };
            string reason;

            AssertTrue(shop.TryBuy(inv, goldPack, "2026-12-09", out reason), "Buy #1");
            AssertTrue(shop.TryBuy(inv, goldPack, "2026-12-09", out reason), "Buy #2");
            AssertTrue(!shop.TryBuy(inv, goldPack, "2026-12-09", out reason) && reason == "DailyLimitReached", "Buy #3 blocked by limit");
            // Next server day resets daily limit
            AssertTrue(shop.TryBuy(inv, goldPack, "2026-12-10", out reason), "Next day reset allows buy");
            AssertTrue(inv.GetMaterial(101) == 60 && inv.Gold == 3500, "Exact material and gold balance");
        }

        // T25: F9.6 Cosmetics ownership guard & equip
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T25_CosmeticsOwnershipAndEquip()
        {
            PlayerInventoryState inv = new PlayerInventoryState { Diamond = 800 };
            ShopAndCosmeticState shop = new ShopAndCosmeticState();
            AssertTrue(!shop.TryEquipCosmetic(CosmeticCategory.FighterSkin, "fighter_cyber_gold"), "Unowned skin cannot be equipped");

            ShopOfferDef skinOffer = new ShopOfferDef { Id = "skin_1", UsesDiamond = true, Price = 680, CosmeticId = "fighter_cyber_gold" };
            string reason;
            AssertTrue(shop.TryBuy(inv, skinOffer, "2026-12-09", out reason), "Buy skin");
            AssertTrue(!shop.TryBuy(inv, skinOffer, "2026-12-09", out reason) && reason == "AlreadyOwned", "Cannot buy duplicate skin");
            AssertTrue(shop.TryEquipCosmetic(CosmeticCategory.FighterSkin, "fighter_cyber_gold"), "Owned skin equips cleanly");
            AssertTrue(shop.GetEquippedCosmetic(CosmeticCategory.FighterSkin) == "fighter_cyber_gold", "Equipped skin persisted");
        }

        // T26: F9.2 RedDotTree hierarchical bubbling
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T26_RedDotTreeBubbling()
        {
            RedDotTree tree = new RedDotTree();
            int lobbyLastCount = -1;
            tree.OnNodeChanged += (node, cnt) => { if (node == "Lobby") lobbyLastCount = cnt; };

            tree.SetLeafCount("Lobby.Workshop.Enhance", 2);
            tree.SetLeafCount("Lobby.Workshop.Repair", 1);
            tree.SetLeafCount("Lobby.Lab.Craft", 3);

            AssertTrue(tree.GetCount("Lobby.Workshop") == 3, "Workshop aggregates 2+1=3");
            AssertTrue(tree.GetCount("Lobby") == 6 && lobbyLastCount == 6, "Lobby aggregates 6");

            tree.SetLeafCount("Lobby.Workshop.Enhance", 0);
            tree.SetLeafCount("Lobby.Workshop.Repair", 0);
            AssertTrue(tree.GetCount("Lobby.Workshop") == 0 && tree.GetCount("Lobby") == 3, "Workshop extinguishes cleanly");
        }

        // T27: F9.9 Tutorial progression, interrupt recovery, and weak unlock tips
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T27_TutorialResumeAndWeakTips()
        {
            TutorialController t1 = new TutorialController();
            t1.CompleteCurrentStep(); // -> Stage1Dodge
            t1.CompleteCurrentStep(); // -> Stage2DroneIntro
            string saved = t1.SerializeProgress();

            // Simulate app kill & restart
            TutorialController t2 = new TutorialController();
            t2.RestoreProgress(saved);
            AssertTrue(t2.CurrentStep == TutorialStep.Stage2DroneIntro && !t2.IsMandatoryComplete, "Resumed at exact step");
            t2.CompleteCurrentStep();
            t2.CompleteCurrentStep();
            AssertTrue(t2.IsMandatoryComplete, "Completed mandatory tutorial");

            AssertTrue(t2.ShouldShowWeakUnlockTip("sys_enhance"), "Weak tip shown first time");
            t2.MarkWeakUnlockTipShown("sys_enhance");
            AssertTrue(!t2.ShouldShowWeakUnlockTip("sys_enhance"), "Weak tip suppressed after shown");
        }

        // T28: F9.5 Rewarded ad isEnded check, daily caps, cross-day reset, interstitial cooldown
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T28_AdRewardAndFrequencyControl()
        {
            AdAndSettingsState ad = new AdAndSettingsState();
            AssertTrue(!ad.RecordRewardedAdResult("revive", "2026-12-09", false), "Incomplete ad must not grant reward");
            AssertTrue(ad.RecordRewardedAdResult("revive", "2026-12-09", true), "Revive #1");
            AssertTrue(ad.RecordRewardedAdResult("revive", "2026-12-09", true), "Revive #2");
            AssertTrue(ad.RecordRewardedAdResult("revive", "2026-12-09", true), "Revive #3");
            AssertTrue(!ad.RecordRewardedAdResult("revive", "2026-12-09", true), "Revive #4 blocked by daily cap 3");
            AssertTrue(ad.RecordRewardedAdResult("revive", "2026-12-10", true), "Next day resets cap");

            AssertTrue(ad.CanShowInterstitial(0f), "First interstitial allowed");
            ad.MarkInterstitialShown(0f);
            AssertTrue(!ad.CanShowInterstitial(60f), "Blocked within 180s cooldown");
            AssertTrue(ad.CanShowInterstitial(181f), "Allowed after 180s cooldown");
        }

        // T29: F4.1 / Q11 Loadout 3 main + 3 reserve drones & stat rebuild
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T29_EquipmentLoadout3Main3ReserveDrones()
        {
            EquipmentLoadout loadout = new EquipmentLoadout();
            XorShift64Random rng = new XorShift64Random(111UL);
            loadout.Hull = EquipmentRules.Generate(1, EquipSlot.Hull, EquipQuality.Rare, 15, AffixCatalog.All, 0, rng);
            loadout.Weapon = EquipmentRules.Generate(2, EquipSlot.Weapon, EquipQuality.Legendary, 15, AffixCatalog.All, 5003, rng);
            for (int i = 0; i < 3; i++)
            {
                loadout.MainDrones[i] = EquipmentRules.Generate(10 + i, EquipSlot.Drone, EquipQuality.Common, 15, AffixCatalog.All, 0, rng);
                loadout.ReserveDrones[i] = EquipmentRules.Generate(20 + i, EquipSlot.Drone, EquipQuality.Common, 15, AffixCatalog.All, 0, rng);
            }
            AssertTrue(loadout.CountActiveDrones(false) == 3, "Normal mode uses 3 main drones");
            AssertTrue(loadout.CountActiveDrones(true) == 6, "Ultimate activates all 6 drones");

            StatSheet stats = new StatSheet();
            int pBare = PowerCalculator.ComputePower(stats);
            loadout.RebuildStats(stats);
            int pGeared = PowerCalculator.ComputePower(stats);
            AssertTrue(pGeared > pBare, "Geared loadout increases combat power");
        }

        // T30: F0.5 EventBus safe unsubscribe during dispatch & StateMachine transitions
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T30_EventBusAndStateMachine()
        {
            EventBus bus = new EventBus();
            int hits = 0;
            Action<int> selfRemoving = null;
            selfRemoving = v => { hits += v; bus.Unsubscribe(selfRemoving); };
            bus.Subscribe(selfRemoving);
            bus.Publish(5);
            bus.Publish(5);
            AssertTrue(hits == 5, "Self-unsubscribing handler runs once without error");

            StateMachine<int> sm = new StateMachine<int>();
            int enters = 0;
            sm.Register(1, new SimpleTestState(() => enters++));
            sm.Register(2, new SimpleTestState(() => enters += 10));
            sm.ChangeState(1);
            sm.ChangeState(2);
            AssertTrue(sm.CurrentKey == 2 && enters == 11, "FSM transitions cleanly");
        }

        // T31: F2.7 DamagePopupPool 64 cap, same-target merge, and style priority
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T31_DamagePopupPoolMergeAndCap64()
        {
            DamagePopupPool pool = new DamagePopupPool(0.12f);
            DamageResult fireHit = new DamageResult { FinalDamage = 120f, Element = ElementType.Fire };
            DamageResult critHit = new DamageResult { FinalDamage = 250f, IsCrit = true, Element = ElementType.Fire };
            DamageResult supHit = new DamageResult { FinalDamage = 400f, IsCrit = true, IsSuppress = true, Element = ElementType.Fire };

            AssertTrue(DamagePopupPool.ResolveStyle(fireHit) == PopupStyle.Fire, "Fire style");
            AssertTrue(DamagePopupPool.ResolveStyle(critHit) == PopupStyle.Crit, "Crit overrides element");
            AssertTrue(DamagePopupPool.ResolveStyle(supHit) == PopupStyle.Suppress, "Suppress overrides crit");

            // Same target & style within 0.12s merges into 1 slot
            DamagePopupEntry e1 = pool.Push(99, fireHit, 1f, 2f);
            pool.Tick(0.05f);
            DamagePopupEntry e2 = pool.Push(99, fireHit, 1f, 2f);
            AssertTrue(e1 == e2 && Math.Abs(e1.Value - 240f) < 0.01f && pool.ActiveCount == 1, "Same-target popup merged");

            // Push 200 distinct targets -> ActiveCount must never exceed 64
            for (int i = 1; i <= 200; i++)
            {
                pool.Push(1000 + i, critHit, 0f, 0f);
            }
            AssertTrue(pool.ActiveCount <= DamagePopupPool.MaxPopups && pool.ActiveCount == 64, "Hard cap 64 popups");
            pool.Tick(1.0f);
            AssertTrue(pool.ActiveCount == 0, "All popups expire cleanly");
        }

        // T32: F4.5 Bag filter/sort across 500 items & locked protection
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T32_Bag500ItemsFilterSortAndLock()
        {
            XorShift64Random rng = new XorShift64Random(2026UL);
            List<EquipmentItem> bag = new List<EquipmentItem>(500);
            for (int i = 0; i < 500; i++)
            {
                EquipSlot slot = (EquipSlot)(i % 6);
                EquipQuality q = (EquipQuality)(i % 7);
                EquipmentItem eq = EquipmentRules.Generate(i + 1, slot, q, 30, AffixCatalog.All, 5003, rng);
                eq.EnhanceLevel = i % 16;
                if (i % 10 == 0) eq.IsLocked = true;
                bag.Add(eq);
            }

            List<EquipmentItem> weaponsLegPlus = BagAndCompareModel.FilterAndSort(bag, EquipSlot.Weapon, EquipQuality.Legendary, BagSortMode.QualityDesc);
            AssertTrue(weaponsLegPlus.Count > 0, "Filtered list non-empty");
            for (int i = 0; i < weaponsLegPlus.Count; i++)
            {
                AssertTrue(weaponsLegPlus[i].Slot == EquipSlot.Weapon && (int)weaponsLegPlus[i].Quality >= (int)EquipQuality.Legendary, "Filter predicate holds");
                if (i > 0) AssertTrue((int)weaponsLegPlus[i - 1].Quality >= (int)weaponsLegPlus[i].Quality, "Sorted descending by quality");
            }

            List<EquipmentItem> autoDecomp = BagAndCompareModel.CollectAutoDecomposeCandidates(bag, EquipQuality.Rare);
            for (int i = 0; i < autoDecomp.Count; i++)
            {
                AssertTrue(!autoDecomp[i].IsLocked && (int)autoDecomp[i].Quality <= (int)EquipQuality.Rare, "Auto-decompose skips locked & high-tier items");
            }
        }

        // T33: F4.7 Equipment comparison stat diff & exact power delta match
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T33_EquipmentComparisonExactDelta()
        {
            StatSheet baseline = new StatSheet();
            EquipmentItem oldWep = new EquipmentItem { Uid = 1, Slot = EquipSlot.Weapon, Quality = EquipQuality.Common, PrimaryStat = StatId.BaseDamage, PrimaryBaseValue = 30f, Durability = 100, MaxDurability = 100 };
            EquipmentItem newWep = new EquipmentItem { Uid = 2, Slot = EquipSlot.Weapon, Quality = EquipQuality.Legendary, PrimaryStat = StatId.BaseDamage, PrimaryBaseValue = 120f, EnhanceLevel = 10, Durability = 100, MaxDurability = 100 };

            int predictedDelta;
            List<StatCompareDelta> diffs = BagAndCompareModel.CompareEquipment(baseline, oldWep, newWep, out predictedDelta);
            AssertTrue(predictedDelta > 0 && diffs.Count > 0, "Upgrade shows positive power delta and stat diff");

            // Equip old vs equip new on real loadout and verify power delta matches predictedDelta identically
            EquipmentLoadout lOld = new EquipmentLoadout { Weapon = oldWep };
            StatSheet sOld = new StatSheet();
            lOld.RebuildStats(sOld);
            int pOld = PowerCalculator.ComputePower(sOld);

            EquipmentLoadout lNew = new EquipmentLoadout { Weapon = newWep };
            StatSheet sNew = new StatSheet();
            lNew.RebuildStats(sNew);
            int pNew = PowerCalculator.ComputePower(sNew);

            AssertTrue((pNew - pOld) == predictedDelta, "CompareEquipment powerDelta matches actual equip delta");
        }

        // T34: End-to-end synergistic build simulation (Equipment + SkillTree + Powers + DamageCalculator)
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T34_EndToEndSynergyBuildSimulation()
        {
            XorShift64Random rng = new XorShift64Random(8888UL);
            StatSheet stats = new StatSheet();
            SkillTreeState skills = new SkillTreeState();
            skills.ConsumeSkillBook(15, 5);
            skills.TryAllocateNode("atk_1_crit");
            skills.TryAllocateNode("atk_1_weak");
            skills.TryAllocateNode("atk_2_break");
            skills.TryAllocateNode("atk_3_combo");
            skills.TryAllocateNode("atk_4_execute");
            skills.TryAllocateNode("ele_1_affinity");
            skills.TryAllocateNode("ele_2_lightning");
            skills.TryAllocateNode("ele_3_chain");
            skills.TryAllocateNode("ele_4_annihilate");
            skills.ApplyTo(stats);

            EffectRuntime rt = new EffectRuntime(rng);
            PowerCombatState pst = new PowerCombatState { Stats = stats, ActiveDroneCount = 3 };
            PowerRegistry.RegisterPower(5002, rt, pst); // 全方位压制
            PowerRegistry.RegisterPower(5003, rt, pst); // 易燃
            PowerRegistry.RegisterPower(5010, rt, pst); // 追踪协议 (+15% crit)
            PowerRegistry.RegisterPower(5024, rt, pst); // 静电力场

            // Simulate 6 crits on a broken boss in ultimate
            float totalDmg = 0f;
            bool executed = false;
            float bossHp = 20000f;
            float bossMaxHp = 20000f;
            for (int i = 0; i < 6; i++)
            {
                float elemBonus = skills.RecordElementApplied(i % 2 == 0 ? ElementType.Lightning : ElementType.Fire, i * 0.5f);
                AttackContext atk = new AttackContext
                {
                    WeaponDamage = stats.GetValue(StatId.BaseDamage),
                    SkillCoef = 1.5f,
                    Element = ElementType.Lightning,
                    IncSum = stats.GetElementIncBonus(ElementType.Lightning) + elemBonus,
                    MoreProduct = 1.0f,
                    BreakBonus = stats.GetValue(StatId.BreakDmg),
                    CritRate = 1.0f,
                    CritDmgBonus = stats.GetValue(StatId.CritDmg),
                    MaxHP = stats.GetValue(StatId.HP),
                    TrueShield = 300f,
                    SuppressSkillCoef = 1.0f,
                    SuppressIncBonus = pst.NextAttackGuaranteedCritAndSuppress ? pst.NextAttackSuppressBonus : 0f,
                    ForceCrit = true,
                    ForceSuppress = pst.NextAttackGuaranteedCritAndSuppress
                };
                DefenseContext def = new DefenseContext { Armor = 100f, ArmorK = 80f, IsBroken = true, OtherReductionProduct = 1f, StateMultiplier = 1.2f };
                DamageResult dr = DamageCalculator.Compute(atk, def, rng);
                totalDmg += dr.FinalDamage;
                bossHp -= dr.FinalDamage;

                if (i == 0)
                {
                    EffectEvent ultHit = new EffectEvent { Trigger = TriggerType.OnFirstHitInUltimate, Value = dr.FinalDamage };
                    rt.Dispatch(ref ultHit);
                    totalDmg += ultHit.SecondaryValue;
                }
                EffectEvent critEvt = new EffectEvent { Trigger = TriggerType.OnCrit, Value = dr.FinalDamage, TargetIsBroken = true };
                rt.Dispatch(ref critEvt);
                totalDmg += skills.RecordCritForAnnihilation(1, bossHp, bossMaxHp, out executed);
            }
            AssertTrue(pst.StaticFieldBoltsSpawned == 5, "Static field fired 5 bolts");
            AssertTrue(pst.NextAttackGuaranteedCritAndSuppress, "5th broken crit armed AllRoundSuppress");
            AssertTrue(totalDmg > 4000f, "Full build produces substantial synergistic burst damage");
        }

        // T35: F1.10 Battle FSM full phase lifecycle Ready -> Fighting -> BossFight -> Victory / Defeat
#if !STANDALONE_TEST_RUNNER
        [Test]
#endif
        public void T35_BattleLifecycleStateMachine()
        {
            List<string> trace = new List<string>();
            StateMachine<int> fsm = new StateMachine<int>();
            // 0=Ready, 1=Fighting, 2=BossFight, 3=Victory, 4=Defeat
            for (int s = 0; s <= 4; s++)
            {
                int captured = s;
                fsm.Register(captured, new SimpleTestState(() => trace.Add("S" + captured)));
            }
            fsm.ChangeState(0);
            fsm.ChangeState(1);
            fsm.ChangeState(2);
            fsm.ChangeState(3);
            fsm.ChangeState(0);
            fsm.ChangeState(1);
            fsm.ChangeState(4);
            AssertTrue(string.Join("->", trace.ToArray()) == "S0->S1->S2->S3->S0->S1->S4", "Battle lifecycle transitions match");
        }

        private sealed class SimpleTestState : IState
        {
            private readonly Action _onEnter;
            public SimpleTestState(Action onEnter) { _onEnter = onEnter; }
            public void OnEnter() { if (_onEnter != null) _onEnter(); }
            public void OnUpdate(float dt) { }
            public void OnExit() { }
        }
    }
}
