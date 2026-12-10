using System;
using System.Collections.Generic;

namespace Leidian.Meta
{
    public enum QualityTier
    {
        Low = 0,
        Medium = 1,
        High = 2
    }

    public enum TutorialStep
    {
        None = 0,
        Stage1MoveAndFire = 1,
        Stage1Dodge = 2,
        Stage2DroneIntro = 3,
        Stage3UltimateIntro = 4,
        CompletedMandatory = 5
    }

    /// <summary>
    /// Resumable tutorial state machine covering mandatory stages 1-3 + feature unlock weak tips (F9.9).
    /// </summary>
    public sealed class TutorialController
    {
        public TutorialStep CurrentStep { get; private set; }
        private readonly HashSet<string> _shownFeatureTips = new HashSet<string>();

        public TutorialController(TutorialStep restoredStep = TutorialStep.Stage1MoveAndFire)
        {
            CurrentStep = restoredStep;
        }

        public bool IsMandatoryComplete
        {
            get { return CurrentStep == TutorialStep.CompletedMandatory; }
        }

        public void CompleteCurrentStep()
        {
            if (CurrentStep == TutorialStep.Stage1MoveAndFire) CurrentStep = TutorialStep.Stage1Dodge;
            else if (CurrentStep == TutorialStep.Stage1Dodge) CurrentStep = TutorialStep.Stage2DroneIntro;
            else if (CurrentStep == TutorialStep.Stage2DroneIntro) CurrentStep = TutorialStep.Stage3UltimateIntro;
            else if (CurrentStep == TutorialStep.Stage3UltimateIntro) CurrentStep = TutorialStep.CompletedMandatory;
        }

        public string SerializeProgress()
        {
            return ((int)CurrentStep).ToString();
        }

        public void RestoreProgress(string serialized)
        {
            int val;
            if (int.TryParse(serialized, out val) && Enum.IsDefined(typeof(TutorialStep), val))
            {
                CurrentStep = (TutorialStep)val;
            }
        }

        public bool ShouldShowWeakUnlockTip(string featureId)
        {
            return !_shownFeatureTips.Contains(featureId);
        }

        public void MarkWeakUnlockTipShown(string featureId)
        {
            _shownFeatureTips.Add(featureId);
        }
    }

    /// <summary>
    /// Client-side rewarded/interstitial ad frequency guard + user settings & compliance (F9.5, F9.10).
    /// </summary>
    public sealed class AdAndSettingsState
    {
        public float MusicVolume = 0.8f;
        public float SfxVolume = 1.0f;
        public bool VibrateEnabled = true;
        public QualityTier Quality = QualityTier.Medium;
        public bool AutoFireEnabled = true;
        public bool UseFourWayDpad = false;
        public bool PrivacyPolicyAccepted = false;

        public string AdDateKey = "2026-12-09";
        public int RewardedReviveUsedToday;
        public int RewardedDoubleLootUsedToday;
        public int RewardedPatrolBoostUsedToday;
        public float LastInterstitialTimeSec = -999f;

        public const int MaxDailyReviveAds = 3;
        public const int MaxDailyDoubleLootAds = 5;
        public const int MaxDailyPatrolBoostAds = 3;
        public const float InterstitialCooldownSec = 180f;

        public void SyncDate(string dateKey)
        {
            if (dateKey != AdDateKey)
            {
                AdDateKey = dateKey;
                RewardedReviveUsedToday = 0;
                RewardedDoubleLootUsedToday = 0;
                RewardedPatrolBoostUsedToday = 0;
            }
        }

        public bool CanWatchRewarded(string placement, string dateKey)
        {
            SyncDate(dateKey);
            if (placement == "revive") return RewardedReviveUsedToday < MaxDailyReviveAds;
            if (placement == "double_loot") return RewardedDoubleLootUsedToday < MaxDailyDoubleLootAds;
            if (placement == "patrol_boost") return RewardedPatrolBoostUsedToday < MaxDailyPatrolBoostAds;
            return false;
        }

        /// <summary>
        /// Grants reward ONLY if WeChat SDK onClose reported isEnded == true (F9.5).
        /// </summary>
        public bool RecordRewardedAdResult(string placement, string dateKey, bool isEnded)
        {
            if (!isEnded || !CanWatchRewarded(placement, dateKey)) return false;
            if (placement == "revive") RewardedReviveUsedToday++;
            else if (placement == "double_loot") RewardedDoubleLootUsedToday++;
            else if (placement == "patrol_boost") RewardedPatrolBoostUsedToday++;
            return true;
        }

        public bool CanShowInterstitial(float nowSec)
        {
            return (nowSec - LastInterstitialTimeSec) >= InterstitialCooldownSec;
        }

        public void MarkInterstitialShown(float nowSec)
        {
            LastInterstitialTimeSec = nowSec;
        }
    }
}
