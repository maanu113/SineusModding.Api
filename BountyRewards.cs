using System.Collections.Generic;
using UnityEngine;

namespace SineusModding.Api
{
    /// <summary>
    /// Facade over PlayerCoinCounter / GoldChestsManager for granting rewards
    /// outside of the game's normal drop pipeline (UnitDropModule). Mirrors
    /// how the game's own CoinDropService/CustomItemDropService grant loot on
    /// Unit.unitDiedAllClients: gate on server, then call straight through.
    /// </summary>
    public static class BountyRewards
    {
        private static readonly BepInEx.Logging.ManualLogSource Log =
            BepInEx.Logging.Logger.CreateLogSource("SineusModding.Api.BountyRewards");

        /// <summary>Grants coins to the given team. Safe to call on server or client (PlayerCoinCounter routes it correctly); no-ops before the match's services are spawned.</summary>
        public static void GrantCoins(PlayerTeam team, float amount)
        {
            if (amount <= 0f)
            {
                return;
            }

            PlayerCoinCounter counter = SafeGet(() => PlayerCoinCounter.I);
            if (counter == null)
            {
                Log.LogWarning("GrantCoins: PlayerCoinCounter.I is unavailable - no coins granted.");
                return;
            }

            counter.AddCoins(team, amount);
        }

        /// <summary>Server-only: spawns a free buff chest at the given world position.</summary>
        public static void SpawnFreeChestAt(Vector3 position)
        {
            GoldChestsManager manager = SafeGet(() => GoldChestsManager.I);
            if (manager == null)
            {
                Log.LogWarning("SpawnFreeChestAt: GoldChestsManager.I is unavailable - no chest spawned.");
                return;
            }

            if (!IsServer())
            {
                Log.LogInfo("SpawnFreeChestAt: skipped, this client is not the host (chest is spawned by whichever machine is hosting).");
                return;
            }

            manager.SpawnChestAt(position, BuffChest.ChestType.Free);
            Log.LogInfo($"Spawned free chest at {position}.");
        }

        /// <summary>
        /// Server-only: spawns one random entry from the game's own custom-item
        /// drop table (CustomItemDropService) at the given position, weighted
        /// by each entry's configured drop chance. This is the same table
        /// elite units roll against for their "extra" drop - includes prefabs
        /// like the Magnet pickup and the free building-upgrade item, neither
        /// of which is a plain coin grant, so it needs its own spawn call
        /// separate from GrantCoins.
        /// </summary>
        public static void SpawnRandomCustomDropAt(Vector3 position)
        {
            CustomItemDropService service = SafeGet(() => CustomItemDropService.I);
            if (service == null)
            {
                Log.LogWarning("SpawnRandomCustomDropAt: CustomItemDropService.I is unavailable - no item spawned.");
                return;
            }

            if (!IsServer())
            {
                Log.LogInfo("SpawnRandomCustomDropAt: skipped, this client is not the host (items are spawned by whichever machine is hosting).");
                return;
            }

            GameObject prefab = PickWeightedDropPrefab(service.DropTable);
            if (prefab == null)
            {
                Log.LogInfo("SpawnRandomCustomDropAt: drop table is empty or every entry rolled a miss - nothing spawned this time.");
                return;
            }

            service.SpawnItem(position, prefab);
            Log.LogInfo($"Spawned custom drop '{prefab.name}' at {position}.");
        }

        /// <summary>
        /// Server-only: spawns the game's free building-upgrade pickup at the
        /// given position, if a prefab for it exists in the custom drop table
        /// (identified by its CollectableItemBuilderUpgrade component, not by
        /// drop-table index, since index ordering isn't guaranteed). No-ops if
        /// every co-op player's buildings are already maxed with no open
        /// large building spot left (see AnyBuildingUpgradeAvailable) - the
        /// pickup itself degrades gracefully in that case (falls back to
        /// building an empty spot, or does nothing), but there's no point
        /// spending a scheduled reward on something nobody can use.
        /// </summary>
        public static void SpawnBuildingUpgradeAt(Vector3 position)
        {
            if (!AnyBuildingUpgradeAvailable())
            {
                Log.LogInfo("SpawnBuildingUpgradeAt: skipped, every player's buildings are already maxed with no open building spot left.");
                return;
            }

            SpawnFirstMatchingCustomDrop<CollectableItemBuilderUpgrade>(position, "building upgrade");
        }

