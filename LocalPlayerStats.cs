using System;
using UnityEngine;

namespace SineusModding.Api
{
    /// <summary>
    /// Facade over the local player's Unit/IStatsModule so mods don't need to
    /// know about PlayerGameDataManager, Unit, or StatsModule directly.
    /// Safe to poll every frame; internally only re-resolves the local Unit
    /// when it is missing or has changed.
    /// </summary>
    public static class LocalPlayerStats
    {
        private static IStatsModule _cachedStats;
        private static Unit _cachedUnit;

        /// <summary>Raised whenever the local player's stats change (mirrors IStatsModule.StatsChanged).</summary>
        public static event Action Changed;

        private static bool _subscribed;

        public static bool TryGetValue(StatType statType, out float value)
        {
            IStatsModule stats = GetStatsModule();
            if (stats == null)
            {
                value = 0f;
                return false;
            }

            value = ReadStat(stats, statType);
            return true;
        }

        public static IStatsModule GetStatsModule()
        {
            Unit unit = SafeGetLocalUnit();
            if (unit == null)
            {
                Detach();
                return null;
            }

            if (!ReferenceEquals(unit, _cachedUnit))
            {
                Detach();
                _cachedUnit = unit;
                _cachedStats = unit.Stats;
                Attach();
            }

            return _cachedStats;
        }

        /// <summary>Current (not max) health of the local player's unit, or false if unavailable.</summary>
        public static bool TryGetCurrentHealth(out float current, out float max)
        {
            GetStatsModule();
            IDamageable damageable = _cachedUnit == null ? null : _cachedUnit.Damageable;
            if (damageable == null)
            {
                current = 0f;
                max = 0f;
                return false;
            }

            current = damageable.CurrentHealth;
            max = damageable.MaxHealth;
            return true;
        }

        /// <summary>Current health as a 0..1 fraction of max health, or 0 if unavailable.</summary>
        public static float GetHealthFraction()
        {
            return TryGetCurrentHealth(out float current, out float max) && max > 0f ? Mathf.Clamp01(current / max) : 0f;
        }

        private static void Attach()
        {
            if (_cachedStats != null && !_subscribed)
            {
                _cachedStats.StatsChanged += OnStatsChanged;
                _subscribed = true;
            }
        }

        private static void Detach()
        {
            if (_cachedStats != null && _subscribed)
            {
                _cachedStats.StatsChanged -= OnStatsChanged;
            }
            _subscribed = false;
            _cachedStats = null;
            _cachedUnit = null;
        }

        private static void OnStatsChanged()
        {
            Changed?.Invoke();
        }

        /// <summary>The local player's hero unit name (e.g. as used by WeaponDefinitionBase.SourceName when a weapon attributes its damage to its owner instead of itself), or false if unavailable.</summary>
        public static bool TryGetLocalUnitName(out string name)
        {
            Unit unit = SafeGetLocalUnit();
            name = unit == null ? null : unit.UnitName;
            return unit != null;
        }

        private static Unit SafeGetLocalUnit()
        {
            try
            {
                PlayerGameDataManager manager = PlayerGameDataManager.I;
                return manager == null ? null : manager.GetLocalPlayerUnit();
            }
            catch
            {
                return null;
            }
        }

        private static float ReadStat(IStatsModule stats, StatType statType)
        {
            switch (statType)
            {
                case StatType.Health: return stats.MaxHealth;
                case StatType.DamageModifier: return stats.DamageModifier;
                case StatType.OwnDamage: return stats.Damage;
                case StatType.MovementSpeed: return stats.MovementSpeed;
                case StatType.AttackRange: return stats.AttackRange;
                case StatType.DamageReduction: return stats.DamageReduction;
                case StatType.Stamina: return stats.MaxStamina;
                case StatType.AttackSpeed: return stats.AttackSpeed;
                case StatType.HealthRegeneration: return stats.HealthRegeneration;
                case StatType.RicochetCount: return stats.RicochetCount;
                case StatType.Barrier: return stats.Barrier;
                case StatType.Lifesteal: return stats.Lifesteal;
                case StatType.Evasion: return stats.Evasion;
                case StatType.CritChance: return stats.CritChance;
                case StatType.CritDamage: return stats.CritDamage;
                case StatType.Size: return stats.Size;
                case StatType.Cooldown: return stats.Cooldown;
                case StatType.ProjectileSpeed: return stats.ProjectileSpeed;
                case StatType.ElitesDamage: return stats.ElitesDamage;
                case StatType.Duration: return stats.Duration;
                case StatType.Knockback: return stats.Knockback;
                case StatType.Mastery: return stats.Mastery;
                case StatType.Magnet: return stats.Magnet;
                case StatType.Luck: return stats.Luck;
                case StatType.ExperienceBonus: return stats.ExperienceBonus;
                case StatType.Armor: return stats.Armor;
                case StatType.LifestealChance: return stats.LifestealChance;
                case StatType.JumpsCount: return stats.JumpsCount;
                case StatType.RepairSpeed: return stats.RepairSpeed;
                case StatType.ExpIncome: return stats.ExpIncome;
                case StatType.GoldIncome: return stats.GoldIncome;
                case StatType.BuildCostDiscount: return stats.BuildCostDiscount;
                case StatType.ProjectileCount: return stats.ProjectileCount;
                case StatType.Weight: return stats.Weight;
                case StatType.MaxTowerReserve: return stats.MaxTowerReserve;
                case StatType.TowerCooldown: return stats.TowerCooldown;
                case StatType.MaxLevel: return stats.MaxLevel;
                case StatType.JumpHeight: return stats.JumpHeight;
                case StatType.GoldByKill: return stats.GoldByKill;
                case StatType.AltarChargeSpeed: return stats.AltarChargeSpeed;
                case StatType.MegaCrit: return stats.MegaCrit;
                case StatType.MetaCurrency: return stats.MetaCurrency;
                case StatType.ChestChance: return stats.ChestChance;
                case StatType.WeaponMaxLevel: return stats.WeaponMaxLevel;
                case StatType.WeaponUpgradeChance: return stats.WeaponUpgradeChance;
                default: return 0f;
            }
        }
    }
}
