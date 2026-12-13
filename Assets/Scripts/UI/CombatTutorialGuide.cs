using EchoesOfReality.Core;
using TMPro;
using UnityEngine;

namespace EchoesOfReality.UI
{
    /// <summary>
    /// Event-driven Wave 1 combat onboarding banner that guides the player step-by-step:
    /// 1) Scan to reveal invisible anomalies, 2) Shoot revealed ghosts, 3) Clear the wave.
    /// </summary>
    public sealed class CombatTutorialGuide : MonoBehaviour
    {
        [SerializeField] private GameLoopController gameLoopController;
        [SerializeField] private EchoesOfReality.Gameplay.EcholocationScanner echolocationScanner;
        [SerializeField] private EchoesOfReality.Gameplay.HandheldScanner handheldScanner;
        [SerializeField] private EchoesOfReality.Gameplay.WeaponRackController weaponRack;
        [SerializeField] private GameObject bannerRoot;
        [SerializeField] private TMP_Text bannerText;

        private bool _hasScanned;
        private bool _hasHitTarget;

        private void OnEnable()
        {
            if (gameLoopController != null)
            {
                gameLoopController.OnStateChanged += HandleStateChanged;
                gameLoopController.OnWaveChanged += HandleWaveChanged;
            }

            if (echolocationScanner != null)
            {
                echolocationScanner.ScanTriggered += HandleScanTriggered;
            }

            if (handheldScanner != null)
            {
                handheldScanner.ScanTriggered += HandleScanTriggered;
            }

            if (weaponRack != null)
            {
                weaponRack.AnyWeaponHitTarget += HandleWeaponHit;
            }

            GameLocalization.OnLanguageChanged += HandleLanguageChanged;
            RefreshBanner();
        }

        private void OnDisable()
        {
            GameLocalization.OnLanguageChanged -= HandleLanguageChanged;

            if (gameLoopController != null)
            {
                gameLoopController.OnStateChanged -= HandleStateChanged;
                gameLoopController.OnWaveChanged -= HandleWaveChanged;
            }

            if (echolocationScanner != null)
            {
                echolocationScanner.ScanTriggered -= HandleScanTriggered;
            }

            if (handheldScanner != null)
            {
                handheldScanner.ScanTriggered -= HandleScanTriggered;
            }

            if (weaponRack != null)
            {
                weaponRack.AnyWeaponHitTarget -= HandleWeaponHit;
            }
        }

        private void HandleStateChanged(GameState state)
        {
            if (state == GameState.MainMenu)
            {
                _hasScanned = false;
                _hasHitTarget = false;
            }
            else if (state == GameState.ActiveWave && gameLoopController != null && gameLoopController.CurrentWave <= 1)
            {
                _hasScanned = false;
                _hasHitTarget = false;
            }

            RefreshBanner();
        }

        private void HandleWaveChanged(int wave)
        {
            if (wave <= 1)
            {
                _hasScanned = false;
                _hasHitTarget = false;
            }

            RefreshBanner();
        }

        private void HandleScanTriggered()
        {
            if (_hasScanned) return;
            _hasScanned = true;
            RefreshBanner();
        }

        private void HandleWeaponHit()
        {
            if (_hasHitTarget) return;
            _hasScanned = true;
            _hasHitTarget = true;
            RefreshBanner();
        }

        /// <summary>
        /// Updates the Wave 1 onboarding banner visibility and current instruction text.
        /// </summary>
        public void RefreshBanner()
        {
            bool show = gameLoopController != null &&
                        gameLoopController.CurrentState == GameState.ActiveWave &&
                        gameLoopController.CurrentWave <= 1;

            if (bannerRoot != null)
            {
                bannerRoot.SetActive(show);
            }

            if (!show || bannerText == null)
            {
                return;
            }

            if (!_hasScanned)
            {
                bannerText.text = GameLocalization.T(
                    "STEP 1/3: SCAN GHOSTS FIRST! Left Open Palm OR Grab Scanner + Trigger",
                    "ШАГ 1/3: СНАЧАЛА ПРОСКАНИРУЙ ПРИЗРАКОВ! Левая ладонь ИЛИ сканер + триггер");
            }
            else if (!_hasHitTarget)
            {
                bannerText.text = GameLocalization.T(
                    "STEP 2/3: SHOOT GLOWING GHOSTS! Hold the blaster and curl your index finger or press the trigger.",
                    "ШАГ 2/3. СТРЕЛЯЙ ПО СВЕТЯЩИМСЯ ЦЕЛЯМ! Возьми бластер и согни указательный палец или нажми триггер.");
            }
            else
            {
                bannerText.text = GameLocalization.T(
                    "STEP 3/3: CLEAR WAVE! Medkit = Hold to Chest (+50 HP) | Grenade = Throw",
                    "ШАГ 3/3: ЗАЧИСТИ ВОЛНУ! Аптечку — к груди (+50 HP) | Гранату — бросить");
            }
        }

        private void HandleLanguageChanged(GameLanguage _) => RefreshBanner();
    }
}
