using System;

namespace Leidian.Numeric
{
    public enum PopupStyle
    {
        Normal = 0,
        Crit = 1,
        Fire = 2,
        Ice = 3,
        Lightning = 4,
        Ray = 5,
        Suppress = 6
    }

    public sealed class DamagePopupEntry
    {
        public bool Active;
        public int TargetEntityId;
        public float Value;
        public PopupStyle Style;
        public float WorldX;
        public float WorldY;
        public float AgeSec;
        public float DurationSec;
    }

    /// <summary>
    /// Fixed-capacity (64) damage number popup manager with short-window same-target merge (F2.7).
    /// Prevents bullet-hell screen clutter and allocates zero GC during combat.
    /// </summary>
    public sealed class DamagePopupPool
    {
        public const int MaxPopups = 64;
        private readonly DamagePopupEntry[] _slots = new DamagePopupEntry[MaxPopups];
        private readonly float _mergeWindowSec;

        public int ActiveCount { get; private set; }

        public DamagePopupPool(float mergeWindowSec = 0.12f)
        {
            _mergeWindowSec = mergeWindowSec;
            for (int i = 0; i < MaxPopups; i++)
            {
                _slots[i] = new DamagePopupEntry();
            }
        }

        public static PopupStyle ResolveStyle(DamageResult res)
        {
            if (res.IsSuppress) return PopupStyle.Suppress;
            if (res.IsCrit) return PopupStyle.Crit;
            switch (res.Element)
            {
                case ElementType.Fire: return PopupStyle.Fire;
                case ElementType.Ice: return PopupStyle.Ice;
                case ElementType.Lightning: return PopupStyle.Lightning;
                case ElementType.Ray: return PopupStyle.Ray;
                default: return PopupStyle.Normal;
            }
        }

        public DamagePopupEntry Push(int targetId, DamageResult res, float x, float y, float durationSec = 0.75f)
        {
            PopupStyle style = ResolveStyle(res);

            // 1. Merge into an active recent popup for the same target & style
            for (int i = 0; i < MaxPopups; i++)
            {
                DamagePopupEntry e = _slots[i];
                if (e.Active && e.TargetEntityId == targetId && e.Style == style && e.AgeSec <= _mergeWindowSec)
                {
                    e.Value += res.FinalDamage;
                    e.WorldX = x;
                    e.WorldY = y;
                    return e;
                }
            }

            // 2. Find an inactive slot, or recycle the oldest slot if all 64 are full
            int chosen = -1;
            float oldestAge = -1f;
            int oldestIdx = 0;
            for (int i = 0; i < MaxPopups; i++)
            {
                if (!_slots[i].Active)
                {
                    chosen = i;
                    break;
                }
                if (_slots[i].AgeSec > oldestAge)
                {
                    oldestAge = _slots[i].AgeSec;
                    oldestIdx = i;
                }
            }

            if (chosen < 0)
            {
                chosen = oldestIdx;
            }
            else
            {
                ActiveCount++;
            }

            DamagePopupEntry slot = _slots[chosen];
            slot.Active = true;
            slot.TargetEntityId = targetId;
            slot.Value = res.FinalDamage;
            slot.Style = style;
            slot.WorldX = x;
            slot.WorldY = y;
            slot.AgeSec = 0f;
            slot.DurationSec = durationSec;
            return slot;
        }

        public void Tick(float dt)
        {
            for (int i = 0; i < MaxPopups; i++)
            {
                DamagePopupEntry e = _slots[i];
                if (!e.Active) continue;
                e.AgeSec += dt;
                e.WorldY += 1.4f * dt;
                if (e.AgeSec >= e.DurationSec)
                {
                    e.Active = false;
                    if (ActiveCount > 0) ActiveCount--;
                }
            }
        }
    }
}
