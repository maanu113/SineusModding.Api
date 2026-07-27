using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;

namespace SineusModding.Api
{
    public readonly struct PresetInfo
    {
        public readonly string SystemId;
        public readonly string DisplayName;
        public readonly Sprite Icon;

        public PresetInfo(string systemId, string displayName, Sprite icon)
        {
            SystemId = systemId;
            DisplayName = displayName;
            Icon = icon;
        }

        public static PresetInfo Unknown(string systemId) => new PresetInfo(systemId, systemId, null);
    }

    /// <summary>
    /// Resolves weapon/passive/item system IDs (the raw strings/keys exposed by
    /// PlayerStatisticsManager - normalized WeaponType/PassiveType/etc enum names,
    /// e.g. "Toxic_Bomb") to their real display name and icon, by reading
    /// TeamUnitBuffPresetService's preset catalog once and caching the result.
    /// Call <see cref="Refresh"/> after a match/service (re)spawns if presets
    /// might have changed; normally you only need <see cref="Resolve"/>.
    ///
    /// TeamUnitBuffPresetService only lists presets usable as reward/upgrade
    /// choices, though - a hero's default starting weapon (never offered as a
    /// pick) has no entry there at all, so the cache alone can't name every
    /// currently-equipped weapon. The game names things in the UI via a
    /// completely separate, more fundamental path: a "Sineus_lore" localization
    /// table entry keyed by the same raw enum name (see
    /// TeamUnitBuffPreset.GetLocalizedBuffName / TeamUnitWeaponUnlockPreset.
    /// GetLocalizedName in the game's own code) - so Resolve falls back to
    /// querying that table directly by system id when the preset cache misses.
    /// </summary>
    public static class PresetCatalog
    {
        private const string LocalizationTable = "Sineus_lore";

        private static Dictionary<string, PresetInfo> _cache;

        public static PresetInfo Resolve(string systemId)
        {
            if (string.IsNullOrEmpty(systemId))
            {
                return PresetInfo.Unknown(systemId);
            }

            EnsureBuilt();

            if (_cache.TryGetValue(systemId, out PresetInfo info))
            {
                return info;
            }

            string localizedName = TryLocalize(systemId);
            return localizedName != null
                ? new PresetInfo(systemId, localizedName, null)
                : PresetInfo.Unknown(systemId);
        }

        /// <summary>Looks up systemId directly in the "Sineus_lore" table the game itself uses for weapon/passive/item names, bypassing the preset catalog entirely. Null if there's no such entry or localization isn't ready.</summary>
        private static string TryLocalize(string systemId)
        {
            try
            {
                string localized = new LocalizedString(LocalizationTable, systemId).GetLocalizedString();
                return string.IsNullOrEmpty(localized) || localized == systemId ? null : localized;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Forces a rebuild of the ID -> preset cache on the next Resolve call.</summary>
        public static void Invalidate()
        {
            _cache = null;
        }

        /// <summary>Eagerly (re)builds the cache now, if the preset service is available.</summary>
        public static void Refresh()
        {
            _cache = BuildCache();
        }

        private static void EnsureBuilt()
        {
            // An empty cache almost always means TeamUnitBuffPresetService wasn't
            // ready yet the first time this ran (e.g. called once from the main
            // menu before a match/service exists) - retry every call until it
            // actually has entries, rather than permanently freezing on an empty
            // cache and falling back to raw system ids forever.
            if (_cache == null || _cache.Count == 0)
            {
                _cache = BuildCache() ?? new Dictionary<string, PresetInfo>();
            }
        }

        private static Dictionary<string, PresetInfo> BuildCache()
        {
            TeamUnitBuffPresetService service;
            try
            {
                service = TeamUnitBuffPresetService.I;
            }
            catch
            {
                return null;
            }

            if (service == null)
            {
                return null;
            }

            var result = new Dictionary<string, PresetInfo>(StringComparer.Ordinal);
            foreach (TeamUnitBuffPreset preset in service.GetAllPresets())
            {
                if (preset == null)
                {
                    continue;
                }

                string id = preset.SystemId;
                if (string.IsNullOrEmpty(id))
                {
                    continue;
                }

                string name = SafeLocalizedName(preset);
                result[id] = new PresetInfo(id, name, preset.icon);
            }

            return result;
        }

        private static string SafeLocalizedName(TeamUnitBuffPreset preset)
        {
            try
            {
                string localized = preset.GetLocalizedName();
                return string.IsNullOrEmpty(localized) ? preset.displayName : localized;
            }
            catch
            {
                return preset.displayName;
            }
        }
    }
}
