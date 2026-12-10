using System;
using System.Collections.Generic;
using Leidian.Numeric;

namespace Leidian.Meta
{
    public enum BagSortMode
    {
        QualityDesc = 0,
        EnhanceDesc = 1,
        SlotAsc = 2
    }

    public struct StatCompareDelta
    {
        public StatId Stat;
        public float CurrentValue;
        public float CandidateValue;
        public float Delta; // >0 green up, <0 red down
    }

    /// <summary>
    /// Bag filter/sort/batch-select (F4.5) and equipment stat diff comparison (F4.7).
    /// </summary>
    public static class BagAndCompareModel
    {
        public static List<EquipmentItem> FilterAndSort(
            IList<EquipmentItem> source,
            EquipSlot? filterSlot,
            EquipQuality? minQuality,
            BagSortMode sortMode)
        {
            List<EquipmentItem> result = new List<EquipmentItem>(source.Count);
            for (int i = 0; i < source.Count; i++)
            {
                EquipmentItem eq = source[i];
                if (filterSlot.HasValue && eq.Slot != filterSlot.Value) continue;
                if (minQuality.HasValue && (int)eq.Quality < (int)minQuality.Value) continue;
                result.Add(eq);
            }

            result.Sort((a, b) =>
            {
                if (sortMode == BagSortMode.QualityDesc)
                {
                    int c = ((int)b.Quality).CompareTo((int)a.Quality);
                    if (c != 0) return c;
                    return b.EnhanceLevel.CompareTo(a.EnhanceLevel);
                }
                if (sortMode == BagSortMode.EnhanceDesc)
                {
                    int c = b.EnhanceLevel.CompareTo(a.EnhanceLevel);
                    if (c != 0) return c;
                    return ((int)b.Quality).CompareTo((int)a.Quality);
                }
                int sc = ((int)a.Slot).CompareTo((int)b.Slot);
                return sc != 0 ? sc : ((int)b.Quality).CompareTo((int)a.Quality);
            });
            return result;
        }

        public static List<EquipmentItem> CollectAutoDecomposeCandidates(IList<EquipmentItem> bag, EquipQuality maxQuality)
        {
            List<EquipmentItem> list = new List<EquipmentItem>();
            for (int i = 0; i < bag.Count; i++)
            {
                EquipmentItem eq = bag[i];
                if (!eq.IsLocked && (int)eq.Quality <= (int)maxQuality)
                {
                    list.Add(eq);
                }
            }
            return list;
        }

        /// <summary>
        /// Computes exact stat & power delta if candidate replaces currently equipped item (F4.7).
        /// </summary>
        public static List<StatCompareDelta> CompareEquipment(
            StatSheet baselineWithoutSlot,
            EquipmentItem currentEquipped,
            EquipmentItem candidate,
            out int powerDelta)
        {
            StatSheet curSheet = CloneBase(baselineWithoutSlot);
            if (currentEquipped != null) currentEquipped.ApplyTo(curSheet, 88881);
            int curPower = PowerCalculator.ComputePower(curSheet);

            StatSheet candSheet = CloneBase(baselineWithoutSlot);
            if (candidate != null) candidate.ApplyTo(candSheet, 88882);
            int candPower = PowerCalculator.ComputePower(candSheet);

            powerDelta = candPower - curPower;

            List<StatCompareDelta> diffs = new List<StatCompareDelta>();
            for (int i = 0; i < (int)StatId.Count; i++)
            {
                StatId sid = (StatId)i;
                float vCur = curSheet.GetValue(sid);
                float vCand = candSheet.GetValue(sid);
                float delta = vCand - vCur;
                if (Math.Abs(delta) > 0.0001f)
                {
                    diffs.Add(new StatCompareDelta
                    {
                        Stat = sid,
                        CurrentValue = vCur,
                        CandidateValue = vCand,
                        Delta = delta
                    });
                }
            }
            return diffs;
        }

        private static StatSheet CloneBase(StatSheet src)
        {
            StatSheet dst = new StatSheet();
            for (int i = 0; i < (int)StatId.Count; i++)
            {
                StatId sid = (StatId)i;
                dst.SetBase(sid, src.GetValue(sid));
            }
            return dst;
        }
    }
}
