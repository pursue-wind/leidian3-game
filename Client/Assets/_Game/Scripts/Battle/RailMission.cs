using System.Collections.Generic;
using Leidian.Numeric;
using UnityEngine;

namespace Leidian.Battle
{
    public sealed class RailMission : MonoBehaviour
    {
        public BattleController Battle;
        public FighterController Pilot;
        public Camera flightCamera;
        public BattleCameraRig briefingRig;
        public CloudFortressView briefingField;
        public ChaseAircraftView briefingAircraft;
        public Transform world, airframe, sky, bossHull, bossShield;
        public Transform[] jetPlumes;
        public Transform[] wingDrones;
        public Transform[] energyWings;
        public Transform[] bossHaloRings;
        public Transform[] tunnelBeams;
        public Renderer courseSky;
        public RailCinemaPostFx postFx;
        public GameObject enemyTemplate, swarmTemplate, gunshipTemplate, aceTemplate, turretTemplate, dreadnoughtTemplate, nodeTemplate, coreTemplate;
        public Transform[] courseSections;
        public RailWeapons weapons;
        public AudioSource radio, bgmSource;
        public AudioClip bgmClip;
        public AudioClip lockTone, launchTone, alertTone, impactTone;
        public AudioClip bigBoomTone, gunTone, rollTone, ultTone, shieldBreakTone, railgunTone, thunderTone, arcChargeTone;
        public event System.Action<AudioClip, float> SoundPlayed;

        public readonly List<RailTarget> Targets = new List<RailTarget>(48);
        public readonly List<RailTarget> Locks = new List<RailTarget>(12);
        public readonly List<RailTarget> LightningPicks = new List<RailTarget>(4);
        private readonly Queue<RailTarget> volley = new Queue<RailTarget>(16);
        private readonly List<RailTarget> activeLightningChain = new List<RailTarget>(4);

        private struct WaveDef
        {
            public float Time;
            public RailFormation Formation;
            public int PrimaryCount;
            public int ExtraCount;
            public bool SpawnTurrets;
        }

        // Clean, well-paced 18-wave showcase: always 6-10 clear readable targets for effortless 4-target Lightning clicking!
        private static readonly WaveDef[] Waves =
        {
            new WaveDef { Time =  0.0f, Formation = RailFormation.VWave,              PrimaryCount = 5, ExtraCount = 3 },
            new WaveDef { Time =  5.0f, Formation = RailFormation.SwarmRibbon,        PrimaryCount = 8, ExtraCount = 0 },
            new WaveDef { Time = 10.5f, Formation = RailFormation.PincerCross,        PrimaryCount = 8, ExtraCount = 0 },
            new WaveDef { Time = 16.0f, Formation = RailFormation.HeavyEscort,        PrimaryCount = 1, ExtraCount = 5, SpawnTurrets = true },
            new WaveDef { Time = 22.0f, Formation = RailFormation.SpiralDive,         PrimaryCount = 7, ExtraCount = 0 },
            new WaveDef { Time = 27.5f, Formation = RailFormation.SwarmRibbon,        PrimaryCount = 10, ExtraCount = 0 },
            new WaveDef { Time = 33.0f, Formation = RailFormation.HeavyEscort,        PrimaryCount = 2, ExtraCount = 4, SpawnTurrets = true },
            new WaveDef { Time = 39.0f, Formation = RailFormation.AceSkirmish,        PrimaryCount = 1, ExtraCount = 5 },
            new WaveDef { Time = 45.0f, Formation = RailFormation.DreadnoughtAssault, PrimaryCount = 1, ExtraCount = 5, SpawnTurrets = true },
            new WaveDef { Time = 53.5f, Formation = RailFormation.PincerCross,        PrimaryCount = 8, ExtraCount = 0 },
            new WaveDef { Time = 59.0f, Formation = RailFormation.SwarmRibbon,        PrimaryCount = 10, ExtraCount = 0 },
            new WaveDef { Time = 64.5f, Formation = RailFormation.HeavyEscort,        PrimaryCount = 2, ExtraCount = 5 },
            new WaveDef { Time = 70.0f, Formation = RailFormation.AceSkirmish,        PrimaryCount = 1, ExtraCount = 6 },
            new WaveDef { Time = 75.5f, Formation = RailFormation.SpiralDive,         PrimaryCount = 8, ExtraCount = 0 },
            new WaveDef { Time = 81.0f, Formation = RailFormation.HeavyEscort,        PrimaryCount = 2, ExtraCount = 5 },
            new WaveDef { Time = 86.5f, Formation = RailFormation.PincerCross,        PrimaryCount = 9, ExtraCount = 0 },
            new WaveDef { Time = 90.5f, Formation = RailFormation.SwarmRibbon,        PrimaryCount = 8, ExtraCount = 0 }
        };

        private static readonly int ShieldHitId = Shader.PropertyToID("_Hit");
        private static readonly int WingAlphaId = Shader.PropertyToID("_Alpha");
        private static MaterialPropertyBlock _shieldMpb;

        private Vector2 offset, camOffset;
        private float distance, bank, rollLeft, rollSign, gunTimer, railgunTimer, droneTimer, volleyTimer, wallGrace;
        private float bossShot, bossLaserTimer, bossReinforceTimer, bossConduitTick, bossSpiralAngle, shieldHitPulse;
        private float trauma, fovBoost, hitstopLeft, coreDeathTimer, coreBlastTick, hitGrace;
        private float gunSoundCooldown, impactSoundRealTime, gunSoundRealTime, lockSoundRealTime;
        private float lightningCooldown, lightningSelectTimer, lightningHopTimer;
        private int lightningHopIndex;
        private Transform lightningPrevTransform;
        private Vector3 lightningPrevPos;
        private int encounter, barrelSide, salvoIndex, livingNodes, prevBridges;
        private bool gunSide, keyboardSteering, ownsPause, coreDying;
        private float savedTimeScale;
        private RailTarget core;
        private Renderer bossShieldRenderer;
        private Renderer[] wingRenderers;
        private string segmentName;

        public const int MaxLightningTargets = 4;
        public const float LightningCooldownDuration = 5.5f;

        // Public Telemetry for HUD & Tests
        public int Phase { get; private set; }
        public float Clock { get; private set; }
        public float Throttle { get; private set; }
        public bool Scanning { get; private set; }
        public bool LightningSelecting { get; private set; }
        public float LightningCooldown { get { return lightningCooldown; } }
        public float LightningCooldownRatio { get { return Mathf.Clamp01(lightningCooldown / LightningCooldownDuration); } }
        public bool LightningReady { get { return lightningCooldown <= 0f && !LightningSelecting && activeLightningChain.Count == 0; } }
        public int LightningCasts { get; private set; }
        public int PeakLocks { get; private set; }
        public int Rolls { get; private set; }
        public int Flybys { get; private set; }
        public int BridgesPassed { get; private set; }
        public int Combo { get; private set; }
        public int MaxCombo { get; private set; }
        public float ComboTimer { get; private set; }
        public float HitMarkerTimer { get; private set; }
        public bool HitMarkerKill { get; private set; }
        public float DamageFlash { get; private set; }
        public float WhiteFlash { get; private set; }
        public string BannerTitle { get; private set; }
        public string BannerSub { get; private set; }
        public float BannerTimer { get; private set; }
        public bool BossShieldActive { get { return bossShield && bossShield.gameObject.activeSelf; } }
        public bool IsRolling { get { return rollLeft > 0f; } }
        public int LivingNodes { get { return livingNodes; } }
        public int MaxLocks { get { return Pilot && Pilot.IsUltimateActive ? 12 : 8; } }
        public Vector3 PreviousPilotPosition { get; private set; }
        public Vector3 AimPoint { get; private set; }
        public bool Engaged { get; private set; }
        public string SegmentName { get { return segmentName; } }
        public Vector2 Offset { get { return offset; } }
        public RailTarget Core { get { return core; } }
        public float LockRadius { get { return Pilot && Pilot.IsUltimateActive ? 0.24f : 0.155f; } }

        public string AceRank
        {
            get
            {
                if (Combo >= 30) return "SSS";
                if (Combo >= 20) return "SS";
                if (Combo >= 12) return "S";
                if (Combo >= 7) return "A";
                if (Combo >= 4) return "B";
                if (Combo >= 2) return "C";
                return "D";
            }
        }

        private void OnEnable()
        {
            if (Pilot)
            {
                Pilot.OnDodge += Roll;
                Pilot.OnUltimateActivated += HandleUltimateActivated;
            }
        }

        private void OnDisable()
        {
            if (Pilot)
            {
                Pilot.OnDodge -= Roll;
                Pilot.OnUltimateActivated -= HandleUltimateActivated;
            }
            RestoreClock();
        }

        private void RestoreClock()
        {
            if (!ownsPause) return;
            Time.timeScale = savedTimeScale;
            ownsPause = false;
        }

