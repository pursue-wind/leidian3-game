using System;
using Leidian.Config;
using Leidian.Core;
using Leidian.Effects;
using Leidian.Meta;
using Leidian.Numeric;
using UnityEngine;

namespace Leidian.Battle
{
    public enum ControlMode
    {
        FloatingJoystick = 0, // Default (Q13)
        FourWayDpad = 1
    }

    public enum WeaponArchetype
    {
        Gatling = 0, // High fire rate, low dmg
        RailEm = 1,  // Medium fire rate, medium dmg
        Rocket = 2   // Low fire rate, high dmg
    }

    /// <summary>
    /// Player fighter controller covering F1.2-F1.6, Q6, Q7, Q11-Q13, and F5.4 TimeRewind sampling.
    /// </summary>
    public sealed class FighterController : MonoBehaviour
    {
        [Header("Controls")]
        public ControlMode controlMode = ControlMode.FloatingJoystick;
        public bool autoFire = true;
        public WeaponArchetype weaponArchetype = WeaponArchetype.RailEm;
        public ElementType weaponElement = ElementType.Lightning;
        public float hitRadius = 0.35f;

        [Header("Drones (3 Main + 3 Reserve)")]
        [SerializeField] private Transform[] droneAnchors;
        [SerializeField] private float droneOrbitRadius = 1.45f;
        [SerializeField] private float droneOrbitSpeedDeg = 90f;
        [SerializeField] private float droneEnergyCostPerShot = 4f;

        public StatSheet Stats { get; private set; }
        public StatusContainer Statuses { get; private set; }
        public EquipmentLoadout Loadout { get; private set; }
        public TimeRewindBuffer RewindBuffer { get; private set; }

        public float CurrentHp { get; private set; }
        public float CurrentShield { get; private set; }
        public float CurrentEnergy { get; private set; }
        public float UltimateGauge { get; private set; } // 0..100
        public bool IsUltimateActive { get; private set; }
        public float UltimateRemainingSec { get; private set; }

        public int DodgeCharges { get; private set; }
        public float DodgeRechargeTimer { get; private set; }
        public bool IsInvincible { get { return _invincibleRemaining > 0f; } }

        public event Action OnDied;
        public event Action OnDodge;
        public Vector2 MoveInput { get { return _moveInput; } }
        public event Action OnUltimateActivated;
        public event Action<float, bool> OnDamaged;

        private GlobalConfig _cfg = GlobalConfig.Default;
        private Vector2 _moveInput;
        private bool _manualFireHeld;
        private float _fireCooldown;
        private float _droneFireCooldown;
        private float _droneOrbitAngle;
        private float _invincibleRemaining;
        private float _dodgeDashRemaining;
        private Vector2 _dodgeDir;
        private float _battleElapsed;
        private bool _hasTimeRewindPower;

        public void Initialize(StatSheet stats, EquipmentLoadout loadout, bool hasTimeRewind = false)
        {
            if (IsUltimateActive && Stats != null) Stats.RemoveUltimateBuff();
            _moveInput = Vector2.zero;
            _manualFireHeld = false;
            Stats = stats ?? new StatSheet();
            Loadout = loadout ?? new EquipmentLoadout();
            Statuses = new StatusContainer();
            RewindBuffer = new TimeRewindBuffer(_cfg.timeRewindMaxSec, _cfg.timeRewindSnapshotIntervalSec);
            _hasTimeRewindPower = hasTimeRewind;

            CurrentHp = Stats.GetValue(StatId.HP);
            CurrentShield = Stats.GetValue(StatId.ShieldMax) + Stats.GetValue(StatId.TrueShield);
            CurrentEnergy = Stats.GetValue(StatId.EnergyMax);
            UltimateGauge = 0f;
            IsUltimateActive = false;
            UltimateRemainingSec = 0f;
            DodgeCharges = _cfg.dodgeMaxCharges;
            DodgeRechargeTimer = 0f;
            _invincibleRemaining = 0f;
            _dodgeDashRemaining = 0f;
            _battleElapsed = 0f;
        }

        public void SetMoveInput(Vector2 dir)
        {
            _moveInput = dir.sqrMagnitude > 1f ? dir.normalized : dir;
        }

        public void SetManualFireHeld(bool held)
        {
            _manualFireHeld = held;
        }

        public bool TryDodge()
        {
            if (DodgeCharges <= 0 || _dodgeDashRemaining > 0f) return false;
            DodgeCharges--;
            _dodgeDir = _moveInput.sqrMagnitude > 0.01f ? _moveInput.normalized : Vector2.up;
            _dodgeDashRemaining = 0.22f;
            _invincibleRemaining = Mathf.Max(_invincibleRemaining, _cfg.dodgeInvincibleSec);
            if (OnDodge != null) OnDodge();
            return true;
        }

