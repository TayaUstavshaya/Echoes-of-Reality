using System.Collections;
using EchoesOfReality.Core;
using UnityEngine;
using UnityEngine.UI;

namespace EchoesOfReality.UI
{
    /// <summary>
    /// Displays soft peripheral edge vignettes when taking damage, healing, or at low HP,
    /// keeping the center unobstructed for Mixed Reality comfort.
    /// </summary>
    public class DamageIndicatorUI : MonoBehaviour
    {
        [SerializeField] private GameLoopController gameLoopController;
        [SerializeField] private Image vignetteImage;
        [SerializeField] private float fadeDuration = 0.4f;
        [SerializeField] private float peakAlpha = 0.55f;
        [SerializeField] private float lowHpThresholdRatio = 0.35f;

        private Coroutine _fadeRoutine;
        private Coroutine _lowHpPulseRoutine;
        private Texture2D _vignetteTexture;
        private Sprite _vignetteSprite;
        private bool _isLowHp;
        private bool _flashActive;

        private void Awake()
        {
            if (vignetteImage != null)
            {
                if (vignetteImage.sprite == null)
                {
                    CreateProceduralVignetteSprite();
                    vignetteImage.sprite = _vignetteSprite;
                }

                Color c = vignetteImage.color;
                c.a = 0f;
                vignetteImage.color = c;
                vignetteImage.raycastTarget = false;
            }
        }

        private void OnEnable()
        {
            if (gameLoopController != null)
            {
                gameLoopController.OnPlayerDamagedFrom += HandlePlayerDamaged;
                gameLoopController.OnPlayerHealed += HandlePlayerHealed;
                gameLoopController.OnPlayerHealthChanged += HandlePlayerHealthChanged;
                gameLoopController.OnStateChanged += HandleGameStateChanged;
                HandlePlayerHealthChanged(gameLoopController.CurrentPlayerHP, gameLoopController.MaxPlayerHP);
            }
        }

        private void OnDisable()
        {
            if (gameLoopController != null)
            {
                gameLoopController.OnPlayerDamagedFrom -= HandlePlayerDamaged;
                gameLoopController.OnPlayerHealed -= HandlePlayerHealed;
                gameLoopController.OnPlayerHealthChanged -= HandlePlayerHealthChanged;
                gameLoopController.OnStateChanged -= HandleGameStateChanged;
            }

            if (_fadeRoutine != null)
            {
                StopCoroutine(_fadeRoutine);
                _fadeRoutine = null;
            }

            StopLowHpPulse();
            _flashActive = false;
        }

        private void OnDestroy()
        {
            if (_vignetteSprite != null)
            {
                Destroy(_vignetteSprite);
                _vignetteSprite = null;
            }

            if (_vignetteTexture != null)
            {
                Destroy(_vignetteTexture);
                _vignetteTexture = null;
            }
        }

        private void HandlePlayerDamaged(Vector3 attackerPosition)
        {
            TriggerFlash(new Color(0.92f, 0.08f, 0.08f, 1f), peakAlpha, fadeDuration);
        }

        private void HandlePlayerHealed(float amount)
        {
            TriggerFlash(new Color(0.10f, 0.95f, 0.45f, 1f), 0.42f, 0.48f);
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (state != GameState.ActiveWave)
            {
                StopLowHpPulse();
            }
            else if (gameLoopController != null)
            {
                HandlePlayerHealthChanged(gameLoopController.CurrentPlayerHP, gameLoopController.MaxPlayerHP);
            }
        }

        private void HandlePlayerHealthChanged(float current, float max)
        {
            bool inCombat = gameLoopController != null && gameLoopController.CurrentState == GameState.ActiveWave;
            bool shouldPulse = inCombat && current > 0f && max > 0f && (current / max) <= lowHpThresholdRatio;
            if (shouldPulse == _isLowHp) return;

            _isLowHp = shouldPulse;
            if (_isLowHp)
            {
                if (_lowHpPulseRoutine == null && gameObject.activeInHierarchy)
                {
                    _lowHpPulseRoutine = StartCoroutine(LowHpPulseRoutine());
                }
            }
            else
            {
                StopLowHpPulse();
            }
        }

        private void TriggerFlash(Color flashColor, float peak, float duration)
        {
            if (vignetteImage == null || !gameObject.activeInHierarchy)
            {
                return;
            }

            if (_fadeRoutine != null)
            {
                StopCoroutine(_fadeRoutine);
            }

            _fadeRoutine = StartCoroutine(FadeVignetteRoutine(flashColor, peak, duration));
        }

        private void StopLowHpPulse()
        {
            _isLowHp = false;
            if (_lowHpPulseRoutine != null)
            {
                StopCoroutine(_lowHpPulseRoutine);
                _lowHpPulseRoutine = null;
            }

            if (!_flashActive && vignetteImage != null)
            {
                Color c = vignetteImage.color;
                c.a = 0f;
                vignetteImage.color = c;
            }
        }

        private IEnumerator FadeVignetteRoutine(Color flashColor, float peak, float dur)
        {
            _flashActive = true;
            float duration = Mathf.Max(0.05f, dur);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float alpha = Mathf.Lerp(peak, 0f, t);

                Color c = flashColor;
                c.a = alpha;
                vignetteImage.color = c;

                yield return null;
            }

            Color endColor = vignetteImage.color;
            endColor.a = 0f;
            vignetteImage.color = endColor;
            _flashActive = false;
            _fadeRoutine = null;
        }

        private IEnumerator LowHpPulseRoutine()
        {
            while (_isLowHp)
            {
                if (!_flashActive && vignetteImage != null)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.2f);
                    vignetteImage.color = new Color(0.88f, 0.06f, 0.08f, Mathf.Lerp(0.08f, 0.28f, pulse));
                }

                yield return null;
            }

            _lowHpPulseRoutine = null;
        }

        private void CreateProceduralVignetteSprite()
        {
            const int size = 64;
            _vignetteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    // Keep center 65% clear for MR comfort; smoothly ramp alpha toward corners/edges.
                    float edgeFactor = Mathf.SmoothStep(0.62f, 1.25f, dist);
                    byte alphaByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(edgeFactor) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alphaByte);
                }
            }

            _vignetteTexture.SetPixels32(pixels);
            _vignetteTexture.Apply(false, true);

            _vignetteSprite = Sprite.Create(
                _vignetteTexture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f);
        }
    }
}