        // === HERO SKILL 1: CHAIN LIGHTNING (TAP UP TO 4 ENEMIES -> SEQUENTIAL HIGH-VOLTAGE CONDUCTION!) ===
        public bool BeginOrFireLightning()
        {
            if (!Engaged || Battle.IsPaused) return false;
            if (LightningSelecting)
            {
                if (LightningPicks.Count == 0) AutoFillLightningPicks(MaxLightningTargets);
                ReleaseLightningChain();
                return true;
            }
            if (!LightningReady) return false;

            CancelLock();
            LightningPicks.Clear();
            LightningSelecting = true;
            lightningSelectTimer = 3.2f;
            fovBoost = Mathf.Max(fovBoost, 4.5f);
            SoundPitch(arcChargeTone ? arcChargeTone : lockTone, 0.42f, 0.92f);
            TriggerBanner("雷电索敌  //  点击最多 4 个目标", "点击敌机按序标记 1→2→3→4，选满自动引爆连锁雷电!", 2.2f);
            return true;
        }

        public bool TryPickLightningAtScreenPoint(Vector2 screenPos, bool allowQuickStart = false)
        {
            if (!Engaged || Battle.IsPaused || !flightCamera) return false;
            if (!LightningSelecting)
            {
                if (!allowQuickStart || !LightningReady) return false;
            }

            RailTarget best = FindBestTargetNearScreenPoint(screenPos, 108f);
            if (!best) return false;

            if (!LightningSelecting)
            {
                CancelLock();
                LightningPicks.Clear();
                LightningSelecting = true;
                lightningSelectTimer = 3.2f;
            }

            return AddLightningTarget(best);
        }

        public bool AddLightningTarget(RailTarget target)
        {
            if (!LightningSelecting || !target || !target.Alive || !target.Vulnerable) return false;
            if (LightningPicks.Count >= MaxLightningTargets) return false;

            if (LightningPicks.Count > 0 && LightningPicks[LightningPicks.Count - 1] == target)
            {
                if (CountVulnerableTargets() > 1) return false;
            }

            LightningPicks.Add(target);
            int idx = LightningPicks.Count;
            SoundPitch(arcChargeTone ? arcChargeTone : lockTone, 0.50f, 1.0f + idx * 0.14f);
            weapons.SpawnShockwave(target.transform.position, 1.0f, 8.5f, 0.22f, new Color(0.28f, 0.90f, 1f));
            weapons.Burst(target.transform.position, 8, new Color(0.35f, 0.92f, 1f), 0.75f);

            if (LightningPicks.Count >= MaxLightningTargets)
            {
                ReleaseLightningChain();
            }
            return true;
        }

        public void ReleaseLightningChain()
        {
            if (!LightningSelecting) return;
            LightningSelecting = false;
            lightningSelectTimer = 0f;

            activeLightningChain.Clear();
            for (int i = 0; i < LightningPicks.Count; i++)
            {
                if (LightningPicks[i] && LightningPicks[i].Alive && LightningPicks[i].Vulnerable)
                    activeLightningChain.Add(LightningPicks[i]);
            }
            LightningPicks.Clear();

            if (activeLightningChain.Count == 0) return;

            LightningCasts++;
            lightningCooldown = (Pilot && Pilot.IsUltimateActive) ? 2.6f : LightningCooldownDuration;
            lightningHopIndex = 0;
            lightningHopTimer = 0f;
            lightningPrevTransform = airframe;
            lightningPrevPos = airframe ? airframe.position : Vector3.zero;
            BannerTimer = 0f;
            fovBoost = Mathf.Max(fovBoost, 8.5f);
            AddTrauma(0.38f);
            if (postFx) postFx.Pulse(0.014f, 0.018f, 0.55f);
            TriggerBanner("CHAIN LIGHTNING // 连锁雷暴", string.Format("{0} 目标高压串联传导!", activeLightningChain.Count), 1.35f);
        }

        private void AutoFillLightningPicks(int maxCount)
        {
            if (!flightCamera) return;
            var candidates = new List<RailTarget>(Targets.Count);
            for (int i = 0; i < Targets.Count; i++)
            {
                var t = Targets[i];
                if (!t || !t.Alive || !t.Vulnerable) continue;
                Vector3 vp = flightCamera.WorldToViewportPoint(t.transform.position);
                if (vp.z > 8f && vp.z < 380f && vp.x > 0.04f && vp.x < 0.96f && vp.y > 0.04f && vp.y < 0.96f)
                    candidates.Add(t);
            }
            candidates.Sort((a, b) =>
            {
                float da = (a.transform.position - Pilot.transform.position).sqrMagnitude;
                float db = (b.transform.position - Pilot.transform.position).sqrMagnitude;
                return da.CompareTo(db);
            });
            for (int i = 0; i < candidates.Count && LightningPicks.Count < maxCount; i++)
                LightningPicks.Add(candidates[i]);
        }

        private RailTarget FindBestTargetNearScreenPoint(Vector2 screenPos, float maxPixelRadius)
        {
            RailTarget best = null;
            float bestDistSq = maxPixelRadius * maxPixelRadius;
            for (int i = 0; i < Targets.Count; i++)
            {
                var t = Targets[i];
                if (!t || !t.Alive || !t.Vulnerable) continue;
                Vector3 sp = flightCamera.WorldToScreenPoint(t.transform.position);
                if (sp.z < 6f || sp.z > 440f) continue;
                float dx = sp.x - screenPos.x;
                float dy = sp.y - screenPos.y;
                float dSq = dx * dx + dy * dy;
                float penalty = LightningPicks.Contains(t) ? 1.45f : 1.0f;
                if (dSq * penalty < bestDistSq)
                {
                    bestDistSq = dSq * penalty;
                    best = t;
                }
            }
            return best;
        }

        private int CountVulnerableTargets()
        {
            int c = 0;
            for (int i = 0; i < Targets.Count; i++)
                if (Targets[i] && Targets[i].Alive && Targets[i].Vulnerable) c++;
            return c;
        }

        private void TickLightningChain(float dt)
        {
            if (activeLightningChain.Count == 0) return;
            lightningHopTimer -= dt;
            if (lightningHopTimer > 0f) return;

            if (lightningHopIndex >= activeLightningChain.Count)
            {
                activeLightningChain.Clear();
                return;
            }

            RailTarget target = activeLightningChain[lightningHopIndex];
            bool isFinal = lightningHopIndex == activeLightningChain.Count - 1;
            bool overdrive = Pilot && Pilot.IsUltimateActive;

            if (target && target.Alive && target.Vulnerable)
            {
                Vector3 strikePos = target.transform.position;
                weapons.StrikeLightningHop(lightningPrevTransform, lightningPrevPos, target.transform, strikePos, lightningHopIndex, isFinal, overdrive);

                float dmgCoef = (1.85f + lightningHopIndex * 0.55f) * (overdrive ? 1.35f : 1.0f);
                Hit(target, dmgCoef, false, true);
                if (!target.Alive) weapons.Explode(strikePos, target.IsHeavy ? 2.1f : 1.35f, true);

                if (isFinal)
                {
                    weapons.ApplyEmpSplash(strikePos, target, 26f, 1.35f);
                    WhiteFlash = Mathf.Max(WhiteFlash, 0.34f);
                    hitstopLeft = Mathf.Max(hitstopLeft, 0.045f);
                    AddTrauma(0.55f);
                    if (postFx) postFx.Pulse(0.018f, 0.020f, 0.72f);
                }
                else
                {
                    AddTrauma(0.24f);
                    if (postFx) postFx.Pulse(0.010f, 0.012f, 0.38f);
                }

                SoundPitch(thunderTone ? thunderTone : bigBoomTone, isFinal ? 0.68f : 0.48f, 1.08f - lightningHopIndex * 0.06f);
                lightningPrevTransform = target.transform;
                lightningPrevPos = strikePos;
            }

            lightningHopIndex++;
            lightningHopTimer = 0.088f;
            if (lightningHopIndex >= activeLightningChain.Count)
                activeLightningChain.Clear();
        }

        private void Roll()
        {
            if (!Engaged || Battle.IsPaused) return;
            rollLeft = 0.56f;
            rollSign = Pilot.MoveInput.x < -0.05f ? 1f : -1f;
            Rolls++;
            fovBoost = Mathf.Max(fovBoost, 8.5f);
            AddTrauma(0.22f);
            if (postFx) postFx.Pulse(0.010f, 0.018f, 0.30f);
            weapons.SpawnShockwave(airframe.position, 1.4f, 15f, 0.28f, new Color(0.24f, 0.95f, 1f));
            Sound(rollTone ? rollTone : launchTone, 0.48f);

            int deflected = weapons.DeflectNearbyThreats(Pilot.transform.position, 18.5f);
            if (deflected > 0)
            {
                Pilot.AddUltimateCharge(deflected * 9f);
                RegisterCombo(deflected);
                TriggerBanner("等离子弹反 x" + deflected, "敌弹已气化  /  终极充能 +", 1.1f);
            }
        }