        public bool TryActivateUltimate()
        {
            if (IsUltimateActive || UltimateGauge < 100f) return false;
            UltimateGauge = 0f;
            IsUltimateActive = true;
            UltimateRemainingSec = _cfg.ultimateDurationSec;
            Stats.ApplyUltimateBuff(_cfg.ultimateAllStatBonus);
            if (OnUltimateActivated != null) OnUltimateActivated();
            return true;
        }

        public void AddUltimateCharge(float amount)
        {
            if (IsUltimateActive) return;
            UltimateGauge = Mathf.Clamp(UltimateGauge + amount, 0f, 100f);
        }

        public void TickFlightSystems(float dt, EffectRuntime effects)
        {
            if (Stats == null) return;
            _battleElapsed += dt;

            // 1. Timers: invincibility, dodge recharge, ultimate duration & gauge
            if (_invincibleRemaining > 0f) _invincibleRemaining -= dt;

            if (DodgeCharges < _cfg.dodgeMaxCharges)
            {
                float cdr = Mathf.Clamp(Stats.GetValue(StatId.Cooldown), 0f, 0.6f);
                float cd = _cfg.dodgeCooldownSec * (1f - cdr);
                DodgeRechargeTimer += dt;
                if (DodgeRechargeTimer >= cd)
                {
                    DodgeRechargeTimer -= cd;
                    DodgeCharges++;
                }
            }

            if (IsUltimateActive)
            {
                UltimateRemainingSec -= dt;
                if (UltimateRemainingSec <= 0f)
                {
                    IsUltimateActive = false;
                    Stats.RemoveUltimateBuff();
                }
            }
            else
            {
                float ultPerSec = (100f / _cfg.ultimateChargeSec) * Mathf.Max(0.1f, Stats.GetValue(StatId.UltRegen));
                UltimateGauge = Mathf.Min(100f, UltimateGauge + ultPerSec * dt);
            }

            // 2. Energy regen & status DOT
            float maxEnergy = Stats.GetValue(StatId.EnergyMax);
            CurrentEnergy = Mathf.Min(maxEnergy, CurrentEnergy + Stats.GetValue(StatId.EnergyRegen) * dt);
            float dot = Statuses.Tick(dt);
            if (dot > 0f) TakeDamage(dot, ElementType.Fire, effects);
        }

        public void TickRailSystems(float dt, EffectRuntime effects)
        {
            TickFlightSystems(dt,effects);
            _dodgeDashRemaining = Mathf.Max(0,_dodgeDashRemaining-dt);
        }

        public void Tick(float dt, BattleCameraRig cameraRig, BulletManager bullets, EffectRuntime effects)
        {
            if (Stats == null) return;
            TickFlightSystems(dt,effects);

            // 3. Movement (F1.2)
            Vector2 velocity;
            if (_dodgeDashRemaining > 0f)
            {
                _dodgeDashRemaining -= dt;
                velocity = _dodgeDir * (Stats.GetValue(StatId.MoveSpeed) * _cfg.dodgeSpeedMultiplier);
            }
            else
            {
                velocity = _moveInput * Stats.GetValue(StatId.MoveSpeed);
            }

            Vector3 nextPos = transform.position + new Vector3(velocity.x, velocity.y, 0f) * dt;
            transform.position = cameraRig != null ? cameraRig.ClampToPlayfield(nextPos) : nextPos;

            // 4. Primary Weapon Fire (F1.3)
            _fireCooldown -= dt;
            if ((autoFire || _manualFireHeld) && _fireCooldown <= 0f && bullets != null)
            {
                FirePrimaryWeapon(bullets);
            }

            // 5. Drones Orbit & Fire (F1.4 / Q11: 3 main + 3 reserve in ultimate)
            TickDrones(dt, bullets);

            // 6. Snapshot for TimeRewind (F5.4)
            RewindBuffer.RecordIfDue(new FighterSnapshot
            {
                TimeSec = _battleElapsed,
                PosX = transform.position.x,
                PosY = transform.position.y,
                CurrentHp = CurrentHp,
                CurrentShield = CurrentShield
            });
        }

