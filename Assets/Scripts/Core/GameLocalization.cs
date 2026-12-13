using System;
using UnityEngine;

namespace EchoesOfReality.Core
{
    /// <summary>
    /// Supported UI and HUD display languages.
    /// </summary>
    public enum GameLanguage
    {
        English = 0,
        Russian = 1
    }

    /// <summary>
    /// Pure C# localization service with live language change notifications.
    /// </summary>
    public static class GameLocalization
    {
        /// <summary>Raised whenever the active display language changes.</summary>
        public static event Action<GameLanguage> OnLanguageChanged;

        /// <summary>Current active language.</summary>
        public static GameLanguage CurrentLanguage { get; private set; } = GameLanguage.English;

        /// <summary>Returns true when Russian is selected.</summary>
        public static bool IsRussian => CurrentLanguage == GameLanguage.Russian;

        /// <summary>Returns ISO-style short code ("ru" or "en") for persistence.</summary>
        public static string LanguageCode => IsRussian ? "ru" : "en";

        /// <summary>Sets the active language and notifies subscribers if it changed.</summary>
        public static void SetLanguage(GameLanguage language)
        {
            if (CurrentLanguage == language)
            {
                return;
            }

            CurrentLanguage = language;
            OnLanguageChanged?.Invoke(CurrentLanguage);
        }

        /// <summary>Sets the active language from a persisted language code ("ru" or "en").</summary>
        public static void SetLanguageByCode(string code)
        {
            bool isRu = !string.IsNullOrEmpty(code) &&
                        string.Equals(code.Trim(), "ru", StringComparison.OrdinalIgnoreCase);
            SetLanguage(isRu ? GameLanguage.Russian : GameLanguage.English);
        }

        /// <summary>Toggles between English and Russian and returns the newly selected language.</summary>
        public static GameLanguage ToggleLanguage()
        {
            GameLanguage next = IsRussian ? GameLanguage.English : GameLanguage.Russian;
            SetLanguage(next);
            return next;
        }

        /// <summary>Selects English or Russian string based on the active language.</summary>
        public static string T(string en, string ru) => IsRussian ? ru : en;

        /// <summary>Returns localized display name for a weapon type.</summary>
        public static string GetWeaponName(WeaponType type)
        {
            if (!IsRussian)
            {
                return WeaponCatalog.Get(type).DisplayName;
            }

            switch (type)
            {
                case WeaponType.PulsePistol: return "ИМПУЛЬСНЫЙ ПИСТОЛЕТ";
                case WeaponType.RapidRepeater: return "СКОРОСТРЕЛ";
                case WeaponType.HeavyRailBlaster: return "ТЯЖЁЛЫЙ РЕЛЬСОТРОН";
                case WeaponType.PlasmaShotgun: return "ПЛАЗМА-ДРОБОВИК";
                case WeaponType.StasisBeam: return "СТАЗИС-ЛУЧ";
                default: return WeaponCatalog.Get(type).DisplayName;
            }
        }

        /// <summary>Returns localized tactical role summary for a weapon type.</summary>
        public static string GetWeaponRoleSummary(WeaponType type)
        {
            if (!IsRussian)
            {
                return WeaponCatalog.Get(type).RoleSummary;
            }

            switch (type)
            {
                case WeaponType.PulsePistol:
                    return "Надёжный базовый пистолет: быстрое охлаждение, точен в бою.";
                case WeaponType.RapidRepeater:
                    return "Автоматический зажим: высокий ДПС по группе, быстрее греется.";
                case WeaponType.HeavyRailBlaster:
                    return "Снайперский импульс: макс. разовый урон, медленный залп.";
                case WeaponType.PlasmaShotgun:
                    return "Веер 6 зарядов: сносит цели вблизи и щитовые ядра босса.";
                case WeaponType.StasisBeam:
                    return "Крио-луч контроля: замедляет призраков на 3 с, меньше урон.";
                default:
                    return WeaponCatalog.Get(type).RoleSummary;
            }
        }

        /// <summary>Returns localized cooling or special trait badge on weapon cards.</summary>
        public static string GetWeaponSpecialTrait(WeaponType type)
        {
            WeaponDefinition def = WeaponCatalog.Get(type);
            if (!IsRussian)
            {
                return !string.IsNullOrEmpty(def.SpecialTrait)
                    ? def.SpecialTrait
                    : (def.HeatPerShot <= 12f ? "Low Heat" : (def.HeatPerShot <= 24f ? "Med Heat" : "High Heat"));
            }

            switch (type)
            {
                case WeaponType.PulsePistol: return "Лёгкий нагрев";
                case WeaponType.RapidRepeater: return "Быстрый авто";
                case WeaponType.HeavyRailBlaster: return "Высокий нагрев";
                case WeaponType.PlasmaShotgun: return "6x дробь";
                case WeaponType.StasisBeam: return "3.0с Стазис";
                default: return "Норм. нагрев";
            }
        }

