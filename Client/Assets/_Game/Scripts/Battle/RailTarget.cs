using UnityEngine;

namespace Leidian.Battle
{
    public enum RailTargetKind
    {
        Interceptor = 0,
        SwarmDrone = 1,
        Gunship = 2,
        AceCaptain = 3,
        Turret = 4,
        Dreadnought = 5,
        PowerNode = 6,
        Core = 7
    }

    public enum RailFormation
    {
        VWave = 0,
        SwarmRibbon = 1,
        PincerCross = 2,
        SpiralDive = 3,
        HeavyEscort = 4,
        AceSkirmish = 5,
        DreadnoughtAssault = 6
    }

    public struct RailFloatingText
    {
        public Vector3 WorldPos;
        public string Label;
        public Color Color;
        public float Age;
        public float Duration;
        public float Scale;
    }

    public sealed class RailTarget : MonoBehaviour
    {
        private static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");
        private static MaterialPropertyBlock _mpb;

        public RailTargetKind Kind { get; private set; }
        public RailFormation Formation;
        public float Health { get; private set; }
        public float MaxHealth { get; private set; }
        public float Radius { get; private set; }
        public bool Vulnerable = true;
        public float Dwell;
        public bool Passed;
        public float Age;
        public int Slot;
        public int SlotCount = 5;
        public int Squadron;
        public float Depth;
        public float BaseSpeed = 40f;
        public float AnchorX;
        public float AnchorY;
        public float NextShot;
        public float HitFlash;
        public bool IsDying;
        public float DeathTimer;
        public float DeathSmokeTick;
        public Vector3 DeathVel;
        public Vector3 DeathSpin;
        public Vector3 PreviousPosition;
        public bool Alive { get { return Health > 0 && !IsDying && gameObject.activeInHierarchy; } }
        public bool IsBossPart { get { return Kind == RailTargetKind.PowerNode || Kind == RailTargetKind.Core; } }
        public bool IsHeavy { get { return Kind == RailTargetKind.Gunship || Kind == RailTargetKind.AceCaptain || Kind == RailTargetKind.Dreadnought || IsBossPart; } }
        public bool IsAirborne { get { return Kind <= RailTargetKind.AceCaptain || Kind == RailTargetKind.Dreadnought; } }

        private Renderer[] _renderers;

        public void Arm(RailTargetKind kind, float hp, float radius)
        {
            Kind = kind;
            Health = MaxHealth = hp;
            Radius = radius;
            Vulnerable = true;
            Dwell = 0f;
            Passed = false;
            Age = 0f;
            HitFlash = 0f;
            IsDying = false;
            DeathTimer = 0f;
            DeathSmokeTick = 0f;
            PreviousPosition = transform.position;
            _renderers = GetComponentsInChildren<Renderer>(true);
            ApplyFlash(0f);
        }

        public float Hit(float damage)
        {
            if (!Vulnerable || !Alive) return 0f;
            float dealt = Mathf.Min(Health, damage);
            Health -= dealt;
            HitFlash = 1f;
            ApplyFlash(1f);
            return dealt;
        }

        public void TickFlash(float dt)
        {
            if (HitFlash <= 0f) return;
            HitFlash = Mathf.Max(0f, HitFlash - dt * 8.5f);
            ApplyFlash(HitFlash);
        }

        private void ApplyFlash(float amount)
        {
            if (_renderers == null || _renderers.Length == 0) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                if (!r) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(HitFlashId, amount);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
