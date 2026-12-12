using System;
using System.Collections.Generic;
using UnityEngine;

namespace EchoesOfReality.Core
{
    /// <summary>
    /// Categories of player equipment upgrades purchasable in the shop phase.
    /// </summary>
    public enum UpgradeType
    {
        Damage = 0,
        Cooldown = 1,
        ScanRadius = 2,
        MaxHealth = 3,
        HeatCapacity = 4
    }

    /// <summary>
    /// Purchasable / equippable blaster weapon archetypes.
    /// </summary>
    public enum WeaponType
    {
        PulsePistol = 0,
        RapidRepeater = 1,
        HeavyRailBlaster = 2,
        PlasmaShotgun = 3,
        StasisBeam = 4
    }

    /// <summary>
    /// Finite state machine states for the core game loop.
    /// </summary>
    public enum GameState
    {
        MainMenu = 0,
        ActiveWave = 1,
        ShopPhase = 2,
        RoundEnd = 3
    }

    /// <summary>
    /// Playable game modes.
    /// </summary>
    public enum GameMode
    {
        Endless = 0,
        CampaignLevel = 1
    }

    /// <summary>
    /// Configuration for a single Campaign level.
    /// </summary>
    public readonly struct LevelDefinition
    {
        public readonly int LevelIndex;
        public readonly string DisplayName;
        public readonly int WaveCount;
        public readonly int BaseEnemies;
        public readonly float BaseHP;
        public readonly bool IncludeBanshee;
        public readonly bool IncludeTeleporter;
        public readonly bool HasBossOnFinalWave;

        public LevelDefinition(
            int levelIndex,
            string displayName,
            int waveCount,
            int baseEnemies,
            float baseHP,
            bool includeBanshee,
            bool includeTeleporter,
            bool hasBossOnFinalWave)
        {
            LevelIndex = levelIndex;
            DisplayName = displayName;
            WaveCount = waveCount;
            BaseEnemies = baseEnemies;
            BaseHP = baseHP;
            IncludeBanshee = includeBanshee;
            IncludeTeleporter = includeTeleporter;
            HasBossOnFinalWave = hasBossOnFinalWave;
        }
    }

    /// <summary>
    /// Pure C# catalog defining the 5 Campaign levels.
    /// </summary>
    public static class CampaignCatalog
    {
        public const int LevelCount = 5;

        private static readonly LevelDefinition[] s_Levels =
        {
            new LevelDefinition(1, "Level 1: Echoes", 2, 3, 40f, false, false, false),
            new LevelDefinition(2, "Level 2: Haunting", 2, 4, 45f, true, false, false),
            new LevelDefinition(3, "Level 3: Phase Shift", 3, 4, 50f, true, true, false),
            new LevelDefinition(4, "Level 4: Rift Swarm", 3, 5, 55f, true, true, false),
            new LevelDefinition(5, "Level 5: Core Overlord", 3, 4, 60f, true, true, true)
        };

        /// <summary>Gets the level definition for a 1-based level index.</summary>
        public static LevelDefinition Get(int levelIndex)
        {
            int idx = Mathf.Clamp(levelIndex - 1, 0, s_Levels.Length - 1);
            return s_Levels[idx];
        }
    }

    /// <summary>
    /// Immutable definition of a blaster weapon's base combat properties and shop price.
    /// </summary>
    public readonly struct WeaponDefinition
    {
        public readonly WeaponType Type;
        public readonly string DisplayName;
        public readonly int ShardCost;
        public readonly float BaseDamage;
        public readonly float BaseCooldown;
        public readonly float HeatPerShot;
        public readonly float MaxRange;
        public readonly Color BeamColor;
        public readonly string RoleSummary;
        public readonly string SpecialTrait;

        public WeaponDefinition(
            WeaponType type,
            string displayName,
            int shardCost,
            float baseDamage,
            float baseCooldown,
            float heatPerShot,
            float maxRange,
            Color beamColor)
            : this(type, displayName, shardCost, baseDamage, baseCooldown, heatPerShot, maxRange, beamColor, string.Empty, string.Empty)
        {
        }

        public WeaponDefinition(
            WeaponType type,
            string displayName,
            int shardCost,
            float baseDamage,
            float baseCooldown,
            float heatPerShot,
            float maxRange,
            Color beamColor,
            string roleSummary,
            string specialTrait)
        {
            Type = type;
            DisplayName = displayName;
            ShardCost = shardCost;
            BaseDamage = baseDamage;
            BaseCooldown = baseCooldown;
            HeatPerShot = heatPerShot;
            MaxRange = maxRange;
            BeamColor = beamColor;
            RoleSummary = roleSummary ?? string.Empty;
            SpecialTrait = specialTrait ?? string.Empty;
        }
    }

