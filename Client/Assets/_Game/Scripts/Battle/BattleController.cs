using System;
using System.Collections.Generic;
using Leidian.Config;
using Leidian.Core;
using Leidian.Effects;
using Leidian.Meta;
using Leidian.Numeric;
using Leidian.Platform;
using UnityEngine;

namespace Leidian.Battle
{
    public enum BattleState
    {
        Ready = 0,
        Fighting = 1,
        BossFight = 2,
        Victory = 3,
        Defeat = 4
    }

    public struct BattleSummary
    {
        public int StageId;
        public ulong Seed;
        public bool Victory;
        public float DurationSec;
        public int KillCount;
        public float TotalDamageDealt;
        public float TotalDamageTaken;
    }

    /// <summary>
    /// Top-level M1 battle orchestrator managing state machine, waves, collisions, pause/onHide, and settlement (F1.8, F1.10).
    /// </summary>
    public sealed class BattleController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private BattleCameraRig cameraRig;
        [SerializeField] private BulletManager bulletManager;
        [SerializeField] private FighterController fighter;
        public RailMission rail;
        public BattleSummary LastSummary { get; private set; }
        [SerializeField] private GameObject enemyPlaceholderPrefab;

        [Header("Stage Parameters")]
        [SerializeField] private int stageId = 1;
        [SerializeField] private bool startOnPlay;
        [SerializeField] private int totalWaves = 3;
        [SerializeField] private float stageArmorK = 50f;

        public BattleState CurrentState { get { return _fsm.CurrentKey; } }
        public int CurrentWave { get; private set; }
        public bool IsPaused { get; private set; }
        public int TotalWaves { get { return totalWaves; } }
        public EnemyUnit ActiveBoss { get; private set; }

        public event Action<BattleState> OnBattleStateChanged;
        public event Action<BattleSummary> OnBattleFinished;
        public event Action<EnemyUnit> OnEnemyDestroyed;

        private readonly StateMachine<BattleState> _fsm = new StateMachine<BattleState>();
        private readonly TimerService _timers = new TimerService();
        private readonly List<EnemyUnit> _enemies = new List<EnemyUnit>(32);
        private XorShift64Random _rng;
        private EffectRuntime _effects;
        private ulong _seed;
        private int _nextEnemyId = 1;
        private int _killCount;
        private float _elapsedSec;
        private float _totalDamageDealt;
        private float _totalDamageTaken;
        private bool _bossSpawned;
        private bool _keyboardMoving;

        private sealed class LambdaState : IState
        {
            private readonly Action _enter;
            private readonly Action<float> _update;
            public LambdaState(Action enter, Action<float> update) { _enter = enter; _update = update; }
            public void OnEnter() { if (_enter != null) _enter(); }
            public void OnUpdate(float dt) { if (_update != null) _update(dt); }
            public void OnExit() { }
        }

        private void Awake()
        {
            _fsm.Register(BattleState.Ready, new LambdaState(null, null));
            _fsm.Register(BattleState.Fighting, new LambdaState(OnEnterFighting, TickCombat));
            _fsm.Register(BattleState.BossFight, new LambdaState(OnEnterBossFight, TickCombat));
            _fsm.Register(BattleState.Victory, new LambdaState(() => Finish(true), null));
            _fsm.Register(BattleState.Defeat, new LambdaState(() => Finish(false), null));
            _fsm.OnStateChanged += (_, next) => { if (OnBattleStateChanged != null) OnBattleStateChanged(next); };
        }

        private void Start()
        {
            if (startOnPlay && CurrentState == BattleState.Ready)
                StartBattle(stageId, 0);
        }

        private void OnEnable()
        {
            PlatformService.Current.OnAppHide += HandleAppHide;
        }

        private void OnDisable()
        {
            PlatformService.Current.OnAppHide -= HandleAppHide;
        }

        private void HandleAppHide()
        {
            // F1.8: Auto pause when WeChat MiniGame goes to background
            SetPaused(true);
        }

