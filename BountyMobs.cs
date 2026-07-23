using System;
using System.Collections.Generic;
using UnityEngine;

namespace SineusModding.Api
{
    public readonly struct BountyKillInfo
    {
        public readonly Vector3 Position;

        public BountyKillInfo(Vector3 position)
        {
            Position = position;
        }
    }

    /// <summary>
    /// Tracks units spawned during the endless post-boss "final wave" and
    /// reports when one of them dies (Unit.unitDiedAllClients), so mods can
    /// grant bonus rewards for surviving it.
    ///
    /// Hooked via PlayerSurvivalSpawner.OnSurvivalEnemySpawned (fired right
    /// after each unit's NetworkObject actually spawns) - this is the
    /// general survival-enemy spawner for the WHOLE match, not just the
    /// final wave, so spawns are additionally gated on
    /// DayNightController.I.IsEndlessNight (the same flag
    /// SurvivalSpawnService checks to switch to its finalWavePool) and boss
    /// spawns are excluded via Unit.isBoss.
    ///
    /// NOTE (Patch 1.1): IsEndlessNight only goes true AFTER the new ~2
    /// minute Siege Wave ends (see DayNightController._isFinalBossSiegeNet /
    /// MatchObjective.IsFinalBossSiege) - siege-phase enemy waves are not
    /// tracked here at all, by design (they're regular attackers on the
    /// Beacon/buildings, not the endless horde). Consumers that want a
    /// "post-boss phase" signal spanning both the siege and the endless
    /// wave should combine this with MatchObjective.IsFinalBossSiege rather
    /// than assuming TrackedAliveCount/kill feed alone covers the whole
    /// post-boss experience.
    /// </summary>
    public static class BountyMobs
    {
        /// <summary>Raised when a final-wave-spawned (non-boss) unit dies, on every client (mirrors Unit.unitDiedAllClients).</summary>
        public static event Action<BountyKillInfo> BountyUnitKilled;

        private static readonly HashSet<Unit> TrackedUnits = new HashSet<Unit>();
        private static bool _subscribed;

        private static readonly BepInEx.Logging.ManualLogSource Log =
            BepInEx.Logging.Logger.CreateLogSource("SineusModding.Api.BountyMobs");

        public static void EnsureSubscribed()
        {
            if (_subscribed)
            {
                return;
            }

            PlayerSurvivalSpawner.OnSurvivalEnemySpawned += OnSurvivalUnitSpawned;
            Unit.unitDiedAllClients += OnUnitDied;
            _subscribed = true;
            Log.LogInfo("Subscribed to PlayerSurvivalSpawner.OnSurvivalEnemySpawned and Unit.unitDiedAllClients.");
        }

        /// <summary>Number of tracked units currently alive.</summary>
        public static int TrackedAliveCount => TrackedUnits.Count;

        private static void OnSurvivalUnitSpawned(Unit unit)
        {
            if (unit == null || unit.isBoss || !IsEndlessNight())
            {
                return;
            }

            TrackedUnits.Add(unit);
        }

        private static bool IsEndlessNight()
        {
            try
            {
                return DayNightController.I != null && DayNightController.I.IsEndlessNight;
            }
            catch
            {
                return false;
            }
        }

        private static void OnUnitDied(Unit unit)
        {
            if (unit == null)
            {
                return;
            }

            if (!TrackedUnits.Remove(unit))
            {
                // Not one of ours (a normal enemy, a finite lair's mob, a boss, or player death) - expected, stay quiet.
                return;
            }

            Vector3 position = unit.transform != null ? unit.transform.position : Vector3.zero;
            BountyUnitKilled?.Invoke(new BountyKillInfo(position));
        }
    }
}
