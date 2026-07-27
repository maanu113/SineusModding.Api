using System.Collections.Generic;
using UnityEngine;

namespace SineusModding.Api
{
    public readonly struct WeaponCombatEntry
    {
        public readonly string SourceId;
        public readonly PresetInfo Preset;
        public readonly float Dps;
        public readonly int Kills;
        public readonly float TotalDamage;

        public WeaponCombatEntry(string sourceId, PresetInfo preset, float dps, int kills, float totalDamage)
        {
            SourceId = sourceId;
            Preset = preset;
            Dps = dps;
            Kills = kills;
            TotalDamage = totalDamage;
        }
    }

    /// <summary>
    /// Per-weapon (per damage-source) breakdown of the local player's rolling DPS
    /// and kill count, built on top of the same cumulative totals
    /// <see cref="LocalPlayerProgress"/> and <see cref="CombatMeter"/> already use.
    ///
    /// The game only tracks damage-by-source (synced, per <see cref="LocalPlayerProgress.GetDamageBySource"/>) -
    /// there's no kills-by-source anywhere in PlayerStatisticsManager. Kills are
    /// therefore attributed heuristically: whichever source's cumulative damage
    /// increased the most in the same sample tick as a kill is credited with that
    /// kill. This is an approximation (simultaneous hits from two sources in the
    /// same ~0.1s tick can misattribute a kill) but is the best signal available
    /// without server-side changes, and matches CombatMeter's own "good enough,
    /// client-derived" approach.
    ///
    /// Damage-by-source is keyed by WeaponDefinitionBase.SourceName, which -
    /// despite the field's name, WeaponStats.DisplayName - is a WeaponType enum
    /// value, not a localized string. .ToString() on it yields the enum member's
    /// own name (e.g. "ToxicBomb"), which is also exactly the string
    /// PresetCatalog/PresetInfo.SystemId is keyed by (both ultimately trace back
    /// to the same NormalizeSourceName(weaponType.ToString()) convention the game
    /// uses for weapon-level tracking) - so matching must use SystemId, not
    /// DisplayName. For most weapons the enum name and the player-facing display
    /// name happen to be identical single words (e.g. "Dagger"), which is why this
    /// mismatch is easy to miss; it only breaks visibly for a weapon whose display
    /// name was written/localized differently from its enum name (e.g. the
    /// "Acid Bomb" weapon is internally WeaponType.ToxicBomb).
    ///
    /// Separately, some weapons (WeaponDefinitionBase.sourceNameFromOwner = true)
    /// report the hero's unit name as the damage source instead of the weapon's
    /// own name/SystemId - handled in <see cref="GetEntries"/> as a fallback when
    /// unambiguous (exactly one equipped weapon with no source of its own); left
    /// unresolved (0/0) if two or more such weapons are equipped at once, since
    /// there's no way to split the combined hero-name damage between them.
    /// </summary>
    public static class WeaponCombatMeter
    {
        private const float DpsWindowSeconds = 10f;
        private const float SampleInterval = 0.1f;

        private readonly struct Sample
        {
            public readonly float Time;
            public readonly float CumulativeDamage;

            public Sample(float time, float cumulativeDamage)
            {
                Time = time;
                CumulativeDamage = cumulativeDamage;
            }
        }

        private class SourceState
        {
            public readonly List<Sample> Samples = new List<Sample>();
            public float LastCumulativeDamage;
            public int Kills;
        }

        private static readonly Dictionary<string, SourceState> Sources =
            new Dictionary<string, SourceState>(System.StringComparer.Ordinal);

        private static readonly HashSet<string> LoggedSources = new HashSet<string>(System.StringComparer.Ordinal);

        private static readonly BepInEx.Logging.ManualLogSource Log =
            BepInEx.Logging.Logger.CreateLogSource("SineusModding.Api.WeaponCombatMeter");

        private static float lastSampleTime = -999f;
        private static float lastTotalDamageSeen;
        private static int lastTotalKillsSeen;

