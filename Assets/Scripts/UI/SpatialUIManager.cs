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
        [SerializeField] private GameObject tutorialPanel;

        [Header("Main Menu Controls")]
        [SerializeField] private Button startButton;
        [SerializeField] private Button campaignButton;
        [SerializeField] private Button howToPlayButton;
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
        [SerializeField] private Button hudHelpButton;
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
        [SerializeField] private Button shopHelpButton;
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
        [SerializeField] private Button languageButton;
        [SerializeField] private TMP_Text languageButtonLabel;
        [SerializeField] private Button recenterUiButton;
        [SerializeField] private Button settingsBackButton;

        [Header("Tutorial Controls")]
        [SerializeField] private Button tutorialBackButton;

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

        /// <summary>
        /// Displays the full How To Play and Hand Gestures guide panel.
        /// </summary>
        public void ShowTutorialPanel()
        {
            SetActivePanels(main: false, levelSelect: false, hud: false, shop: false, roundEnd: false, settings: false, tutorial: true);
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
            if (howToPlayButton != null) howToPlayButton.onClick.AddListener(ShowTutorialPanel);
            if (settingsButton != null) settingsButton.onClick.AddListener(ShowSettingsPanel);
            if (recalibrateButton != null) recalibrateButton.onClick.AddListener(OnRecalibrateClicked);
            if (quitButton != null) quitButton.onClick.AddListener(OnQuitClicked);
            if (levelSelectBackButton != null) levelSelectBackButton.onClick.AddListener(CloseSettingsPanel);
            BindLevelButtons(true);

            if (pauseButton != null) pauseButton.onClick.AddListener(OnPauseClicked);
            if (hudHelpButton != null) hudHelpButton.onClick.AddListener(ShowTutorialPanel);
            if (hudReturnMenuButton != null) hudReturnMenuButton.onClick.AddListener(OnReturnMenuClicked);

            if (buyGrenadeButton != null) buyGrenadeButton.onClick.AddListener(OnBuyGrenadeClicked);
            if (buyMedkitButton != null) buyMedkitButton.onClick.AddListener(OnBuyMedkitClicked);
            if (nextWaveButton != null) nextWaveButton.onClick.AddListener(OnNextWaveClicked);
            if (shopHelpButton != null) shopHelpButton.onClick.AddListener(ShowTutorialPanel);
            if (shopReturnMenuButton != null) shopReturnMenuButton.onClick.AddListener(OnReturnMenuClicked);

            if (retryButton != null) retryButton.onClick.AddListener(OnStartClicked);
            if (roundEndMenuButton != null) roundEndMenuButton.onClick.AddListener(OnReturnMenuClicked);

            if (bgmVolumeSlider != null) bgmVolumeSlider.onValueChanged.AddListener(OnSettingsSliderChanged);
            if (sfxVolumeSlider != null) sfxVolumeSlider.onValueChanged.AddListener(OnSettingsSliderChanged);
            if (laserIntensitySlider != null) laserIntensitySlider.onValueChanged.AddListener(OnSettingsSliderChanged);
            if (languageButton != null) languageButton.onClick.AddListener(OnLanguageClicked);
            if (recenterUiButton != null) recenterUiButton.onClick.AddListener(OnRecenterUiClicked);
            if (settingsBackButton != null) settingsBackButton.onClick.AddListener(CloseSettingsPanel);
            if (tutorialBackButton != null) tutorialBackButton.onClick.AddListener(CloseSettingsPanel);
            GameLocalization.OnLanguageChanged += HandleLanguageChanged;
        }

        private void UnbindEvents()
        {
            GameLocalization.OnLanguageChanged -= HandleLanguageChanged;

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
            if (howToPlayButton != null) howToPlayButton.onClick.RemoveListener(ShowTutorialPanel);
            if (settingsButton != null) settingsButton.onClick.RemoveListener(ShowSettingsPanel);
            if (recalibrateButton != null) recalibrateButton.onClick.RemoveListener(OnRecalibrateClicked);
            if (quitButton != null) quitButton.onClick.RemoveListener(OnQuitClicked);
            if (levelSelectBackButton != null) levelSelectBackButton.onClick.RemoveListener(CloseSettingsPanel);
            BindLevelButtons(false);

            if (pauseButton != null) pauseButton.onClick.RemoveListener(OnPauseClicked);
            if (hudHelpButton != null) hudHelpButton.onClick.RemoveListener(ShowTutorialPanel);
            if (hudReturnMenuButton != null) hudReturnMenuButton.onClick.RemoveListener(OnReturnMenuClicked);

            if (buyGrenadeButton != null) buyGrenadeButton.onClick.RemoveListener(OnBuyGrenadeClicked);
            if (buyMedkitButton != null) buyMedkitButton.onClick.RemoveListener(OnBuyMedkitClicked);
            if (nextWaveButton != null) nextWaveButton.onClick.RemoveListener(OnNextWaveClicked);
            if (shopHelpButton != null) shopHelpButton.onClick.RemoveListener(ShowTutorialPanel);
            if (shopReturnMenuButton != null) shopReturnMenuButton.onClick.RemoveListener(OnReturnMenuClicked);

            if (retryButton != null) retryButton.onClick.RemoveListener(OnStartClicked);
            if (roundEndMenuButton != null) roundEndMenuButton.onClick.RemoveListener(OnReturnMenuClicked);

            if (bgmVolumeSlider != null) bgmVolumeSlider.onValueChanged.RemoveListener(OnSettingsSliderChanged);
            if (sfxVolumeSlider != null) sfxVolumeSlider.onValueChanged.RemoveListener(OnSettingsSliderChanged);
            if (laserIntensitySlider != null) laserIntensitySlider.onValueChanged.RemoveListener(OnSettingsSliderChanged);
            if (languageButton != null) languageButton.onClick.RemoveListener(OnLanguageClicked);
            if (recenterUiButton != null) recenterUiButton.onClick.RemoveListener(OnRecenterUiClicked);
            if (settingsBackButton != null) settingsBackButton.onClick.RemoveListener(CloseSettingsPanel);
            if (tutorialBackButton != null) tutorialBackButton.onClick.RemoveListener(CloseSettingsPanel);
        }

        private void HandleLanguageChanged(GameLanguage _) => RefreshAllUI();

        private void RefreshAllUI()
        {
            RefreshLocalizedStaticLabels();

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
            RefreshLevelSelectUI();
            RefreshRoundEndUI();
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
                RefreshRoundEndUI();
            }
        }

        private void RefreshRoundEndUI()
        {
            if (gameLoopController == null) return;

            if (roundEndHeaderText != null)
            {
                if (gameLoopController.WasPlayerEliminated)
                {
                    roundEndHeaderText.text = GameLocalization.T("ELIMINATED", "ПОРАЖЕНИЕ");
                }
                else if (gameLoopController.LevelCleared)
                {
                    roundEndHeaderText.text = gameLoopController.IsNewBestTime
                        ? GameLocalization.T("LEVEL CLEARED - NEW RECORD!", "УРОВЕНЬ ПРОЙДЕН — НОВЫЙ РЕКОРД!")
                        : GameLocalization.T("LEVEL CLEARED!", "УРОВЕНЬ ПРОЙДЕН!");
                }
                else
                {
                    roundEndHeaderText.text = GameLocalization.T("ROUND COMPLETE", "РАУНД ЗАВЕРШЁН");
                }
            }

            if (finalScoreText != null)
            {
                if (gameLoopController.LevelCleared)
                {
                    finalScoreText.text = GameLocalization.IsRussian
                        ? $"Время: {gameLoopController.LastClearTimeSeconds:F2} с  |  Счёт: {gameLoopController.Score}"
                        : $"Time: {gameLoopController.LastClearTimeSeconds:F2} s  |  Score: {gameLoopController.Score}";
                }
                else
                {
                    finalScoreText.SetText(GameLocalization.IsRussian ? "Счёт: {0}" : "Score: {0}", gameLoopController.Score);
                }
            }

            if (bestScoreText != null)
            {
                if (gameLoopController.CurrentMode == GameMode.CampaignLevel)
                {
                    float best = gameLoopController.GetLevelBestTime(gameLoopController.SelectedLevel);
                    bestScoreText.text = GameLocalization.IsRussian
                        ? (best > 0f ? $"Лучшее время: {best:F2} с" : "Лучшее время: --.-- с")
                        : (best > 0f ? $"Best Time: {best:F2} s" : "Best Time: --.-- s");
                }
                else
                {
                    bestScoreText.SetText(GameLocalization.IsRussian ? "Рекорд: {0}" : "Best: {0}", gameLoopController.Stats.bestScore);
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

        private void SetActivePanels(bool main, bool levelSelect, bool hud, bool shop, bool roundEnd, bool settings, bool tutorial = false)
        {
            if (mainMenuPanel != null) mainMenuPanel.SetActive(main);
            if (levelSelectPanel != null) levelSelectPanel.SetActive(levelSelect);
            if (hudPanel != null) hudPanel.SetActive(hud);
            if (shopPanel != null) shopPanel.SetActive(shop);
            if (roundEndPanel != null) roundEndPanel.SetActive(roundEnd);
            if (settingsPanel != null) settingsPanel.SetActive(settings);
            if (tutorialPanel != null) tutorialPanel.SetActive(tutorial);
        }

        private void HandleTimerChanged(float remainingSeconds)
        {
            if (timerText == null) return;
            int total = Mathf.CeilToInt(Mathf.Max(0f, remainingSeconds));
            timerText.SetText(GameLocalization.IsRussian ? "Время: {0:00}:{1:00}" : "Time: {0:00}:{1:00}", (float)(total / 60), total % 60);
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
            if (scoreText != null) scoreText.SetText(GameLocalization.IsRussian ? "Счёт: {0}" : "Score: {0}", score);
        }

        private void HandleComboChanged(int comboCount, float multiplier)
        {
            if (comboText == null) return;
            comboText.SetText(GameLocalization.IsRussian ? "Комбо: x{0:0.0} ({1})" : "Combo: x{0:0.0} ({1})", multiplier, comboCount);
            comboText.color = multiplier >= 2.9f
                ? new Color(1f, 0.45f, 0.1f)
                : (multiplier >= 1.4f ? new Color(1f, 0.9f, 0.25f) : Color.white);
        }

        private void HandleShardsChanged(int shards)
        {
            if (shardsText != null) shardsText.SetText(GameLocalization.IsRussian ? "Осколки: {0}" : "Shards: {0}", shards);
            if (shopShardsText != null) shopShardsText.SetText(GameLocalization.IsRussian ? "Осколки: {0}" : "Shards: {0}", shards);
            RefreshShopUI();
        }

        private void HandleWaveChanged(int wave)
        {
            if (waveText != null) waveText.SetText(GameLocalization.IsRussian ? "Волна {0}" : "Wave {0}", wave);
        }

        private void HandlePauseChanged(bool paused)
        {
            if (pauseButtonLabel != null)
            {
                pauseButtonLabel.text = paused
                    ? GameLocalization.T("Resume", "Продолжить")
                    : GameLocalization.T("Pause", "Пауза");
            }
        }

        private void HandleGrenadesChanged(int _) => RefreshShopUI();
        private void HandleMedkitsChanged(int _) => RefreshShopUI();

        private void RefreshShopUI()
        {
            if (gameLoopController == null) return;

            if (shopWaveTitleText != null)
            {
                shopWaveTitleText.SetText(GameLocalization.IsRussian ? "ВОЛНА {0} ПРОЙДЕНА" : "WAVE {0} COMPLETE", gameLoopController.CurrentWave);
            }

            if (shopShardsText != null)
            {
                shopShardsText.SetText(GameLocalization.IsRussian ? "Осколки: {0}" : "Shards: {0}", gameLoopController.EnergyShards);
            }

            if (buyGrenadeButton != null)
            {
                buyGrenadeButton.interactable = gameLoopController.CanBuyGrenade();
            }

            if (buyGrenadeLabel != null)
            {
                if (gameLoopController.GrenadeCount >= gameLoopController.MaxGrenades)
                {
                    buyGrenadeLabel.SetText(
                        GameLocalization.IsRussian ? "Гранаты: МАКС ({0}/{1})" : "Grenades: MAX ({0}/{1})",
                        (float)gameLoopController.GrenadeCount,
                        gameLoopController.MaxGrenades);
                }
                else
                {
                    buyGrenadeLabel.SetText(
                        GameLocalization.IsRussian ? "Граната: Взрыв+Скан ({0}) [{1}/{2}]" : "Buy Grenade: Blast+Reveal ({0}) [{1}/{2}]",
                        (float)gameLoopController.GrenadeCost,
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
                    buyMedkitLabel.SetText(
                        GameLocalization.IsRussian ? "Аптечки: МАКС ({0}/{1})" : "Medkits: MAX ({0}/{1})",
                        (float)gameLoopController.MedkitCount,
                        gameLoopController.MaxMedkits);
                }
                else
                {
                    buyMedkitLabel.SetText(
                        GameLocalization.IsRussian ? "Аптечка: к груди +50 HP ({0}) [{1}/{2}]" : "Buy Medkit: Chest +50 HP ({0}) [{1}/{2}]",
                        (float)gameLoopController.MedkitCost,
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

            if (languageButtonLabel != null)
            {
                languageButtonLabel.text = GameLocalization.IsRussian ? "РУССКИЙ (RU)" : "ENGLISH (EN)";
            }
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
                string levelName = GameLocalization.GetLevelName(lvl);
                float best = gameLoopController.GetLevelBestTime(lvl);
                lbl.text = GameLocalization.IsRussian
                    ? (best > 0f ? $"{levelName}  —  Рекорд: {best:F2} с" : $"{levelName}  —  Рекорд: --.-- с")
                    : (best > 0f ? $"{levelName}  —  Best: {best:F2} s" : $"{levelName}  —  Best: --.-- s");
            }
        }

        private void OnLanguageClicked()
        {
            if (gameLoopController != null)
            {
                gameLoopController.ToggleLanguage();
            }
            else
            {
                GameLocalization.ToggleLanguage();
            }
        }

        private void RefreshLocalizedStaticLabels()
        {
            SetChildLabel(mainMenuPanel, "Title", GameLocalization.T("ECHOES OF REALITY", "ECHOES OF REALITY"));
            SetChildLabel(mainMenuPanel, "StartButton/Label", GameLocalization.T("ENDLESS MODE", "БЕСКОНЕЧНЫЙ РЕЖИМ"));
            SetChildLabel(mainMenuPanel, "CampaignButton/Label", GameLocalization.T("CAMPAIGN (5 LEVELS)", "КАМПАНИЯ (5 УРОВНЕЙ)"));
            SetChildLabel(mainMenuPanel, "HowToPlayButton/Label", GameLocalization.T("HOW TO PLAY & CONTROLS", "ОБУЧЕНИЕ И УПРАВЛЕНИЕ"));
            SetChildLabel(mainMenuPanel, "SettingsButton/Label", GameLocalization.T("SETTINGS", "НАСТРОЙКИ"));
            SetChildLabel(mainMenuPanel, "RecalibrateButton/Label", GameLocalization.T("RECALIBRATE ROOM", "КАЛИБРОВКА КОМНАТЫ"));
            SetChildLabel(mainMenuPanel, "QuitButton/Label", GameLocalization.T("QUIT", "ВЫХОД"));

            SetChildLabel(levelSelectPanel, "Header", GameLocalization.T("CAMPAIGN LEVELS (SPEEDRUN)", "УРОВНИ КАМПАНИИ (СПИДРАН)"));
            SetChildLabel(levelSelectPanel, "LevelSelectBackButton/Label", GameLocalization.T("BACK", "НАЗАД"));

            SetChildLabel(hudPanel, "HudReturnMenuButton/Label", GameLocalization.T("Menu", "Меню"));

            SetChildLabel(shopPanel, "NextWaveButton/Label", GameLocalization.T("Next Wave / Resume", "След. волна / Продолжить"));
            SetChildLabel(shopPanel, "ShopReturnMenuButton/Label", GameLocalization.T("Main Menu", "Главное меню"));
            SetChildLabel(shopPanel, "ShopGuideHint", GameLocalization.T(
                "TIP: Grab glowing upgrade crystals on the Arsenal Stand or press BUY. Hover weapon cards to compare stats!",
                "СОВЕТ: бери светящиеся кристаллы апгрейдов на стойке или жми КУПИТЬ. Наведи на оружие для сравнения!"));

            SetChildLabel(roundEndPanel, "RetryButton/Label", GameLocalization.T("PLAY AGAIN", "ИГРАТЬ СНОВА"));
            SetChildLabel(roundEndPanel, "RoundEndMenuButton/Label", GameLocalization.T("MAIN MENU", "ГЛАВНОЕ МЕНЮ"));

            SetChildLabel(settingsPanel, "SettingsHeader", GameLocalization.T("SETTINGS", "НАСТРОЙКИ"));
            SetChildLabel(settingsPanel, "BgmVolumeRow/Label", GameLocalization.T("BGM Volume", "Громкость музыки"));
            SetChildLabel(settingsPanel, "SfxVolumeRow/Label", GameLocalization.T("SFX Volume", "Громкость эффектов"));
            SetChildLabel(settingsPanel, "LaserIntensityRow/Label", GameLocalization.T("Laser Intensity", "Яркость лазера"));
            SetChildLabel(settingsPanel, "LanguageRow/Label", GameLocalization.T("Language", "Язык интерфейса"));
            SetChildLabel(settingsPanel, "SettingsBackButton/Label", GameLocalization.T("BACK", "НАЗАД"));
            SetChildLabel(settingsPanel, "RecenterUIButton/Label", GameLocalization.T("Recenter UI", "Центрировать UI"));
            if (languageButtonLabel != null)
            {
                languageButtonLabel.text = GameLocalization.IsRussian ? "РУССКИЙ (RU)" : "ENGLISH (EN)";
            }

            SetChildLabel(tutorialPanel, "TutorialHeader", GameLocalization.T("HOW TO PLAY & CONTROLS", "ОБУЧЕНИЕ И УПРАВЛЕНИЕ"));
            SetChildLabel(tutorialPanel, "SectionCombat/Title", GameLocalization.T(
                "1. COMBAT LOOP (SCAN BEFORE YOU SHOOT!)",
                "1. КАК СРАЖАТЬСЯ (СНАЧАЛА СКАНИРУЙ!)"));
            SetChildLabel(tutorialPanel, "SectionCombat/Body", GameLocalization.T(
                "Hidden phantoms are immune and whisper nearby. Pulse SCAN (Left Trigger / Handheld Scanner / Open Palm) to reveal them, then shoot with Right Trigger or Pinch. Dodge or shoot incoming red enemy orbs!",
                "Скрытые призраки неуязвимы и выдают себя тихим звуком. Используй СКАН (левый триггер / сканер / открытая ладонь), чтобы проявить их, затем стреляй! Уклоняйся или сбивай красные снаряды."));
            SetChildLabel(tutorialPanel, "SectionGestures/Title", GameLocalization.T(
                "2. HAND TRACKING GESTURES",
                "2. ЖЕСТЫ ТРЕКИНГА РУК"));
            SetChildLabel(tutorialPanel, "SectionGestures/Body", GameLocalization.T(
                "Left Open Palm: Echo Scan  |  Left Middle Pinch or Peace (V): Pause\nRight Finger-Gun: Summon/Swap Owned Gun  |  Right Open Palm (0.5s): Dismiss Gun\nRight Index Pinch: Fire (hold = auto)  |  Any Pinch / Fist: UI Click & Grab Items",
                "Левая ладонь: Эхо-скан  |  Левая средний щипок или знак V: Пауза\nПравая «пистолет»: Взять/сменить купл. оружие  |  Правая ладонь (0.5с): Убрать оружие\nПравый щипок указат.: Огонь (зажать = авто)  |  Щипок / кулак: UI и хват предметов"));
            SetChildLabel(tutorialPanel, "SectionArsenal/Title", GameLocalization.T(
                "3. ARSENAL STAND, MEDKIT & GRENADE",
                "3. АРСЕНАЛ, АПТЕЧКА И ГРАНАТА"));
            SetChildLabel(tutorialPanel, "SectionArsenal/Body", GameLocalization.T(
                "Between waves, grab weapons or glowing Upgrade Crystals on the Arsenal Stand to boost Damage, Fire Rate, Health, Scan Radius & Cooling. Hold Green Medkit to chest (+50 HP). Throw Grenade to blast groups.",
                "Между волнами покупай оружие и кристаллы улучшений на стойке (Урон, Скорострельность, HP, Скан и Охлаждение). Зелёную аптечку поднеси к груди (+50 HP), гранату брось во врагов."));
            SetChildLabel(tutorialPanel, "TutorialBackButton/Label", GameLocalization.T("BACK", "НАЗАД"));
        }

        private static void SetChildLabel(GameObject root, string relativePath, string text)
        {
            if (root == null) return;
            Transform child = root.transform.Find(relativePath);
            if (child == null) return;
            TMP_Text tmp = child.GetComponent<TMP_Text>();
            if (tmp != null)
            {
                tmp.text = text;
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