    /// <summary>
    /// Pure C# catalog providing stats and shop prices for all blaster weapons.
    /// </summary>
    public static class WeaponCatalog
    {
        private static readonly WeaponDefinition[] s_Definitions =
        {
            new WeaponDefinition(
                WeaponType.PulsePistol,
                "Pulse Pistol",
                0,
                25f,
                0.24f,
                16f,
                22f,
                new Color(0.15f, 0.95f, 1.0f, 1.0f),
                "Balanced semi-auto sidearm",
                "Reliable"),
            new WeaponDefinition(
                WeaponType.RapidRepeater,
                "Rapid Repeater",
                30,
                18f,
                0.11f,
                8f,
                20f,
                new Color(0.20f, 1.0f, 0.45f, 1.0f),
                "Full-auto SMG - hold trigger to spray",
                "AUTO / Low Heat"),
            new WeaponDefinition(
                WeaponType.HeavyRailBlaster,
                "Rail Blaster",
                50,
                65f,
                0.50f,
                32f,
                28f,
                new Color(1.0f, 0.30f, 0.85f, 1.0f),
                "High-power railgun - massive burst DMG",
                "28m / Sniper"),
            new WeaponDefinition(
                WeaponType.PlasmaShotgun,
                "Plasma Shotgun",
                40,
                14f,
                0.48f,
                24f,
                16f,
                new Color(1.0f, 0.55f, 0.10f, 1.0f),
                "6-pellet plasma spread - shreds close",
                "6x14 Spread"),
            new WeaponDefinition(
                WeaponType.StasisBeam,
                "Stasis Beam",
                45,
                10f,
                0.20f,
                12f,
                22f,
                new Color(0.35f, 0.85f, 1.0f, 1.0f),
                "Auto cryo beam - slows ghosts 3.0s",
                "AUTO / 3s Slow")
        };

        /// <summary>
        /// Gets the definition for the specified weapon type.
        /// </summary>
        public static WeaponDefinition Get(WeaponType type)
        {
            int idx = (int)type;
            if (idx < 0 || idx >= s_Definitions.Length)
            {
                return s_Definitions[0];
            }
            return s_Definitions[idx];
        }
    }

    /// <summary>
    /// Pure C# calculator for wave enemy counts, anomaly HP scaling, upgrade costs, and equipment multipliers.
    /// </summary>
    [Serializable]
    public sealed class WaveProgressionCalculator
    {
        public int baseEnemiesPerWave = 3;
        public int enemiesIncrementPerWave = 1;
        public int maxEnemiesPerWave = 10;

        public float baseAnomalyHP = 40f;
        public float hpIncrementPerWave = 10f;

        public float baseBlasterDamage = 25f;
        public float damagePerLevel = 15f;

        public float baseFireCooldown = 0.24f;
        public float cooldownReductionPerLevel = 0.03f;
        public float minFireCooldown = 0.08f;

        public float baseScanRadius = 3.0f;
        public float scanRadiusPerLevel = 0.25f;
        public float maxScanRadius = 4.0f;

        public int baseUpgradeCost = 20;
        public int upgradeCostStep = 15;
        public int maxUpgradeLevel = 5;

        public int GetWaveEnemyCount(int wave)
        {
            int w = Mathf.Max(1, wave);
            return Mathf.Min(maxEnemiesPerWave, baseEnemiesPerWave + (w - 1) * enemiesIncrementPerWave);
        }

        public float GetAnomalyMaxHP(int wave)
        {
            int w = Mathf.Max(1, wave);
            return baseAnomalyHP + (w - 1) * hpIncrementPerWave;
        }

        public int GetUpgradeCost(int currentLevel) => baseUpgradeCost + Mathf.Max(0, currentLevel) * upgradeCostStep;
        public bool CanUpgrade(int currentLevel) => currentLevel < maxUpgradeLevel;

        public float GetDamageMultiplier(int level) => 1f + Mathf.Max(0, level) * 0.35f;
        public float GetCooldownMultiplier(int level) => Mathf.Max(0.45f, 1f - Mathf.Max(0, level) * 0.10f);
        public float GetCoolingMultiplier(int level) => 1f + Mathf.Max(0, level) * 0.25f;