        public void CycleThrottle()
        {
            if (!Engaged || Battle.IsPaused) return;
            Throttle = Throttle > 0.5f ? -1f : (Throttle < -0.5f ? 0f : 1f);
            fovBoost = Throttle > 0.5f ? 6.5f : (Throttle < -0.5f ? -4.5f : 0f);
        }

        private void HandleUltimateActivated()
        {
            if (!Engaged) return;
            fovBoost = 13f;
            WhiteFlash = 0.58f;
            AddTrauma(0.75f);
            lightningCooldown = 0f;
            if (postFx) postFx.Pulse(0.022f, 0.028f, 0.85f);
            weapons.DeflectNearbyThreats(Pilot.transform.position, 55f);
            weapons.SpawnShockwave(airframe.position, 2.0f, 40f, 0.54f, new Color(0.28f, 0.94f, 1f));
            weapons.SpawnShockwave(airframe.position, 1.2f, 26f, 0.36f, new Color(1f, 0.86f, 0.30f));
            weapons.SpawnFlare(airframe.position, 44f, 12f, 0.32f, new Color(0.35f, 0.95f, 1f));
            Sound(ultTone ? ultTone : lockTone, 0.74f);
            TriggerBanner("OVERDRIVE // 苍穹雷暴", "6 浮游炮全展开  /  连锁雷电冷却重置!", 2.2f);
            HoldLock();
        }

        public void TriggerBanner(string title, string sub, float duration = 2.0f)
        {
            BannerTitle = title;
            BannerSub = sub;
            BannerTimer = duration;
        }

        public void AddTrauma(float amount)
        {
            trauma = Mathf.Clamp01(trauma + amount);
        }

        public void Begin()
        {
            RestoreClock();
            CancelLock();
            LightningSelecting = false;
            LightningPicks.Clear();
            activeLightningChain.Clear();
            volley.Clear();
            foreach (var t in Targets) if (t) { t.gameObject.SetActive(false); Destroy(t.gameObject); }
            Targets.Clear();
            core = null;
            distance = Clock = Throttle = bank = rollLeft = wallGrace = gunTimer = railgunTimer = droneTimer = volleyTimer = 0f;
            bossShot = bossLaserTimer = bossReinforceTimer = bossConduitTick = bossSpiralAngle = shieldHitPulse = 0f;
            trauma = fovBoost = hitstopLeft = coreDeathTimer = coreBlastTick = gunSoundCooldown = hitGrace = 0f;
            lightningCooldown = lightningSelectTimer = lightningHopTimer = 0f;
            lightningHopIndex = LightningCasts = 0;
            encounter = PeakLocks = Rolls = Flybys = BridgesPassed = prevBridges = livingNodes = Phase = 0;
            Combo = MaxCombo = 0;
            ComboTimer = HitMarkerTimer = DamageFlash = WhiteFlash = BannerTimer = 0f;
            HitMarkerKill = false;
            barrelSide = 1;
            salvoIndex = 0;
            keyboardSteering = false;
            coreDying = false;
            camOffset = offset = Vector2.zero;
            segmentName = "01  /  破云突入";
            Engaged = true;

            briefingAircraft.enabled = false;
            briefingAircraft.artwork.gameObject.SetActive(false);
            briefingField.gameObject.SetActive(false);
            briefingRig.enabled = false;
            world.gameObject.SetActive(true);
            airframe.gameObject.SetActive(true);
            bossHull.gameObject.SetActive(false);
            if (bossShield)
            {
                bossShield.gameObject.SetActive(false);
                bossShieldRenderer = bossShield.GetComponentInChildren<Renderer>();
            }
            if (energyWings != null && energyWings.Length > 0)
            {
                wingRenderers = new Renderer[energyWings.Length];
                for (int i = 0; i < energyWings.Length; i++)
                {
                    if (!energyWings[i]) continue;
                    wingRenderers[i] = energyWings[i].GetComponentInChildren<Renderer>();
                    energyWings[i].gameObject.SetActive(false);
                }
            }
            if (_shieldMpb == null) _shieldMpb = new MaterialPropertyBlock();

            flightCamera.orthographic = false;
            flightCamera.fieldOfView = 56f;
            flightCamera.nearClipPlane = 0.24f;
            flightCamera.farClipPlane = 2800f;
            weapons.Begin(this);
            if (radio) radio.Stop();
            if (bgmSource && bgmClip)
            {
                bgmSource.clip = bgmClip;
                bgmSource.loop = true;
                bgmSource.volume = 0.30f;
                bgmSource.pitch = 1.0f;
                bgmSource.Play();
            }

            PoseFlight(0f);
            PoseWingDrones(0f);
            PreviousPilotPosition = Pilot.transform.position;
            SpawnWave(Waves[0]);
            encounter = 1;
            Pilot.AddUltimateCharge(50f);
            UpdateSections();
            TriggerBanner("云海要塞  //  破云突入", "左手摇杆驾驶  /  点选 4 敌释放「连锁雷电」", 2.2f);
        }

        public void SetPaused(bool value)
        {
            if (!Engaged) return;
            if (value)
            {
                if (!ownsPause) { savedTimeScale = Time.timeScale; ownsPause = true; Time.timeScale = 0f; }
                CancelLock();
                LightningSelecting = false;
                LightningPicks.Clear();
                Pilot.SetMoveInput(Vector2.zero);
                keyboardSteering = false;
                if (radio) radio.Pause();
                if (bgmSource) bgmSource.Pause();
            }
            else
            {
                RestoreClock();
                if (radio) radio.UnPause();
                if (bgmSource) bgmSource.UnPause();
            }
            weapons.SetPaused(value);
        }

        public void HoldLock()
        {
            if (!Engaged || Battle.IsPaused || volley.Count > 0 || Scanning) return;
            if (LightningSelecting) ReleaseLightningChain();
            Locks.Clear();
            Scanning = true;
        }

        public void ReleaseLock()
        {
            if (!Scanning) return;
            salvoIndex = 0;
            foreach (var t in Locks) if (t && t.Alive && t.Vulnerable) volley.Enqueue(t);
            CancelLock();
            volleyTimer = 0f;
        }

        public void CancelLock()
        {
            Scanning = false;
            Locks.Clear();
            foreach (var t in Targets) if (t) t.Dwell = 0f;
        }

        private void ReadKeyboard()
        {
            Vector2 input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            bool moving = input.sqrMagnitude > 0.001f;
            if (moving || keyboardSteering) Pilot.SetMoveInput(input);
            keyboardSteering = moving;
            if (Input.GetKeyDown(KeyCode.Space)) Pilot.TryDodge();
            if (Input.GetKeyDown(KeyCode.Q)) Pilot.TryActivateUltimate();
            if (Input.GetKeyDown(KeyCode.E)) BeginOrFireLightning();
            if (Input.GetKeyDown(KeyCode.X)) HoldLock();
            if (Input.GetKeyUp(KeyCode.X)) ReleaseLock();
        }

