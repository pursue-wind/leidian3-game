using System;

namespace Leidian.Meta
{
    /// <summary>
    /// Patrol & Endless formulas shared with Go server (F8.3 & F8.4).
    /// Higher combat power monotonically reduces patrol duration.
    /// </summary>
    public static class PatrolAndEndlessFormula
    {
        public static int ComputePatrolDurationSec(int stageId, int recommendedPower, int playerPower)
        {
            const int baseDurationSec = 3600; // 1 hour baseline
            const int minDurationSec = 300;   // 5 minute floor
            double ratio = Math.Max(0.5, (double)Math.Max(1, playerPower) / Math.Max(1, recommendedPower));
            int dur = (int)Math.Round(baseDurationSec / Math.Pow(ratio, 0.75));
            if (dur < minDurationSec) dur = minDurationSec;
            if (dur > baseDurationSec * 2) dur = baseDurationSec * 2;
            return dur;
        }

        public static long ComputePatrolGoldReward(int stageId)
        {
            return 200L + stageId * 45L;
        }

        public static long ComputeEndlessScore(int waveReached, int clearTimeSec)
        {
            // Higher wave dominates; faster time breaks ties
            int clampedTime = Math.Max(1, Math.Min(99999, clearTimeSec));
            return (long)waveReached * 100000L + (100000L - clampedTime);
        }
    }
}
