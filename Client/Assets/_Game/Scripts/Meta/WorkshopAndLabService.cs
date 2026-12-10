using System;
using System.Collections.Generic;
using Leidian.Config;
using Leidian.Core;
using Leidian.Numeric;

namespace Leidian.Meta
{
    public enum OpError
    {
        None = 0,
        FeatureLocked = 1,
        BrokenCannotEnhance = 2,
        MaxEnhanceReached = 3,
        InsufficientGold = 4,
        InsufficientMaterial = 5,
        AlreadyFullDurability = 6,
        InvalidAffixIndex = 7,
        PendingReforgeExists = 8,
        NoPendingReforge = 9,
        IllegalModLimitReached = 10,
        EquipmentLocked = 11,
        BlueprintMissing = 12,
        MythicPowerUnique = 13,
        PowerNotOwned = 14,
        PoolEntryNotUnlocked = 15,
        MissingPaidCoreItem = 16
    }

    public sealed class PendingReforgeOffer
    {
        public long EquipUid;
        public int TargetAffixIndex;
        public AffixInstance CandidateA;
        public AffixInstance CandidateB;
    }

    public sealed class DevAuditEntry
    {
        public string ReqId;
        public long EquipUid;
        public int PaidItemConsumed;
        public long GoldConsumed;
    }

    public sealed class PlayerInventoryState
    {
        public int PlayerLevel = 1;
        public long Gold = 0;
        public long Diamond = 0;
        // Material IDs: 101=普通, 102=中级, 103=特级, 104=终极, 201=非法改装核心, 301=氪金开发核心
        public readonly Dictionary<int, int> Materials = new Dictionary<int, int>();
        public readonly Dictionary<int, int> Blueprints = new Dictionary<int, int>();     // blueprintId -> count
        public readonly Dictionary<int, int> StoredPowers = new Dictionary<int, int>();   // powerId -> count (from decompose)
        public readonly HashSet<int> UnlockedAffixPool = new HashSet<int>();
        public readonly HashSet<int> UnlockedPowerPool = new HashSet<int>();
        public readonly List<EquipmentItem> Bag = new List<EquipmentItem>();
        public readonly Dictionary<long, PendingReforgeOffer> PendingReforges = new Dictionary<long, PendingReforgeOffer>();
        public readonly List<DevAuditEntry> AuditLogs = new List<DevAuditEntry>();

        public int GetMaterial(int matId)
        {
            int c;
            return Materials.TryGetValue(matId, out c) ? c : 0;
        }

        public void AddMaterial(int matId, int delta)
        {
            Materials[matId] = Math.Max(0, GetMaterial(matId) + delta);
        }
    }

    /// <summary>
    /// Full Workshop (F7.1-F7.4) & Research Lab (F7.5-F7.8) business rules with atomic deduction.
    /// Mirrors Go server rules 1-to-1.
    /// </summary>
    public static class WorkshopAndLabService
    {
        public const int MatCommon = 101;
        public const int MatMid = 102;
        public const int MatHigh = 103;
        public const int MatUltimate = 104;
        public const int MatIllegalModCore = 201;
        public const int MatPaidDevCore = 301;

        private static readonly int[] EnhanceMatIds = new int[]
        {
            0, 101, 101, 101, 101, 101, 102, 102, 102, 102, 102, 103, 103, 103, 104, 104
        };
        private static readonly int[] EnhanceBaseMatCounts = new int[]
        {
            0, 10, 15, 20, 25, 35, 15, 20, 28, 36, 45, 20, 30, 45, 25, 40
        };
        private static readonly long[] EnhanceGoldCosts = new long[]
        {
            0, 100, 200, 350, 500, 750, 1200, 1600, 2200, 3000, 4000, 6000, 8500, 12000, 18000, 25000
        };

