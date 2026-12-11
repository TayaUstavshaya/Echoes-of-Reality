using EchoesOfReality.Core;
using EchoesOfReality.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;


namespace EchoesOfReality.UI
{
    /// <summary>
    /// Manages all spatial World Space UI panels, weapon shop, upgrades, settings sliders, and zero-GC TMP updates.
    /// </summary>
    public sealed class SpatialUIManager : MonoBehaviour
    {
        [Header("Core Reference")]
        [SerializeField] private GameLoopController gameLoopController;
        [SerializeField] private MRSessionAnchorController anchorController;

        [Header("Panels")]
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private GameObject levelSelectPanel;
        [SerializeField] private GameObject hudPanel;
        [SerializeField] private GameObject shopPanel;
        [SerializeField] private GameObject roundEndPanel;
        [SerializeField] private GameObject settingsPanel;

        [Header("Main Menu Controls")]
        [SerializeField] private Button startButton;
        [SerializeField] private Button campaignButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button recalibrateButton;
        [SerializeField] private Button quitButton;

        [Header("Level Select Controls")]
        [SerializeField] private Button[] levelButtons;
        [SerializeField] private TMP_Text[] levelButtonLabels;
        [SerializeField] private Button levelSelectBackButton;

        [Header("HUD Elements")]
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text shardsText;
        [SerializeField] private TMP_Text waveText;
        [SerializeField] private TMP_Text playerHpText;
        [SerializeField] private TMP_Text comboText;
        [SerializeField] private Button pauseButton;
        [SerializeField] private Button hudReturnMenuButton;
        [SerializeField] private TMP_Text pauseButtonLabel;

        [Header("Shop / Intermission Controls")]
        [SerializeField] private TMP_Text shopWaveTitleText;
        [SerializeField] private TMP_Text shopShardsText;
        [SerializeField] private Button buyGrenadeButton;
        [SerializeField] private TMP_Text buyGrenadeLabel;
        [SerializeField] private Button buyMedkitButton;
        [SerializeField] private TMP_Text buyMedkitLabel;
        [SerializeField] private Button nextWaveButton;
        [SerializeField] private Button shopReturnMenuButton;

        [Header("Round End Elements")]
        [SerializeField] private TMP_Text roundEndHeaderText;
        [SerializeField] private TMP_Text finalScoreText;
        [SerializeField] private TMP_Text bestScoreText;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button roundEndMenuButton;

        [Header("Settings Controls")]
        [SerializeField] private Slider bgmVolumeSlider;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private Slider laserIntensitySlider;
        [SerializeField] private Button recenterUiButton;
        [SerializeField] private Button settingsBackButton;

        private bool _suppressSliderCallbacks;

        private void Start()
        {
            var grab = GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (grab != null)
            {
                Vector3 e = grab.transform.eulerAngles;
                grab.transform.rotation = Quaternion.Euler(0f, e.y, 0f);
                UprightSmoothGrabTransformer.EnsureConfigured(
                    grab.gameObject,
                    ConstrainedGrabMode.OrbitalAroundPlayer,
                    anchorController,
                    facePlayer: true,
                    forwardAway: true,
                    vertSensitivity: 1.0f,
                    minHeight: 0.7f,
                    maxHeight: 2.0f,
                    minRadius: 1.0f,
                    maxRadius: 2.4f);
            }
        }

        private void OnEnable()
        {
            BindEvents();
            RefreshAllUI();
        }

        private void OnDisable()
        {
            UnbindEvents();
        }

        public void ShowSettingsPanel()
        {
            SetActivePanels(main: false, levelSelect: false, hud: false, shop: false, roundEnd: false, settings: true);
            SyncSettingsSliders(gameLoopController != null ? gameLoopController.Stats : PlayerStats.CreateDefault());
        }

        public void ShowLevelSelectPanel()
        {
            SetActivePanels(main: false, levelSelect: true, hud: false, shop: false, roundEnd: false, settings: false);
            RefreshLevelSelectUI();
        }

        public void CloseSettingsPanel()
        {
            ShowPanelForState(gameLoopController != null ? gameLoopController.CurrentState : GameState.MainMenu);
        }