        public void Step(float dt)
        {
            ReadKeyboard();

            if (lightningCooldown > 0f) lightningCooldown = Mathf.Max(0f, lightningCooldown - dt);
            if (ComboTimer > 0f)
            {
                ComboTimer -= dt;
                if (ComboTimer <= 0f) Combo = 0;
            }
            if (HitMarkerTimer > 0f) HitMarkerTimer = Mathf.Max(0f, HitMarkerTimer - dt);
            if (DamageFlash > 0f) DamageFlash = Mathf.Max(0f, DamageFlash - dt * 2.4f);
            if (WhiteFlash > 0f) WhiteFlash = Mathf.Max(0f, WhiteFlash - dt * 2.2f);
            if (BannerTimer > 0f) BannerTimer = Mathf.Max(0f, BannerTimer - dt);
            if (gunSoundCooldown > 0f) gunSoundCooldown -= dt;
            if (hitGrace > 0f) hitGrace = Mathf.Max(0f, hitGrace - dt);
            trauma = Mathf.Max(0f, trauma - dt * 1.9f);
            fovBoost = Mathf.Lerp(fovBoost, 0f, 1f - Mathf.Exp(-4.5f * dt));

            if (LightningSelecting)
            {
                for (int i = LightningPicks.Count - 1; i >= 0; i--)
                    if (!LightningPicks[i] || !LightningPicks[i].Alive) LightningPicks.RemoveAt(i);
                lightningSelectTimer -= dt;
                if (lightningSelectTimer <= 0f)
                {
                    if (LightningPicks.Count > 0) ReleaseLightningChain();
                    else LightningSelecting = false;
                }
            }

            if (hitstopLeft > 0f)
            {
                hitstopLeft -= dt;
                PoseFlight(dt * 0.12f);
                weapons.Step(dt * 0.12f, dt * 0.12f);
                return;
            }

            if (coreDying)
            {
                coreDeathTimer -= dt;
                coreBlastTick -= dt;
                PoseFlight(dt * 0.42f);
                PoseWingDrones(dt);
                weapons.Step(dt * 0.58f, dt * 0.35f);
                if (coreBlastTick <= 0f && bossHull)
                {
                    coreBlastTick = 0.20f;
                    Vector3 burstPos = bossHull.TransformPoint(new Vector3(
                        Random.Range(-24f, 24f), Random.Range(-15f, 16f), Random.Range(-12f, 8f)));
                    weapons.Explode(burstPos, 2.8f, coreDeathTimer < 0.45f);
                    AddTrauma(0.62f);
                    WhiteFlash = Mathf.Max(WhiteFlash, 0.38f);
                    Sound(bigBoomTone ? bigBoomTone : impactTone, 0.65f);
                }
                if (coreDeathTimer <= 0f)
                {
                    coreDying = false;
                    if (bgmSource) bgmSource.Stop();
                    Battle.ClearRailCore();
                }
                return;
            }

            float worldDt = LightningSelecting ? dt * 0.26f : dt;
            Clock += worldDt;
            distance = Clock <= 95f ? Clock * RailCourse.Speed : RailCourse.BossDistance + 65f * (1f - Mathf.Exp(-(Clock - 95f) * 0.8f));
            int phase = Clock < 25f ? 0 : Clock < 62f ? 1 : Clock < 95f ? 2 : 3;
            if (phase != Phase)
            {
                Phase = phase;
                if (phase == 1)
                {
                    segmentName = "02  /  穿桥突袭";
                    TriggerBanner("SECTOR 02 // 穿桥突袭", "重型炮艇编队来袭  /  善用连锁雷电清场", 2.0f);
                }
                else if (phase == 2)
                {
                    segmentName = "03  /  王牌夹击";
                    TriggerBanner("SECTOR 03 // 王牌夹击", "敌军精英全线合围  /  决战在即", 2.0f);
                    if (bgmSource) bgmSource.pitch = 1.05f;
                }
                else
                {
                    segmentName = "04  /  要塞核心";
                    SpawnBoss();
                    if (bgmSource) bgmSource.pitch = 1.10f;
                    TriggerBanner("WARNING // 云海要塞", "摧毁 4 座供能节点  /  击碎核心护盾", 2.6f);
                    Sound(alertTone, 0.58f);
                }
            }

            while (encounter < Waves.Length && Clock >= Waves[encounter].Time)
                SpawnWave(Waves[encounter++]);

            PreviousPilotPosition = Pilot.transform.position;
            PoseFlight(dt);
            PoseWingDrones(dt);
            UpdateSections();

            float enemyDt = worldDt * (Pilot.IsUltimateActive ? 0.40f : 1f);
            TickTargets(enemyDt, worldDt);
            if (Battle.IsPaused) return;
            Physics.SyncTransforms();

            TickLightningChain(dt);
            if (Scanning) TickLocks(dt);

            if (volley.Count > 0 && (volleyTimer -= dt) <= 0f)
            {
                var t = volley.Dequeue();
                if (t && t.Alive)
                {
                    barrelSide = -barrelSide;
                    float arcAngle = (salvoIndex % 4) * 0.36f - 0.54f;
                    Vector3 kick = airframe.forward * 0.84f
                                   + airframe.right * (barrelSide * (0.60f + (salvoIndex % 3) * 0.14f))
                                   + airframe.up * (0.28f + arcAngle * 0.55f);
                    Vector3 launchPos = airframe.TransformPoint(new Vector3(barrelSide * 2.9f, -0.15f, -0.3f));
                    weapons.Missile(launchPos, kick, t, salvoIndex);
                    salvoIndex++;
                    AddTrauma(0.075f);
                    Sound(launchTone, 0.36f);
                }
                volleyTimer = 0.055f;
            }

            bool overdrive = Pilot.IsUltimateActive;
            if (!LightningSelecting)
            {
                gunTimer -= dt;
                if (Pilot.autoFire && gunTimer <= 0f)
                {
                    gunSide = !gunSide;
                    weapons.Gun(airframe.TransformPoint(new Vector3(1.85f, -0.05f, 1.5f)), AimPoint + airframe.right * 0.35f, overdrive, 0.72f);
                    weapons.Gun(airframe.TransformPoint(new Vector3(-1.85f, -0.05f, 1.5f)), AimPoint - airframe.right * 0.35f, overdrive, 0.72f);
                    if (overdrive)
                    {
                        float s = gunSide ? 3.7f : -3.7f;
                        weapons.Gun(airframe.TransformPoint(new Vector3(s, -0.1f, 0.5f)), AimPoint + airframe.right * (s * 0.45f), true, 0.72f);
                    }
                    if (gunSoundCooldown <= 0f)
                    {
                        Sound(gunTone, overdrive ? 0.14f : 0.10f);
                        gunSoundCooldown = overdrive ? 0.085f : 0.12f;
                    }
                    float rate = (overdrive ? 13.5f : 10.0f) * Mathf.Max(0.1f, Pilot.Stats.GetValue(StatId.AttackSpeed));
                    gunTimer = 1f / rate;
                }

                if (overdrive)
                {
                    railgunTimer -= dt;
                    if (railgunTimer <= 0f)
                    {
                        railgunTimer = 1.15f;
                        Vector3 nose = airframe.TransformPoint(new Vector3(0f, -0.1f, 3.6f));
                        weapons.FireRailgun(nose, AimPoint, 1.35f, true);
                        AddTrauma(0.24f);
                        if (postFx) postFx.Pulse(0.012f, 0.016f, 0.40f);
                        Sound(railgunTone ? railgunTone : launchTone, 0.36f);
                    }
                }

                TickWingDroneWeapons(dt, overdrive);
            }

            CheckStructure(worldDt);
            if (Battle.IsPaused) return;
            weapons.Step(dt, enemyDt);
        }

        private void PoseFlight(float dt)
        {
            Vector2 steer = Pilot.MoveInput;
            float move = Pilot.Stats.GetValue(StatId.MoveSpeed) * 3.9f;
            offset += steer * (dt * move);
            offset.x = Mathf.Clamp(offset.x, -23f, 23f);
            offset.y = Mathf.Clamp(offset.y, -10.5f, 11.5f);

            Quaternion frame = RailCourse.Attitude(distance);
            Vector3 centre = RailCourse.Centre(distance);
            Vector3 player = centre + frame * (Vector3)offset;
            Pilot.transform.SetPositionAndRotation(player, frame);

            float ease = 1f - Mathf.Exp(-9f * dt);
            bank = Mathf.Lerp(bank, -steer.x * 36f, ease);
            rollLeft = Mathf.Max(0f, rollLeft - dt);
            float roll = rollLeft > 0f ? rollSign * 360f * Mathf.SmoothStep(0f, 1f, 1f - rollLeft / 0.56f) : 0f;
            airframe.SetPositionAndRotation(player, frame * Quaternion.Euler(-steer.y * 10f, steer.x * 6f, bank + roll));

            bool overdrive = Pilot.IsUltimateActive;
            if (jetPlumes != null)
            {
                float throttleScale = Throttle > 0.5f ? 1.55f : (Throttle < -0.5f ? 0.38f : 1.0f);
                float flare = throttleScale * (overdrive ? 1.35f : (rollLeft > 0f ? 1.28f : 1.0f));
                float pulse = 1f + Mathf.Sin(Clock * 38f) * 0.06f;
                for (int i = 0; i < jetPlumes.Length; i++)
                {
                    if (!jetPlumes[i]) continue;
                    float side = i == 0 ? -1f : 1f;
                    float len = 3.2f * flare * pulse;
                    jetPlumes[i].localScale = new Vector3(1.05f * (overdrive ? 1.18f : 1f), len, 1f);
                    Vector3 anchor = new Vector3(side * 0.83f, 0f, -2.76f);
                    jetPlumes[i].localPosition = anchor - (jetPlumes[i].localRotation * Vector3.up) * (len * 0.5f);
                }
            }

            if (energyWings != null)
            {
                float wingScale = 1.05f + 0.06f * Mathf.Sin(Clock * 18f);
                for (int i = 0; i < energyWings.Length; i++)
                {
                    if (!energyWings[i]) continue;
                    if (energyWings[i].gameObject.activeSelf != overdrive) energyWings[i].gameObject.SetActive(overdrive);
                    if (!overdrive) continue;
                    float side = i == 0 ? -1f : 1f;
                    energyWings[i].localScale = new Vector3(side * 5.2f * wingScale, 2.8f * wingScale, 1f);
                    if (wingRenderers != null && wingRenderers[i])
                    {
                        _shieldMpb.Clear();
                        _shieldMpb.SetFloat(WingAlphaId, 0.65f);
                        wingRenderers[i].SetPropertyBlock(_shieldMpb);
                    }
                }
            }

            camOffset = Vector2.Lerp(camOffset, offset * 0.70f, 1f - Mathf.Exp(-5.5f * dt));
            Vector3 shakePos = Vector3.zero;
            float shakeRoll = 0f;
            if (trauma > 0.001f)
            {
                float t2 = trauma * trauma;
                shakePos = new Vector3(
                    (Mathf.PerlinNoise(Clock * 31f, 1.3f) - 0.5f) * 2.4f * t2,
                    (Mathf.PerlinNoise(2.7f, Clock * 34f) - 0.5f) * 2.0f * t2,
                    0f);
                shakeRoll = (Mathf.PerlinNoise(Clock * 28f, 9.1f) - 0.5f) * 5.2f * t2;
            }

            float targetFov = 56f + (overdrive ? 7.5f : 0f) + (LightningSelecting ? -4f : 0f) + fovBoost + steer.magnitude * 2.0f;
            flightCamera.fieldOfView = Mathf.Lerp(flightCamera.fieldOfView, targetFov, 1f - Mathf.Exp(-7f * dt));
            flightCamera.transform.SetPositionAndRotation(
                centre + frame * (new Vector3(camOffset.x, camOffset.y + 4.5f, -15.5f) + shakePos),
                frame * Quaternion.Euler(2f, 0f, bank * 0.12f + shakeRoll));

            AimPoint = player + frame * new Vector3(offset.x * 1.5f, offset.y * 1.65f, 110f);
            sky.position = flightCamera.transform.position + Vector3.forward * 1550f;
        }