        // F7.1: Enhance (Lv.10, max +15, Broken rejected, Legendary/Mythic 2x materials, atomic failure)
        public static OpError TryEnhance(PlayerInventoryState inv, EquipmentItem eq)
        {
            if (!UnlockTable.IsUnlocked("sys_enhance", inv.PlayerLevel)) return OpError.FeatureLocked;
            if (eq.Quality == EquipQuality.Broken) return OpError.BrokenCannotEnhance;
            if (eq.EnhanceLevel >= GlobalConfig.Default.maxEnhanceLevel) return OpError.MaxEnhanceReached;

            int nextLv = eq.EnhanceLevel + 1;
            int matId = EnhanceMatIds[nextLv];
            int matNeed = (int)Math.Ceiling(EnhanceBaseMatCounts[nextLv] * EquipmentRules.GetEnhanceMaterialMultiplier(eq.Quality));
            long goldNeed = EnhanceGoldCosts[nextLv];

            // Atomic check BEFORE mutating anything
            if (inv.Gold < goldNeed) return OpError.InsufficientGold;
            if (inv.GetMaterial(matId) < matNeed) return OpError.InsufficientMaterial;

            inv.Gold -= goldNeed;
            inv.AddMaterial(matId, -matNeed);
            eq.EnhanceLevel = nextLv;
            return OpError.None;
        }

        // F7.2: Repair single or all equipment (full durability costs 0)
        public static OpError TryRepair(PlayerInventoryState inv, EquipmentItem eq, out long goldPaid)
        {
            goldPaid = 0;
            int missing = Math.Max(0, eq.MaxDurability - eq.Durability);
            if (missing == 0) return OpError.AlreadyFullDurability;
            long cost = missing * 5L;
            if (inv.Gold < cost) return OpError.InsufficientGold;
            inv.Gold -= cost;
            eq.Durability = eq.MaxDurability;
            goldPaid = cost;
            return OpError.None;
        }

        public static long RepairAll(PlayerInventoryState inv, IList<EquipmentItem> items)
        {
            long totalPaid = 0;
            for (int i = 0; i < items.Count; i++)
            {
                long paid;
                if (TryRepair(inv, items[i], out paid) == OpError.None) totalPaid += paid;
            }
            return totalPaid;
        }

        // F7.3: Reforge / 性能提升 (Lv.30, 2 non-duplicate candidates persisted, non-refundable, Leg +50%, Mythic +100%)
        public static OpError RollReforgeCandidates(PlayerInventoryState inv, EquipmentItem eq, int affixIndex, IRandom rng, out PendingReforgeOffer offer)
        {
            offer = null;
            if (!UnlockTable.IsUnlocked("sys_reforge", inv.PlayerLevel)) return OpError.FeatureLocked;
            if (affixIndex < 0 || affixIndex >= eq.Affixes.Count) return OpError.InvalidAffixIndex;

            // If an offer is already persisted for this equipment, return it without re-rolling (anti-refresh-scum)
            if (inv.PendingReforges.TryGetValue(eq.Uid, out offer))
            {
                return OpError.PendingReforgeExists;
            }

            float mult = EquipmentRules.GetReforgeCostMultiplier(eq.Quality);
            long goldNeed = (long)Math.Ceiling(500 * mult);
            int matNeed = (int)Math.Ceiling(10 * mult);
            if (inv.Gold < goldNeed) return OpError.InsufficientGold;
            if (inv.GetMaterial(MatMid) < matNeed) return OpError.InsufficientMaterial;

            // Collect existing affix IDs to prevent duplicates
            HashSet<int> existing = new HashSet<int>();
            for (int i = 0; i < eq.Affixes.Count; i++) existing.Add(eq.Affixes[i].AffixId);

            List<AffixDef> eligible = new List<AffixDef>();
            for (int i = 0; i < AffixCatalog.All.Length; i++)
            {
                if (!existing.Contains(AffixCatalog.All[i].Id)) eligible.Add(AffixCatalog.All[i]);
            }
            if (eligible.Count < 2) return OpError.InvalidAffixIndex;

            // Deduct non-refundable cost
            inv.Gold -= goldNeed;
            inv.AddMaterial(MatMid, -matNeed);

            int idx1 = rng.NextInt(0, eligible.Count);
            AffixDef d1 = eligible[idx1];
            eligible.RemoveAt(idx1);
            int idx2 = rng.NextInt(0, eligible.Count);
            AffixDef d2 = eligible[idx2];

            offer = new PendingReforgeOffer
            {
                EquipUid = eq.Uid,
                TargetAffixIndex = affixIndex,
                CandidateA = RollSingle(d1, rng),
                CandidateB = RollSingle(d2, rng)
            };
            inv.PendingReforges[eq.Uid] = offer;
            return OpError.None;
        }

