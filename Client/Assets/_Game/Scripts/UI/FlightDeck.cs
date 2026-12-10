using Leidian.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace Leidian.UI
{
    public sealed class FlightDeck : MonoBehaviour
    {
        public BattleController battle;
        public RectTransform safeArea;
        public GameObject briefing, instruments;
        public Text heading, instruction, launchLabel, wave;
        public Button launch, pause;

        // 4 Clean Skill Buttons & Throttle Control
        public Button lightningButton;
        public Button throttleButton;
        public Text throttleReadout;
        public Text lightningReadout;
        public Image lightningCdMask;
        public Text lockReadout;
        public Text dodgeReadout;
        public Text ultButtonLabel;

        // Lightning Pick Order Badges (⚡1, ⚡2, ⚡3, ⚡4)
        public Text[] lightningBadges;

        // Clean Telemetry
        public GameObject comboRoot;
        public Text comboCount, comboRank;
        public Slider comboBar;
        public GameObject bannerRoot;
        public Text bannerTitle, bannerSub;
        public GameObject bossRoot;
        public Text bossLabel;
        public Slider bossBar;

        private int _lastWave = -1;
        private int _lastMode = -1;
        private int _lastCombo = -1;
        private Rect _lastSafeArea;

        private void Awake()
        {
            launch.onClick.AddListener(PrimaryAction);
            pause.onClick.AddListener(() => battle.SetPaused(true));
            if (lightningButton)
            {
                lightningButton.onClick.AddListener(() =>
                {
                    if (battle && battle.rail) battle.rail.BeginOrFireLightning();
                });
            }
            if (throttleButton)
            {
                throttleButton.onClick.AddListener(() =>
                {
                    if (battle && battle.rail) battle.rail.CycleThrottle();
                });
            }
        }

        public void PrimaryAction()
        {
            switch (battle.CurrentState)
            {
                case BattleState.Ready: battle.LaunchStage(); break;
                case BattleState.Defeat:
                case BattleState.Victory: battle.RestartStage(); break;
                default: battle.SetPaused(false); break;
            }
        }

        private void Update()
        {
            Rect safe = Screen.safeArea;
            if (safe != _lastSafeArea && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 size = new Vector2(Screen.width, Screen.height);
                safeArea.anchorMin = safe.min / size;
                safeArea.anchorMax = safe.max / size;
                _lastSafeArea = safe;
            }
            BattleState state = battle.CurrentState;
            bool flying = state == BattleState.Fighting || state == BattleState.BossFight;
            if (Input.GetKeyDown(KeyCode.Escape) && flying) battle.SetPaused(!battle.IsPaused);
            bool showInstruments = flying && !battle.IsPaused;
            if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) && !showInstruments)
                PrimaryAction();
            int mode = flying && battle.IsPaused ? 5 : (int)state;
            if (mode != _lastMode)
            {
                _lastMode = mode;
                instruments.SetActive(showInstruments);
                briefing.SetActive(!showInstruments);
                heading.text = mode == 5 ? "飞行暂停" : state == BattleState.Defeat ? "机体失联" :
                    state == BattleState.Victory ? "要塞已击溃" : "云海要塞";
                launchLabel.text = mode == 5 ? "继续飞行" : state == BattleState.Ready ? "进入战斗" : "再次出击";
                if (state == BattleState.Victory || state == BattleState.Defeat)
                {
                    int maxCombo = battle.rail ? battle.rail.MaxCombo : 0;
                    instruction.text = string.Format("击破 {0}   /   最大连击 {1}   /   {2:0} 秒",
                        battle.LastSummary.KillCount, maxCombo, battle.LastSummary.DurationSec);
                }
                else
                {
                    instruction.text = Application.isMobilePlatform
                        ? "左手摇杆驾驶  /  点选4敌放「连锁雷电」  /  按住「导弹」齐射  /  「桶滚」弹反  /  「苍穹雷暴」"
                        : "WASD/摇杆驾驶  /  E或直接点4怪放连锁雷电  /  X按住导弹齐射  /  空格桶滚  /  Q终极过载";
                }
            }

            if (battle.rail && showInstruments)
            {
                var rail = battle.rail;
                wave.text = rail.SegmentName;

                // Throttle readout
                if (throttleReadout)
                {
                    throttleReadout.text = rail.Throttle > 0.5f ? "加力 ▲" : (rail.Throttle < -0.5f ? "减速 ▼" : "巡航");
                }

                // Skill 1: Chain Lightning readout & cooldown overlay
                if (lightningButton)
                    lightningButton.interactable = rail.LightningSelecting || rail.LightningReady;
                if (lightningCdMask)
                {
                    lightningCdMask.fillAmount = rail.LightningCooldownRatio;
                    lightningCdMask.enabled = rail.LightningCooldown > 0.02f;
                }
                if (lightningReadout)
                {
                    if (rail.LightningSelecting)
                        lightningReadout.text = string.Format("雷电 {0}/4", rail.LightningPicks.Count);
                    else if (rail.LightningCooldown > 0.05f)
                        lightningReadout.text = string.Format("{0:0.0}s", rail.LightningCooldown);
                    else
                        lightningReadout.text = "连锁雷电\n[E]";
                }

                // Skill 2: Missile Lock-On
                if (lockReadout)
                {
                    lockReadout.text = rail.Scanning
                        ? string.Format("锁定 {0}/{1}", rail.Locks.Count, rail.MaxLocks)
                        : "导弹齐射\n[X]";
                }

                // Skill 3: Barrel Roll charges
                if (dodgeReadout && rail.Pilot)
                {
                    dodgeReadout.text = string.Format("桶滚 x{0}\n[空格]", rail.Pilot.DodgeCharges);
                }

                // Skill 4: Overdrive Ultimate
                if (ultButtonLabel && rail.Pilot)
                {
                    ultButtonLabel.text = rail.Pilot.IsUltimateActive
                        ? string.Format("过载 {0:0}s", Mathf.Ceil(rail.Pilot.UltimateRemainingSec))
                        : rail.Pilot.UltimateGauge >= 100f
                            ? "苍穹雷暴\n[Q]就绪"
                            : string.Format("终极 {0:0}%", rail.Pilot.UltimateGauge);
                }

                // Numbered Lightning Target Badges (⚡1, ⚡2, ⚡3, ⚡4) on screen
                if (lightningBadges != null && rail.flightCamera)
                {
                    Camera cam = rail.flightCamera;
                    Rect sr = safeArea.rect;
                    Rect sa = Screen.safeArea;
                    float sw = Mathf.Max(1f, Screen.width), sh = Mathf.Max(1f, Screen.height);
                    for (int i = 0; i < lightningBadges.Length; i++)
                    {
                        var badge = lightningBadges[i];
                        if (!badge) continue;
                        if (!rail.LightningSelecting || i >= rail.LightningPicks.Count || !rail.LightningPicks[i] || !rail.LightningPicks[i].Alive)
                        {
                            if (badge.gameObject.activeSelf) badge.gameObject.SetActive(false);
                            continue;
                        }
                        Vector3 vp = cam.WorldToViewportPoint(rail.LightningPicks[i].transform.position);
                        if (vp.z <= cam.nearClipPlane) { badge.gameObject.SetActive(false); continue; }
                        if (!badge.gameObject.activeSelf) badge.gameObject.SetActive(true);
                        badge.text = "⚡" + (i + 1);
                        badge.rectTransform.anchoredPosition = new Vector2(
                            sr.xMin + sr.width * (vp.x * sw - sa.xMin) / Mathf.Max(1f, sa.width),
                            sr.yMin + sr.height * (vp.y * sh - sa.yMin) / Mathf.Max(1f, sa.height) + 34f);
                    }
                }

                // Clean Combo & Ace Rank
                if (comboRoot)
                {
                    bool showCombo = rail.Combo > 0;
                    if (comboRoot.activeSelf != showCombo) comboRoot.SetActive(showCombo);
                    if (showCombo)
                    {
                        if (rail.Combo != _lastCombo)
                        {
                            _lastCombo = rail.Combo;
                            if (comboCount) comboCount.text = string.Format("{0} HIT", rail.Combo);
                            if (comboRank)
                            {
                                comboRank.text = rail.AceRank;
                                comboRank.color = rail.Combo >= 20 ? new Color(1f, 0.35f, 0.18f) :
                                                  rail.Combo >= 10 ? new Color(1f, 0.84f, 0.25f) :
                                                  new Color(0.45f, 0.96f, 1f);
                            }
                        }
                        if (comboBar) comboBar.value = Mathf.Clamp01(rail.ComboTimer / 4.5f);
                    }
                    else _lastCombo = 0;
                }

                // Clean Tactical Banner
                if (bannerRoot)
                {
                    bool showBanner = rail.BannerTimer > 0f && !string.IsNullOrEmpty(rail.BannerTitle);
                    if (bannerRoot.activeSelf != showBanner) bannerRoot.SetActive(showBanner);
                    if (showBanner)
                    {
                        if (bannerTitle) bannerTitle.text = rail.BannerTitle;
                        if (bannerSub) bannerSub.text = rail.BannerSub;
                    }
                }

                // Top-Center Citadel Boss Bar
                if (bossRoot)
                {
                    bool showBoss = rail.Phase == 3 && rail.Core != null && rail.Core.Alive;
                    if (bossRoot.activeSelf != showBoss) bossRoot.SetActive(showBoss);
                    if (showBoss)
                    {
                        if (bossLabel)
                        {
                            bossLabel.text = rail.LivingNodes > 0
                                ? string.Format("云海要塞  //  供能节点剩余 {0}/4", rail.LivingNodes)
                                : "云海要塞  //  核心暴露 · 集火摧毁";
                        }
                        if (bossBar)
                        {
                            bossBar.value = rail.LivingNodes > 0
                                ? rail.LivingNodes / 4f
                                : Mathf.Clamp01(rail.Core.Health / Mathf.Max(1f, rail.Core.MaxHealth));
                        }
                    }
                }
            }
            else if (battle.CurrentWave != _lastWave || (state == BattleState.BossFight && wave.text != "要塞守卫"))
            {
                _lastWave = battle.CurrentWave;
                wave.text = state == BattleState.BossFight ? "要塞守卫" : string.Format("波次   {0:00}  /  {1:00}", _lastWave, battle.TotalWaves);
            }
        }
    }
}