        private void PoseWingDrones(float dt)
        {
            if (wingDrones == null || wingDrones.Length == 0) return;
            bool overdrive = Pilot && Pilot.IsUltimateActive;
            int activeCount = overdrive ? wingDrones.Length : Mathf.Min(3, wingDrones.Length);
            float follow = dt <= 0f ? 1f : 1f - Mathf.Exp(-10f * dt);

            for (int i = 0; i < wingDrones.Length; i++)
            {
                var d = wingDrones[i];
                if (!d) continue;
                bool active = i < activeCount;
                if (d.gameObject.activeSelf != active) d.gameObject.SetActive(active);
                if (!active) continue;

                Vector3 localSlot;
                if (!overdrive)
                {
                    float[] xs = { -6.0f, 6.0f, 0f };
                    float[] ys = { 1.1f, 1.1f, 3.6f };
                    float[] zs = { 0.8f, 0.8f, 0.2f };
                    int idx = i % 3;
                    float bob = Mathf.Sin(Clock * 4.2f + i * 2.1f) * 0.35f;
                    localSlot = new Vector3(xs[idx], ys[idx] + bob, zs[idx]);
                }
                else
                {
                    float[] xs = { -8.6f, -5.8f, -3.2f, 3.2f, 5.8f, 8.6f };
                    float[] ys = { -0.4f,  2.2f,  4.1f, 4.1f, 2.2f, -0.4f };
                    float[] zs = {  1.6f,  1.2f,  0.8f, 0.8f, 1.2f,  1.6f };
                    int idx = i % 6;
                    float bob = Mathf.Sin(Clock * 7.2f + i * 1.4f) * 0.3f;
                    localSlot = new Vector3(xs[idx], ys[idx] + bob, zs[idx]);
                }

                Vector3 targetPos = Pilot.transform.TransformPoint(localSlot);
                d.position = dt <= 0f ? targetPos : Vector3.Lerp(d.position, targetPos, follow);
                d.rotation = Quaternion.Slerp(d.rotation, airframe.rotation, follow);
            }
        }

        private void TickWingDroneWeapons(float dt, bool overdrive)
        {
            if (wingDrones == null || wingDrones.Length == 0) return;
            droneTimer -= dt;
            if (droneTimer > 0f) return;

            int activeCount = overdrive ? wingDrones.Length : Mathf.Min(3, wingDrones.Length);
            droneTimer = overdrive ? 0.34f : 0.68f;

            for (int i = 0; i < activeCount; i++)
            {
                var d = wingDrones[i];
                if (!d || !d.gameObject.activeSelf) continue;
                RailTarget target = PickDroneTarget(d.position, i);
                if (!target) continue;
                weapons.DroneShot(d.position + d.forward * 1.1f, target.transform.position, overdrive);
                if (overdrive && (i % 3 == 0))
                    weapons.SpawnJaggedArc(d.position + d.forward * 0.8f, target.transform.position, 4, 1.6f, 0.95f, 0.11f, new Color(0.24f, 0.92f, 1f), 0);
            }
        }

        private RailTarget PickDroneTarget(Vector3 from, int offsetIdx)
        {
            RailTarget best = null;
            float bestScore = float.MaxValue;
            int count = Targets.Count;
            for (int n = 0; n < count; n++)
            {
                var t = Targets[(n + offsetIdx) % count];
                if (!t || !t.Alive || !t.Vulnerable) continue;
                Vector3 delta = t.transform.position - from;
                float z = Vector3.Dot(delta, Pilot.transform.forward);
                if (z < 8f || z > 320f) continue;
                float dSq = delta.sqrMagnitude;
                if (dSq < bestScore) { bestScore = dSq; best = t; }
            }
            return best;
        }

        private void UpdateSections()
        {
            foreach (var section in courseSections)
            {
                float ahead = section.position.z - distance;
                bool visible = ahead > -170f && ahead < 1350f;
                if (section.gameObject.activeSelf != visible) section.gameObject.SetActive(visible);
            }
            BridgesPassed = (distance >= 16f * RailCourse.Speed ? 1 : 0)
                          + (distance >= 32f * RailCourse.Speed ? 1 : 0)
                          + (distance >= 49f * RailCourse.Speed ? 1 : 0);
            if (BridgesPassed > prevBridges)
            {
                prevBridges = BridgesPassed;
                fovBoost = Mathf.Max(fovBoost, 8f);
                AddTrauma(0.24f);
                if (postFx) postFx.Pulse(0.008f, 0.018f, 0.20f);
            }
            if (bossHaloRings != null && bossHull && bossHull.gameObject.activeSelf)
            {
                for (int i = 0; i < bossHaloRings.Length; i++)
                {
                    if (!bossHaloRings[i]) continue;
                    float spd = i == 0 ? 18f : -26f;
                    bossHaloRings[i].Rotate(spd * 0.35f * Time.deltaTime, spd * Time.deltaTime, spd * 0.5f * Time.deltaTime, Space.Self);
                }
            }
        }

        private RailTarget AddTarget(GameObject template, RailTargetKind kind, float hp, float radius, Vector3 p)
        {
            GameObject useTemplate = template ? template : enemyTemplate;
            var go = Instantiate(useTemplate, p, Quaternion.identity, world);
            var actor = go.GetComponent<RailTarget>();
            if (!actor) actor = go.AddComponent<RailTarget>();
            actor.Arm(kind, hp, radius);
            go.SetActive(true);
            Targets.Add(actor);
            return actor;
        }