        /// <summary>
        /// True if at least one active co-op player has a building that isn't
        /// max level yet, or an empty large building spot that could still be
        /// built - mirrors the exact eligibility check
        /// CollectableItemBuilderUpgrade.OnCollectClientRpc uses when a
        /// player actually picks one up, so "nothing left to upgrade" here
        /// matches what the pickup would do if spawned anyway.
        /// </summary>
        public static bool AnyBuildingUpgradeAvailable()
        {
            try
            {
                PlayerBaseManager baseManager = PlayerBaseManager.I;
                if (baseManager == null)
                {
                    // Unknown state - err on the side of spawning rather than silently withholding a reward.
                    return true;
                }

                foreach (PlayerTeam team in GetActivePlayerTeams())
                {
                    foreach (PlayerBuilding building in baseManager.GetPlayerBuildings(team))
                    {
                        if (building != null && building.LevelModule != null && !building.LevelModule.IsMaxLevel)
                        {
                            return true;
                        }
                    }

                    foreach (BuildingSpot spot in baseManager.GetBuildingSpots(team))
                    {
                        if (spot != null && spot.BuildingSize == BuildingSize.Large_building && !spot.IsBuilt
                            && spot.Interactable != null && spot.Interactable.isEnabled)
                        {
                            return true;
                        }
                    }
                }

                return false;
            }
            catch
            {
                return true;
            }
        }

        /// <summary>Server-only: spawns the game's Magnet pickup (vacuums nearby coins) at the given position, if present in the custom drop table.</summary>
        public static void SpawnMagnetAt(Vector3 position)
        {
            SpawnFirstMatchingCustomDrop<CollectableItemMagnet>(position, "magnet");
        }

        private static void SpawnFirstMatchingCustomDrop<T>(Vector3 position, string logName) where T : Component
        {
            CustomItemDropService service = SafeGet(() => CustomItemDropService.I);
            if (service == null)
            {
                Log.LogWarning($"Spawn{logName}: CustomItemDropService.I is unavailable - nothing spawned.");
                return;
            }

            if (!IsServer())
            {
                Log.LogInfo($"Spawn{logName}: skipped, this client is not the host.");
                return;
            }

            GameObject prefab = null;
            foreach (CustomItemDropService.CustomDropEntry entry in service.DropTable)
            {
                if (entry != null && entry.prefab != null && entry.prefab.GetComponent<T>() != null)
                {
                    prefab = entry.prefab;
                    break;
                }
            }

            if (prefab == null)
            {
                Log.LogInfo($"SpawnFirstMatchingCustomDrop: no {logName} prefab found in the drop table - nothing spawned.");
                return;
            }

            service.SpawnItem(position, prefab);
            Log.LogInfo($"Spawned {logName} ('{prefab.name}') at {position}.");
        }

        private static GameObject PickWeightedDropPrefab(List<CustomItemDropService.CustomDropEntry> dropTable)
        {
            float total = 0f;
            foreach (CustomItemDropService.CustomDropEntry entry in dropTable)
            {
                if (entry != null && entry.prefab != null && entry.dropChancePercent > 0f)
                {
                    total += entry.dropChancePercent;
                }
            }

            if (total <= 0f)
            {
                return null;
            }

            float roll = Random.Range(0f, total);
            float cumulative = 0f;
            foreach (CustomItemDropService.CustomDropEntry entry in dropTable)
            {
                if (entry == null || entry.prefab == null || entry.dropChancePercent <= 0f)
                {
                    continue;
                }
                cumulative += entry.dropChancePercent;
                if (roll <= cumulative)
                {
                    return entry.prefab;
                }
            }

            return null;
        }

        /// <summary>The local player's current team, or PlayerTeam.Neutral if unavailable.</summary>
        public static PlayerTeam GetLocalPlayerTeam()
        {
            try
            {
                PlayerGameDataManager manager = PlayerGameDataManager.I;
                return manager == null ? PlayerTeam.Neutral : manager.localPlayerTeam;
            }
            catch
            {
                return PlayerTeam.Neutral;
            }
        }