        public float GetDamage(int level) => baseBlasterDamage + Mathf.Max(0, level) * damagePerLevel;
        public float GetFireCooldown(int level) =>
            Mathf.Max(minFireCooldown, baseFireCooldown - Mathf.Max(0, level) * cooldownReductionPerLevel);
        public float GetScanRadius(int level) =>
            Mathf.Min(maxScanRadius, baseScanRadius + Mathf.Max(0, level) * scanRadiusPerLevel);
    }

    /// <summary>
    /// Pure C# state container and business logic for round timer, player HP, score, shards, weapons, and upgrades.
    /// </summary>
    public sealed class GameSessionLogic
    {
        public const float DefaultRoundDurationSeconds = 180f;
        public const float DefaultMaxPlayerHP = 150f;
        public const int DefaultStartingGrenades = 1;
        public const int GrenadeShardCost = 10;
        public const int MaxGrenades = 5;
        public const int DefaultStartingMedkits = 1;
        public const int MedkitShardCost = 15;
        public const int MaxMedkits = 3;
        public const float MedkitHealAmount = 50f;

        private readonly WaveProgressionCalculator _progression;
        private readonly HashSet<WeaponType> _unlockedWeapons = new HashSet<WeaponType>();

        public GameState CurrentState { get; private set; } = GameState.MainMenu;
        public GameMode CurrentMode { get; private set; } = GameMode.Endless;
        public int SelectedLevel { get; private set; } = 1;
        public int TargetWaveCount { get; private set; }
        public bool LevelCleared { get; private set; }
        public bool IsPaused { get; private set; }
        public float RemainingTime { get; private set; } = DefaultRoundDurationSeconds;
        public float MaxPlayerHP { get; private set; } = DefaultMaxPlayerHP;
        public float CurrentPlayerHP { get; private set; } = DefaultMaxPlayerHP;
        public bool HasShield { get; private set; }
        public int ComboCount { get; private set; }
        public float ComboMultiplier { get; private set; } = 1.0f;
        public bool WasEliminated { get; private set; }
        public int Score { get; private set; }
        public int EnergyShards { get; private set; }
        public int CurrentWave { get; private set; } = 1;

        public int DamageLevel { get; private set; }
        public int CooldownLevel { get; private set; }
        public int ScanRadiusLevel { get; private set; }
        public int MaxHealthLevel { get; private set; }
        public int HeatCapacityLevel { get; private set; }
        public int GrenadeCount { get; private set; } = DefaultStartingGrenades;
        public int MedkitCount { get; private set; } = DefaultStartingMedkits;
        public WeaponType EquippedWeapon { get; private set; } = WeaponType.PulsePistol;

        public event Action<GameState> StateChanged;
        public event Action<bool> PauseChanged;
        public event Action<float> TimerChanged;
        public event Action<float, float> PlayerHealthChanged;
        public event Action<bool> ShieldChanged;
        public event Action<int, float> ComboChanged;
        public event Action<int> ScoreChanged;
        public event Action<int> ShardsChanged;
        public event Action<int> WaveChanged;
        public event Action<int> GrenadesChanged;
        public event Action<int> MedkitsChanged;
        public event Action UpgradesChanged;
        public event Action WeaponsChanged;

        public GameSessionLogic(WaveProgressionCalculator progression)
        {
            _progression = progression ?? new WaveProgressionCalculator();
            _unlockedWeapons.Add(WeaponType.PulsePistol);
        }

        public void StartRound(float roundDurationSeconds = DefaultRoundDurationSeconds)
        {
            CurrentMode = GameMode.Endless;
            SelectedLevel = 1;
            TargetWaveCount = 0;
            LevelCleared = false;
            ResetAndEnterWave(roundDurationSeconds);
        }

        /// <summary>
        /// Starts a Campaign level with a fixed number of waves.
        /// </summary>
        public void StartCampaignLevel(int levelIndex, float roundDurationSeconds = DefaultRoundDurationSeconds)
        {
            LevelDefinition def = CampaignCatalog.Get(levelIndex);
            CurrentMode = GameMode.CampaignLevel;
            SelectedLevel = def.LevelIndex;
            TargetWaveCount = def.WaveCount;
            LevelCleared = false;
            ResetAndEnterWave(roundDurationSeconds);
        }