        public void StartBattle(int targetStageId, ulong seed, StatSheet stats = null, EquipmentLoadout loadout = null)
        {
            stageId = targetStageId;
            _seed = seed == 0 ? (ulong)DateTime.UtcNow.Ticks : seed;
            _rng = new XorShift64Random(_seed);
            _effects = new EffectRuntime(_rng);
            _timers.Clear();
            ClearEnemies();
            if (bulletManager != null) bulletManager.ClearAll();

            _killCount = 0;
            _elapsedSec = 0f;
            _totalDamageDealt = 0f;
            _totalDamageTaken = 0f;
            CurrentWave = 0;
            _bossSpawned = false;
            _keyboardMoving = false;
            ActiveBoss = null;
            IsPaused = false;
            _timers.IsPaused = false;

            if (cameraRig != null) cameraRig.ConfigureCamera();
            if (fighter != null)
            {
                fighter.transform.position = cameraRig != null ? cameraRig.DefaultFighterSpawn : new Vector3(0f, -3f, 0f);
                fighter.Initialize(stats ?? new StatSheet(), loadout ?? new EquipmentLoadout());
                fighter.OnDied -= HandleFighterDied;
                fighter.OnDied += HandleFighterDied;
                fighter.OnDamaged -= HandleFighterDamaged;
                fighter.OnDamaged += HandleFighterDamaged;
            }

            _fsm.ChangeState(BattleState.Fighting);
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            _timers.IsPaused = paused;
            if (rail) rail.SetPaused(paused);
        }

        private void OnApplicationPause(bool hidden) { if (hidden) HandleAppHide(); }

        public void RestartStage()
        {
            StartBattle(stageId, _seed + 1UL);
        }

        public void LaunchStage() { StartBattle(stageId,0); }

        private void Update()
        {
            AdvanceSimulation(Mathf.Min(Time.deltaTime,0.05f));
        }

        public void AdvanceSimulation(float dt)
        {
            if (!IsPaused && dt>0) _fsm.Update(dt);
        }

        private void OnEnterFighting()
        {
            if (rail) { CurrentWave = 1; rail.Begin(); return; }
            SpawnNextWave();
        }

        private void OnEnterBossFight()
        {
            if (rail) return;
            if (_bossSpawned) return;
            _bossSpawned = true;
            ActiveBoss = SpawnEnemy(EnemyTier.Boss, new Vector3(0f, 8.5f, 0f), 3200f * (1f + stageId * 0.25f), 40f + stageId * 2f, 2.5f, 1.2f);
        }

        private void SpawnNextWave()
        {
            CurrentWave++;
            int minions = 4 + CurrentWave * 2;
            for (int i = 0; i < minions; i++)
            {
                float x = Mathf.Lerp(-4.0f, 4.0f, (float)i / Mathf.Max(1, minions - 1));
                SpawnEnemy(EnemyTier.Minion, new Vector3(x, 8.5f + (i % 2) * 1.1f, 0f), 180f * (1f + stageId * 0.15f), 10f, 3.2f, 0.45f);
            }
            if (CurrentWave >= 2)
            {
                SpawnEnemy(EnemyTier.Elite, new Vector3(-2.0f, 9.2f, 0f), 520f * (1f + stageId * 0.2f), 20f, 2.2f, 0.6f);
            }
            if (CurrentWave >= 3)
            {
                SpawnEnemy(EnemyTier.EliteCaptain, new Vector3(2.0f, 9.5f, 0f), 950f * (1f + stageId * 0.22f), 30f, 2.0f, 0.75f);
            }
        }