        /// <summary>Records a sample of each source's cumulative damage/kills. Cheap; call once per frame (throttled internally).</summary>
        public static void Tick()
        {
            float now = Time.unscaledTime;
            if (now - lastSampleTime < SampleInterval)
            {
                return;
            }
            lastSampleTime = now;

            List<DamageSourceEntry> bySource = LocalPlayerProgress.GetDamageBySource();
            int totalKills = LocalPlayerProgress.GetKills();
            float totalDamage = 0f;
            foreach (DamageSourceEntry entry in bySource)
            {
                totalDamage += entry.Damage;
            }

            // A new match resets the game's cumulative totals to 0 - detect that
            // and drop all client-side tracked state instead of carrying over
            // stale per-source samples/kills from the previous match.
            if (totalDamage < lastTotalDamageSeen || totalKills < lastTotalKillsSeen)
            {
                Reset();
            }
            lastTotalDamageSeen = totalDamage;

            int killDelta = totalKills - lastTotalKillsSeen;
            lastTotalKillsSeen = totalKills;

            string bestSource = null;
            float bestDelta = 0f;

            foreach (DamageSourceEntry entry in bySource)
            {
                LogSourceOnceIfNew(entry.SourceName);

                SourceState state = GetOrCreate(entry.SourceName);
                float delta = entry.Damage - state.LastCumulativeDamage;
                state.LastCumulativeDamage = entry.Damage;
                state.Samples.Add(new Sample(now, entry.Damage));
                TrimSamples(state, now);

                if (delta > bestDelta)
                {
                    bestDelta = delta;
                    bestSource = entry.SourceName;
                }
            }

            if (killDelta > 0 && bestSource != null)
            {
                Sources[bestSource].Kills += killDelta;
            }
        }

        /// <summary>
        /// Per-weapon DPS/kills/total-damage for the weapons currently in your
        /// loadout, sorted by total damage descending. Scoped to
        /// <see cref="LocalPlayerProgress.GetWeaponLevels"/> (the same list the
        /// "[weapons]" token uses) rather than every source ever recorded, so a
        /// weapon dropped/rerolled out of your loadout stops appearing immediately
        /// instead of lingering with its last-known stats. A currently-equipped
        /// weapon that hasn't dealt damage yet this match still appears, at 0/0.
        /// </summary>
        public static List<WeaponCombatEntry> GetEntries()
        {
            float now = Time.unscaledTime;
            List<PresetLevelEntry> weapons = LocalPlayerProgress.GetWeaponLevels();

            // Damage-by-source is keyed by WeaponDefinitionBase.SourceName, which
            // is weaponStats.DisplayName.ToString() - and DisplayName is a
            // WeaponType enum, so that's the enum member's own name (e.g.
            // "ToxicBomb"), not the localized display text ("Acid Bomb"). SystemId
            // is built from that same enum-name convention, so it's the correct
            // key to match against - DisplayName only worked by coincidence for
            // weapons whose enum name and display text are the same word.
            var states = new SourceState[weapons.Count];
            var unmatched = new List<int>();
            for (int i = 0; i < weapons.Count; i++)
            {
                if (Sources.TryGetValue(weapons[i].Preset.SystemId, out SourceState state))
                {
                    states[i] = state;
                }
                else
                {
                    unmatched.Add(i);
                }
            }

            // Some weapons (WeaponDefinitionBase.sourceNameFromOwner = true)
            // attribute their damage to the hero's own unit name instead of their
            // own SystemId. When exactly one equipped weapon has no source of its
            // own and there's an unclaimed source entry matching the hero's unit
            // name, it's unambiguous: that leftover entry must be the unmatched
            // weapon's.
            if (unmatched.Count == 1
                && LocalPlayerStats.TryGetLocalUnitName(out string heroName)
                && Sources.TryGetValue(heroName, out SourceState heroState))
            {
                states[unmatched[0]] = heroState;
            }
            else if (unmatched.Count > 0)
            {
                LogUnmatchedOnce(weapons, unmatched);
            }

            var result = new List<WeaponCombatEntry>(weapons.Count);
            for (int i = 0; i < weapons.Count; i++)
            {
                float dps = 0f;
                int kills = 0;
                float totalDamage = 0f;

                SourceState state = states[i];
                if (state != null)
                {
                    TrimSamples(state, now);
                    dps = GetDps(state, now);
                    kills = state.Kills;
                    totalDamage = state.LastCumulativeDamage;
                }

                result.Add(new WeaponCombatEntry(weapons[i].Preset.SystemId, weapons[i].Preset, dps, kills, totalDamage));
            }

            result.Sort((a, b) => b.TotalDamage.CompareTo(a.TotalDamage));
            return result;
        }