        private void BindEvents()
        {
            if (gameLoopController != null)
            {
                gameLoopController.OnStateChanged += HandleStateChanged;
                gameLoopController.OnPauseChanged += HandlePauseChanged;
                gameLoopController.OnTimerChanged += HandleTimerChanged;
                gameLoopController.OnPlayerHealthChanged += HandlePlayerHealthChanged;
                gameLoopController.OnScoreChanged += HandleScoreChanged;
                gameLoopController.OnShardsChanged += HandleShardsChanged;
                gameLoopController.OnWaveChanged += HandleWaveChanged;
                gameLoopController.OnComboChanged += HandleComboChanged;
                gameLoopController.OnGrenadesChanged += HandleGrenadesChanged;
                gameLoopController.OnMedkitsChanged += HandleMedkitsChanged;
                gameLoopController.OnUpgradesChanged += RefreshShopUI;
                gameLoopController.OnWeaponsChanged += RefreshShopUI;
                gameLoopController.OnStatsUpdated += SyncSettingsSliders;
            }

            if (startButton != null) startButton.onClick.AddListener(OnStartClicked);
            if (campaignButton != null) campaignButton.onClick.AddListener(ShowLevelSelectPanel);
            if (settingsButton != null) settingsButton.onClick.AddListener(ShowSettingsPanel);
            if (recalibrateButton != null) recalibrateButton.onClick.AddListener(OnRecalibrateClicked);
            if (quitButton != null) quitButton.onClick.AddListener(OnQuitClicked);
            if (levelSelectBackButton != null) levelSelectBackButton.onClick.AddListener(CloseSettingsPanel);
            BindLevelButtons(true);

            if (pauseButton != null) pauseButton.onClick.AddListener(OnPauseClicked);
            if (hudReturnMenuButton != null) hudReturnMenuButton.onClick.AddListener(OnReturnMenuClicked);

            if (buyGrenadeButton != null) buyGrenadeButton.onClick.AddListener(OnBuyGrenadeClicked);
            if (buyMedkitButton != null) buyMedkitButton.onClick.AddListener(OnBuyMedkitClicked);
            if (nextWaveButton != null) nextWaveButton.onClick.AddListener(OnNextWaveClicked);
            if (shopReturnMenuButton != null) shopReturnMenuButton.onClick.AddListener(OnReturnMenuClicked);

            if (retryButton != null) retryButton.onClick.AddListener(OnStartClicked);
            if (roundEndMenuButton != null) roundEndMenuButton.onClick.AddListener(OnReturnMenuClicked);

            if (bgmVolumeSlider != null) bgmVolumeSlider.onValueChanged.AddListener(OnSettingsSliderChanged);
            if (sfxVolumeSlider != null) sfxVolumeSlider.onValueChanged.AddListener(OnSettingsSliderChanged);
            if (laserIntensitySlider != null) laserIntensitySlider.onValueChanged.AddListener(OnSettingsSliderChanged);
            if (recenterUiButton != null) recenterUiButton.onClick.AddListener(OnRecenterUiClicked);
            if (settingsBackButton != null) settingsBackButton.onClick.AddListener(CloseSettingsPanel);
        }