        public static OpError ConfirmReforge(PlayerInventoryState inv, EquipmentItem eq, int choiceIndex)
        {
            PendingReforgeOffer offer;
            if (!inv.PendingReforges.TryGetValue(eq.Uid, out offer)) return OpError.NoPendingReforge;
            inv.PendingReforges.Remove(eq.Uid);
            // choiceIndex: 0 = CandidateA, 1 = CandidateB, -1 = Abandon (cost NOT refunded)
            if (choiceIndex == 0) eq.Affixes[offer.TargetAffixIndex] = offer.CandidateA;
            else if (choiceIndex == 1) eq.Affixes[offer.TargetAffixIndex] = offer.CandidateB;
            return OpError.None;
        }

        // F7.4: Illegal Mod / 非法改装 (Lv.60, adds 1 extra affix slot, cap = 1)
        public static OpError TryIllegalMod(PlayerInventoryState inv, EquipmentItem eq, IRandom rng)
        {
            if (!UnlockTable.IsUnlocked("sys_illegal_mod", inv.PlayerLevel)) return OpError.FeatureLocked;
            if (eq.HasIllegalModSlot) return OpError.IllegalModLimitReached;
            if (inv.GetMaterial(MatIllegalModCore) < 1) return OpError.InsufficientMaterial;

            HashSet<int> existing = new HashSet<int>();
            for (int i = 0; i < eq.Affixes.Count; i++) existing.Add(eq.Affixes[i].AffixId);
            List<AffixDef> eligible = new List<AffixDef>();
            for (int i = 0; i < AffixCatalog.All.Length; i++)
            {
                if (!existing.Contains(AffixCatalog.All[i].Id)) eligible.Add(AffixCatalog.All[i]);
            }
            if (eligible.Count == 0) return OpError.InvalidAffixIndex;

            inv.AddMaterial(MatIllegalModCore, -1);
            eq.HasIllegalModSlot = true;
            AffixDef picked = eligible[rng.NextInt(0, eligible.Count)];
            eq.Affixes.Add(RollSingle(picked, rng));
            return OpError.None;
        }

        // F7.5: Decompose / 装备分解 (Lv.20, atomic batch, locked rejected, returns quality-matched materials + legendary power)
        public static OpError TryDecomposeBatch(PlayerInventoryState inv, IList<EquipmentItem> targets, out int matIdGranted, out int matCountGranted)
        {
            matIdGranted = MatCommon;
            matCountGranted = 0;
            if (!UnlockTable.IsUnlocked("sys_decompose", inv.PlayerLevel)) return OpError.FeatureLocked;
            for (int i = 0; i < targets.Count; i++)
            {
                if (targets[i].IsLocked) return OpError.EquipmentLocked;
            }

            for (int i = 0; i < targets.Count; i++)
            {
                EquipmentItem eq = targets[i];
                inv.Bag.Remove(eq);
                int matId = QualityToDecomposeMaterial(eq.Quality);
                int cnt = 5 + (int)eq.Quality * 4;
                inv.AddMaterial(matId, cnt);
                matIdGranted = matId;
                matCountGranted += cnt;

                // Extract non-mythic legendary power into power library (Mythic powers cannot be copied)
                if (eq.CanCopyPower && eq.PowerId != 0)
                {
                    int cur;
                    inv.StoredPowers.TryGetValue(eq.PowerId, out cur);
                    inv.StoredPowers[eq.PowerId] = cur + 1;
                }
            }
            return OpError.None;
        }

        // F7.6: Craft / 装备合成 (Lv.50, requires blueprint + materials)
        public static OpError TryCraft(PlayerInventoryState inv, int blueprintId, EquipSlot slot, EquipQuality quality, int powerId, long newUid, IRandom rng, out EquipmentItem created)
        {
            created = null;
            if (!UnlockTable.IsUnlocked("sys_craft", inv.PlayerLevel)) return OpError.FeatureLocked;
            int bpCount;
            if (!inv.Blueprints.TryGetValue(blueprintId, out bpCount) || bpCount <= 0) return OpError.BlueprintMissing;

            int matId = QualityToDecomposeMaterial(quality);
            int matNeed = 20;
            if (inv.GetMaterial(matId) < matNeed) return OpError.InsufficientMaterial;

            inv.Blueprints[blueprintId] = bpCount - 1;
            inv.AddMaterial(matId, -matNeed);
            created = EquipmentRules.Generate(newUid, slot, quality, inv.PlayerLevel, AffixCatalog.All, powerId, rng);
            inv.Bag.Add(created);
            return OpError.None;
        }

