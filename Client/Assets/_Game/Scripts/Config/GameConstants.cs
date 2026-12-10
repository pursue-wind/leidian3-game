using System;

namespace Leidian.Config
{
    /// <summary>
    /// Synced with Config/Datas/global_config.json.
    /// </summary>
    [Serializable]
    public sealed class GlobalConfig
    {
        public float breakBaseMultiplier = 1.2f;       // Q1: 战损默认1.2倍
        public float critBaseMultiplier = 1.5f;        // 默认暴击1.5倍
        public float defaultSuppressRate = 0.03f;      // 压制几率3%
        public float suppressArmorDivisor = 50.0f;     // 压制护甲公式 1/(1+护甲/50)
        public float armorReductionCap = 0.75f;        // Q3: 常规护甲减伤上限75%
        public float resistReductionCap = 0.75f;       // 抗性减伤上限75%
        public float defaultStateMultiplier = 1.2f;    // 状态判定默认1.2倍
        public float ultimateDurationSec = 10.0f;      // 终极技能持续10秒
        public float ultimateChargeSec = 60.0f;        // Q7: 基准60秒充满
        public float ultimateAllStatBonus = 1.0f;      // 全属性提升100%
        public int dodgeMaxCharges = 2;                // Q6: 默认2次闪避充能
        public float dodgeCooldownSec = 3.0f;
        public float dodgeInvincibleSec = 0.35f;
        public float dodgeSpeedMultiplier = 2.8f;
        public float zeroDurabilityEfficiency = 0.5f;  // Q14: 耐久为0时效能-50%
        public float brokenQualityEfficiency = 0.5f;   // 残缺品质效能-50%
        public int maxEnhanceLevel = 15;
        public int maxIllegalModSlots = 1;
        public int maxEffectChainDepth = 5;
        public float timeRewindMaxSec = 2.0f;
        public float timeRewindSnapshotIntervalSec = 0.1f;
        public float powerFormulaScale = 1.0f;
        public int mainDroneSlots = 3;
        public int reserveDroneSlots = 3;

        public static readonly GlobalConfig Default = new GlobalConfig();
    }
}
