using System;
using System.Collections;
using EchoesOfReality.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EchoesOfReality.Core
{
    /// <summary>
    /// Thin scene coordinator for the core game loop FSM, player health, weapons, upgrades, and audio/persistence wiring.
    /// </summary>
    public sealed class GameLoopController : MonoBehaviour
    {
        [Header("Round Settings")]
        [SerializeField] private float roundDurationSeconds = 180f;
        [SerializeField] private WaveProgressionCalculator progression = new WaveProgressionCalculator();

        [Header("Scene References")]
        [SerializeField] private AnomalyPoolSpawner anomalySpawner;
        [SerializeField] private PowerUpPoolSpawner powerUpSpawner;
        [SerializeField] private WeaponRackController weaponRack;
        [SerializeField] private WeaponArsenalAnchor arsenalAnchor;
        [SerializeField] private MRSessionAnchorController anchorController;
        [SerializeField] private EcholocationScanner echolocationScanner;
        [SerializeField] private InputActionReference pauseGameAction;

        [Header("Audio")]
        [SerializeField] private AudioSource bgmSource;
        [SerializeField] private AudioSource uiSfxSource;
        [SerializeField] private AudioClip clickSfx;
        [SerializeField] private AudioClip waveClearSfx;
        [SerializeField] private AudioClip playerHitSfx;
        [SerializeField] private AudioClip roundEndSfx;

        private const float ShopPurchaseGraceSeconds = 1.0f;

        private DataPersistenceService _persistenceService;
        private GameSessionLogic _session;
        private PlayerStats _playerStats;
        private WaitForSeconds _oneSecondWait;
        private WaitForSeconds _comboTimeoutWait;
        private Coroutine _timerCoroutine;
        private Coroutine _comboTimeoutCoroutine;
        private InputAction _cycleWeaponFallbackAction;
        private float _campaignElapsedSeconds;
        private float _lastClearTimeSeconds;
        private float _shopPhaseEnteredTime = -10f;
        private bool _isNewBestTime;

        private bool IsInShopPurchaseGrace => Time.unscaledTime - _shopPhaseEnteredTime < ShopPurchaseGraceSeconds;

        public DataPersistenceService PersistenceService =>
            _persistenceService ?? (_persistenceService = new DataPersistenceService(Application.persistentDataPath));

        public GameState CurrentState => _session != null ? _session.CurrentState : GameState.MainMenu;
        public GameMode CurrentMode => _session != null ? _session.CurrentMode : GameMode.Endless;
        public int SelectedLevel => _session != null ? _session.SelectedLevel : 1;
        public bool LevelCleared => _session != null && _session.LevelCleared;
        public float LastClearTimeSeconds => _lastClearTimeSeconds;
        public bool IsNewBestTime => _isNewBestTime;
        public int ComboCount => _session != null ? _session.ComboCount : 0;
        public float ComboMultiplier => _session != null ? _session.ComboMultiplier : 1.0f;
        public bool HasShield => _session != null && _session.HasShield;
        public bool IsPaused => _session != null && _session.IsPaused;
        public float RemainingTime => _session != null ? _session.RemainingTime : roundDurationSeconds;
        public float CurrentPlayerHP => _session != null ? _session.CurrentPlayerHP : GameSessionLogic.DefaultMaxPlayerHP;
        public float MaxPlayerHP => _session != null ? _session.MaxPlayerHP : GameSessionLogic.DefaultMaxPlayerHP;
        public bool WasPlayerEliminated => _session != null && _session.WasEliminated;
        public int Score => _session != null ? _session.Score : 0;
        public int EnergyShards => _session != null ? _session.EnergyShards : 0;
        public int CurrentWave => _session != null ? _session.CurrentWave : 1;
        public int GrenadeCount => _session != null ? _session.GrenadeCount : GameSessionLogic.DefaultStartingGrenades;
        public int GrenadeCost => GameSessionLogic.GrenadeShardCost;
        public int MaxGrenades => GameSessionLogic.MaxGrenades;
        public int MedkitCount => _session != null ? _session.MedkitCount : GameSessionLogic.DefaultStartingMedkits;
        public int MedkitCost => GameSessionLogic.MedkitShardCost;
        public int MaxMedkits => GameSessionLogic.MaxMedkits;
        public float MedkitHealAmount => GameSessionLogic.MedkitHealAmount;
        public WeaponType EquippedWeapon => _session != null ? _session.EquippedWeapon : WeaponType.PulsePistol;
        public PlayerStats Stats => _playerStats;
        public WaveProgressionCalculator Progression => progression;

        public event Action<GameState> OnStateChanged;
        public event Action<bool> OnPauseChanged;
        public event Action<float> OnTimerChanged;
        public event Action<float, float> OnPlayerHealthChanged;
        public event Action<Vector3> OnPlayerDamagedFrom;
        public event Action<float> OnPlayerHealed;
        public event Action<bool> OnShieldChanged;
        public event Action<int, float> OnComboChanged;
        public event Action<int> OnScoreChanged;
        public event Action<int> OnShardsChanged;
        public event Action<int> OnWaveChanged;
        public event Action<int> OnGrenadesChanged;
        public event Action<int> OnMedkitsChanged;
        public event Action OnUpgradesChanged;
        public event Action OnWeaponsChanged;
        public event Action<PlayerStats> OnStatsUpdated;

        private void Awake()
        {
            _oneSecondWait = new WaitForSeconds(1f);
            _comboTimeoutWait = new WaitForSeconds(4f);
            if (powerUpSpawner == null) powerUpSpawner = FindObjectOfType<PowerUpPoolSpawner>(true);
            if (arsenalAnchor == null) arsenalAnchor = FindObjectOfType<WeaponArsenalAnchor>(true);
            if (anchorController == null) anchorController = FindObjectOfType<MRSessionAnchorController>(true);
            _persistenceService = new DataPersistenceService(Application.persistentDataPath);
            _playerStats = _persistenceService.LoadStats();
            GameLocalization.SetLanguageByCode(_playerStats.languageCode);
            _session = new GameSessionLogic(progression);

            _session.StateChanged += HandleStateChanged;
            _session.PauseChanged += HandlePauseChanged;
            _session.TimerChanged += HandleTimerChanged;
            _session.PlayerHealthChanged += HandlePlayerHealthChanged;
            _session.ShieldChanged += HandleShieldChanged;
            _session.ComboChanged += HandleComboChanged;
            _session.ScoreChanged += HandleScoreChanged;
            _session.ShardsChanged += HandleShardsChanged;
            _session.WaveChanged += HandleWaveChanged;
            _session.GrenadesChanged += HandleGrenadesChanged;
            _session.MedkitsChanged += HandleMedkitsChanged;
            _session.UpgradesChanged += HandleUpgradesChanged;
            _session.WeaponsChanged += HandleWeaponsChanged;

            ApplyAudioAndLaserSettings(_playerStats);
        }

        private void OnEnable()
        {
            if (pauseGameAction != null && pauseGameAction.action != null)
            {
                pauseGameAction.action.Enable();
                pauseGameAction.action.performed += OnPauseActionPerformed;
            }

            if (_cycleWeaponFallbackAction == null)
            {
                _cycleWeaponFallbackAction = new InputAction(
                    "CycleWeapon",
                    InputActionType.Button,
                    "<XRController>{RightHand}/secondaryButton");
            }
            _cycleWeaponFallbackAction.Enable();
            _cycleWeaponFallbackAction.performed += OnCycleWeaponPerformed;

            if (anomalySpawner != null)
            {
                anomalySpawner.AllWaveAnomaliesCleared += HandleWaveCleared;
                anomalySpawner.PlayerDamaged += ApplyDamageToPlayer;
            }

            if (weaponRack != null)
            {
                weaponRack.AnyWeaponHitTarget += RegisterShotHit;
                weaponRack.AnyWeaponMissedTarget += RegisterShotMiss;
            }
        }

        private void OnDisable()
        {
            if (pauseGameAction != null && pauseGameAction.action != null)
            {
                pauseGameAction.action.performed -= OnPauseActionPerformed;
            }

            if (_cycleWeaponFallbackAction != null)
            {
                _cycleWeaponFallbackAction.performed -= OnCycleWeaponPerformed;
                _cycleWeaponFallbackAction.Disable();
            }

            if (anomalySpawner != null)
            {
                anomalySpawner.AllWaveAnomaliesCleared -= HandleWaveCleared;
                anomalySpawner.PlayerDamaged -= ApplyDamageToPlayer;
            }

            if (weaponRack != null)
            {
                weaponRack.AnyWeaponHitTarget -= RegisterShotHit;
                weaponRack.AnyWeaponMissedTarget -= RegisterShotMiss;
            }

            StopTimerCoroutine();
            StopComboTimeoutCoroutine();
        }

        private void OnDestroy()
        {
            if (_session != null)
            {
                _session.StateChanged -= HandleStateChanged;
                _session.PauseChanged -= HandlePauseChanged;
                _session.TimerChanged -= HandleTimerChanged;
                _session.PlayerHealthChanged -= HandlePlayerHealthChanged;
                _session.ShieldChanged -= HandleShieldChanged;
                _session.ComboChanged -= HandleComboChanged;
                _session.ScoreChanged -= HandleScoreChanged;
                _session.ShardsChanged -= HandleShardsChanged;
                _session.WaveChanged -= HandleWaveChanged;
                _session.GrenadesChanged -= HandleGrenadesChanged;
                _session.MedkitsChanged -= HandleMedkitsChanged;
                _session.UpgradesChanged -= HandleUpgradesChanged;
                _session.WeaponsChanged -= HandleWeaponsChanged;
            }
        }

        private void Start()
        {
            SyncEquipmentStats();
            SyncWeaponRack();
            if (bgmSource != null && bgmSource.clip != null && !bgmSource.isPlaying)
            {
                bgmSource.loop = true;
                bgmSource.Play();
            }
            OnStatsUpdated?.Invoke(_playerStats);
            OnPlayerHealthChanged?.Invoke(CurrentPlayerHP, MaxPlayerHP);
            OnGrenadesChanged?.Invoke(GrenadeCount);
            OnMedkitsChanged?.Invoke(MedkitCount);
            OnStateChanged?.Invoke(_session.CurrentState);
        }

        private void Update()
        {
            if (_session != null &&
                _session.CurrentMode == GameMode.CampaignLevel &&
                !_session.IsPaused &&
                (_session.CurrentState == GameState.ActiveWave || _session.CurrentState == GameState.ShopPhase))
            {
                _campaignElapsedSeconds += Time.deltaTime;
            }
        }

        /// <summary>
        /// Starts an Endless-mode round from wave 1.
        /// </summary>
        public void StartRound()
        {
            PlayUiSfx(clickSfx);
            _campaignElapsedSeconds = 0f;
            _lastClearTimeSeconds = 0f;
            _isNewBestTime = false;

            StopComboTimeoutCoroutine();
            if (anomalySpawner != null)
            {
                anomalySpawner.DespawnAllActive();
            }
            powerUpSpawner?.DespawnAllActive();
            arsenalAnchor?.ResetStandForNewSession();
            weaponRack?.ResetEquipmentForNewRound();

            _session.StartRound(roundDurationSeconds);
            StartTimerCoroutine();
            SpawnCurrentWave();
        }

        /// <summary>
        /// Starts a 5-level Campaign run at the specified 1-based level index.
        /// </summary>
        public void StartCampaignLevel(int levelIndex)
        {
            PlayUiSfx(clickSfx);
            _campaignElapsedSeconds = 0f;
            _lastClearTimeSeconds = 0f;
            _isNewBestTime = false;

            StopComboTimeoutCoroutine();
            if (anomalySpawner != null)
            {
                anomalySpawner.DespawnAllActive();
            }
            powerUpSpawner?.DespawnAllActive();
            arsenalAnchor?.ResetStandForNewSession();
            weaponRack?.ResetEquipmentForNewRound();

            _session.StartCampaignLevel(levelIndex, roundDurationSeconds);
            StartTimerCoroutine();
            SpawnCurrentWave();
        }

        /// <summary>
        /// Gets the saved best completion time in seconds for the given 1-based level, or -1 if never cleared.
        /// </summary>
        public float GetLevelBestTime(int levelIndex)
        {
            if (_playerStats.bestTimeSeconds != null &&
                _playerStats.bestTimeSeconds.TryGetValue(levelIndex, out float best))
            {
                return best;
            }

            return -1f;
        }

        public void AddReward(int scoreReward, int shardReward) => _session.AddReward(scoreReward, shardReward);

        public void ApplyDamageToPlayer(float damage, Vector3 attackerWorldPos)
        {
            if (_session != null && _session.ConsumeShield())
            {
                PlayUiSfx(waveClearSfx);
                return;
            }

            PlayUiSfx(playerHitSfx);
            StopComboTimeoutCoroutine();
            _session?.ApplyPlayerDamage(damage);
            OnPlayerDamagedFrom?.Invoke(attackerWorldPos);
        }

        /// <summary>Registers a successful shot hit and restarts the 4s combo timeout.</summary>
        public void RegisterShotHit()
        {
            if (_session == null || _session.CurrentState != GameState.ActiveWave) return;
            _session.RegisterHit();
            StopComboTimeoutCoroutine();
            _comboTimeoutCoroutine = StartCoroutine(ComboTimeoutRoutine());
        }

        /// <summary>Resets the hit combo on a missed shot.</summary>
        public void RegisterShotMiss()
        {
            if (_session == null || _session.CurrentState != GameState.ActiveWave) return;
            StopComboTimeoutCoroutine();
            _session.ResetCombo();
        }

        /// <summary>Activates the 5-second infinite weapon cooling buff.</summary>
        public void ActivateWeaponCooling(float durationSeconds)
        {
            weaponRack?.ActivateCoolingAll();
        }

        /// <summary>Grants a single-hit energy shield to the player.</summary>
        public void GrantShield() => _session?.GrantShield();

        /// <summary>Restores player health/anchor integrity.</summary>
        public void RepairPlayer(float amount)
        {
            if (_session == null) return;
            float before = _session.CurrentPlayerHP;
            _session.HealPlayer(amount);
            float delta = _session.CurrentPlayerHP - before;
            if (delta > 0.01f)
            {
                OnPlayerHealed?.Invoke(delta);
            }
        }

        private void StopComboTimeoutCoroutine()
        {
            if (_comboTimeoutCoroutine != null)
            {
                StopCoroutine(_comboTimeoutCoroutine);
                _comboTimeoutCoroutine = null;
            }
        }

        private IEnumerator ComboTimeoutRoutine()
        {
            yield return _comboTimeoutWait;
            _comboTimeoutCoroutine = null;
            _session?.ResetCombo();
        }

        public bool BuyUpgrade(UpgradeType type)
        {
            if (IsInShopPurchaseGrace) return false;
            bool bought = _session.BuyUpgrade(type);
            if (bought) PlayUiSfx(clickSfx);
            return bought;
        }

        /// <summary>
        /// Purchases a weapon if locked in the shop, or summons/equips it on the weapon rack if owned.
        /// </summary>
        public bool BuyOrEquipWeapon(WeaponType type)
        {
            if (!IsWeaponUnlocked(type) && IsInShopPurchaseGrace)
            {
                return false;
            }

            bool success = _session.BuyOrEquipWeapon(type);
            if (success)
            {
                PlayUiSfx(clickSfx);
                SyncWeaponRack();
            }
            return success;
        }

        public bool IsWeaponUnlocked(WeaponType type) => _session != null && _session.IsWeaponUnlocked(type);

        /// <summary>
        /// Returns whether the player can currently buy a single impulse grenade in the shop.
        /// </summary>
        public bool CanBuyGrenade() => _session != null && _session.CanBuyGrenade();

        /// <summary>
        /// Purchases a single impulse grenade if in the shop phase and shards suffice.
        /// </summary>
        public bool BuyGrenade()
        {
            if (_session == null || IsInShopPurchaseGrace) return false;
            bool bought = _session.BuyGrenade();
            if (bought) PlayUiSfx(clickSfx);
            return bought;
        }

        /// <summary>
        /// Consumes one impulse grenade from player stock.
        /// </summary>
        public bool ConsumeGrenade() => _session != null && _session.ConsumeGrenade();

        /// <summary>
        /// Returns whether the player can currently buy a medkit in the shop.
        /// </summary>
        public bool CanBuyMedkit() => _session != null && _session.CanBuyMedkit();

        /// <summary>
        /// Purchases a single medkit if in the shop phase and shards suffice.
        /// </summary>
        public bool BuyMedkit()
        {
            if (_session == null || IsInShopPurchaseGrace) return false;
            bool bought = _session.BuyMedkit();
            if (bought) PlayUiSfx(clickSfx);
            return bought;
        }

        /// <summary>
        /// Returns whether a medkit can currently be consumed to heal missing HP.
        /// </summary>
        public bool CanUseMedkit() => _session != null && _session.CanUseMedkit();

        /// <summary>
        /// Consumes one medkit from stock and heals player HP.
        /// </summary>
        public bool UseMedkit()
        {
            if (_session == null) return false;
            float before = _session.CurrentPlayerHP;
            bool used = _session.ConsumeMedkit();
            if (used)
            {
                PlayUiSfx(waveClearSfx != null ? waveClearSfx : clickSfx);
                float delta = _session.CurrentPlayerHP - before;
                if (delta > 0.01f)
                {
                    OnPlayerHealed?.Invoke(delta);
                }
            }
            return used;
        }

        /// <summary>
        /// Grants one free medkit into player stock if below capacity.
        /// </summary>
        public bool GrantMedkit() => _session != null && _session.GrantMedkit();

        public void NextWave()
        {
            PlayUiSfx(clickSfx);
            _session.NextWave();
            if (_session.CurrentState == GameState.ActiveWave)
            {
                SpawnCurrentWave();
            }
        }

        /// <summary>
        /// Resets the run, equipment, spatial UI, and weapon rack back to the initial Main Menu state.
        /// </summary>
        public void ReturnToMenu()
        {
            PlayUiSfx(clickSfx);
            StopTimerCoroutine();
            StopComboTimeoutCoroutine();
            if (anomalySpawner != null)
            {
                anomalySpawner.DespawnAllActive();
            }
            powerUpSpawner?.DespawnAllActive();

            _campaignElapsedSeconds = 0f;
            _lastClearTimeSeconds = 0f;
            _isNewBestTime = false;

            _session.ReturnToMenu(roundDurationSeconds);
            SyncWeaponRack();
            SyncEquipmentStats();
            arsenalAnchor?.ResetStandForNewSession();
            anchorController?.ResetSpatialUIToDefaultPose();
            weaponRack?.ResetRackToStartingState(
                Camera.main != null ? Camera.main.transform : null,
                anchorController != null ? anchorController.FloorY : 0f);
        }

        /// <summary>
        /// Recenters SpatialUIRoot, WeaponArsenalStand, and WeaponRackRoot in front of the player
        /// without resetting active wave progress or score.
        /// </summary>
        public void RecenterWorkspace()
        {
            PlayUiSfx(clickSfx);
            anchorController?.ResetSpatialUIToDefaultPose();
            arsenalAnchor?.ResetStandForNewSession();
            weaponRack?.ResetRackToStartingState(
                Camera.main != null ? Camera.main.transform : null,
                anchorController != null ? anchorController.FloorY : 0f);
        }

        public void TogglePause()
        {
            if (_session.CurrentState != GameState.ActiveWave && _session.CurrentState != GameState.ShopPhase)
            {
                return;
            }

            PlayUiSfx(clickSfx);
            _session.SetPaused(!_session.IsPaused);
        }

        public void UpdateSettings(float bgmVolume, float sfxVolume, float laserIntensity)
        {
            _playerStats.bgmVolume = Mathf.Clamp01(bgmVolume);
            _playerStats.sfxVolume = Mathf.Clamp01(sfxVolume);
            _playerStats.laserIntensity = Mathf.Clamp(laserIntensity, 0.25f, 2.0f);

            ApplyAudioAndLaserSettings(_playerStats);
            PersistenceService.SaveStats(_playerStats);
            OnStatsUpdated?.Invoke(_playerStats);
        }

        /// <summary>
        /// Updates the display language, persists it to player stats, and broadcasts the change.
        /// </summary>
        public void SetLanguage(GameLanguage language)
        {
            GameLocalization.SetLanguage(language);
            _playerStats.languageCode = GameLocalization.LanguageCode;
            PlayUiSfx(clickSfx);
            PersistenceService.SaveStats(_playerStats);
            OnStatsUpdated?.Invoke(_playerStats);
        }

        /// <summary>
        /// Toggles between English and Russian display languages and saves the selection.
        /// </summary>
        public void ToggleLanguage()
        {
            GameLanguage next = GameLocalization.ToggleLanguage();
            _playerStats.languageCode = GameLocalization.LanguageCode;
            PlayUiSfx(clickSfx);
            PersistenceService.SaveStats(_playerStats);
            OnStatsUpdated?.Invoke(_playerStats);
        }

        public int GetUpgradeLevel(UpgradeType type) => _session != null ? _session.GetUpgradeLevel(type) : 0;
        public int GetUpgradeCost(UpgradeType type) => _session != null ? _session.GetNextUpgradeCost(type) : progression.baseUpgradeCost;
        public bool CanAffordUpgrade(UpgradeType type) => _session != null && _session.CanAffordUpgrade(type);

        private void OnPauseActionPerformed(InputAction.CallbackContext ctx) => TogglePause();

        private void OnCycleWeaponPerformed(InputAction.CallbackContext ctx) => CycleUnlockedWeapon();

        /// <summary>
        /// Cycles to the next unlocked weapon mode and updates the active blaster.
        /// </summary>
        public void CycleUnlockedWeapon()
        {
            if (_session == null) return;
            WeaponType next = _session.CycleNextUnlockedWeapon();
            PlayUiSfx(clickSfx);
            if (weaponRack != null)
            {
                weaponRack.SetActiveWeaponMode(next);
            }
        }

        private void StartTimerCoroutine()
        {
            StopTimerCoroutine();
            _timerCoroutine = StartCoroutine(RoundTimerRoutine());
        }

        private void StopTimerCoroutine()
        {
            if (_timerCoroutine != null)
            {
                StopCoroutine(_timerCoroutine);
                _timerCoroutine = null;
            }
        }

        private IEnumerator RoundTimerRoutine()
        {
            while (_session.CurrentState == GameState.ActiveWave || _session.CurrentState == GameState.ShopPhase)
            {
                yield return _oneSecondWait;
                if (_session.TickOneSecond()) yield break;
            }
        }

        private void SpawnCurrentWave()
        {
            if (anomalySpawner == null) return;
            if (_session.CurrentMode == GameMode.CampaignLevel)
            {
                LevelDefinition def = CampaignCatalog.Get(_session.SelectedLevel);
                anomalySpawner.SpawnCampaignWave(def, _session.CurrentWave);
            }
            else
            {
                int count = progression.GetWaveEnemyCount(_session.CurrentWave);
                float hp = progression.GetAnomalyMaxHP(_session.CurrentWave);
                anomalySpawner.SpawnWave(count, hp, _session.CurrentWave);
            }
        }

        private void HandleWaveCleared()
        {
            if (_session.CurrentState == GameState.ActiveWave)
            {
                PlayUiSfx(waveClearSfx);
                _session.CompleteActiveWave();
            }
        }

        private void HandleStateChanged(GameState state)
        {
            if (state == GameState.ShopPhase)
            {
                _shopPhaseEnteredTime = Time.unscaledTime;
            }
            else if (state == GameState.RoundEnd)
            {
                StopTimerCoroutine();
                StopComboTimeoutCoroutine();
                if (anomalySpawner != null)
                {
                    anomalySpawner.DespawnAllActive();
                }
                powerUpSpawner?.DespawnAllActive();

                PlayUiSfx(roundEndSfx);
                RecordRoundStats();
            }

            SyncWeaponRack();
            UpdateCombatStates();
            OnStateChanged?.Invoke(state);
        }

        private void HandlePauseChanged(bool paused)
        {
            UpdateCombatStates();
            OnPauseChanged?.Invoke(paused);
        }

        /// <summary>Gets whether wave combat is currently paused or outside the active wave.</summary>
        public static bool IsCombatPaused { get; private set; }

        private void UpdateCombatStates()
        {
            bool waveCombat = _session.CurrentState == GameState.ActiveWave && !_session.IsPaused;
            IsCombatPaused = !waveCombat;
            if (echolocationScanner != null)
            {
                echolocationScanner.SetCombatActive(waveCombat);
            }
            if (weaponRack != null)
            {
                weaponRack.SetWeaponsCombatActive(waveCombat || _session.CurrentState == GameState.MainMenu || _session.CurrentState == GameState.ShopPhase);
            }
        }

        private void HandleTimerChanged(float remaining) => OnTimerChanged?.Invoke(remaining);
        private void HandlePlayerHealthChanged(float current, float max) => OnPlayerHealthChanged?.Invoke(current, max);
        private void HandleShieldChanged(bool hasShield) => OnShieldChanged?.Invoke(hasShield);
        private void HandleComboChanged(int count, float mult) => OnComboChanged?.Invoke(count, mult);
        private void HandleScoreChanged(int score) => OnScoreChanged?.Invoke(score);
        private void HandleShardsChanged(int shards) => OnShardsChanged?.Invoke(shards);
        private void HandleWaveChanged(int wave) => OnWaveChanged?.Invoke(wave);
        private void HandleGrenadesChanged(int count) => OnGrenadesChanged?.Invoke(count);
        private void HandleMedkitsChanged(int count) => OnMedkitsChanged?.Invoke(count);

        private void HandleUpgradesChanged()
        {
            SyncEquipmentStats();
            OnUpgradesChanged?.Invoke();
        }

        private void HandleWeaponsChanged()
        {
            SyncWeaponRack();
            if (weaponRack != null && _session != null)
            {
                weaponRack.SetActiveWeaponMode(_session.EquippedWeapon);
            }
            SyncEquipmentStats();
            OnWeaponsChanged?.Invoke();
        }

        private void SyncWeaponRack()
        {
            if (weaponRack == null || _session == null) return;
            weaponRack.RefreshUnlockedWeapons(
                _session.IsWeaponUnlocked(WeaponType.PulsePistol),
                _session.IsWeaponUnlocked(WeaponType.RapidRepeater),
                _session.IsWeaponUnlocked(WeaponType.HeavyRailBlaster),
                _session.IsWeaponUnlocked(WeaponType.PlasmaShotgun),
                _session.IsWeaponUnlocked(WeaponType.StasisBeam),
                _session.EquippedWeapon
            );
        }

        private void SyncEquipmentStats()
        {
            if (weaponRack != null && _session != null)
            {
                weaponRack.ApplyUpgradeMultipliers(
                    progression.GetDamageMultiplier(_session.DamageLevel),
                    progression.GetCooldownMultiplier(_session.CooldownLevel),
                    progression.GetCoolingMultiplier(_session.HeatCapacityLevel)
                );
            }

            if (echolocationScanner != null && _session != null)
            {
                echolocationScanner.SetScanRadius(progression.GetScanRadius(_session.ScanRadiusLevel));
            }
        }

        private void RecordRoundStats()
        {
            bool dirty = false;
            if (_session.Score > _playerStats.bestScore)
            {
                _playerStats.bestScore = _session.Score;
                dirty = true;
            }

            if (_session.CurrentWave > _playerStats.maxWave)
            {
                _playerStats.maxWave = _session.CurrentWave;
                dirty = true;
            }

            if (_session.CurrentMode == GameMode.CampaignLevel && _session.LevelCleared)
            {
                float clearTime = Mathf.Round(_campaignElapsedSeconds * 100f) / 100f;
                _lastClearTimeSeconds = clearTime;

                if (_playerStats.bestTimeSeconds == null)
                {
                    _playerStats.bestTimeSeconds = new System.Collections.Generic.Dictionary<int, float>();
                }

                int lvl = _session.SelectedLevel;
                if (!_playerStats.bestTimeSeconds.TryGetValue(lvl, out float prevBest) || clearTime < prevBest)
                {
                    _playerStats.bestTimeSeconds[lvl] = clearTime;
                    _isNewBestTime = true;
                    dirty = true;
                }
            }

            if (dirty)
            {
                PersistenceService.SaveStats(_playerStats);
                OnStatsUpdated?.Invoke(_playerStats);
            }
        }

        private void ApplyAudioAndLaserSettings(PlayerStats stats)
        {
            if (bgmSource != null) bgmSource.volume = stats.bgmVolume;
            if (uiSfxSource != null) uiSfxSource.volume = stats.sfxVolume;
            if (weaponRack != null) weaponRack.SetLaserIntensity(stats.laserIntensity);
        }

        private void PlayUiSfx(AudioClip clip)
        {
            if (uiSfxSource != null && clip != null)
            {
                uiSfxSource.PlayOneShot(clip, _playerStats.sfxVolume);
            }
        }
    }
}