        private void UnbindEvents()
        {
            if (gameLoopController != null)
            {
                gameLoopController.OnStateChanged -= HandleStateChanged;
                gameLoopController.OnPauseChanged -= HandlePauseChanged;
                gameLoopController.OnTimerChanged -= HandleTimerChanged;
                gameLoopController.OnPlayerHealthChanged -= HandlePlayerHealthChanged;
                gameLoopController.OnScoreChanged -= HandleScoreChanged;
                gameLoopController.OnShardsChanged -= HandleShardsChanged;
                gameLoopController.OnWaveChanged -= HandleWaveChanged;
                gameLoopController.OnComboChanged -= HandleComboChanged;
                gameLoopController.OnGrenadesChanged -= HandleGrenadesChanged;
                gameLoopController.OnMedkitsChanged -= HandleMedkitsChanged;
                gameLoopController.OnUpgradesChanged -= RefreshShopUI;
                gameLoopController.OnWeaponsChanged -= RefreshShopUI;
                gameLoopController.OnStatsUpdated -= SyncSettingsSliders;
            }

            if (startButton != null) startButton.onClick.RemoveListener(OnStartClicked);
            if (campaignButton != null) campaignButton.onClick.RemoveListener(ShowLevelSelectPanel);
            if (settingsButton != null) settingsButton.onClick.RemoveListener(ShowSettingsPanel);
            if (recalibrateButton != null) recalibrateButton.onClick.RemoveListener(OnRecalibrateClicked);
            if (quitButton != null) quitButton.onClick.RemoveListener(OnQuitClicked);
            if (levelSelectBackButton != null) levelSelectBackButton.onClick.RemoveListener(CloseSettingsPanel);
            BindLevelButtons(false);

            if (pauseButton != null) pauseButton.onClick.RemoveListener(OnPauseClicked);
            if (hudReturnMenuButton != null) hudReturnMenuButton.onClick.RemoveListener(OnReturnMenuClicked);

            if (buyGrenadeButton != null) buyGrenadeButton.onClick.RemoveListener(OnBuyGrenadeClicked);
            if (buyMedkitButton != null) buyMedkitButton.onClick.RemoveListener(OnBuyMedkitClicked);
            if (nextWaveButton != null) nextWaveButton.onClick.RemoveListener(OnNextWaveClicked);
            if (shopReturnMenuButton != null) shopReturnMenuButton.onClick.RemoveListener(OnReturnMenuClicked);

            if (retryButton != null) retryButton.onClick.RemoveListener(OnStartClicked);
            if (roundEndMenuButton != null) roundEndMenuButton.onClick.RemoveListener(OnReturnMenuClicked);

            if (bgmVolumeSlider != null) bgmVolumeSlider.onValueChanged.RemoveListener(OnSettingsSliderChanged);
            if (sfxVolumeSlider != null) sfxVolumeSlider.onValueChanged.RemoveListener(OnSettingsSliderChanged);
            if (laserIntensitySlider != null) laserIntensitySlider.onValueChanged.RemoveListener(OnSettingsSliderChanged);
            if (recenterUiButton != null) recenterUiButton.onClick.RemoveListener(OnRecenterUiClicked);
            if (settingsBackButton != null) settingsBackButton.onClick.RemoveListener(CloseSettingsPanel);
        }

        private void RefreshAllUI()
        {
            if (gameLoopController == null)
            {
                ShowPanelForState(GameState.MainMenu);
                return;
            }

            ShowPanelForState(gameLoopController.CurrentState);
            HandleTimerChanged(gameLoopController.RemainingTime);
            HandlePlayerHealthChanged(gameLoopController.CurrentPlayerHP, gameLoopController.MaxPlayerHP);
            HandleScoreChanged(gameLoopController.Score);
            HandleShardsChanged(gameLoopController.EnergyShards);
            HandleWaveChanged(gameLoopController.CurrentWave);
            HandleComboChanged(gameLoopController.ComboCount, gameLoopController.ComboMultiplier);
            HandlePauseChanged(gameLoopController.IsPaused);
            RefreshShopUI();
            SyncSettingsSliders(gameLoopController.Stats);
        }

        private void HandleStateChanged(GameState state)
        {
            ShowPanelForState(state);
            if (state == GameState.ShopPhase)
            {
                RefreshShopUI();
            }
            else if (state == GameState.RoundEnd && gameLoopController != null)
            {
                if (roundEndHeaderText != null)
                {
                    if (gameLoopController.WasPlayerEliminated)
                        roundEndHeaderText.text = "ELIMINATED";
                    else if (gameLoopController.LevelCleared)
                        roundEndHeaderText.text = gameLoopController.IsNewBestTime ? "LEVEL CLEARED - NEW RECORD!" : "LEVEL CLEARED!";
                    else
                        roundEndHeaderText.text = "ROUND COMPLETE";
                }
                if (finalScoreText != null)
                {
                    if (gameLoopController.LevelCleared)
                        finalScoreText.text = $"Time: {gameLoopController.LastClearTimeSeconds:F2} s  |  Score: {gameLoopController.Score}";
                    else
                        finalScoreText.SetText("Score: {0}", gameLoopController.Score);
                }
                if (bestScoreText != null)
                {
                    if (gameLoopController.CurrentMode == GameMode.CampaignLevel)
                    {
                        float best = gameLoopController.GetLevelBestTime(gameLoopController.SelectedLevel);
                        bestScoreText.text = best > 0f ? $"Best Time: {best:F2} s" : "Best Time: --.-- s";
                    }
                    else
                    {
                        bestScoreText.SetText("Best: {0}", gameLoopController.Stats.bestScore);
                    }
                }
            }
        }