        // F7.7: Power Copy / 威能复刻 (Lv.40, Mythic unique rejected)
        public static OpError TryCopyPower(PlayerInventoryState inv, EquipmentItem target, int newPowerId)
        {
            if (!UnlockTable.IsUnlocked("sys_power_copy", inv.PlayerLevel)) return OpError.FeatureLocked;
            if (target.IsMythicTier) return OpError.MythicPowerUnique;
            int owned;
            if (!inv.StoredPowers.TryGetValue(newPowerId, out owned) || owned <= 0) return OpError.PowerNotOwned;

            inv.StoredPowers[newPowerId] = owned - 1;
            target.PowerId = newPowerId;
            return OpError.None;
        }

        // F7.8: Custom Equipment Development / 装备开发 (Lv.70, unlocked pool only + paid core + audit log)
        public static OpError TryDevelopCustomEquipment(
            PlayerInventoryState inv,
            string reqId,
            EquipSlot slot,
            IList<int> chosenAffixIds,
            int chosenPowerId,
            long newUid,
            out EquipmentItem created)
        {
            created = null;
            if (!UnlockTable.IsUnlocked("sys_develop", inv.PlayerLevel)) return OpError.FeatureLocked;
            for (int i = 0; i < chosenAffixIds.Count; i++)
            {
                if (!inv.UnlockedAffixPool.Contains(chosenAffixIds[i])) return OpError.PoolEntryNotUnlocked;
            }
            if (chosenPowerId != 0 && !inv.UnlockedPowerPool.Contains(chosenPowerId)) return OpError.PoolEntryNotUnlocked;

            const long goldCost = 50000L;
            if (inv.Gold < goldCost) return OpError.InsufficientGold;
            if (inv.GetMaterial(MatPaidDevCore) < 1) return OpError.MissingPaidCoreItem;

            inv.Gold -= goldCost;
            inv.AddMaterial(MatPaidDevCore, -1);

            created = new EquipmentItem
            {
                Uid = newUid,
                ConfigId = 9000 + (int)slot,
                Name = "Custom_" + slot,
                Slot = slot,
                Quality = EquipQuality.Legendary,
                Durability = 100,
                MaxDurability = 100,
                PrimaryStat = StatId.BaseDamage,
                PrimaryBaseValue = 120f,
                PowerId = chosenPowerId
            };
            for (int i = 0; i < chosenAffixIds.Count; i++)
            {
                AffixDef d = AffixCatalog.GetById(chosenAffixIds[i]);
                if (d != null)
                {
                    created.Affixes.Add(new AffixInstance { AffixId = d.Id, Stat = d.Stat, ModKind = d.ModKind, Value = d.MaxVal });
                }
            }
            inv.Bag.Add(created);
            inv.AuditLogs.Add(new DevAuditEntry { ReqId = reqId, EquipUid = newUid, PaidItemConsumed = 1, GoldConsumed = goldCost });
            return OpError.None;
        }

        private static AffixInstance RollSingle(AffixDef d, IRandom rng)
        {
            return new AffixInstance
            {
                AffixId = d.Id,
                Stat = d.Stat,
                ModKind = d.ModKind,
                Value = d.MinVal + (d.MaxVal - d.MinVal) * rng.NextFloat()
            };
        }

        private static int QualityToDecomposeMaterial(EquipQuality q)
        {
            switch (q)
            {
                case EquipQuality.Broken:
                case EquipQuality.Common: return MatCommon;
                case EquipQuality.Rare: return MatMid;
                case EquipQuality.Legendary:
                case EquipQuality.AncientLegendary: return MatHigh;
                default: return MatUltimate;
            }
        }
    }
}