        /// <summary>
        /// Debug aid for tracking down weapons whose damage doesn't attribute
        /// correctly (see the Acid Bomb-style gap documented on this class): logs
        /// each distinct damage-source name exactly once, the first time it's seen,
        /// so a BepInEx log capture from a real match shows the raw source strings
        /// the game actually reports - no guessing needed about what a given
        /// weapon's damage shows up as.
        /// </summary>
        private static void LogSourceOnceIfNew(string sourceName)
        {
            if (!LoggedSources.Add(sourceName))
            {
                return;
            }

            string heroInfo = LocalPlayerStats.TryGetLocalUnitName(out string heroName)
                ? $"\"{heroName}\""
                : "N/A";
            Log.LogInfo($"[WeaponCombatMeter] new damage source: \"{sourceName}\" (local hero unit name: {heroInfo})");
        }

        /// <summary>Debug aid: logs (once per distinct situation) why the hero-name reattribution didn't fire, to help track down attribution gaps like Acid Bomb's.</summary>
        private static void LogUnmatchedOnce(List<PresetLevelEntry> weapons, List<int> unmatched)
        {
            var names = new List<string>();
            foreach (int i in unmatched)
            {
                names.Add(weapons[i].Preset.DisplayName);
            }
            string key = "unmatched:" + string.Join(",", names);
            if (!LoggedSources.Add(key))
            {
                return;
            }

            bool haveHeroName = LocalPlayerStats.TryGetLocalUnitName(out string heroName);
            bool heroHasSource = haveHeroName && Sources.ContainsKey(heroName);
            Log.LogInfo(
                $"[WeaponCombatMeter] {unmatched.Count} equipped weapon(s) with no damage-source match: [{string.Join(", ", names)}]. "
                + $"Hero unit name: {(haveHeroName ? $"\"{heroName}\"" : "N/A")}, has its own damage entry: {heroHasSource}. "
                + $"Known damage sources: [{string.Join(", ", Sources.Keys)}]");
        }

        private static float GetDps(SourceState state, float now)
        {
            if (state.Samples.Count < 2)
            {
                return 0f;
            }

            Sample oldest = state.Samples[0];
            Sample newest = state.Samples[state.Samples.Count - 1];
            float elapsed = newest.Time - oldest.Time;
            if (elapsed <= 0.01f)
            {
                return 0f;
            }

            return Mathf.Max(0f, (newest.CumulativeDamage - oldest.CumulativeDamage) / elapsed);
        }

        private static void TrimSamples(SourceState state, float now)
        {
            float cutoff = now - DpsWindowSeconds;
            int removeCount = 0;
            while (removeCount < state.Samples.Count && state.Samples[removeCount].Time < cutoff)
            {
                removeCount++;
            }
            if (removeCount > 0)
            {
                state.Samples.RemoveRange(0, removeCount);
            }
        }

        private static SourceState GetOrCreate(string sourceId)
        {
            if (!Sources.TryGetValue(sourceId, out SourceState state))
            {
                state = new SourceState();
                Sources[sourceId] = state;
            }
            return state;
        }

        private static void Reset()
        {
            Sources.Clear();
            lastTotalDamageSeen = 0f;
            lastTotalKillsSeen = 0;
        }
    }
}