        private void ShowPanelForState(GameState state)
        {
            SetActivePanels(
                main: state == GameState.MainMenu,
                levelSelect: false,
                hud: state == GameState.ActiveWave,
                shop: state == GameState.ShopPhase,
                roundEnd: state == GameState.RoundEnd,
                settings: false
            );
        }

        private void SetActivePanels(bool main, bool levelSelect, bool hud, bool shop, bool roundEnd, bool settings)
        {
            if (mainMenuPanel != null) mainMenuPanel.SetActive(main);
            if (levelSelectPanel != null) levelSelectPanel.SetActive(levelSelect);
            if (hudPanel != null) hudPanel.SetActive(hud);
            if (shopPanel != null) shopPanel.SetActive(shop);
            if (roundEndPanel != null) roundEndPanel.SetActive(roundEnd);
            if (settingsPanel != null) settingsPanel.SetActive(settings);
        }

        private void HandleTimerChanged(float remainingSeconds)
        {
            if (timerText == null) return;
            int total = Mathf.CeilToInt(Mathf.Max(0f, remainingSeconds));
            timerText.SetText("Time: {0:00}:{1:00}", (float)(total / 60), total % 60);
        }

        private void HandlePlayerHealthChanged(float current, float max)
        {
            if (playerHpText != null)
            {
                playerHpText.SetText("HP: {0}/{1}", Mathf.Ceil(current), Mathf.Ceil(max));
            }
        }

        private void HandleScoreChanged(int score)
        {
            if (scoreText != null) scoreText.SetText("Score: {0}", score);
        }

        private void HandleComboChanged(int comboCount, float multiplier)
        {
            if (comboText == null) return;
            comboText.SetText("Combo: x{0:0.0} ({1})", multiplier, comboCount);
            comboText.color = multiplier >= 2.9f
                ? new Color(1f, 0.45f, 0.1f)
                : (multiplier >= 1.4f ? new Color(1f, 0.9f, 0.25f) : Color.white);
        }

        private void HandleShardsChanged(int shards)
        {
            if (shardsText != null) shardsText.SetText("Shards: {0}", shards);
            if (shopShardsText != null) shopShardsText.SetText("Shards: {0}", shards);
            RefreshShopUI();
        }

        private void HandleWaveChanged(int wave)
        {
            if (waveText != null) waveText.SetText("Wave {0}", wave);
        }

        private void HandlePauseChanged(bool paused)
        {
            if (pauseButtonLabel != null)
            {
                pauseButtonLabel.text = paused ? "Resume" : "Pause";
            }
        }

        private void HandleGrenadesChanged(int _) => RefreshShopUI();
        private void HandleMedkitsChanged(int _) => RefreshShopUI();

