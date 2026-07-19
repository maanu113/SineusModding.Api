using System.Collections.Generic;

namespace SineusModding.Api
{
    public enum StatFormat
    {
        Integer,
        Decimal,
        Percent
    }

    public readonly struct StatDisplayInfo
    {
        public readonly StatType StatType;
        public readonly string Label;
        public readonly StatFormat Format;

        public StatDisplayInfo(StatType statType, string label, StatFormat format)
        {
            StatType = statType;
            Label = label;
            Format = format;
        }

        public string FormatValue(float value)
        {
            switch (Format)
            {
                case StatFormat.Percent:
                    return $"{value * 100f:0}%";
                case StatFormat.Decimal:
                    return value >= 1000f || value <= -1000f ? NumberFormat.Abbreviate(value) : $"{value:0.#}";
                default:
                    return value >= 1000f || value <= -1000f ? NumberFormat.Abbreviate(value) : $"{value:0}";
            }
        }
    }

    /// <summary>
    /// Maps StatType to the label/format used by the game's own ESC-menu stats
    /// panel, so mods can reproduce that presentation without hardcoding it
    /// themselves. Order matches the in-game panel.
    /// </summary>
    public static class StatCatalog
    {
        public static readonly IReadOnlyList<StatDisplayInfo> DisplayOrder = new List<StatDisplayInfo>
        {
            new StatDisplayInfo(StatType.Health, "Health", StatFormat.Integer),
            new StatDisplayInfo(StatType.HealthRegeneration, "Regeneration", StatFormat.Integer),
            new StatDisplayInfo(StatType.Barrier, "Barrier", StatFormat.Integer),
            new StatDisplayInfo(StatType.Cooldown, "Cooldown", StatFormat.Percent),
            new StatDisplayInfo(StatType.DamageModifier, "Damage", StatFormat.Percent),
            new StatDisplayInfo(StatType.CritChance, "Crit Chance", StatFormat.Percent),
            new StatDisplayInfo(StatType.CritDamage, "Crit Damage", StatFormat.Percent),
            new StatDisplayInfo(StatType.Duration, "Duration", StatFormat.Percent),
            new StatDisplayInfo(StatType.ElitesDamage, "Elites Damage", StatFormat.Percent),
            new StatDisplayInfo(StatType.MovementSpeed, "Speed", StatFormat.Decimal),
            new StatDisplayInfo(StatType.Evasion, "Evasion", StatFormat.Integer),
            new StatDisplayInfo(StatType.ExperienceBonus, "Experience Bonus", StatFormat.Percent),
            new StatDisplayInfo(StatType.LifestealChance, "Lifesteal Chance", StatFormat.Percent),
            new StatDisplayInfo(StatType.ProjectileCount, "Projectiles Count", StatFormat.Integer),
            new StatDisplayInfo(StatType.Armor, "Armor", StatFormat.Integer),
            new StatDisplayInfo(StatType.Size, "Size", StatFormat.Percent),
            new StatDisplayInfo(StatType.Magnet, "Magnet", StatFormat.Integer),
            new StatDisplayInfo(StatType.JumpsCount, "Jumps", StatFormat.Integer),
            new StatDisplayInfo(StatType.JumpHeight, "Jump Height", StatFormat.Integer),
            new StatDisplayInfo(StatType.TowerCooldown, "Tower Respawn Time", StatFormat.Integer),
            new StatDisplayInfo(StatType.AltarChargeSpeed, "Altar Charge Speed", StatFormat.Integer),
            new StatDisplayInfo(StatType.Luck, "Luck", StatFormat.Integer),
            new StatDisplayInfo(StatType.ChestChance, "Bonus Chest Frequency", StatFormat.Integer),
        };
    }
}
