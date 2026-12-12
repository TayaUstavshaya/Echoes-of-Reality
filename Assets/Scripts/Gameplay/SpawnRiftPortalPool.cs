using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Object pool for glowing 3D dimensional rift portals played when anomalies materialize in Mixed Reality.
    /// </summary>
    public sealed class SpawnRiftPortalPool : MonoBehaviour
    {
        [SerializeField] private Material portalRingMat;
        [SerializeField] private Material portalCoreMat;
        [SerializeField] private AudioClip portalOpenClip;
        [SerializeField] private int defaultCapacity = 10;
        [SerializeField] private int maxSize = 24;

        private ObjectPool<SpawnRiftPortal> _pool;
        private readonly List<SpawnRiftPortal> _active = new List<SpawnRiftPortal>(16);
        private Transform _cameraTransform;

        private void Awake()
        {
            if (Camera.main != null)
            {
                _cameraTransform = Camera.main.transform;
            }

            _pool = new ObjectPool<SpawnRiftPortal>(
                createFunc: CreatePortal,
                actionOnGet: p => p.gameObject.SetActive(true),
                actionOnRelease: p =>
                {
                    _active.Remove(p);
                    p.gameObject.SetActive(false);
                },
                actionOnDestroy: p => { if (p != null) Destroy(p.gameObject); },
                collectionCheck: false,
                defaultCapacity: defaultCapacity,
                maxSize: maxSize);
        }

        private void OnDestroy()
        {
            _pool?.Dispose();
        }

        /// <summary>
        /// Opens a glowing rift portal at <paramref name="position"/> and smoothly scales
        /// <paramref name="targetToScaleIn"/> from inside it.
        /// </summary>
        public void PlaySpawnRift(Vector3 position, Transform targetToScaleIn, Color riftColor, float scaleMultiplier = 1.0f)
        {
            if (_pool == null) return;
            if (_cameraTransform == null && Camera.main != null)
            {
                _cameraTransform = Camera.main.transform;
            }

            if (portalOpenClip != null)
            {
                AudioSource.PlayClipAtPoint(portalOpenClip, position, 0.55f);
            }

            SpawnRiftPortal portal = _pool.Get();
            _active.Add(portal);
            portal.Play(position, targetToScaleIn, riftColor, scaleMultiplier, _cameraTransform, ReleasePortal);
        }

        /// <summary>
        /// Immediately cancels active spawn portals and restores target scales before wave teardown.
        /// </summary>
        public void DespawnAllActive()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                SpawnRiftPortal p = _active[i];
                if (p != null && p.gameObject.activeSelf && _pool != null)
                {
                    p.ForceRestoreTargetScale();
                    _pool.Release(p);
                }
            }
            _active.Clear();
        }

        private void ReleasePortal(SpawnRiftPortal portal)
        {
            if (portal != null && portal.gameObject.activeSelf && _pool != null)
            {
                _pool.Release(portal);
            }
        }

        private SpawnRiftPortal CreatePortal()
        {
            var root = new GameObject("SpawnRiftPortal");
            root.transform.SetParent(transform, false);

            var coreDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            coreDisc.name = "PortalVoidDisc";
            coreDisc.transform.SetParent(root.transform, false);
            coreDisc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            coreDisc.transform.localScale = new Vector3(0.42f, 0.008f, 0.42f);
            Destroy(coreDisc.GetComponent<Collider>());
            Renderer coreRend = coreDisc.GetComponent<Renderer>();
            if (coreRend != null && portalCoreMat != null)
            {
                coreRend.sharedMaterial = portalCoreMat;
            }

            var outerRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            outerRing.name = "PortalEnergyRim";
            outerRing.transform.SetParent(root.transform, false);
            outerRing.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            outerRing.transform.localScale = new Vector3(0.48f, 0.014f, 0.48f);
            Destroy(outerRing.GetComponent<Collider>());
            Renderer ringRend = outerRing.GetComponent<Renderer>();
            if (ringRend != null && portalRingMat != null)
            {
                ringRend.sharedMaterial = portalRingMat;
            }

            var portal = root.AddComponent<SpawnRiftPortal>();
            portal.Bind(ringRend);
            root.SetActive(false);
            return portal;
        }
    }

    /// <summary>
    /// Individual pooled rift portal visual instance.
    /// </summary>
    public sealed class SpawnRiftPortal : MonoBehaviour
    {
        private static readonly int BaseColorShaderId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorShaderId = Shader.PropertyToID("_EmissionColor");

        private Renderer _ringRenderer;
        private MaterialPropertyBlock _propBlock;
        private Transform _targetTransform;
        private Vector3 _targetRestScale = Vector3.one;
        private Transform _cameraTransform;
        private System.Action<SpawnRiftPortal> _releaseCallback;
        private Coroutine _routine;

        internal void Bind(Renderer ringRenderer)
        {
            _ringRenderer = ringRenderer;
            _propBlock = new MaterialPropertyBlock();
        }

        internal void Play(
            Vector3 position,
            Transform targetToScaleIn,
            Color riftColor,
            float scaleMultiplier,
            Transform cam,
            System.Action<SpawnRiftPortal> release)
        {
            transform.position = position;
            _targetTransform = targetToScaleIn;
            _targetRestScale = targetToScaleIn != null ? targetToScaleIn.localScale : Vector3.one;
            _cameraTransform = cam;
            _releaseCallback = release;

            if (_ringRenderer != null)
            {
                if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
                _propBlock.SetColor(BaseColorShaderId, riftColor);
                _propBlock.SetColor(EmissionColorShaderId, riftColor * 2.8f);
                _ringRenderer.SetPropertyBlock(_propBlock);
            }

            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(PortalSequenceRoutine(Mathf.Max(0.4f, scaleMultiplier)));
        }

        internal void ForceRestoreTargetScale()
        {
            if (_targetTransform != null)
            {
                _targetTransform.localScale = _targetRestScale;
                _targetTransform = null;
            }
        }

        private void OnDisable()
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }
            ForceRestoreTargetScale();
        }

        private IEnumerator PortalSequenceRoutine(float scaleMult)
        {
            const float openDuration = 0.22f;
            const float emergeDuration = 0.42f;
            const float closeDuration = 0.28f;
            float totalDuration = openDuration + emergeDuration + closeDuration;

            if (_targetTransform != null)
            {
                _targetTransform.localScale = _targetRestScale * 0.05f;
            }

            float elapsed = 0f;
            while (elapsed < totalDuration)
            {
                elapsed += Time.deltaTime;
                if (_cameraTransform != null)
                {
                    Vector3 toCam = _cameraTransform.position - transform.position;
                    if (toCam.sqrMagnitude > 0.0001f)
                    {
                        transform.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
                    }
                }

                float portalScale;
                if (elapsed < openDuration)
                {
                    portalScale = Mathf.SmoothStep(0.05f, 1.0f, elapsed / openDuration);
                }
                else if (elapsed < openDuration + emergeDuration)
                {
                    portalScale = 1.0f;
                }
                else
                {
                    float closeT = (elapsed - openDuration - emergeDuration) / closeDuration;
                    portalScale = Mathf.SmoothStep(1.0f, 0.02f, closeT);
                }

                transform.localScale = Vector3.one * (portalScale * scaleMult);
                transform.Rotate(0f, 0f, 160f * Time.deltaTime, Space.Self);

                if (_targetTransform != null)
                {
                    float emergeT = Mathf.Clamp01(elapsed / (openDuration + emergeDuration));
                    float objFactor = Mathf.SmoothStep(0.05f, 1.0f, emergeT);
                    _targetTransform.localScale = _targetRestScale * objFactor;
                }

                yield return null;
            }

            ForceRestoreTargetScale();
            _routine = null;
            _releaseCallback?.Invoke(this);
        }
    }
}
