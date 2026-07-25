using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using UnityEngine;

namespace SineusModding.Api
{
    /// <summary>
    /// Shared helper for creating the dynamic OS font used by every mod's IMGUI panels
    /// (LiveStatsOverlay, EndlessBounty, UpdateNotice).
    /// </summary>
    public static class UiFont
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("SineusModding.Api.UiFont");

        private static readonly string[] LinuxFallbacks =
        {
            "Noto Sans", "DejaVu Sans", "Liberation Sans", "Ubuntu", "Cantarell", "FreeSans"
        };

        private static HashSet<string> installedFontNames;

        /// <summary>
        /// Creates a dynamic OS font from the first name in <paramref name="preferredNames"/>
        /// that is actually installed, falling back to common Linux desktop fonts (for games
        /// running natively or under Proton, where Windows-only names like "Segoe UI" resolve
        /// to a name but no backing font face - which otherwise makes Unity's text rasterizer
        /// fail every glyph draw and can eventually crash the renderer), and finally to Unity's
        /// built-in GUI font (null) if nothing usable is found. Windows behavior is unchanged:
        /// there, the preferred names are normally installed and get picked first, same as before.
        /// </summary>
        public static Font CreateSafe(string[] preferredNames, int fontSize)
        {
            try
            {
                EnsureInstalledFontNamesLoaded();

                string chosen = preferredNames.FirstOrDefault(installedFontNames.Contains)
                    ?? LinuxFallbacks.FirstOrDefault(installedFontNames.Contains);

                if (chosen == null)
                {
                    Log.LogWarning("No usable OS font found among preferred or fallback names; using Unity's built-in GUI font.");
                    return null;
                }

                var font = Font.CreateDynamicFontFromOSFont(chosen, fontSize);
                if (font != null)
                {
                    font.hideFlags = HideFlags.HideAndDontSave;
                }
                return font;
            }
            catch (Exception e)
            {
                Log.LogWarning($"Failed to create OS font, falling back to Unity's built-in GUI font: {e}");
                return null;
            }
        }

        private static void EnsureInstalledFontNamesLoaded()
        {
            if (installedFontNames != null)
            {
                return;
            }

            try
            {
                installedFontNames = new HashSet<string>(Font.GetOSInstalledFontNames(), StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception e)
            {
                Log.LogWarning($"Could not enumerate OS installed fonts: {e}");
                installedFontNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }
        }
    }
}