        /// <summary>Returns localized short title for an upgrade crystal module.</summary>
        public static string GetUpgradeName(UpgradeType type)
        {
            switch (type)
            {
                case UpgradeType.Damage: return T("DAMAGE", "УРОН");
                case UpgradeType.Cooldown: return T("FIRE RATE", "СКОРОСТР.");
                case UpgradeType.ScanRadius: return T("SCAN RADIUS", "РАДИУС СКАНА");
                case UpgradeType.MaxHealth: return T("MAX HP", "МАКС. HP");
                default: return T("COOLING", "ОХЛАЖДЕНИЕ");
            }
        }

        /// <summary>Returns localized effect description for an upgrade crystal module.</summary>
        public static string GetUpgradeDescription(UpgradeType type, int level, bool maxed, WaveProgressionCalculator prog, int currentMaxHp)
        {
            if (prog == null)
            {
                prog = new WaveProgressionCalculator();
            }

            switch (type)
            {
                case UpgradeType.Damage:
                {
                    float cur = prog.GetDamageMultiplier(level);
                    if (maxed)
                    {
                        return IsRussian
                            ? $"Весь урон оружия\nТекущий: x{cur:0.00} (МАКС)"
                            : $"All weapon damage\nCurrent: x{cur:0.00} (MAX)";
                    }

                    float next = prog.GetDamageMultiplier(level + 1);
                    return IsRussian
                        ? $"+35% урона оружию\nВсё оружие: x{cur:0.00} -> x{next:0.00}"
                        : $"+35% Weapon Damage\nAll guns: x{cur:0.00} -> x{next:0.00}";
                }
                case UpgradeType.Cooldown:
                {
                    int curPct = Mathf.RoundToInt(prog.GetCooldownMultiplier(level) * 100f);
                    if (maxed)
                    {
                        return IsRussian
                            ? $"Скорость стрельбы\nЗадержка: {curPct}% (МАКС)"
                            : $"Faster weapon shots\nCooldown: {curPct}% (MAX)";
                    }

                    int nextPct = Mathf.RoundToInt(prog.GetCooldownMultiplier(level + 1) * 100f);
                    return IsRussian
                        ? $"+10% скорострельности\nЗадержка: {curPct}% -> {nextPct}%"
                        : $"+10% Faster Fire Rate\nCooldown: {curPct}% -> {nextPct}%";
                }
                case UpgradeType.ScanRadius:
                {
                    float cur = prog.GetScanRadius(level);
                    if (maxed)
                    {
                        return IsRussian
                            ? $"Дальность эхо-скана\nРадиус: {cur:0.00}м (МАКС)"
                            : $"Wider anomaly reveal\nRadius: {cur:0.00}m (MAX)";
                    }

                    float next = prog.GetScanRadius(level + 1);
                    return IsRussian
                        ? $"+0.25м радиус скана\nРадиус: {cur:0.00}м -> {next:0.00}м"
                        : $"+0.25m Echo Scan Range\nRadius: {cur:0.00}m -> {next:0.00}m";
                }
                case UpgradeType.MaxHealth:
                {
                    if (maxed)
                    {
                        return IsRussian
                            ? $"Усиление брони\nМакс. HP: {currentMaxHp} HP (МАКС)"
                            : $"Increased armor HP\nMax Health: {currentMaxHp} HP (MAX)";
                    }

                    return IsRussian
                        ? $"+25 макс. HP и +25 хил\nЗдоровье: {currentMaxHp} -> {currentMaxHp + 25} HP"
                        : $"+25 Max HP & +25 Heal\nHealth: {currentMaxHp} -> {currentMaxHp + 25} HP";
                }
                default:
                {
                    float cur = prog.GetCoolingMultiplier(level);
                    if (maxed)
                    {
                        return IsRussian
                            ? $"Снижение перегрева\nОхлажд.: x{cur:0.00} (МАКС)"
                            : $"Less weapon overheat\nCooling: x{cur:0.00} (MAX)";
                    }

                    float next = prog.GetCoolingMultiplier(level + 1);
                    return IsRussian
                        ? $"+25% запас и охл.\nОхлажд.: x{cur:0.00} -> x{next:0.00}"
                        : $"+25% Heat Limit & Cool\nCooling: x{cur:0.00} -> x{next:0.00}";
                }
            }
        }

        /// <summary>Returns localized campaign level display name.</summary>
        public static string GetLevelName(int levelIndex)
        {
            if (!IsRussian)
            {
                return CampaignCatalog.Get(levelIndex).DisplayName;
            }

            switch (levelIndex)
            {
                case 1: return "Уровень 1: Эхо";
                case 2: return "Уровень 2: Призраки";
                case 3: return "Уровень 3: Фазовый сдвиг";
                case 4: return "Уровень 4: Рой разлома";
                case 5: return "Уровень 5: Повелитель ядра";
                default: return CampaignCatalog.Get(levelIndex).DisplayName;
            }
        }
    }
}