        private void SpawnWave(WaveDef w)
        {
            int sq = encounter;
            switch (w.Formation)
            {
                case RailFormation.VWave:
                    for (int i = 0; i < w.PrimaryCount; i++)
                    {
                        var t = AddTarget(enemyTemplate, RailTargetKind.Interceptor, 150f, 3.6f, Vector3.zero);
                        ConfigureAirTarget(t, sq, i, w.PrimaryCount, RailFormation.VWave, 190f + Mathf.Abs(i - w.PrimaryCount * 0.5f) * 12f, 48f, 1.3f + i * 0.25f);
                    }
                    for (int j = 0; j < w.ExtraCount; j++)
                    {
                        var d = AddTarget(swarmTemplate, RailTargetKind.SwarmDrone, 65f, 2.9f, Vector3.zero);
                        ConfigureAirTarget(d, sq, j, w.ExtraCount, RailFormation.SwarmRibbon, 165f + j * 10f, 56f, 1.6f + j * 0.35f);
                    }
                    break;

                case RailFormation.SwarmRibbon:
                    for (int i = 0; i < w.PrimaryCount; i++)
                    {
                        var d = AddTarget(swarmTemplate, RailTargetKind.SwarmDrone, 65f, 2.9f, Vector3.zero);
                        ConfigureAirTarget(d, sq, i, w.PrimaryCount, RailFormation.SwarmRibbon, 180f + i * 10f, 55f, 1.5f + (i % 4) * 0.45f);
                    }
                    break;

                case RailFormation.PincerCross:
                    for (int i = 0; i < w.PrimaryCount; i++)
                    {
                        bool swarm = i >= 6;
                        bool flankSkimmer = i < 2;
                        var t = AddTarget(swarm ? swarmTemplate : enemyTemplate, swarm ? RailTargetKind.SwarmDrone : RailTargetKind.Interceptor, swarm ? 68f : (flankSkimmer ? 230f : 155f), 3.5f, Vector3.zero);
                        ConfigureAirTarget(t, sq, i, w.PrimaryCount, RailFormation.PincerCross, 180f + (i / 2) * 14f, flankSkimmer ? 115f : 52f, 1.2f + (i % 3) * 0.40f);
                    }
                    break;

                case RailFormation.SpiralDive:
                    for (int i = 0; i < w.PrimaryCount; i++)
                    {
                        var t = AddTarget(enemyTemplate, RailTargetKind.Interceptor, 160f, 3.6f, Vector3.zero);
                        ConfigureAirTarget(t, sq, i, w.PrimaryCount, RailFormation.SpiralDive, 195f + i * 10f, 52f, 1.3f + i * 0.28f);
                    }
                    break;

                case RailFormation.HeavyEscort:
                    for (int g = 0; g < w.PrimaryCount; g++)
                    {
                        var gunship = AddTarget(gunshipTemplate, RailTargetKind.Gunship, 480f, 6.4f, Vector3.zero);
                        ConfigureAirTarget(gunship, sq, g, w.PrimaryCount, RailFormation.HeavyEscort, 210f + g * 18f, 32f, 1.1f + g * 0.6f);
                    }
                    for (int e = 0; e < w.ExtraCount; e++)
                    {
                        var d = AddTarget(e % 2 == 0 ? swarmTemplate : enemyTemplate, e % 2 == 0 ? RailTargetKind.SwarmDrone : RailTargetKind.Interceptor, e % 2 == 0 ? 68f : 145f, 3.3f, Vector3.zero);
                        ConfigureAirTarget(d, sq, e, w.ExtraCount, RailFormation.VWave, 180f + e * 9f, 52f, 1.4f + e * 0.25f);
                    }
                    break;

                case RailFormation.AceSkirmish:
                    for (int a = 0; a < w.PrimaryCount; a++)
                    {
                        var ace = AddTarget(aceTemplate ? aceTemplate : enemyTemplate, RailTargetKind.AceCaptain, 430f, 4.9f, Vector3.zero);
                        ConfigureAirTarget(ace, sq, a, w.PrimaryCount, RailFormation.AceSkirmish, 200f + a * 20f, 36f, 0.9f + a * 0.45f);
                    }
                    for (int e = 0; e < w.ExtraCount; e++)
                    {
                        var d = AddTarget(swarmTemplate, RailTargetKind.SwarmDrone, 72f, 3.0f, Vector3.zero);
                        ConfigureAirTarget(d, sq, e, w.ExtraCount, RailFormation.PincerCross, 175f + e * 11f, 56f, 1.3f + e * 0.3f);
                    }
                    break;

                case RailFormation.DreadnoughtAssault:
                    var carrier = AddTarget(dreadnoughtTemplate ? dreadnoughtTemplate : gunshipTemplate, RailTargetKind.Dreadnought, 1600f, 11.5f, Vector3.zero);
                    ConfigureAirTarget(carrier, sq, 0, 1, RailFormation.DreadnoughtAssault, 230f, 24f, 1.2f);
                    TriggerBanner("WARNING // 空中无畏战舰", "锁定重甲旗舰  /  连锁雷电可贯穿护卫集群!", 2.4f);
                    Sound(alertTone, 0.55f);
                    for (int e = 0; e < w.ExtraCount; e++)
                    {
                        var d = AddTarget(e % 2 == 0 ? swarmTemplate : enemyTemplate, e % 2 == 0 ? RailTargetKind.SwarmDrone : RailTargetKind.Interceptor, 75f, 3.1f, Vector3.zero);
                        ConfigureAirTarget(d, sq, e, w.ExtraCount, RailFormation.SpiralDive, 190f + e * 11f, 52f, 1.3f + e * 0.28f);
                    }
                    break;
            }

            if (w.SpawnTurrets)
            {
                float s = distance + 265f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 pos = RailCourse.Point(s, side * 19.5f, -3.5f);
                    var turret = AddTarget(turretTemplate, RailTargetKind.Turret, 220f, 4.2f, pos);
                    turret.Squadron = sq;
                    turret.NextShot = 1.2f + (side > 0 ? 0.5f : 0f);
                    turret.transform.rotation = Quaternion.LookRotation((Pilot.transform.position - pos).normalized, Vector3.up);
                }
            }
        }

        private void ConfigureAirTarget(RailTarget t, int sq, int slot, int count, RailFormation form, float depth, float speed, float nextShot)
        {
            t.Squadron = sq;
            t.Slot = slot;
            t.SlotCount = Mathf.Max(1, count);
            t.Formation = form;
            t.Depth = depth;
            t.BaseSpeed = speed;
            t.NextShot = nextShot;
            PlaceEnemy(t);
            t.PreviousPosition = t.transform.position;
        }

        private void PlaceEnemy(RailTarget t)
        {
            float half = (t.SlotCount - 1) * 0.5f;
            float lane = t.Slot - half;
            float x, y, roll = 0f;

            switch (t.Formation)
            {
                case RailFormation.SwarmRibbon:
                    float wavePhase = t.Age * 2.0f - t.Slot * 0.55f + t.Squadron * 1.1f;
                    x = Mathf.Sin(wavePhase) * 16.5f;
                    y = 2.5f + Mathf.Cos(wavePhase * 1.2f) * 6.0f;
                    roll = -Mathf.Cos(wavePhase) * 38f;
                    break;

                case RailFormation.PincerCross:
                    float sideSign = (t.Slot % 2 == 0) ? -1f : 1f;
                    float progress = Mathf.Clamp01(1f - t.Depth / 220f);
                    if (t.Slot < 2)
                    {
                        x = sideSign * (19.5f + Mathf.Sin(t.Age * 2.4f) * 2.5f);
                        y = (t.Slot == 0 ? 4.5f : -2.5f) + Mathf.Cos(t.Age * 2f) * 1.5f;
                        roll = sideSign * 56f;
                    }
                    else
                    {
                        x = sideSign * Mathf.Lerp(21f, -13f, progress) + Mathf.Sin(t.Age * 1.6f + t.Slot) * 2.5f;
                        y = ((t.Slot / 2) % 2 == 0 ? 6.5f : -3.5f) + Mathf.Cos(t.Age * 1.4f + t.Slot) * 2.0f;
                        roll = sideSign * 34f;
                    }
                    break;

                case RailFormation.SpiralDive:
                    float theta = t.Age * 2.3f + t.Slot * (Mathf.PI * 2f / Mathf.Max(1, t.SlotCount));
                    float rad = Mathf.Lerp(15f, 7f, Mathf.Clamp01(1f - t.Depth / 250f));
                    x = Mathf.Cos(theta) * rad;
                    y = 1.8f + Mathf.Sin(theta) * rad * 0.52f;
                    roll = Mathf.Sin(theta) * 44f;
                    break;

                case RailFormation.HeavyEscort:
                    x = lane * 14f + Mathf.Sin(t.Age * 0.65f + t.Slot * 2f) * 4.2f;
                    y = 3.8f + Mathf.Cos(t.Age * 0.8f + t.Slot) * 1.8f;
                    roll = Mathf.Sin(t.Age * 0.65f) * 8f;
                    break;

                case RailFormation.DreadnoughtAssault:
                    x = Mathf.Sin(t.Age * 0.45f) * 8.5f;
                    y = 4.6f + Mathf.Cos(t.Age * 0.6f) * 2.2f;
                    roll = Mathf.Sin(t.Age * 0.45f) * 6f;
                    break;

                case RailFormation.AceSkirmish:
                    x = Mathf.Sin(t.Age * 2.1f + t.Slot * 1.7f) * 15f;
                    y = 3.2f + Mathf.Sin(t.Age * 2.8f) * 4.5f;
                    roll = -Mathf.Cos(t.Age * 2.1f + t.Slot * 1.7f) * 50f;
                    break;

                default: // VWave
                    x = lane * 8.2f + Mathf.Sin(t.Age * 0.85f + t.Squadron * 0.9f) * 3.8f;
                    if (t.Depth < 82f) x += (t.Slot % 2 == 0 ? 1f : -1f) * Mathf.Clamp01((82f - t.Depth) / 95f) * 10f;
                    y = (t.Squadron % 3 == 2 ? (t.Slot % 2 == 0 ? 7.5f : -3.2f) : 3.0f) + Mathf.Sin(t.Age * 1.2f + t.Slot) * 2.0f;
                    roll = 16f * Mathf.Sin(t.Age * 1.1f + t.Slot);
                    break;
            }

            float s = distance + t.Depth;
            t.transform.SetPositionAndRotation(
                RailCourse.Point(s, x, y),
                RailCourse.Attitude(s) * Quaternion.Euler(0f, 180f, roll));
        }

