using System;
using System.Collections.Generic;

namespace Leidian.Meta
{
    public enum CosmeticCategory
    {
        FighterSkin = 0, // 战机皮肤
        DroneSkin = 1,   // 浮游炮皮肤
        SkillVfx = 2     // 技能特效
    }

    public sealed class ShopOfferDef
    {
        public string Id;
        public string Name;
        public bool UsesDiamond; // false = Gold Shop, true = System Diamond Mall
        public long Price;
        public int DailyLimit;   // 0 = unlimited
        public int RewardItemId; // Material/Item ID or 0 if cosmetic
        public int RewardCount;
        public string CosmeticId;
    }

    /// <summary>
    /// Gold Shop (daily limit + server date reset), Diamond Mall, and Cosmetics ownership (F9.3, F9.4, F9.6).
    /// </summary>
    public sealed class ShopAndCosmeticState
    {
        public string LastRefreshDateKey = "2026-12-09"; // Server UTC+8 YYYY-MM-DD
        private readonly Dictionary<string, int> _dailyPurchased = new Dictionary<string, int>();
        private readonly HashSet<string> _ownedCosmetics = new HashSet<string>();
        private readonly Dictionary<CosmeticCategory, string> _equippedCosmetics = new Dictionary<CosmeticCategory, string>();

        public ShopAndCosmeticState()
        {
            // Default starter cosmetics owned and equipped
            _ownedCosmetics.Add("fighter_default");
            _ownedCosmetics.Add("drone_default");
            _ownedCosmetics.Add("vfx_default");
            _equippedCosmetics[CosmeticCategory.FighterSkin] = "fighter_default";
            _equippedCosmetics[CosmeticCategory.DroneSkin] = "drone_default";
            _equippedCosmetics[CosmeticCategory.SkillVfx] = "vfx_default";
        }

        public void SyncServerDate(string serverDateKey)
        {
            if (string.IsNullOrEmpty(serverDateKey)) return;
            if (serverDateKey != LastRefreshDateKey)
            {
                LastRefreshDateKey = serverDateKey;
                _dailyPurchased.Clear();
            }
        }

        public int GetPurchasedToday(string offerId)
        {
            int c;
            return _dailyPurchased.TryGetValue(offerId, out c) ? c : 0;
        }

        public bool TryBuy(PlayerInventoryState inv, ShopOfferDef offer, string serverDateKey, out string reason)
        {
            SyncServerDate(serverDateKey);
            if (offer.DailyLimit > 0 && GetPurchasedToday(offer.Id) >= offer.DailyLimit)
            {
                reason = "DailyLimitReached";
                return false;
            }
            if (!string.IsNullOrEmpty(offer.CosmeticId) && _ownedCosmetics.Contains(offer.CosmeticId))
            {
                reason = "AlreadyOwned";
                return false;
            }

            if (offer.UsesDiamond)
            {
                if (inv.Diamond < offer.Price) { reason = "InsufficientDiamond"; return false; }
                inv.Diamond -= offer.Price;
            }
            else
            {
                if (inv.Gold < offer.Price) { reason = "InsufficientGold"; return false; }
                inv.Gold -= offer.Price;
            }

            _dailyPurchased[offer.Id] = GetPurchasedToday(offer.Id) + 1;
            if (offer.RewardItemId > 0 && offer.RewardCount > 0)
            {
                inv.AddMaterial(offer.RewardItemId, offer.RewardCount);
            }
            if (!string.IsNullOrEmpty(offer.CosmeticId))
            {
                _ownedCosmetics.Add(offer.CosmeticId);
            }

            reason = "OK";
            return true;
        }

        public bool IsCosmeticOwned(string cosmeticId)
        {
            return _ownedCosmetics.Contains(cosmeticId);
        }

        public bool TryEquipCosmetic(CosmeticCategory category, string cosmeticId)
        {
            if (!_ownedCosmetics.Contains(cosmeticId)) return false;
            _equippedCosmetics[category] = cosmeticId;
            return true;
        }

        public string GetEquippedCosmetic(CosmeticCategory category)
        {
            string id;
            return _equippedCosmetics.TryGetValue(category, out id) ? id : "";
        }
    }

    /// <summary>
    /// Hierarchical Red-Dot tree for Lobby UI (F9.2).
    /// Leaf counts propagate automatically up to parent tabs (e.g. Lobby.Workshop.Enhance -> Lobby.Workshop -> Lobby).
    /// </summary>
    public sealed class RedDotTree
    {
        private readonly Dictionary<string, int> _leafCounts = new Dictionary<string, int>();
        public event Action<string, int> OnNodeChanged;

        public void SetLeafCount(string path, int count)
        {
            int clamped = count < 0 ? 0 : count;
            int prev;
            _leafCounts.TryGetValue(path, out prev);
            if (prev == clamped) return;

            _leafCounts[path] = clamped;
            NotifyHierarchy(path);
        }

        public int GetCount(string prefixPath)
        {
            int exact;
            if (_leafCounts.TryGetValue(prefixPath, out exact)) return exact;

            string prefixWithDot = prefixPath + ".";
            int sum = 0;
            foreach (KeyValuePair<string, int> kv in _leafCounts)
            {
                if (kv.Key.StartsWith(prefixWithDot))
                {
                    sum += kv.Value;
                }
            }
            return sum;
        }

        private void NotifyHierarchy(string leafPath)
        {
            if (OnNodeChanged == null) return;
            string cur = leafPath;
            while (!string.IsNullOrEmpty(cur))
            {
                OnNodeChanged(cur, GetCount(cur));
                int dot = cur.LastIndexOf('.');
                cur = dot > 0 ? cur.Substring(0, dot) : "";
            }
        }
    }
}