        private void ResetSessionFields(float roundDurationSeconds)
        {
            IsPaused = false;
            WasEliminated = false;
            HasShield = false;
            ComboCount = 0;
            ComboMultiplier = 1.0f;
            MaxPlayerHP = DefaultMaxPlayerHP;
            CurrentPlayerHP = DefaultMaxPlayerHP;
            Score = 0;
            EnergyShards = 0;
            CurrentWave = 1;
            DamageLevel = 0;
            CooldownLevel = 0;
            ScanRadiusLevel = 0;
            MaxHealthLevel = 0;
            HeatCapacityLevel = 0;
            GrenadeCount = DefaultStartingGrenades;
            MedkitCount = DefaultStartingMedkits;
            _unlockedWeapons.Clear();
            _unlockedWeapons.Add(WeaponType.PulsePistol);
            EquippedWeapon = WeaponType.PulsePistol;
            RemainingTime = Mathf.Max(1f, roundDurationSeconds);
        }

        private void BroadcastAllSessionState()
        {
            PauseChanged?.Invoke(IsPaused);
            PlayerHealthChanged?.Invoke(CurrentPlayerHP, MaxPlayerHP);
            ShieldChanged?.Invoke(HasShield);
            ComboChanged?.Invoke(ComboCount, ComboMultiplier);
            TimerChanged?.Invoke(RemainingTime);
            ScoreChanged?.Invoke(Score);
            ShardsChanged?.Invoke(EnergyShards);
            WaveChanged?.Invoke(CurrentWave);
            GrenadesChanged?.Invoke(GrenadeCount);
            MedkitsChanged?.Invoke(MedkitCount);
            UpgradesChanged?.Invoke();
            WeaponsChanged?.Invoke();
        }

        private void ResetAndEnterWave(float roundDurationSeconds)
        {
            ResetSessionFields(roundDurationSeconds);
            SetState(GameState.ActiveWave);
            BroadcastAllSessionState();
        }

        public bool TickOneSecond()
        {
            if (IsPaused || CurrentState != GameState.ActiveWave)
            {
                return false;
            }

            RemainingTime = Mathf.Max(0f, RemainingTime - 1f);
            TimerChanged?.Invoke(RemainingTime);

            if (RemainingTime <= 0f)
            {
                IsPaused = false;
                PauseChanged?.Invoke(false);
                SetState(GameState.RoundEnd);
                return true;
            }

            return false;
        }

        public void ApplyPlayerDamage(float amount)
        {
            if (CurrentState != GameState.ActiveWave || IsPaused || amount <= 0f || CurrentPlayerHP <= 0f)
            {
                return;
            }

            ResetCombo();
            CurrentPlayerHP = Mathf.Max(0f, CurrentPlayerHP - amount);
            PlayerHealthChanged?.Invoke(CurrentPlayerHP, MaxPlayerHP);

            if (CurrentPlayerHP <= 0f)
            {
                WasEliminated = true;
                IsPaused = false;
                PauseChanged?.Invoke(false);
                SetState(GameState.RoundEnd);
            }
        }

        /// <summary>Activates a single-hit energy shield that absorbs the next enemy attack.</summary>
        public void GrantShield()
        {
            if (HasShield) return;
            HasShield = true;
            ShieldChanged?.Invoke(true);
        }

        /// <summary>Consumes the active shield if present. Returns true if an attack was absorbed.</summary>
        public bool ConsumeShield()
        {
            if (!HasShield) return false;
            HasShield = false;
            ShieldChanged?.Invoke(false);
            return true;
        }

        /// <summary>Registers a successful shot hit and updates the combo multiplier.</summary>
        public void RegisterHit()
        {
            ComboCount++;
            ComboMultiplier = ComboCount >= 10 ? 3.0f : (ComboCount >= 6 ? 2.0f : (ComboCount >= 3 ? 1.5f : 1.0f));
            ComboChanged?.Invoke(ComboCount, ComboMultiplier);
        }

        /// <summary>Resets the hit combo back to x1.0.</summary>
        public void ResetCombo()
        {
            if (ComboCount == 0 && Mathf.Approximately(ComboMultiplier, 1.0f)) return;
            ComboCount = 0;
            ComboMultiplier = 1.0f;
            ComboChanged?.Invoke(ComboCount, ComboMultiplier);
        }

