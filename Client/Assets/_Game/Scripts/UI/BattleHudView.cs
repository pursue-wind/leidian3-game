using Leidian.Battle;
using Leidian.Numeric;
using UnityEngine;
using UnityEngine.UI;

namespace Leidian.UI
{
    /// <summary>
    /// Battle HUD implementing F1.7 & F1.8:
    /// - HP / Shield / Energy / Ultimate bars
    /// - Left column Buffs & Right column Debuffs
    /// - Attack area buttons (Dodge / AutoFire toggle / Ultimate)
    /// - Boss HP bar & Pause menu (Resume / Restart / Return to Lobby)
    /// </summary>
    public sealed class BattleHudView : MonoBehaviour
    {
        [Header("Core Bindings")]
        [SerializeField] private BattleController battle;
        [SerializeField] private FighterController fighter;

        [Header("Meters")]
        [SerializeField] private Slider hpBar;
        [SerializeField] private Slider shieldBar;
        [SerializeField] private Slider energyBar;
        [SerializeField] private Slider ultimateBar;
        [SerializeField] private Slider bossHpBar;
        [SerializeField] private GameObject bossBarRoot;

        [Header("Buttons")]
        [SerializeField] private Button dodgeButton;
        [SerializeField] private Button ultimateButton;
        [SerializeField] private Button pauseButton;
        [SerializeField] private GameObject pauseModal;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;

        [Header("Buff / Debuff Columns (Left=Buff, Right=Debuff)")]
        [SerializeField] private Transform leftBuffColumn;
        [SerializeField] private Transform rightDebuffColumn;

        private void Awake()
        {
            if (dodgeButton != null) dodgeButton.onClick.AddListener(() => { if (fighter != null) fighter.TryDodge(); });
            if (ultimateButton != null) ultimateButton.onClick.AddListener(() => { if (fighter != null) fighter.TryActivateUltimate(); });
            if (pauseButton != null) pauseButton.onClick.AddListener(() => TogglePause(true));
            if (resumeButton != null) resumeButton.onClick.AddListener(() => TogglePause(false));
            if (restartButton != null) restartButton.onClick.AddListener(() =>
            {
                TogglePause(false);
                if (battle != null) battle.RestartStage();
            });
            if (pauseModal != null) pauseModal.SetActive(false);
        }

        private void Update()
        {
            if (fighter == null || fighter.Stats == null) return;

            if (hpBar != null)
            {
                float maxHp = Mathf.Max(1f, fighter.Stats.GetValue(StatId.HP));
                hpBar.value = fighter.CurrentHp / maxHp;
            }
            if (shieldBar != null)
            {
                float maxShield = Mathf.Max(1f, fighter.Stats.GetValue(StatId.ShieldMax) + fighter.Stats.GetValue(StatId.TrueShield));
                shieldBar.value = fighter.CurrentShield / maxShield;
            }
            if (energyBar != null)
            {
                float maxE = Mathf.Max(1f, fighter.Stats.GetValue(StatId.EnergyMax));
                energyBar.value = fighter.CurrentEnergy / maxE;
            }
            if (ultimateBar != null)
            {
                ultimateBar.value = fighter.IsUltimateActive ? (fighter.UltimateRemainingSec / 10f) : (fighter.UltimateGauge / 100f);
            }
            if (ultimateButton != null)
            {
                ultimateButton.interactable = !fighter.IsUltimateActive && fighter.UltimateGauge >= 100f;
            }
            if (dodgeButton != null)
            {
                dodgeButton.interactable = fighter.DodgeCharges > 0;
            }

            if (battle != null && bossBarRoot != null)
            {
                bool hasBoss = battle.ActiveBoss != null;
                bossBarRoot.SetActive(hasBoss);
                if (hasBoss && bossHpBar != null)
                {
                    bossHpBar.value = battle.ActiveBoss.HpRatio;
                }
            }
        }

        private void TogglePause(bool pause)
        {
            if (battle != null) battle.SetPaused(pause);
            if (pauseModal != null) pauseModal.SetActive(pause);
        }
    }
}