        private void RefreshShopUI()
        {
            if (gameLoopController == null) return;

            if (shopWaveTitleText != null)
            {
                shopWaveTitleText.SetText("WAVE {0} COMPLETE", gameLoopController.CurrentWave);
            }

            if (shopShardsText != null)
            {
                shopShardsText.SetText("Shards: {0}", gameLoopController.EnergyShards);
            }

            if (buyGrenadeButton != null)
            {
                buyGrenadeButton.interactable = gameLoopController.CanBuyGrenade();
            }

            if (buyGrenadeLabel != null)
            {
                if (gameLoopController.GrenadeCount >= gameLoopController.MaxGrenades)
                {
                    buyGrenadeLabel.SetText("Grenades: MAX ({0}/{1})", (float)gameLoopController.GrenadeCount, gameLoopController.MaxGrenades);
                }
                else
                {
                    buyGrenadeLabel.SetText(
                        "Buy Grenade ({0} Shards) [{1}/{2}]",
                        gameLoopController.GrenadeCost,
                        gameLoopController.GrenadeCount,
                        gameLoopController.MaxGrenades);
                }
            }

            if (buyMedkitButton != null)
            {
                buyMedkitButton.interactable = gameLoopController.CanBuyMedkit();
            }

            if (buyMedkitLabel != null)
            {
                if (gameLoopController.MedkitCount >= gameLoopController.MaxMedkits)
                {
                    buyMedkitLabel.SetText("Medkits: MAX ({0}/{1})", (float)gameLoopController.MedkitCount, gameLoopController.MaxMedkits);
                }
                else
                {
                    buyMedkitLabel.SetText(
                        "Buy Medkit +50 HP ({0} Shards) [{1}/{2}]",
                        gameLoopController.MedkitCost,
                        gameLoopController.MedkitCount,
                        gameLoopController.MaxMedkits);
                }
            }
        }

        private void SyncSettingsSliders(PlayerStats stats)
        {
            _suppressSliderCallbacks = true;
            if (bgmVolumeSlider != null) bgmVolumeSlider.value = stats.bgmVolume;
            if (sfxVolumeSlider != null) sfxVolumeSlider.value = stats.sfxVolume;
            if (laserIntensitySlider != null) laserIntensitySlider.value = stats.laserIntensity;
            _suppressSliderCallbacks = false;
        }

        private void OnSettingsSliderChanged(float _)
        {
            if (_suppressSliderCallbacks || gameLoopController == null) return;

            float bgm = bgmVolumeSlider != null ? bgmVolumeSlider.value : 0.7f;
            float sfx = sfxVolumeSlider != null ? sfxVolumeSlider.value : 0.85f;
            float laser = laserIntensitySlider != null ? laserIntensitySlider.value : 1.0f;
            gameLoopController.UpdateSettings(bgm, sfx, laser);
        }

        private void OnStartClicked()
        {
            if (gameLoopController == null) return;
            if (gameLoopController.CurrentMode == GameMode.CampaignLevel && gameLoopController.CurrentState == GameState.RoundEnd)
                gameLoopController.StartCampaignLevel(gameLoopController.SelectedLevel);
            else
                gameLoopController.StartRound();
        }

        private void BindLevelButtons(bool bind)
        {
            if (levelButtons == null) return;
            for (int i = 0; i < levelButtons.Length; i++)
            {
                Button btn = levelButtons[i];
                if (btn == null) continue;
                int levelNum = i + 1;
                btn.onClick.RemoveAllListeners();
                if (bind)
                {
                    btn.onClick.AddListener(() => gameLoopController?.StartCampaignLevel(levelNum));
                }
            }
        }

        private void RefreshLevelSelectUI()
        {
            if (levelButtonLabels == null || gameLoopController == null) return;
            for (int i = 0; i < levelButtonLabels.Length; i++)
            {
                TMP_Text lbl = levelButtonLabels[i];
                if (lbl == null) continue;
                int lvl = i + 1;
                LevelDefinition def = CampaignCatalog.Get(lvl);
                float best = gameLoopController.GetLevelBestTime(lvl);
                lbl.text = best > 0f
                    ? $"{def.DisplayName}  —  Best: {best:F2} s"
                    : $"{def.DisplayName}  —  Best: --.-- s";
            }
        }
        private void OnPauseClicked() => gameLoopController?.TogglePause();
        private void OnReturnMenuClicked() => gameLoopController?.ReturnToMenu();
        private void OnBuyGrenadeClicked() => gameLoopController?.BuyGrenade();
        private void OnBuyMedkitClicked() => gameLoopController?.BuyMedkit();
        private void OnNextWaveClicked() => gameLoopController?.NextWave();
        private void OnRecenterUiClicked() => gameLoopController?.RecenterWorkspace();
        private void OnRecalibrateClicked() => anchorController?.RequestRoomRecalibration();

        private static void OnQuitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
