using System.Collections;
using EchoesOfReality.Core;
using UnityEngine;
using UnityEngine.UI;

namespace EchoesOfReality.UI
{
    /// <summary>
    /// Displays a soft peripheral red vignette around the edges of the screen when the player takes damage,
    /// keeping the center unobstructed for Mixed Reality comfort and fading out smoothly over 0.4 seconds.
    /// </summary>
    public class DamageIndicatorUI : MonoBehaviour
    {
        [SerializeField] private GameLoopController gameLoopController;
        [SerializeField] private Image vignetteImage;
        [SerializeField] private float fadeDuration = 0.4f;
        [SerializeField] private float peakAlpha = 0.55f;

        private Coroutine _fadeRoutine;
        private Texture2D _vignetteTexture;
        private Sprite _vignetteSprite;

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
            }
        }

        private void OnDisable()
        {
            if (gameLoopController != null)
            {
                gameLoopController.OnPlayerDamagedFrom -= HandlePlayerDamaged;
            }

            if (_fadeRoutine != null)
            {
                StopCoroutine(_fadeRoutine);
                _fadeRoutine = null;
            }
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
            if (vignetteImage == null)
            {
                return;
            }

            if (_fadeRoutine != null)
            {
                StopCoroutine(_fadeRoutine);
            }

            _fadeRoutine = StartCoroutine(FadeVignetteRoutine());
        }

        private IEnumerator FadeVignetteRoutine()
        {
            float duration = Mathf.Max(0.05f, fadeDuration);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float alpha = Mathf.Lerp(peakAlpha, 0f, t);

                Color c = vignetteImage.color;
                c.r = 0.9f;
                c.g = 0.08f;
                c.b = 0.08f;
                c.a = alpha;
                vignetteImage.color = c;

                yield return null;
            }

            Color endColor = vignetteImage.color;
            endColor.a = 0f;
            vignetteImage.color = endColor;
            _fadeRoutine = null;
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
