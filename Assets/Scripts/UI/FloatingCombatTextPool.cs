using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Pool;

namespace EchoesOfReality.UI
{
    /// <summary>
    /// Object-pooled 3D floating combat text spawner for damage numbers and status popups
    /// (e.g. IMMUNE - SCAN!, SLOWED, INTERCEPTED! +50, DODGED!, +50 HP).
    /// </summary>
    public sealed class FloatingCombatTextPool : MonoBehaviour
    {
        public static FloatingCombatTextPool Instance { get; private set; }

        [SerializeField] private TMP_FontAsset sharedFont;
        [SerializeField] private int defaultCapacity = 20;
        [SerializeField] private int maxPoolSize = 40;

        private ObjectPool<FloatingCombatTextItem> _pool;
        private Transform _cameraTransform;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (Camera.main != null)
            {
                _cameraTransform = Camera.main.transform;
            }

            _pool = new ObjectPool<FloatingCombatTextItem>(
                createFunc: CreateItem,
                actionOnGet: item => item.gameObject.SetActive(true),
                actionOnRelease: item => item.gameObject.SetActive(false),
                actionOnDestroy: item => { if (item != null) Destroy(item.gameObject); },
                collectionCheck: false,
                defaultCapacity: defaultCapacity,
                maxSize: maxPoolSize);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            _pool?.Dispose();
        }

        /// <summary>
        /// Spawns an object-pooled floating damage number at the hit world position.
        /// </summary>
        public void SpawnDamage(Vector3 worldPos, int damageAmount, bool isHeavy = false)
        {
            if (_pool == null) return;
            FloatingCombatTextItem item = _pool.Get();
            Color col = isHeavy ? new Color(1f, 0.86f, 0.22f, 1f) : Color.white;
            float scale = isHeavy ? 1.25f : 1.0f;
            item.PlayDamage(worldPos, damageAmount, isHeavy, col, scale, ResolveCamera(), ReleaseItem);
        }

        /// <summary>
        /// Spawns an object-pooled floating status label (zero-GC for constant string labels).
        /// </summary>
        public void SpawnStatus(Vector3 worldPos, string label, Color color, float scale = 1.0f)
        {
            if (_pool == null || string.IsNullOrEmpty(label)) return;
            FloatingCombatTextItem item = _pool.Get();
            item.PlayStatus(worldPos, label, color, scale, ResolveCamera(), ReleaseItem);
        }

        private Transform ResolveCamera()
        {
            if (_cameraTransform == null && Camera.main != null)
            {
                _cameraTransform = Camera.main.transform;
            }
            return _cameraTransform;
        }

        private FloatingCombatTextItem CreateItem()
        {
            var go = new GameObject("FloatingCombatText");
            go.transform.SetParent(transform, false);

            var tmp = go.AddComponent<TextMeshPro>();
            if (sharedFont != null)
            {
                tmp.font = sharedFont;
            }
            tmp.fontSize = 1.75f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.outlineWidth = 0.22f;
            tmp.outlineColor = new Color32(8, 12, 20, 235);

            var rect = tmp.rectTransform;
            rect.sizeDelta = new Vector2(4f, 1f);

            var item = go.AddComponent<FloatingCombatTextItem>();
            item.Bind(tmp);
            go.SetActive(false);
            return item;
        }

        private void ReleaseItem(FloatingCombatTextItem item)
        {
            if (item != null && item.gameObject.activeSelf && _pool != null)
            {
                _pool.Release(item);
            }
        }
    }

    /// <summary>
    /// Pooled floating 3D TMP popup instance driven by a single coroutine.
    /// </summary>
    public sealed class FloatingCombatTextItem : MonoBehaviour
    {
        private TextMeshPro _tmp;
        private Transform _cameraTransform;
        private System.Action<FloatingCombatTextItem> _releaseCallback;
        private Coroutine _routine;

        internal void Bind(TextMeshPro tmp) => _tmp = tmp;

        internal void PlayDamage(
            Vector3 worldPos,
            int amount,
            bool isHeavy,
            Color color,
            float scale,
            Transform cam,
            System.Action<FloatingCombatTextItem> release)
        {
            if (_tmp == null) return;
            if (isHeavy)
            {
                _tmp.SetText("{0}!", (float)amount);
            }
            else
            {
                _tmp.SetText("{0}", (float)amount);
            }
            StartAnimation(worldPos, color, scale, cam, release);
        }

        internal void PlayStatus(
            Vector3 worldPos,
            string label,
            Color color,
            float scale,
            Transform cam,
            System.Action<FloatingCombatTextItem> release)
        {
            if (_tmp == null) return;
            _tmp.text = label;
            StartAnimation(worldPos, color, scale, cam, release);
        }

        private void StartAnimation(
            Vector3 worldPos,
            Color color,
            float scale,
            Transform cam,
            System.Action<FloatingCombatTextItem> release)
        {
            transform.position = worldPos;
            _cameraTransform = cam;
            _releaseCallback = release;
            _tmp.color = color;

            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(AnimateRoutine(worldPos, color, scale));
        }

        private void OnDisable()
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }
        }

        private IEnumerator AnimateRoutine(Vector3 startPos, Color baseColor, float baseScale)
        {
            const float duration = 0.72f;
            float elapsed = 0f;
            Vector3 targetScale = Vector3.one * (0.28f * baseScale);
            Vector3 popScale = targetScale * 1.28f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                float rise = 0.34f * (1f - (1f - t) * (1f - t));
                transform.position = startPos + Vector3.up * rise;

                float popT = Mathf.Clamp01(t / 0.18f);
                transform.localScale = Vector3.Lerp(popScale, targetScale, popT);

                if (_cameraTransform != null)
                {
                    transform.rotation = _cameraTransform.rotation;
                }

                Color c = baseColor;
                c.a = t < 0.55f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.55f) / 0.45f);
                _tmp.color = c;

                yield return null;
            }

            _routine = null;
            _releaseCallback?.Invoke(this);
        }
    }
}
