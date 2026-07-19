using System;
using System.Collections.Generic;
using UnityEngine;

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
    /// PlayerStatisticsManager) to their real display name and icon, by reading
    /// TeamUnitBuffPresetService's preset catalog once and caching the result.
    /// Call <see cref="Refresh"/> after a match/service (re)spawns if presets
    /// might have changed; normally you only need <see cref="Resolve"/>.
    /// </summary>
    public static class PresetCatalog
    {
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

            return PresetInfo.Unknown(systemId);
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
            if (_cache == null)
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
