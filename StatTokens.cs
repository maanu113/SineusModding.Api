using System;
using System.Collections.Generic;
using System.Text;

namespace SineusModding.Api
{
    /// <summary>
    /// A registry of named tokens (e.g. "damage", "speed", "availableJumps")
    /// that resolve to a live, formatted string for the local player.
    /// Modeled after the Risk of Rain 2 mod LookingGlass's stat-display
    /// token system: mods/users write a template string like
    /// "Damage: [damage]\nSpeed: [speed]" and <see cref="StatTemplate.Render"/>
    /// expands each [token] using this registry.
    ///
    /// Built-in tokens are seeded from <see cref="StatCatalog"/> (one token
    /// per StatType, named after the enum, e.g. "[Health]", "[JumpsCount]")
    /// plus a handful of convenience/progress tokens ("kills", "totalDamage").
    /// Call <see cref="Register"/> to add custom tokens from your own mod.
    /// </summary>
    public static class StatTokens
    {
        private static readonly Dictionary<string, Func<string>> Tokens =
            new Dictionary<string, Func<string>>(StringComparer.OrdinalIgnoreCase);

        private static bool _builtinsRegistered;

        /// <summary>
        /// When true (default), built-in tokens wrap their values in LookingGlass-style
        /// category colors (damage red, healing green, utility teal, score gold) via
        /// Unity rich-text tags. Consumers rendering without rich text support, or
        /// users who prefer plain values, can turn this off.
        /// </summary>
        public static bool ColorizeValues = true;

        private const string DamageColor = "#FF6B57";
        private const string HealColor = "#7CE07C";
        private const string UtilityColor = "#6FD3E0";
        private const string ScoreColor = "#E6C478";
        private const string WarnColor = "#F0D060";

        private static string Colorize(string hex, string value)
        {
            return ColorizeValues ? $"<color={hex}>{value}</color>" : value;
        }

        private static string CategoryColorFor(StatType statType)
        {
            switch (statType)
            {
                case StatType.OwnDamage:
                case StatType.DamageModifier:
                case StatType.CritChance:
                case StatType.CritDamage:
                case StatType.ElitesDamage:
                case StatType.AttackSpeed:
                    return DamageColor;
                case StatType.Health:
                case StatType.HealthRegeneration:
                case StatType.Barrier:
                case StatType.Lifesteal:
                case StatType.LifestealChance:
                case StatType.Armor:
                    return HealColor;
                default:
                    return UtilityColor;
            }
        }

        private static string HealthColorFor(float fraction01)
        {
            return fraction01 >= 0.6f ? HealColor : (fraction01 >= 0.3f ? WarnColor : DamageColor);
        }

        /// <summary>Registers a custom token. Overwrites any existing token with the same name.</summary>
        public static void Register(string tokenName, Func<string> resolver)
        {
            if (string.IsNullOrEmpty(tokenName) || resolver == null)
            {
                return;
            }
            Tokens[tokenName] = resolver;
        }

        public static bool TryResolve(string tokenName, out string value)
        {
            EnsureBuiltinsRegistered();
            if (Tokens.TryGetValue(tokenName, out Func<string> resolver))
            {
                try
                {
                    value = resolver() ?? "N/A";
                    return true;
                }
                catch
                {
                    value = "N/A";
                    return true;
                }
            }

            value = null;
            return false;
        }

        public static IEnumerable<string> KnownTokenNames()
        {
            EnsureBuiltinsRegistered();
            return Tokens.Keys;
        }

