using System;
using Leidian.Config;
using Leidian.Meta;
using Leidian.Platform;
using UnityEngine;
using UnityEngine.UI;

namespace Leidian.UI
{
    /// <summary>
    /// Loading & Lobby UI controller covering F9.1, F9.2, F9.7, F9.8, F9.10:
    /// - Progress loading screen & privacy policy gate
    /// - 3D fighter turntable showcase
    /// - Level-gated entry buttons + RedDot badges
    /// - Friend power ranking & share hooks
    /// - Instant quality tier switch (Low / Medium / High)
    /// </summary>
    public sealed class LobbyAndLoadingView : MonoBehaviour
    {
        [Header("Loading & Privacy")]
        [SerializeField] private GameObject loadingPanel;
        [SerializeField] private Slider loadingBar;
        [SerializeField] private GameObject privacyDialog;
        [SerializeField] private Button privacyAcceptButton;

        [Header("3D Fighter Showcase")]
        [SerializeField] private Transform fighterShowcaseRoot;
        [SerializeField] private float showcaseRotateSpeedDeg = 18f;

        [Header("Lobby Entry Buttons & Locks")]
        [SerializeField] private Button workshopButton;
        [SerializeField] private GameObject workshopLockBadge;
        [SerializeField] private Button labButton;
        [SerializeField] private GameObject labLockBadge;
        [SerializeField] private Button endlessButton;
        [SerializeField] private GameObject endlessLockBadge;
        [SerializeField] private Button shareButton;
        [SerializeField] private Button friendRankButton;

        [Header("Red Dots")]
        [SerializeField] private GameObject workshopRedDot;
        [SerializeField] private GameObject labRedDot;

        public RedDotTree RedDots { get; private set; }
        public AdAndSettingsState Settings { get; private set; }

        private int _playerLevel = 1;
        private int _lastReportedPower = -1;
        private float _lastPowerReportTime = -999f;

        private void Awake()
        {
            RedDots = new RedDotTree();
            Settings = new AdAndSettingsState();
            RedDots.OnNodeChanged += HandleRedDotChanged;

            if (privacyAcceptButton != null)
            {
                privacyAcceptButton.onClick.AddListener(AcceptPrivacyPolicy);
            }
            if (shareButton != null)
            {
                shareButton.onClick.AddListener(() =>
                    PlatformService.Current.ShareAppMessage("代号·雷电：打造你的科幻弹幕流派！", "from=lobby_share"));
            }
            if (friendRankButton != null)
            {
                friendRankButton.onClick.AddListener(() => Debug.Log("[Lobby] Toggle WeChat OpenDataContext Friend Rank Canvas"));
            }
        }

        private void Start()
        {
            bool accepted = PlatformService.Current.GetStorage("privacy_accepted", "0") == "1";
            Settings.PrivacyPolicyAccepted = accepted;
            if (privacyDialog != null) privacyDialog.SetActive(!accepted);
            RefreshUnlocks(_playerLevel);
        }

        private void Update()
        {
            if (fighterShowcaseRoot != null)
            {
                fighterShowcaseRoot.Rotate(0f, showcaseRotateSpeedDeg * Time.deltaTime, 0f, Space.World);
            }
        }

        public void SetLoadingProgress(float progress01)
        {
            if (loadingBar != null) loadingBar.value = Mathf.Clamp01(progress01);
            if (loadingPanel != null) loadingPanel.SetActive(progress01 < 1f);
        }

        public void RefreshUnlocks(int playerLevel)
        {
            _playerLevel = playerLevel;
            bool workshopOpen = UnlockTable.IsUnlocked("sys_enhance", playerLevel);
            bool labOpen = UnlockTable.IsUnlocked("sys_decompose", playerLevel);
            bool endlessOpen = UnlockTable.IsUnlocked("sys_endless", playerLevel);

            SetGate(workshopButton, workshopLockBadge, workshopOpen);
            SetGate(labButton, labLockBadge, labOpen);
            SetGate(endlessButton, endlessLockBadge, endlessOpen);
        }

        /// <summary>
        /// Throttled power upload to WeChat OpenDataContext (F9.7: upload only when power changes, max once per 10s).
        /// </summary>
        public void ReportPowerThrottled(int newPower)
        {
            if (newPower <= 0 || newPower == _lastReportedPower) return;
            if (Time.realtimeSinceStartup - _lastPowerReportTime < 10f) return;
            _lastReportedPower = newPower;
            _lastPowerReportTime = Time.realtimeSinceStartup;
            PlatformService.Current.ReportFriendRankPower(newPower);
        }

        public void ApplyQualityTier(QualityTier tier)
        {
            Settings.Quality = tier;
            int unityLevel = Mathf.Clamp((int)tier, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            QualitySettings.SetQualityLevel(unityLevel, true);
            Application.targetFrameRate = tier == QualityTier.Low ? 30 : 60;
        }

        private void AcceptPrivacyPolicy()
        {
            Settings.PrivacyPolicyAccepted = true;
            PlatformService.Current.SetStorage("privacy_accepted", "1");
            if (privacyDialog != null) privacyDialog.SetActive(false);
        }

        private void HandleRedDotChanged(string node, int count)
        {
            if (node == "Lobby.Workshop" && workshopRedDot != null) workshopRedDot.SetActive(count > 0);
            if (node == "Lobby.Lab" && labRedDot != null) labRedDot.SetActive(count > 0);
        }

        private static void SetGate(Button btn, GameObject lockBadge, bool unlocked)
        {
            if (btn != null) btn.interactable = unlocked;
            if (lockBadge != null) lockBadge.SetActive(!unlocked);
        }
    }
}