        private void TickTargets(float dt, float unscaledDt)
        {
            for (int i = Targets.Count - 1; i >= 0; i--)
            {
                var t = Targets[i];
                if (!t)
                {
                    Locks.Remove(t);
                    Targets.RemoveAt(i);
                    continue;
                }
                if (t.IsDying)
                {
                    t.DeathTimer -= unscaledDt;
                    t.DeathSmokeTick -= unscaledDt;
                    t.DeathVel.y -= 28f * unscaledDt;
                    t.transform.position += t.DeathVel * unscaledDt;
                    t.transform.Rotate(t.DeathSpin * unscaledDt, Space.Self);
                    if (t.DeathSmokeTick <= 0f)
                    {
                        t.DeathSmokeTick = 0.08f;
                        weapons.SpawnSpiralFlame(t.transform.position, t.IsHeavy ? 1.45f : 0.9f);
                    }
                    if (t.DeathTimer <= 0f)
                    {
                        weapons.Explode(t.transform.position, t.Kind == RailTargetKind.Dreadnought ? 3.2f : (t.IsHeavy ? 2.1f : 1.35f), false);
                        AddTrauma(t.IsHeavy ? 0.48f : 0.22f);
                        if (postFx) postFx.Pulse(t.IsHeavy ? 0.014f : 0.006f, 0.012f, t.IsHeavy ? 0.45f : 0.20f);
                        Sound(t.IsHeavy ? (bigBoomTone ? bigBoomTone : impactTone) : impactTone, t.IsHeavy ? 0.56f : 0.32f);
                        Targets.RemoveAt(i);
                        Destroy(t.gameObject);
                    }
                    continue;
                }
                if (!t.Alive)
                {
                    Locks.Remove(t);
                    Targets.RemoveAt(i);
                    Destroy(t.gameObject);
                    continue;
                }

                t.PreviousPosition = t.transform.position;
                t.TickFlash(unscaledDt);

                if (t.Kind == RailTargetKind.Turret)
                {
                    t.Age += dt;
                    Vector3 toPilot = Pilot.transform.position - t.transform.position;
                    float dist = toPilot.magnitude;
                    if (toPilot.sqrMagnitude > 1f)
                        t.transform.rotation = Quaternion.LookRotation(toPilot.normalized, Vector3.up);
                    if (dist > 24f && dist < 270f && t.Age >= t.NextShot)
                    {
                        t.NextShot += 2.3f;
                        FireWarning(t.transform.position, toPilot, 64f);
                    }
                    if (Vector3.Dot(t.transform.position - Pilot.transform.position, Pilot.transform.forward) < -40f)
                    {
                        Locks.Remove(t); Targets.RemoveAt(i); Destroy(t.gameObject);
                    }
                    continue;
                }

                if (!t.IsAirborne) continue;

                float approachRate = t.BaseSpeed;
                if (t.Kind == RailTargetKind.Dreadnought && t.Depth < 115f && t.Depth > 68f && t.Age < 11f)
                    approachRate *= 0.14f;
                else if ((t.Kind == RailTargetKind.Gunship || t.Kind == RailTargetKind.AceCaptain) && t.Depth < 115f && t.Depth > 42f && t.Age < 7.5f)
                    approachRate *= 0.28f;

                t.Depth -= dt * approachRate;
                t.Age += dt;
                PlaceEnemy(t);

                if (t.Depth > 20f && t.Depth < 240f && t.Age >= t.NextShot)
                {
                    Vector3 p = t.transform.position;
                    Vector3 aimDir = (Pilot.transform.position - p).normalized;
                    if (t.Kind == RailTargetKind.Dreadnought)
                    {
                        t.NextShot += 1.95f;
                        FireSpread(p + Vector3.left * 5f, aimDir, 3, 12f, 62f);
                        FireSpread(p + Vector3.right * 5f, aimDir, 3, 12f, 62f);
                    }
                    else if (t.Kind == RailTargetKind.Gunship)
                    {
                        t.NextShot += 2.25f;
                        FireSpread(p, aimDir, 3, 11f, 62f);
                    }
                    else if (t.Kind == RailTargetKind.AceCaptain)
                    {
                        t.NextShot += 2.1f;
                        FireSpread(p, aimDir, 5, 16f, 66f);
                    }
                    else if (t.Kind == RailTargetKind.SwarmDrone)
                    {
                        t.NextShot += 4.6f;
                        FireWarning(p, aimDir, 56f);
                    }
                    else
                    {
                        t.NextShot += 3.2f;
                        FireWarning(p, aimDir, 60f);
                    }
                }

                if (!t.Passed && t.Depth <= 0f)
                {
                    t.Passed = true;
                    Flybys++;
                    if ((t.transform.position - Pilot.transform.position).sqrMagnitude < 460f)
                        fovBoost = Mathf.Max(fovBoost, 5.0f);
                }
                if ((t.transform.position - Pilot.transform.position).sqrMagnitude < (t.IsHeavy ? 28f : 13f) && wallGrace <= 0f)
                {
                    OnPlayerHit(Pilot.transform.position, 85f, ElementType.Physical);
                    wallGrace = 0.65f;
                }
                if (t.Depth < -35f)
                {
                    Locks.Remove(t);
                    Targets.RemoveAt(i);
                    t.gameObject.SetActive(false);
                    Destroy(t.gameObject);
                }
            }

            if (Phase == 3 && core && core.Alive)
                TickBossCombat(dt, unscaledDt);
        }

        private void TickBossCombat(float dt, float unscaledDt)
        {
            if (bossShield && bossShield.gameObject.activeSelf)
            {
                bossShield.Rotate(0f, 24f * unscaledDt, 10f * unscaledDt, Space.Self);
                if (shieldHitPulse > 0f)
                {
                    shieldHitPulse = Mathf.Max(0f, shieldHitPulse - unscaledDt * 4f);
                    if (bossShieldRenderer)
                    {
                        _shieldMpb.Clear();
                        _shieldMpb.SetFloat(ShieldHitId, shieldHitPulse);
                        bossShieldRenderer.SetPropertyBlock(_shieldMpb);
                    }
                }
                bossConduitTick -= unscaledDt;
                if (bossConduitTick <= 0f)
                {
                    bossConduitTick = 0.10f;
                    for (int i = 0; i < Targets.Count; i++)
                    {
                        var node = Targets[i];
                        if (node && node.Alive && node.Kind == RailTargetKind.PowerNode)
                            weapons.SpawnBeam(node.transform.position, core.transform.position, 1.9f, 0.12f, new Color(0.22f, 0.90f, 1f));
                    }
                }
            }

            if ((bossShot -= dt) <= 0f)
            {
                Vector3 origin = core.transform.position;
                Vector3 toPilot = (Pilot.transform.position - origin).normalized;
                bossSpiralAngle += 28f;
                if (livingNodes > 0)
                {
                    FireSpread(origin, toPilot, 3, 13f, 62f);
                    bossShot = 2.0f;
                }
                else
                {
                    FireSpread(origin, toPilot, 5, 20f, 68f);
                    Vector3 spinA = Quaternion.AngleAxis(bossSpiralAngle, toPilot) * Vector3.up * 0.25f;
                    weapons.Threat(origin, (toPilot + spinA).normalized, 64f);
                    weapons.Threat(origin, (toPilot - spinA).normalized, 64f);
                    bossShot = 1.65f;
                }
            }

            bossLaserTimer += dt;
            if (bossLaserTimer >= 5.5f && bossLaserTimer < 7.0f)
            {
                Vector3 targetPt = Pilot.transform.position + Pilot.transform.right * Mathf.Sin(Clock * 2.2f) * 3.5f;
                weapons.SpawnBeam(core.transform.position, targetPt, 0.6f, 0.08f, new Color(1f, 0.16f, 0.10f));
            }
            else if (bossLaserTimer >= 7.0f && bossLaserTimer < 7.75f)
            {
                Vector3 dir = (Pilot.transform.position - core.transform.position).normalized;
                Vector3 end = core.transform.position + dir * 260f;
                weapons.SpawnBeam(core.transform.position, end, 4.8f, 0.09f, new Color(1f, 0.34f, 0.08f));
                weapons.SpawnBeam(core.transform.position, end, 1.6f, 0.08f, Color.white);
                AddTrauma(0.16f);
            }
            else if (bossLaserTimer >= 7.75f)
            {
                bossLaserTimer = 0f;
            }

            if ((bossReinforceTimer -= dt) <= 0f && Targets.Count < 12)
            {
                bossReinforceTimer = 6.5f;
                for (int i = 0; i < 4; i++)
                {
                    var d = AddTarget(swarmTemplate, RailTargetKind.SwarmDrone, 55f, 2.9f, Vector3.zero);
                    ConfigureAirTarget(d, 99, i, 4, RailFormation.SwarmRibbon, 190f + i * 11f, 50f, 1.5f + i * 0.35f);
                }
            }
        }

        private void FireWarning(Vector3 p, Vector3 dir, float speed = 60f)
        {
            weapons.Threat(p, dir, speed);
            if (radio && !radio.isPlaying) Sound(alertTone, 0.20f);
        }

        private void FireSpread(Vector3 p, Vector3 centerDir, int count, float spreadDeg, float speed)
        {
            if (count <= 1) { FireWarning(p, centerDir, speed); return; }
            for (int i = 0; i < count; i++)
            {
                float u = (float)i / (count - 1) - 0.5f;
                Vector3 dir = Quaternion.AngleAxis(u * spreadDeg * 2f, Vector3.up) * centerDir;
                weapons.Threat(p, dir, speed);
            }
            if (radio && !radio.isPlaying) Sound(alertTone, 0.24f);
        }