        /// <summary>
        /// World position of the middle of the given team's base, or false if
        /// that team has no buildings right now (base manager unavailable, or
        /// nothing built yet).
        ///
        /// This is the centroid (average position) of every one of the
        /// team's buildings, not a single named "main building" - there's no
        /// such single building in this game's data: HouseType has a "Keep"
        /// value, but it's never actually present on any real base (logged
        /// and confirmed live - a team's buildings came back as
        /// [Mage_Tower, Tower x6, Forge, Arsenal], no Keep at all, so it's
        /// seemingly unused/vestigial content). Unit.isKeyBuilding looked
        /// promising but serves a different purpose entirely (excluding
        /// certain buildings from PlayerBaseManager's base-wipe detection),
        /// and the Unit it lives on isn't reliably positioned in world space
        /// (observed spawning reward pickups at (0,0,0) and other
        /// inconsistent positions when keyed off that). Averaging every
        /// building's own transform sidesteps needing to identify any one
        /// building as "the" main one, and lands solidly inside the base
        /// cluster regardless of its layout.
        /// </summary>
        public static bool TryGetBaseCenterPosition(PlayerTeam team, out Vector3 position)
        {
            position = default;
            try
            {
                PlayerBaseManager baseManager = PlayerBaseManager.I;
                if (baseManager == null)
                {
                    return false;
                }

                Vector3 sum = Vector3.zero;
                int count = 0;
                foreach (PlayerBuilding building in baseManager.GetPlayerBuildings(team))
                {
                    if (building == null)
                    {
                        continue;
                    }
                    sum += building.transform.position;
                    count++;
                }

                if (count == 0)
                {
                    return false;
                }

                position = sum / count;
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// World position of the middle of the first active player team's
        /// base found with any buildings (co-op safe - checks every active
        /// team, not just the local one), or false if none has any.
        /// </summary>
        public static bool TryGetAnyBaseCenterPosition(out Vector3 position)
        {
            foreach (PlayerTeam team in GetActivePlayerTeams())
            {
                if (TryGetBaseCenterPosition(team, out position))
                {
                    return true;
                }
            }
            position = default;
            return false;
        }

        /// <summary>
        /// Distinct teams of every currently-spawned player unit (co-op safe:
        /// covers every player in the session, not just the local one).
        /// </summary>
        public static List<PlayerTeam> GetActivePlayerTeams()
        {
            var teams = new List<PlayerTeam>();
            try
            {
                PlayerGameDataManager manager = PlayerGameDataManager.I;
                if (manager == null)
                {
                    return teams;
                }

                foreach (Unit unit in manager.GetAllPlayerUnits())
                {
                    if (unit != null && !teams.Contains(unit.Team))
                    {
                        teams.Add(unit.Team);
                    }
                }
            }
            catch
            {
                // Leave whatever was collected before the failure.
            }
            return teams;
        }

        /// <summary>
        /// Server-only: grants the given amount of coins to every active
        /// player's team (co-op: everyone benefits from a bounty kill, not
        /// just whoever's client happened to land the killing blow).
        /// </summary>
        private static bool _loggedClientSkip;

        public static void GrantCoinsToAllPlayers(float amount)
        {
            if (amount <= 0f)
            {
                return;
            }

            if (!IsServer())
            {
                // This fires on every kill on a non-host client - log it once per
                // session, not every time, or a busy endless wave floods the log
                // (and the file I/O behind it) badly enough to visibly stutter the game.
                if (!_loggedClientSkip)
                {
                    _loggedClientSkip = true;
                    Log.LogInfo("GrantCoinsToAllPlayers: skipped, this client is not the host (rewards are granted by whichever machine is hosting). This will not be logged again this session.");
                }
                return;
            }

            List<PlayerTeam> teams = GetActivePlayerTeams();
            foreach (PlayerTeam team in teams)
            {
                GrantCoins(team, amount);
            }
        }

        private static bool IsServer()
        {
            try
            {
                return Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsServer;
            }
            catch
            {
                return false;
            }
        }

        private static T SafeGet<T>(System.Func<T> getter) where T : class
        {
            try
            {
                return getter();
            }
            catch
            {
                return null;
            }
        }
    }
}