        private static void EnsureBuiltinsRegistered()
        {
            if (_builtinsRegistered)
            {
                return;
            }
            _builtinsRegistered = true;

            foreach (StatDisplayInfo info in StatCatalog.DisplayOrder)
            {
                StatType statType = info.StatType;
                StatDisplayInfo captured = info;
                Register(statType.ToString(), () =>
                {
                    return LocalPlayerStats.TryGetValue(statType, out float value)
                        ? Colorize(CategoryColorFor(statType), captured.FormatValue(value))
                        : "N/A";
                });
            }

            Register("kills", () => Colorize(ScoreColor, LocalPlayerProgress.GetKills().ToString()));
            Register("totalDamage", () => Colorize(DamageColor, NumberFormat.Abbreviate(LocalPlayerProgress.GetTotalDamage())));
            Register("weaponCount", () => LocalPlayerProgress.GetWeaponLevels().Count.ToString());
            Register("passiveCount", () => LocalPlayerProgress.GetPassiveLevels().Count.ToString());
            Register("itemCount", () => LocalPlayerProgress.GetItemLevels().Count.ToString());
            Register("weapons", () => JoinPresetLevels(LocalPlayerProgress.GetWeaponLevels()));
            Register("passives", () => JoinPresetLevels(LocalPlayerProgress.GetPassiveLevels()));
            Register("items", () => JoinPresetLevels(LocalPlayerProgress.GetItemLevels()));

            Register("questStep", () =>
            {
                return MatchObjective.TryGetCurrentStep(out QuestStep step) ? DescribeQuestStep(step) : "N/A";
            });

            Register("weaponStats", BuildWeaponStatsBlock);

            Register("dps", () => Colorize(DamageColor, NumberFormat.Abbreviate(CombatMeter.GetDps())));
            Register("kpm", () => Colorize(ScoreColor, $"{CombatMeter.GetKillsPerMinute():0.#}"));
            Register("comboDamage", () => Colorize(DamageColor, NumberFormat.Abbreviate(CombatMeter.GetCurrentComboDamage())));
            Register("timeSinceLastHit", () =>
            {
                float t = CombatMeter.GetTimeSinceLastHit();
                return t < 0f ? "N/A" : Colorize(UtilityColor, $"{t:0.0}s");
            });

            Register("currentHealth", () =>
            {
                if (!LocalPlayerStats.TryGetCurrentHealth(out float current, out float max))
                {
                    return "N/A";
                }
                float fraction = max > 0f ? current / max : 0f;
                return Colorize(HealthColorFor(fraction), NumberFormat.Abbreviate(current));
            });
            Register("maxHealthCurrent", () =>
            {
                return LocalPlayerStats.TryGetCurrentHealth(out _, out float max) ? NumberFormat.Abbreviate(max) : "N/A";
            });
            Register("healthFraction", () =>
            {
                float fraction = LocalPlayerStats.GetHealthFraction();
                return Colorize(HealthColorFor(fraction), $"{fraction * 100f:0}%");
            });
            Register("healthBar", () =>
            {
                float fraction = LocalPlayerStats.GetHealthFraction();
                return Colorize(HealthColorFor(fraction), BuildBar(fraction, 20));
            });

            Register("matchTime", () => Colorize(UtilityColor, MatchTimer.GetFormattedTime()));
        }

        private static string BuildBar(float fraction01, int length)
        {
            fraction01 = fraction01 < 0f ? 0f : (fraction01 > 1f ? 1f : fraction01);
            int filled = (int)(fraction01 * length + 0.5f);
            return new string('#', filled) + new string('-', length - filled);
        }

        private static string DescribeQuestStep(QuestStep step)
        {
            switch (step)
            {
                case QuestStep.FindBossLair: return "Find the boss's lair";
                case QuestStep.SummonBoss: return "Summon the boss";
                case QuestStep.DefeatBoss: return "Defeat the boss";
                case QuestStep.ActivateSvetoch: return "Activate the Svetoch";
                case QuestStep.Completed: return "Completed";
                default: return step.ToString();
            }
        }

        private static string BuildWeaponStatsBlock()
        {
            List<WeaponCombatEntry> entries = WeaponCombatMeter.GetEntries();
            if (entries.Count == 0)
            {
                return "None";
            }

            var sb = new StringBuilder();
            for (int i = 0; i < entries.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append('\n');
                }
                WeaponCombatEntry entry = entries[i];
                sb.Append(entry.Preset.DisplayName)
                  .Append("  ")
                  .Append(Colorize(DamageColor, $"DPS: {NumberFormat.Abbreviate(entry.Dps)}"))
                  .Append("  ")
                  .Append(Colorize(ScoreColor, $"Kills: {entry.Kills}"));
            }
            return sb.ToString();
        }

        private static string JoinPresetLevels(List<PresetLevelEntry> entries)
        {
            if (entries.Count == 0)
            {
                return "None";
            }

            var sb = new StringBuilder();
            for (int i = 0; i < entries.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }
                sb.Append(entries[i].Preset.DisplayName).Append(" Lv").Append(entries[i].Level);
            }
            return sb.ToString();
        }
    }
}