        private void TickLocks(float dt)
        {
            Vector3 aim = flightCamera.WorldToViewportPoint(AimPoint);
            int cap = MaxLocks;
            float dwellNeeded = Pilot.IsUltimateActive ? 0.055f : 0.105f;

            foreach (var t in Targets)
            {
                if (!t || !t.Alive || !t.Vulnerable || Locks.Count >= cap || Locks.Contains(t)) continue;
                Vector3 v = flightCamera.WorldToViewportPoint(t.transform.position);
                float dx = (v.x - aim.x) * flightCamera.aspect, dy = v.y - aim.y;
                if (v.z < 6f || v.z > 460f || dx * dx + dy * dy > LockRadius * LockRadius ||
                    Physics.Linecast(flightCamera.transform.position, t.transform.position, RailCourse.StructureMask))
                {
                    t.Dwell = 0f;
                    continue;
                }
                t.Dwell += dt;
                if (t.Dwell >= dwellNeeded)
                {
                    Locks.Add(t);
                    PeakLocks = Mathf.Max(PeakLocks, Locks.Count);
                    SoundPitch(lockTone, 0.40f, 1f + (Locks.Count - 1) * 0.08f);
                }
            }
        }

        private void CheckStructure(float dt)
        {
            wallGrace -= dt;
            Vector3 delta = Pilot.transform.position - PreviousPilotPosition;
            if (wallGrace > 0f || delta.sqrMagnitude < 0.00001f) return;
            if (Physics.SphereCast(PreviousPilotPosition, 0.85f, delta.normalized, out _, delta.magnitude, RailCourse.StructureMask) ||
                Physics.CheckSphere(Pilot.transform.position, 0.85f, RailCourse.StructureMask))
            {
                OnPlayerHit(Pilot.transform.position + Pilot.transform.forward * 2f, 180f, ElementType.Physical);
                weapons.Burst(Pilot.transform.position + Pilot.transform.forward * 2f, 18);
                wallGrace = 1.1f;
            }
        }

        public void OnPlayerHit(Vector3 pos, float damage, ElementType element)
        {
            if (Pilot.IsInvincible || hitGrace > 0f) return;
            hitGrace = 0.35f;
            Pilot.TakeDamage(damage, element, null);
            DamageFlash = 0.82f;
            AddTrauma(0.52f);
            if (postFx) postFx.Pulse(0.018f, 0.014f, 0.35f);
            weapons.Burst(pos, 10, new Color(1f, 0.25f, 0.1f), 0.65f);
            Sound(impactTone, 0.42f);
        }

        private void SpawnBoss()
        {
            float s = RailCourse.BossDistance + 150f;
            bossHull.SetPositionAndRotation(RailCourse.Point(s, 0f, 0f), RailCourse.Attitude(s));
            bossHull.gameObject.SetActive(true);
            livingNodes = 4;
            Vector3[] nodeOffsets =
            {
                new Vector3(-19f,  6.5f, -6f),
                new Vector3( 19f,  6.5f, -6f),
                new Vector3(-16f, -9.5f, -7f),
                new Vector3( 16f, -9.5f, -7f)
            };
            for (int i = 0; i < nodeOffsets.Length; i++)
                AddTarget(nodeTemplate, RailTargetKind.PowerNode, 540f, 4.9f, bossHull.TransformPoint(nodeOffsets[i]));
            core = AddTarget(coreTemplate, RailTargetKind.Core, 3500f, 7.8f, bossHull.TransformPoint(new Vector3(0f, -1f, -9f)));
            core.Vulnerable = false;
            if (bossShield)
            {
                bossShield.position = core.transform.position;
                bossShield.gameObject.SetActive(true);
            }
            bossShot = 1.8f;
            bossLaserTimer = 2.0f;
            bossReinforceTimer = 4.0f;
        }

        private void RegisterCombo(int delta)
        {
            Combo += delta;
            if (Combo > MaxCombo) MaxCombo = Combo;
            ComboTimer = 4.5f;
        }

        public void Hit(RailTarget target, float coefficient, bool isMissile = false, bool isOverdrive = false)
        {
            if (!target || !target.Alive) return;
            if (!target.Vulnerable)
            {
                if (target.Kind == RailTargetKind.Core) shieldHitPulse = 1f;
                return;
            }
            float armor = target.Kind == RailTargetKind.SwarmDrone ? 2f :
                          target.Kind == RailTargetKind.Interceptor ? 5f :
                          target.IsHeavy ? 14f : 8f;
            float damage = target.Hit(Battle.RailDamage(coefficient, armor));
            if (damage <= 0f) return;

            bool dead = target.Health <= 0f;
            Battle.RecordRailHit(damage, dead);
            HitMarkerTimer = dead ? 0.22f : 0.10f;
            HitMarkerKill = dead;

            if (!dead) return;

            Locks.Remove(target);
            LightningPicks.Remove(target);
            RegisterCombo(1);

            bool doSpiral = target.IsAirborne && (target.IsHeavy || (target.Kind == RailTargetKind.Interceptor && (Combo % 5 == 0 || Combo % 5 == 2)));
            if (doSpiral)
            {
                target.IsDying = true;
                target.DeathTimer = target.Kind == RailTargetKind.Dreadnought ? 0.60f : (target.IsHeavy ? 0.45f : 0.36f);
                target.DeathSmokeTick = 0f;
                float spinDir = (Combo % 2 == 0) ? 1f : -1f;
                target.DeathVel = new Vector3(spinDir * Random.Range(14f, 24f), Random.Range(-10f, 7f), -Random.Range(16f, 34f));
                target.DeathSpin = new Vector3(Random.Range(180f, 300f), Random.Range(-150f, 150f), spinDir * Random.Range(360f, 580f));
            }
            else
            {
                target.gameObject.SetActive(false);
            }

            float bonusUlt = (target.IsHeavy ? 12f : 2.8f) + Mathf.Min(Combo, 20) * 0.22f;
            Pilot.AddUltimateCharge(bonusUlt);

            if (target.Kind == RailTargetKind.Dreadnought)
            {
                WhiteFlash = Mathf.Max(WhiteFlash, 0.48f);
                if (postFx) postFx.Pulse(0.020f, 0.022f, 0.72f);
                TriggerBanner("DREADNOUGHT DOWN!", "空中无畏战舰击沉  /  终极能量大幅充能!", 2.0f);
                Pilot.AddUltimateCharge(35f);
            }

            if (target.IsHeavy)
            {
                AddTrauma(target.IsBossPart || target.Kind == RailTargetKind.Dreadnought ? 0.72f : 0.48f);
                hitstopLeft = Mathf.Max(hitstopLeft, target.IsBossPart || target.Kind == RailTargetKind.Dreadnought ? 0.055f : 0.032f);
                if (postFx) postFx.Pulse(0.016f, 0.016f, 0.55f);
                Sound(bigBoomTone ? bigBoomTone : impactTone, 0.58f);
            }
            else
            {
                AddTrauma(isMissile ? 0.22f : 0.13f);
                Sound(impactTone, 0.34f);
            }

            if (target.Kind == RailTargetKind.PowerNode && --livingNodes <= 0)
            {
                if (bossShield) bossShield.gameObject.SetActive(false);
                core.Vulnerable = true;
                segmentName = "04  /  核心暴露";
                WhiteFlash = 0.72f;
                AddTrauma(0.88f);
                hitstopLeft = 0.065f;
                weapons.SpawnShockwave(core.transform.position, 4f, 60f, 0.75f, new Color(0.18f, 0.95f, 1f));
                weapons.SpawnFlare(core.transform.position, 64f, 16f, 0.48f, new Color(0.28f, 0.96f, 1f));
                weapons.Explode(core.transform.position, 2.4f, true);
                Sound(shieldBreakTone ? shieldBreakTone : lockTone, 0.76f);
                TriggerBanner("SHIELD SHATTERED // 核心暴露", "全力集火要塞反应炉核心!", 2.5f);
            }

            if (target.Kind == RailTargetKind.Core)
            {
                coreDying = true;
                coreDeathTimer = 1.55f;
                coreBlastTick = 0f;
                WhiteFlash = 0.85f;
                AddTrauma(1.0f);
                TriggerBanner("TARGET DESTROYED // 云海要塞崩塌", "核心反应炉连锁引爆!", 2.6f);
            }
        }

        private void Sound(AudioClip clip, float volume)
        {
            SoundPitch(clip, volume, 1f);
        }

        private void SoundPitch(AudioClip clip, float volume, float pitch)
        {
            if (!radio || !clip) return;
            float now = Time.realtimeSinceStartup;
            if (clip == gunTone)
            {
                if (now - gunSoundRealTime < 0.075f) return;
                gunSoundRealTime = now;
            }
            else if (clip == impactTone)
            {
                if (now - impactSoundRealTime < 0.055f) return;
                impactSoundRealTime = now;
            }
            else if (clip == lockTone)
            {
                if (now - lockSoundRealTime < 0.045f) return;
                lockSoundRealTime = now;
            }
            radio.pitch = pitch;
            radio.PlayOneShot(clip, volume);
            SoundPlayed?.Invoke(clip, volume);
        }
    }
}
