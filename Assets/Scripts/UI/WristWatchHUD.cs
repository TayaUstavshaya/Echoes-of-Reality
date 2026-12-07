using EchoesOfReality.Core;
using EchoesOfReality.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EchoesOfReality.UI
{
    /// <summary>
    /// Wrist watch HUD: health bar, shards, score, wave/timer and scanner readiness.
    /// </summary>
    public sealed class WristWatchHUD : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameLoopController gameLoopController;
        [SerializeField] private EcholocationScanner scanner;
        [SerializeField] private HandheldScanner handheldScanner;

        [Header("Watch UI Elements")]
        [SerializeField] private Image hpFillImage;
        [SerializeField] private TMP_Text hpText;
        [SerializeField] private TMP_Text scanStatusText;
        [SerializeField] private TMP_Text waveTimerText;
        [SerializeField] private TMP_Text shardsText;
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text shieldStatusText;

        [Header("Damage Direction Indicator")]
        [SerializeField] private RectTransform damageArrowRect;
        [SerializeField] private Image damageArrowImage;
        [SerializeField] private float damageArrowDuration = 1.2f;

        private bool _pulseReady = true;
        private bool _handheldReady = true;
        private WaitForSeconds _arrowHideWait;
        private Transform _cameraTransform;
        private Vector3 _lastAttackerPosition;
        private Coroutine _arrowRoutine;

        private void Awake()
        {
            _arrowHideWait = new WaitForSeconds(Mathf.Max(0.2f, damageArrowDuration));
            if (Camera.main != null)
            {
                _cameraTransform = Camera.main.transform;
            }

            if (damageArrowRect != null)
            {
                damageArrowRect.gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (gameLoopController != null)
            {
                gameLoopController.OnStateChanged += HandleStateChanged;
                gameLoopController.OnPlayerHealthChanged += HandleHealthChanged;
                gameLoopController.OnMedkitsChanged += HandleMedkitsChanged;
                gameLoopController.OnTimerChanged += HandleTimerChanged;
                gameLoopController.OnWaveChanged += HandleWaveChanged;
                gameLoopController.OnShardsChanged += HandleShardsChanged;
                gameLoopController.OnScoreChanged += HandleScoreChanged;
                gameLoopController.OnPlayerDamagedFrom += HandlePlayerDamagedFrom;
                gameLoopController.OnShieldChanged += HandleShieldChanged;
                HandleHealthChanged(gameLoopController.CurrentPlayerHP, gameLoopController.MaxPlayerHP);
                UpdateWaveTimer(gameLoopController.CurrentWave, gameLoopController.RemainingTime);
                HandleShardsChanged(gameLoopController.EnergyShards);
                HandleScoreChanged(gameLoopController.Score);
                HandleShieldChanged(gameLoopController.HasShield);
            }

            if (scanner != null)
            {
                scanner.CooldownStateChanged += HandlePulseReady;
                _pulseReady = scanner.IsReady;
            }

            if (handheldScanner != null)
            {
                handheldScanner.CooldownStateChanged += HandleHandheldReady;
                _handheldReady = handheldScanner.IsReady;
            }

            RefreshScanText();
        }

        private void OnDisable()
        {
            if (gameLoopController != null)
            {
                gameLoopController.OnStateChanged -= HandleStateChanged;
                gameLoopController.OnPlayerHealthChanged -= HandleHealthChanged;
                gameLoopController.OnMedkitsChanged -= HandleMedkitsChanged;
                gameLoopController.OnTimerChanged -= HandleTimerChanged;
                gameLoopController.OnWaveChanged -= HandleWaveChanged;
                gameLoopController.OnShardsChanged -= HandleShardsChanged;
                gameLoopController.OnScoreChanged -= HandleScoreChanged;
                gameLoopController.OnPlayerDamagedFrom -= HandlePlayerDamagedFrom;
                gameLoopController.OnShieldChanged -= HandleShieldChanged;
            }

            if (_arrowRoutine != null)
            {
                StopCoroutine(_arrowRoutine);
                _arrowRoutine = null;
            }

            if (damageArrowRect != null)
            {
                damageArrowRect.gameObject.SetActive(false);
            }

            if (scanner != null) scanner.CooldownStateChanged -= HandlePulseReady;
            if (handheldScanner != null) handheldScanner.CooldownStateChanged -= HandleHandheldReady;
        }

        private void HandleStateChanged(GameState state)
        {
            if (state == GameState.MainMenu || state == GameState.RoundEnd)
            {
                if (_arrowRoutine != null)
                {
                    StopCoroutine(_arrowRoutine);
                    _arrowRoutine = null;
                }

                if (damageArrowRect != null)
                {
                    damageArrowRect.gameObject.SetActive(false);
                }
            }
        }

        private void HandleHealthChanged(float current, float max)
        {
            float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            if (hpFillImage != null)
            {
                hpFillImage.fillAmount = ratio;
                hpFillImage.color = Color.Lerp(new Color(1f, 0.2f, 0.2f), new Color(0.15f, 0.95f, 0.45f), ratio);
            }

            if (hpText != null)
            {
                int medkits = gameLoopController != null ? gameLoopController.MedkitCount : 0;
                hpText.SetText("HP {0}/{1}  MED {2}", Mathf.CeilToInt(current), Mathf.CeilToInt(max), medkits);
            }
        }

        private void HandleMedkitsChanged(int _)
        {
            if (gameLoopController != null)
            {
                HandleHealthChanged(gameLoopController.CurrentPlayerHP, gameLoopController.MaxPlayerHP);
            }
        }

        private void HandleShardsChanged(int shards)
        {
            if (shardsText != null) shardsText.SetText("SHARDS {0}", shards);
        }

        private void HandleScoreChanged(int score)
        {
            if (scoreText != null) scoreText.SetText("SCORE {0}", score);
        }

        private void HandlePulseReady(bool ready)
        {
            _pulseReady = ready;
            RefreshScanText();
        }

        private void HandleHandheldReady(bool ready)
        {
            _handheldReady = ready;
            RefreshScanText();
        }

        private void RefreshScanText()
        {
            if (scanStatusText == null) return;
            bool ready = handheldScanner != null ? _handheldReady : _pulseReady;
            scanStatusText.text = ready ? "SCAN READY" : "SCAN RECHARGING";
            scanStatusText.color = ready ? new Color(0.2f, 0.95f, 1f) : new Color(1f, 0.65f, 0.2f);
        }

        private void HandleTimerChanged(float remainingSeconds)
        {
            int wave = gameLoopController != null ? gameLoopController.CurrentWave : 1;
            UpdateWaveTimer(wave, remainingSeconds);
        }

        private void HandleWaveChanged(int wave)
        {
            float remaining = gameLoopController != null ? gameLoopController.RemainingTime : 180f;
            UpdateWaveTimer(wave, remaining);
        }

        private void UpdateWaveTimer(int wave, float remainingSeconds)
        {
            if (waveTimerText == null) return;
            int total = Mathf.CeilToInt(Mathf.Max(0f, remainingSeconds));
            waveTimerText.SetText("WAVE {0}   {1:00}:{2:00}", wave, total / 60, total % 60);
        }

        private void Update()
        {
            if (damageArrowRect != null && damageArrowRect.gameObject.activeSelf)
            {
                UpdateDamageArrowRotation();
            }
        }

        private void HandleShieldChanged(bool hasShield)
        {
            if (shieldStatusText == null) return;
            shieldStatusText.text = hasShield ? "SHIELD: ACTIVE" : "SHIELD: NONE";
            shieldStatusText.color = hasShield ? new Color(1f, 0.88f, 0.25f) : new Color(0.6f, 0.65f, 0.72f);
        }

        private void HandlePlayerDamagedFrom(Vector3 attackerPosition)
        {
            if (damageArrowRect == null) return;

            _lastAttackerPosition = attackerPosition;
            damageArrowRect.gameObject.SetActive(true);
            UpdateDamageArrowRotation();

            if (_arrowRoutine != null)
            {
                StopCoroutine(_arrowRoutine);
            }

            _arrowRoutine = StartCoroutine(HideArrowRoutine());
        }

        private void UpdateDamageArrowRotation()
        {
            if (_cameraTransform == null)
            {
                if (Camera.main == null) return;
                _cameraTransform = Camera.main.transform;
            }

            Vector3 forward = _cameraTransform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();

            Vector3 toAttacker = _lastAttackerPosition - _cameraTransform.position;
            toAttacker.y = 0f;
            if (toAttacker.sqrMagnitude < 0.0001f) return;
            toAttacker.Normalize();

            float angle = Vector3.SignedAngle(forward, toAttacker, Vector3.up);
            damageArrowRect.localEulerAngles = new Vector3(0f, 0f, -angle);
        }

        private System.Collections.IEnumerator HideArrowRoutine()
        {
            yield return _arrowHideWait;
            if (damageArrowRect != null)
            {
                damageArrowRect.gameObject.SetActive(false);
            }
            _arrowRoutine = null;
        }
    }
}
