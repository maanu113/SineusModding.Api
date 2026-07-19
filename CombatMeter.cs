using System.Collections.Generic;
using UnityEngine;

namespace SineusModding.Api
{
    /// <summary>
    /// Client-side rolling combat meter for the local player: DPS, kills-per-minute,
    /// and "in-combat" damage burst tracking, derived by sampling the cumulative
    /// totals from <see cref="LocalPlayerProgress"/> over time. Modeled after the
    /// Risk of Rain 2 mod LookingGlass's DPSMeter (rolling window damage /
    /// DPS_MAX_TIME, combo/current-combat-damage that resets after a few seconds
    /// without a hit).
    ///
    /// The game's own PlayerStatisticsManager only tracks match-lifetime totals
    /// (total kills, total damage) - there's no rolling recent-DPS data anywhere
    /// in the game, so this has to be computed client-side by recording samples
    /// over time and trimming anything older than the window.
    /// </summary>
    public static class CombatMeter
    {
        private const float DpsWindowSeconds = 10f;
        private const float CombatBurstIdleSeconds = 3f;

        private readonly struct Sample
        {
            public readonly float Time;
            public readonly float CumulativeDamage;
            public readonly int CumulativeKills;

            public Sample(float time, float cumulativeDamage, int cumulativeKills)
            {
                Time = time;
                CumulativeDamage = cumulativeDamage;
                CumulativeKills = cumulativeKills;
            }
        }

        private static readonly List<Sample> Samples = new List<Sample>();

        private static float lastCumulativeDamage;
        private static float lastDamageTime = -999f;
        private static float burstStartDamage;
        private static float burstStartTime = -999f;

        private static float lastSampleTime = -999f;

        /// <summary>Records a sample of the current cumulative damage/kills. Cheap; call once per frame (throttled internally).</summary>
        public static void Tick()
        {
            float now = Time.unscaledTime;
            if (now - lastSampleTime < 0.1f)
            {
                return;
            }
            lastSampleTime = now;

            float cumulativeDamage = LocalPlayerProgress.GetTotalDamage();
            int cumulativeKills = LocalPlayerProgress.GetKills();

            if (cumulativeDamage > lastCumulativeDamage)
            {
                if (now - lastDamageTime > CombatBurstIdleSeconds)
                {
                    burstStartDamage = lastCumulativeDamage;
                    burstStartTime = now;
                }
                lastDamageTime = now;
            }
            lastCumulativeDamage = cumulativeDamage;

            Samples.Add(new Sample(now, cumulativeDamage, cumulativeKills));

            float cutoff = now - DpsWindowSeconds;
            int removeCount = 0;
            while (removeCount < Samples.Count && Samples[removeCount].Time < cutoff)
            {
                removeCount++;
            }
            if (removeCount > 0)
            {
                Samples.RemoveRange(0, removeCount);
            }
        }

        /// <summary>Damage dealt per second, averaged over the last ~10 seconds.</summary>
        public static float GetDps()
        {
            if (Samples.Count < 2)
            {
                return 0f;
            }

            Sample oldest = Samples[0];
            Sample newest = Samples[Samples.Count - 1];
            float elapsed = newest.Time - oldest.Time;
            if (elapsed <= 0.01f)
            {
                return 0f;
            }

            return (newest.CumulativeDamage - oldest.CumulativeDamage) / elapsed;
        }

        /// <summary>Kills per minute, averaged over the last ~10 seconds.</summary>
        public static float GetKillsPerMinute()
        {
            if (Samples.Count < 2)
            {
                return 0f;
            }

            Sample oldest = Samples[0];
            Sample newest = Samples[Samples.Count - 1];
            float elapsed = newest.Time - oldest.Time;
            if (elapsed <= 0.01f)
            {
                return 0f;
            }

            return (newest.CumulativeKills - oldest.CumulativeKills) / elapsed * 60f;
        }

        /// <summary>Total damage dealt in the current unbroken combat burst (resets after ~3s without dealing damage).</summary>
        public static float GetCurrentComboDamage()
        {
            bool inCombat = Time.unscaledTime - lastDamageTime <= CombatBurstIdleSeconds;
            if (!inCombat)
            {
                return 0f;
            }
            return Mathf.Max(0f, lastCumulativeDamage - burstStartDamage);
        }

        /// <summary>How many seconds since the local player last dealt damage.</summary>
        public static float GetTimeSinceLastHit()
        {
            if (lastDamageTime < 0f)
            {
                return -1f;
            }
            return Mathf.Max(0f, Time.unscaledTime - lastDamageTime);
        }
    }
}
