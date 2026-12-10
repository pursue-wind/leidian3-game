using System;
using UnityEngine;

namespace Leidian.Platform
{
    public struct PlatformSafeArea
    {
        public float TopPx;
        public float BottomPx;
        public float LeftPx;
        public float RightPx;
    }

    /// <summary>
    /// Platform abstraction layer for WeChat MiniGame SDK & Editor Mock (F0.6).
    /// </summary>
    public interface IPlatform
    {
        event Action OnAppHide;
        event Action OnAppShow;

        void Init(Action onReady);
        void Login(Action<bool, string> onCode);
        void ShowRewardedAd(string adUnitId, Action<bool> onComplete);
        void ShowInterstitialAd(string adUnitId);
        void RequestPayment(string orderId, int amountFen, Action<bool, string> onResult);
        void ShareAppMessage(string title, string query);
        void ReportFriendRankPower(int power);
        void VibrateShort();
        PlatformSafeArea GetSafeArea();
        void SetStorage(string key, string value);
        string GetStorage(string key, string defaultValue = "");
    }

    public sealed class EditorMockPlatform : IPlatform
    {
        public event Action OnAppHide;
        public event Action OnAppShow;

        public void Init(Action onReady)
        {
            if (onReady != null) onReady();
        }

        public void Login(Action<bool, string> onCode)
        {
            if (onCode != null) onCode(true, "mock_wx_code_" + SystemInfo.deviceUniqueIdentifier);
        }

        public void ShowRewardedAd(string adUnitId, Action<bool> onComplete)
        {
            Debug.Log("[MockPlatform] RewardedAd completed: " + adUnitId);
            if (onComplete != null) onComplete(true);
        }

        public void ShowInterstitialAd(string adUnitId)
        {
            Debug.Log("[MockPlatform] InterstitialAd: " + adUnitId);
        }

        public void RequestPayment(string orderId, int amountFen, Action<bool, string> onResult)
        {
            Debug.Log("[MockPlatform] Payment sandbox success: " + orderId + " (" + amountFen + " fen)");
            if (onResult != null) onResult(true, "mock_tx_" + orderId);
        }

        public void ShareAppMessage(string title, string query)
        {
            Debug.Log("[MockPlatform] Share: " + title + " ?" + query);
        }

        public void ReportFriendRankPower(int power)
        {
            Debug.Log("[MockPlatform] Report friend cloud storage power=" + power);
        }

        public void VibrateShort() { }

        public PlatformSafeArea GetSafeArea()
        {
            Rect sa = Screen.safeArea;
            return new PlatformSafeArea
            {
                LeftPx = sa.xMin,
                BottomPx = sa.yMin,
                RightPx = Screen.width - sa.xMax,
                TopPx = Screen.height - sa.yMax
            };
        }

        public void SetStorage(string key, string value)
        {
            PlayerPrefs.SetString(key, value);
            PlayerPrefs.Save();
        }

        public string GetStorage(string key, string defaultValue = "")
        {
            return PlayerPrefs.GetString(key, defaultValue);
        }

        public void SimulateHide()
        {
            if (OnAppHide != null) OnAppHide();
        }

        public void SimulateShow()
        {
            if (OnAppShow != null) OnAppShow();
        }
    }

    public static class PlatformService
    {
        private static IPlatform _instance;

        public static IPlatform Current
        {
            get
            {
                if (_instance == null)
                {
#if UNITY_WEBGL && !UNITY_EDITOR && WX_MINIGAME
                    _instance = new WeChatMiniGamePlatform();
#else
                    _instance = new EditorMockPlatform();
#endif
                }
                return _instance;
            }
            set { _instance = value; }
        }
    }

#if UNITY_WEBGL && !UNITY_EDITOR && WX_MINIGAME
    /// <summary>
    /// WeChat MiniGame SDK v2 bridge (enabled automatically in Tuanjie WeChat builds).
    /// Wire directly to WeChatWASM.WX.* APIs when WX-WASM-SDK-V2 is imported.
    /// </summary>
    public sealed class WeChatMiniGamePlatform : IPlatform
    {
        public event Action OnAppHide;
        public event Action OnAppShow;

        public void Init(Action onReady)
        {
            WeChatWASM.WX.InitSDK(code =>
            {
                WeChatWASM.WX.OnHide(_ => { if (OnAppHide != null) OnAppHide(); });
                WeChatWASM.WX.OnShow(_ => { if (OnAppShow != null) OnAppShow(); });
                if (onReady != null) onReady();
            });
        }

        public void Login(Action<bool, string> onCode)
        {
            WeChatWASM.WX.Login(new WeChatWASM.LoginOption
            {
                success = res => { if (onCode != null) onCode(true, res.code); },
                fail = err => { if (onCode != null) onCode(false, err.errMsg); }
            });
        }

        public void ShowRewardedAd(string adUnitId, Action<bool> onComplete)
        {
            var ad = WeChatWASM.WX.CreateRewardedVideoAd(new WeChatWASM.WXCreateRewardedVideoAdParam { adUnitId = adUnitId });
            ad.OnClose(res => { if (onComplete != null) onComplete(res != null && res.isEnded); });
            ad.Show();
        }

        public void ShowInterstitialAd(string adUnitId)
        {
            var ad = WeChatWASM.WX.CreateInterstitialAd(new WeChatWASM.WXCreateInterstitialAdParam { adUnitId = adUnitId });
            ad.Show();
        }

        public void RequestPayment(string orderId, int amountFen, Action<bool, string> onResult)
        {
            // Uses wx.requestMidasPaymentGameItem after server order creation
            if (onResult != null) onResult(false, "Configure Midas offerId in Tuanjie WX SDK");
        }

        public void ShareAppMessage(string title, string query)
        {
            WeChatWASM.WX.ShareAppMessage(new WeChatWASM.ShareAppMessageOption { title = title, query = query });
        }

        public void ReportFriendRankPower(int power)
        {
            WeChatWASM.WX.SetUserCloudStorage(new WeChatWASM.SetUserCloudStorageOption
            {
                KVDataList = new[] { new WeChatWASM.KVData { key = "power", value = power.ToString() } }
            });
        }

        public void VibrateShort()
        {
            WeChatWASM.WX.VibrateShort(new WeChatWASM.VibrateShortOption { type = "light" });
        }

        public PlatformSafeArea GetSafeArea()
        {
            var info = WeChatWASM.WX.GetSystemInfoSync();
            return new PlatformSafeArea
            {
                TopPx = (float)info.safeArea.top,
                BottomPx = (float)(info.windowHeight - info.safeArea.bottom),
                LeftPx = (float)info.safeArea.left,
                RightPx = (float)(info.windowWidth - info.safeArea.right)
            };
        }

        public void SetStorage(string key, string value) { WeChatWASM.WX.StorageSetStringSync(key, value); }
        public string GetStorage(string key, string defaultValue = "") { return WeChatWASM.WX.StorageGetStringSync(key, defaultValue); }
    }
#endif
}