        private void TickCombat(float dt)
        {
            _elapsedSec += dt;
            _effects.SetTime(_elapsedSec);
            _timers.Tick(dt);
            if (rail)
            {
                fighter.TickRailSystems(dt,_effects);
                if (IsPaused) return;
                rail.Step(dt);
                CurrentWave = rail.Phase + 1;
                if (CurrentState == BattleState.Fighting && rail.Phase == 3) _fsm.ChangeState(BattleState.BossFight);
                return;
            }

            if (cameraRig != null) cameraRig.TickParallax(dt);
            if (fighter != null)
            {
                // Keyboard fallback in Unity Editor for quick testing
                float hx = Input.GetAxisRaw("Horizontal");
                float hy = Input.GetAxisRaw("Vertical");
                bool keyboardMoving = hx != 0f || hy != 0f;
                if (keyboardMoving || _keyboardMoving)
                {
                    fighter.SetMoveInput(new Vector2(hx, hy));
                }
                _keyboardMoving = keyboardMoving;
                if (Input.GetKeyDown(KeyCode.Space)) fighter.TryDodge();
                if (Input.GetKeyDown(KeyCode.Q)) fighter.TryActivateUltimate();

                fighter.Tick(dt, cameraRig, bulletManager, _effects);
            }

            if (bulletManager != null)
            {
                Rect bounds = cameraRig != null ? cameraRig.PlayBounds : Rect.MinMaxRect(-5.4f, -9.6f, 5.4f, 9.6f);
                bulletManager.Tick(dt, bounds);
            }

            // Tick enemies & resolve collisions
            Vector3 playerPos = fighter != null ? fighter.transform.position : Vector3.zero;
            for (int i = _enemies.Count - 1; i >= 0; i--)
            {
                EnemyUnit e = _enemies[i];
                if (e == null) { _enemies.RemoveAt(i); continue; }

                e.Tick(dt, playerPos, bulletManager, pos =>
                {
                    if (_enemies.Count < 24)
                    {
                        SpawnEnemy(EnemyTier.Minion, pos, 120f, 5f, 3.5f, 0.4f);
                    }
                });

                // Player bullets -> Enemy
                if (bulletManager != null && fighter != null)
                {
                    bulletManager.ResolveHitsAgainstCircle(BulletFaction.Player, e.transform.position.x, e.transform.position.y, e.HitRadius, b =>
                    {
                        AttackContext atk = BuildAttackContext(b);
                        DefenseContext def = new DefenseContext
                        {
                            Armor = e.Armor,
                            ArmorK = stageArmorK,
                            ElementResist = 0f,
                            OtherReductionProduct = 1.0f,
                            IsBroken = e.Statuses.HasStatus(StatusType.Broken),
                            StateMultiplier = e.Statuses.GetNonBrokenStateMultiplier()
                        };
                        DamageResult res = DamageCalculator.Compute(atk, def, _rng);
                        _totalDamageDealt += res.FinalDamage;
                        e.ApplyDamage(res.FinalDamage);
                    });
                }

                // Enemy ram collision -> Player
                if (fighter != null && e.CurrentHp > 0f)
                {
                    float distSq = ((Vector2)(e.transform.position - playerPos)).sqrMagnitude;
                    float rr = e.HitRadius + fighter.hitRadius;
                    if (distSq <= rr * rr)
                    {
                        fighter.TakeDamage(80f, ElementType.Physical, _effects);
                        if (e.Tier == EnemyTier.Minion) e.ApplyDamage(e.MaxHp);
                    }
                }
            }

            // Enemy bullets -> Player
            if (bulletManager != null && fighter != null)
            {
                bulletManager.ResolveHitsAgainstCircle(BulletFaction.Enemy, playerPos.x, playerPos.y, fighter.hitRadius, b =>
                {
                    fighter.TakeDamage(45f * b.DamageCoef, b.Element, _effects);
                });
            }

            // Wave / Boss progression
            if (_enemies.Count == 0)
            {
                if (CurrentState == BattleState.Fighting)
                {
                    if (CurrentWave < totalWaves) SpawnNextWave();
                    else _fsm.ChangeState(BattleState.BossFight);
                }
                else if (CurrentState == BattleState.BossFight && _bossSpawned)
                {
                    _fsm.ChangeState(BattleState.Victory);
                }
            }
        }

        private AttackContext BuildAttackContext(BulletData b)
        { return BuildAttackContext(b.Element,b.DamageCoef*b.CurrentMult); }

