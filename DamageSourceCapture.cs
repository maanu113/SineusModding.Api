using System.Collections.Generic;
using HarmonyLib;

namespace SineusModding.Api
{
    /// <summary>
    /// Independently captures raw (team, sourceName, amount) damage events straight
    /// from PlayerStatisticsManager.AddDamage via our own Harmony prefix, instead of
    /// relying solely on the game's own synced damage-by-source NetworkList.
    ///
    /// Why: other installed mods can patch AddDamage themselves and return false
    /// from their own Harmony prefix to skip the ORIGINAL method entirely - e.g.
    /// the separate DpsMeter mod's AddDamagePatch treats any source whose name
    /// contains "bomb" as a duplicate-tracking guard for its own bomb-pickup
    /// mechanic, which also matches the "Acid Bomb" weapon (WeaponType.Toxic_Bomb)
    /// by pure substring coincidence - and skips calling AddDamage's real body when
    /// it matches, so the game's own damage-by-source list (and therefore its
    /// ESC-menu stats display too) never records that weapon's damage at all while
    /// DpsMeter is installed. Harmony still invokes every mod's registered prefix
    /// regardless of what any other prefix returns, so our own prefix here still
    /// observes the raw call and can record it independently of whether some other
    /// mod's prefix later cancels the original method.
    /// </summary>
    public static class DamageSourceCapture
    {
        private static readonly Dictionary<string, float> LocalDamageBySource =
            new Dictionary<string, float>(System.StringComparer.Ordinal);

        private static Harmony _harmony;
        private static PlayerStatisticsManager _lastManager;

        public static void EnsureInstalled()
        {
            if (_harmony != null)
            {
                return;
            }

            _harmony = new Harmony("com.community.sineusmodding.api.damagesourcecapture");
            _harmony.Patch(
                AccessTools.Method(typeof(PlayerStatisticsManager), "AddDamage"),
                prefix: new HarmonyMethod(typeof(DamageSourceCapture), nameof(OnAddDamage)));
        }

        private static void OnAddDamage(PlayerStatisticsManager __instance, PlayerTeam team, string sourceName, float amount)
        {
            // A new match spawns a new PlayerStatisticsManager - drop stale totals
            // from whatever match we captured previously.
            if (!ReferenceEquals(__instance, _lastManager))
            {
                _lastManager = __instance;
                LocalDamageBySource.Clear();
            }

            if (amount <= 0f || string.IsNullOrEmpty(sourceName))
            {
                return;
            }

            PlayerGameDataManager gameData;
            try
            {
                gameData = PlayerGameDataManager.I;
            }
            catch
            {
                return;
            }
            if (gameData == null || team != gameData.localPlayerTeam)
            {
                return;
            }

            LocalDamageBySource.TryGetValue(sourceName, out float current);
            LocalDamageBySource[sourceName] = current + amount;
        }

        /// <summary>Our own independently-captured cumulative damage per source, for the local player only.</summary>
        public static IReadOnlyDictionary<string, float> GetLocalDamageBySource() => LocalDamageBySource;
    }
}