        public void HealPlayer(float amount)
        {
            if (amount <= 0f) return;
            CurrentPlayerHP = Mathf.Min(MaxPlayerHP, CurrentPlayerHP + amount);
            PlayerHealthChanged?.Invoke(CurrentPlayerHP, MaxPlayerHP);
        }

        public void SetPaused(bool paused)
        {
            if (CurrentState != GameState.ActiveWave && CurrentState != GameState.ShopPhase)
            {
                paused = false;
            }

            if (IsPaused == paused) return;
            IsPaused = paused;
            PauseChanged?.Invoke(IsPaused);
        }

        public void AddReward(int scoreReward, int shardReward)
        {
            if (scoreReward > 0)
            {
                Score += Mathf.RoundToInt(scoreReward * ComboMultiplier);
                ScoreChanged?.Invoke(Score);
            }

            if (shardReward > 0)
            {
                EnergyShards += Mathf.RoundToInt(shardReward * ComboMultiplier);
                ShardsChanged?.Invoke(EnergyShards);
            }
        }

        public void CompleteActiveWave()
        {
            if (CurrentState != GameState.ActiveWave) return;
            if (RemainingTime <= 0f)
            {
                SetState(GameState.RoundEnd);
                return;
            }

            if (CurrentMode == GameMode.CampaignLevel && CurrentWave >= TargetWaveCount)
            {
                LevelCleared = true;
                IsPaused = false;
                PauseChanged?.Invoke(false);
                SetState(GameState.RoundEnd);
                return;
            }

            SetState(GameState.ShopPhase);
        }

        public void NextWave()
        {
            if (CurrentState != GameState.ShopPhase) return;
            if (RemainingTime <= 0f)
            {
                SetState(GameState.RoundEnd);
                return;
            }

            HealPlayer(50f);
            CurrentWave++;
            WaveChanged?.Invoke(CurrentWave);
            SetState(GameState.ActiveWave);
        }

        public bool BuyUpgrade(UpgradeType type)
        {
            if (CurrentState != GameState.ShopPhase) return false;
            int level = GetUpgradeLevel(type);
            if (!_progression.CanUpgrade(level)) return false;

            int cost = _progression.GetUpgradeCost(level);
            if (EnergyShards < cost) return false;

            EnergyShards -= cost;
            switch (type)
            {
                case UpgradeType.Damage: DamageLevel++; break;
                case UpgradeType.Cooldown: CooldownLevel++; break;
                case UpgradeType.ScanRadius: ScanRadiusLevel++; break;
                case UpgradeType.MaxHealth:
                    MaxHealthLevel++;
                    MaxPlayerHP += 25f;
                    CurrentPlayerHP = Mathf.Min(MaxPlayerHP, CurrentPlayerHP + 25f);
                    PlayerHealthChanged?.Invoke(CurrentPlayerHP, MaxPlayerHP);
                    break;
                case UpgradeType.HeatCapacity: HeatCapacityLevel++; break;
            }

            ShardsChanged?.Invoke(EnergyShards);
            UpgradesChanged?.Invoke();
            return true;
        }

        public bool BuyOrEquipWeapon(WeaponType type)
        {
            if (_unlockedWeapons.Contains(type))
            {
                EquippedWeapon = type;
                WeaponsChanged?.Invoke();
                return true;
            }

            if (CurrentState != GameState.ShopPhase)
            {
                return false;
            }

            WeaponDefinition def = WeaponCatalog.Get(type);
            if (EnergyShards < def.ShardCost)
            {
                return false;
            }

            EnergyShards -= def.ShardCost;
            _unlockedWeapons.Add(type);
            EquippedWeapon = type;

            ShardsChanged?.Invoke(EnergyShards);
            WeaponsChanged?.Invoke();
            return true;
        }

        public bool IsWeaponUnlocked(WeaponType type) => _unlockedWeapons.Contains(type);

        /// <summary>
        /// Cycles to the next unlocked weapon mode and returns the newly equipped <see cref="WeaponType"/>.
        /// </summary>
        public WeaponType CycleNextUnlockedWeapon()
        {
            const int total = 5;
            int current = (int)EquippedWeapon;
            for (int offset = 1; offset <= total; offset++)
            {
                WeaponType candidate = (WeaponType)((current + offset) % total);
                if (_unlockedWeapons.Contains(candidate))
                {
                    EquippedWeapon = candidate;
                    WeaponsChanged?.Invoke();
                    return EquippedWeapon;
                }
            }

            return EquippedWeapon;
        }