        private AttackContext BuildAttackContext(ElementType element,float coefficient)
        {
            StatSheet s = fighter.Stats;
            return new AttackContext
            {
                WeaponDamage = s.GetValue(StatId.BaseDamage),
                SkillCoef = coefficient,
                ElementCoef = 1.0f,
                Element = element,
                IncSum = s.GetStat(StatId.BaseDamage).IncSum + s.GetElementIncBonus(element),
                MoreProduct = s.GetStat(StatId.BaseDamage).MoreProduct,
                BreakBonus = s.GetValue(StatId.BreakDmg),
                CritRate = s.GetValue(StatId.CritRate),
                CritDmgBonus = s.GetValue(StatId.CritDmg),
                DirectAmp = 0f,
                MaxHP = s.GetValue(StatId.HP),
                TrueShield = s.GetValue(StatId.TrueShield),
                SuppressRate = s.GetValue(StatId.SuppressRate),
                SuppressSkillCoef = 1.0f,
                SuppressIncBonus = s.GetValue(StatId.SuppressDmg),
                ArmorPen = s.GetValue(StatId.ArmorPen)
            };
        }

        private EnemyUnit SpawnEnemy(EnemyTier tier, Vector3 pos, float hp, float armor, float speed, float radius)
        {
            GameObject go;
            if (enemyPlaceholderPrefab != null)
            {
                go = Instantiate(enemyPlaceholderPrefab, pos, Quaternion.identity, transform);
                var view = go.GetComponent<ChaseAircraftView>();
                if (view) view.SetEnemyTier(tier);
                go.SetActive(true);
            }
            else
            {
                go = GameObject.CreatePrimitive(tier == EnemyTier.Boss ? PrimitiveType.Sphere : PrimitiveType.Cube);
                go.transform.position = pos;
                go.transform.localScale = Vector3.one * (radius * 2f);
                go.transform.SetParent(transform, true);
                Collider col = go.GetComponent<Collider>();
                if (col != null) Destroy(col); // No Unity physics overhead (F1.9)
            }
            go.name = tier.ToString() + "_" + _nextEnemyId;
            EnemyUnit unit = go.AddComponent<EnemyUnit>();
            unit.Init(_nextEnemyId++, tier, hp, armor, speed, radius);
            unit.OnKilled += HandleEnemyKilled;
            _enemies.Add(unit);
            return unit;
        }

        private void HandleEnemyKilled(EnemyUnit u)
        {
            if (OnEnemyDestroyed != null) OnEnemyDestroyed(u);
            _killCount++;
            if (fighter != null) fighter.AddUltimateCharge(u.Tier == EnemyTier.Boss ? 50f : 4f);
            _enemies.Remove(u);
            if (u == ActiveBoss) ActiveBoss = null;
            Destroy(u.gameObject);
        }

        private void HandleFighterDamaged(float dmg, bool _)
        {
            _totalDamageTaken += dmg;
        }

        private void HandleFighterDied()
        {
            _fsm.ChangeState(BattleState.Defeat);
        }

        public float RailDamage(float coefficient, float armor)
        {
            var attack = BuildAttackContext(fighter.weaponElement,coefficient);
            attack.IncSum = fighter.Stats.GetElementIncBonus(attack.Element);
            attack.MoreProduct = 1f;
            attack.SuppressRate = 0f;
            return DamageCalculator.Compute(attack,new DefenseContext {
                Armor=armor, ArmorK=stageArmorK, OtherReductionProduct=1f, StateMultiplier=1f
            },_rng).FinalDamage;
        }

        public void RecordRailHit(float damage, bool killed)
        {
            _totalDamageDealt += damage;
            if (killed) { _killCount++; fighter.AddUltimateCharge(6f); }
        }

        public void ClearRailCore() { _fsm.ChangeState(BattleState.Victory); }

        private void Finish(bool victory)
        {
            SetPaused(true);
            BattleSummary summary = new BattleSummary
            {
                StageId = stageId,
                Seed = _seed,
                Victory = victory,
                DurationSec = _elapsedSec,
                KillCount = _killCount,
                TotalDamageDealt = _totalDamageDealt,
                TotalDamageTaken = _totalDamageTaken
            };
            LastSummary = summary;
            if (OnBattleFinished != null) OnBattleFinished(summary);
        }

        private void ClearEnemies()
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                if (_enemies[i] != null) Destroy(_enemies[i].gameObject);
            }
            _enemies.Clear();
        }
    }
}
