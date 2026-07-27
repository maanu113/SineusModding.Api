using System;
using System.Collections.Generic;

namespace SineusModding.Api
{
    public readonly struct DamageSourceEntry
    {
        public readonly string SourceName;
        public readonly float Damage;

        public DamageSourceEntry(string sourceName, float damage)
        {
            SourceName = sourceName;
            Damage = damage;
        }
    }

    public readonly struct PresetLevelEntry
    {
        public readonly PresetInfo Preset;
        public readonly int Level;

        public PresetLevelEntry(PresetInfo preset, int level)
        {
            Preset = preset;
            Level = level;
        }
    }

    /// <summary>
    /// Facade over PlayerStatisticsManager for the local player: kills, damage,
    /// and weapon/passive/item levels resolved to real names via PresetCatalog
    /// instead of raw system-id strings.
    /// </summary>
    public static class LocalPlayerProgress
    {
        public static event Action Changed;

        private static bool _subscribed;

        public static void EnsureSubscribed()
        {
            if (_subscribed)
            {
                return;
            }

            if (SafeGetManager() == null)
            {
                return;
            }

            DamageSourceCapture.EnsureInstalled();

            PlayerStatisticsManager.KillsChanged += (_, __, ___) => Changed?.Invoke();
            PlayerStatisticsManager.DamageBySourceChanged += (_, __, ___, ____) => Changed?.Invoke();
            PlayerStatisticsManager.WeaponLevelChanged += (_, __, ___, ____) => Changed?.Invoke();
            PlayerStatisticsManager.PassiveLevelChanged += (_, __, ___, ____) => Changed?.Invoke();
            PlayerStatisticsManager.ItemLevelChanged += (_, __, ___, ____) => Changed?.Invoke();
            _subscribed = true;
        }

        public static int GetKills()
        {
            PlayerStatisticsManager manager = SafeGetManager();
            return manager == null ? 0 : manager.GetLocalPlayerKills();
        }

        public static float GetTotalDamage()
        {
            float total = 0f;
            foreach (DamageSourceEntry entry in GetDamageBySource())
            {
                total += entry.Damage;
            }
            return total;
        }

        public static List<DamageSourceEntry> GetDamageBySource()
        {
            var result = new List<DamageSourceEntry>();
            var seen = new HashSet<string>(System.StringComparer.Ordinal);
            IReadOnlyDictionary<string, float> captured = DamageSourceCapture.GetLocalDamageBySource();

            PlayerStatisticsManager manager = SafeGetManager();
            if (manager != null)
            {
                foreach (PlayerStatisticsManager.DamageSourceStatEntry entry in manager.GetLocalPlayerDamageBySourceStats())
                {
                    string sourceName = entry.SourceName.ToString();
                    float capturedAmount = captured.TryGetValue(sourceName, out float amount) ? amount : 0f;
                    // Max, not sum: the common case is both agree: this only
                    // matters when the official value is missing/stale because
                    // some other mod's Harmony prefix blocked it (see
                    // DamageSourceCapture) - never double-counts a source that
                    // was tracked normally.
                    result.Add(new DamageSourceEntry(sourceName, System.Math.Max(entry.Damage, capturedAmount)));
                    seen.Add(sourceName);
                }
            }

            // Sources some other mod's Harmony prefix kept out of the game's own
            // synced list entirely still show up here via our own capture.
            foreach (KeyValuePair<string, float> kvp in captured)
            {
                if (!seen.Contains(kvp.Key))
                {
                    result.Add(new DamageSourceEntry(kvp.Key, kvp.Value));
                }
            }

            return result;
        }

        public static List<PresetLevelEntry> GetWeaponLevels() => ResolveLevels(m => m.GetLocalPlayerWeaponLevelStats());

        public static List<PresetLevelEntry> GetPassiveLevels() => ResolveLevels(m => m.GetLocalPlayerPassiveLevelStats());

        public static List<PresetLevelEntry> GetItemLevels() => ResolveLevels(m => m.GetLocalPlayerItemLevelStats());

        private static List<PresetLevelEntry> ResolveLevels(Func<PlayerStatisticsManager, List<PlayerStatisticsManager.PresetLevelStatEntry>> getter)
        {
            var result = new List<PresetLevelEntry>();
            PlayerStatisticsManager manager = SafeGetManager();
            if (manager == null)
            {
                return result;
            }

            foreach (PlayerStatisticsManager.PresetLevelStatEntry entry in getter(manager))
            {
                string id = entry.Key.ToString();
                result.Add(new PresetLevelEntry(PresetCatalog.Resolve(id), entry.Level));
            }
            return result;
        }

        private static PlayerStatisticsManager SafeGetManager()
        {
            try
            {
                return PlayerStatisticsManager.I;
            }
            catch
            {
                return null;
            }
        }
    }
}