        /// <summary>
        /// Returns whether the player can purchase an impulse grenade during the shop phase.
        /// </summary>
        public bool CanBuyGrenade() =>
            CurrentState == GameState.ShopPhase &&
            GrenadeCount < MaxGrenades &&
            EnergyShards >= GrenadeShardCost;

        /// <summary>
        /// Purchases a single impulse grenade if in shop phase, below max capacity, and shards suffice.
        /// </summary>
        public bool BuyGrenade()
        {
            if (!CanBuyGrenade())
            {
                return false;
            }

            EnergyShards -= GrenadeShardCost;
            GrenadeCount++;
            ShardsChanged?.Invoke(EnergyShards);
            GrenadesChanged?.Invoke(GrenadeCount);
            return true;
        }

        /// <summary>
        /// Consumes one impulse grenade from player stock. Returns true if a grenade was consumed.
        /// </summary>
        public bool ConsumeGrenade()
        {
            if (GrenadeCount <= 0)
            {
                return false;
            }

            GrenadeCount--;
            GrenadesChanged?.Invoke(GrenadeCount);
            return true;
        }

        /// <summary>
        /// Returns whether the player can purchase a medkit during the shop phase.
        /// </summary>
        public bool CanBuyMedkit() =>
            CurrentState == GameState.ShopPhase &&
            MedkitCount < MaxMedkits &&
            EnergyShards >= MedkitShardCost;

        /// <summary>
        /// Purchases a single medkit if in shop phase, below max capacity, and shards suffice.
        /// </summary>
        public bool BuyMedkit()
        {
            if (!CanBuyMedkit())
            {
                return false;
            }

            EnergyShards -= MedkitShardCost;
            MedkitCount++;
            ShardsChanged?.Invoke(EnergyShards);
            MedkitsChanged?.Invoke(MedkitCount);
            return true;
        }

        /// <summary>
        /// Returns whether a medkit can currently be consumed to heal missing player HP.
        /// </summary>
        public bool CanUseMedkit() =>
            (CurrentState == GameState.ActiveWave || CurrentState == GameState.ShopPhase) &&
            MedkitCount > 0 &&
            CurrentPlayerHP > 0f &&
            CurrentPlayerHP < MaxPlayerHP;

        /// <summary>
        /// Consumes one medkit and restores <see cref="MedkitHealAmount"/> HP.
        /// </summary>
        public bool ConsumeMedkit()
        {
            if (!CanUseMedkit())
            {
                return false;
            }

            MedkitCount--;
            HealPlayer(MedkitHealAmount);
            MedkitsChanged?.Invoke(MedkitCount);
            return true;
        }

        /// <summary>
        /// Grants one free medkit into stock if below maximum capacity.
        /// </summary>
        public bool GrantMedkit()
        {
            if (MedkitCount >= MaxMedkits)
            {
                return false;
            }

            MedkitCount++;
            MedkitsChanged?.Invoke(MedkitCount);
            return true;
        }

        /// <summary>
        /// Resets all run state, unlocks, upgrades, and stats back to the starting menu defaults.
        /// </summary>
        public void ReturnToMenu(float roundDurationSeconds = DefaultRoundDurationSeconds)
        {
            CurrentMode = GameMode.Endless;
            SelectedLevel = 1;
            TargetWaveCount = 0;
            LevelCleared = false;
            ResetSessionFields(roundDurationSeconds);
            SetState(GameState.MainMenu);
            BroadcastAllSessionState();
        }

        public int GetUpgradeLevel(UpgradeType type)
        {
            switch (type)
            {
                case UpgradeType.Damage: return DamageLevel;
                case UpgradeType.Cooldown: return CooldownLevel;
                case UpgradeType.ScanRadius: return ScanRadiusLevel;
                case UpgradeType.MaxHealth: return MaxHealthLevel;
                case UpgradeType.HeatCapacity: return HeatCapacityLevel;
                default: return 0;
            }
        }

        public int GetNextUpgradeCost(UpgradeType type) => _progression.GetUpgradeCost(GetUpgradeLevel(type));
        public bool CanAffordUpgrade(UpgradeType type)
        {
            int level = GetUpgradeLevel(type);
            return _progression.CanUpgrade(level) && EnergyShards >= _progression.GetUpgradeCost(level);
        }

        private void SetState(GameState newState)
        {
            if (CurrentState == newState) return;
            CurrentState = newState;
            StateChanged?.Invoke(CurrentState);
        }
    }
}