        public void TakeDamage(float rawDamage, ElementType element, EffectRuntime effects)
        {
            if (IsInvincible || CurrentHp <= 0f) return;

            float dmg = Mathf.Max(0f, rawDamage);
            if (CurrentShield > 0f)
            {
                float absorbed = Mathf.Min(CurrentShield, dmg);
                CurrentShield -= absorbed;
                dmg -= absorbed;
                if (CurrentShield <= 0f && effects != null)
                {
                    EffectEvent sb = new EffectEvent
                    {
                        Trigger = TriggerType.OnShieldBreak,
                        Value = Stats.GetValue(StatId.TrueShield)
                    };
                    effects.Dispatch(ref sb);
                }
            }

            if (dmg > 0f)
            {
                CurrentHp -= dmg;
                if (OnDamaged != null) OnDamaged(dmg, false);
            }

            if (CurrentHp <= 0f)
            {
                // Black Hole power "时空回溯" (F5.4)
                if (_hasTimeRewindPower && CurrentEnergy > 0f)
                {
                    float ratio = CurrentEnergy / Mathf.Max(1f, Stats.GetValue(StatId.EnergyMax));
                    FighterSnapshot snap;
                    float rewoundSec;
                    if (RewindBuffer.TryRewind(_battleElapsed, ratio, out snap, out rewoundSec))
                    {
                        CurrentEnergy = 0f;
                        transform.position = new Vector3(snap.PosX, snap.PosY, 0f);
                        CurrentHp = Mathf.Max(1f, snap.CurrentHp);
                        CurrentShield = snap.CurrentShield;
                        _invincibleRemaining = 0.5f;
                        return;
                    }
                }

                CurrentHp = 0f;
                if (OnDied != null) OnDied();
            }
        }

        public void ReviveFull()
        {
            CurrentHp = Stats.GetValue(StatId.HP);
            CurrentShield = Stats.GetValue(StatId.ShieldMax) + Stats.GetValue(StatId.TrueShield);
            _invincibleRemaining = 2.0f;
        }

        private void FirePrimaryWeapon(BulletManager bullets)
        {
            float baseRate;
            float dmgCoef;
            float speed;
            switch (weaponArchetype)
            {
                case WeaponArchetype.Gatling:
                    baseRate = 10f; dmgCoef = 0.45f; speed = 22f;
                    break;
                case WeaponArchetype.Rocket:
                    baseRate = 1.6f; dmgCoef = 2.60f; speed = 15f;
                    break;
                default:
                    baseRate = 4.5f; dmgCoef = 1.00f; speed = 26f;
                    break;
            }

            float effectiveRate = baseRate * Mathf.Max(0.1f, Stats.GetValue(StatId.AttackSpeed));
            _fireCooldown = 1.0f / effectiveRate;

            Vector2 origin = new Vector2(transform.position.x, transform.position.y + 0.55f);
            bullets.Spawn(BulletFaction.Player, origin, Vector2.up * speed, 0.22f, dmgCoef, weaponElement);
        }

        private void TickDrones(float dt, BulletManager bullets)
        {
            int activeCount = IsUltimateActive ? 6 : 3;
            _droneOrbitAngle = (_droneOrbitAngle + droneOrbitSpeedDeg * dt) % 360f;

            if (droneAnchors != null)
            {
                for (int i = 0; i < droneAnchors.Length; i++)
                {
                    if (droneAnchors[i] == null) continue;
                    bool show = i < activeCount;
                    droneAnchors[i].gameObject.SetActive(show);
                    if (!show) continue;
                    float rad = (_droneOrbitAngle + (360f / activeCount) * i) * Mathf.Deg2Rad;
                    droneAnchors[i].position = transform.position + new Vector3(Mathf.Cos(rad) * droneOrbitRadius, Mathf.Sin(rad) * droneOrbitRadius, 0f);
                }
            }

            _droneFireCooldown -= dt;
            if (_droneFireCooldown <= 0f && bullets != null)
            {
                float costRed = Mathf.Clamp(Stats.GetValue(StatId.DroneEnergyCostRed), 0f, 0.8f);
                float totalCost = droneEnergyCostPerShot * (1f - costRed);
                if (CurrentEnergy >= totalCost)
                {
                    CurrentEnergy -= totalCost;
                    _droneFireCooldown = 0.65f / Mathf.Max(0.1f, Stats.GetValue(StatId.AttackSpeed));
                    for (int i = 0; i < activeCount; i++)
                    {
                        float rad = (_droneOrbitAngle + (360f / activeCount) * i) * Mathf.Deg2Rad;
                        Vector2 p = new Vector2(transform.position.x + Mathf.Cos(rad) * droneOrbitRadius, transform.position.y + Mathf.Sin(rad) * droneOrbitRadius);
                        bullets.Spawn(BulletFaction.Player, p, Vector2.up * 20f, 0.16f, 0.55f, weaponElement);
                    }
                }
            }
        }
    }
}
