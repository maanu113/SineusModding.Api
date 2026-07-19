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
            PlayerStatisticsManager manager = SafeGetManager();
            if (manager == null)
            {
                return result;
            }

            foreach (PlayerStatisticsManager.DamageSourceStatEntry entry in manager.GetLocalPlayerDamageBySourceStats())
            {
                result.Add(new DamageSourceEntry(entry.SourceName.ToString(), entry.Damage));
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
