using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Attaches a live <see cref="MeshCollider"/> to each detected <see cref="ARPlane"/> (floor, tables, walls)
    /// so thrown grenades and dropped objects physically bounce off real-world surfaces,
    /// and flashes a brief neon grid pulse when the player triggers an echolocation scan.
    /// </summary>
    [RequireComponent(typeof(ARPlane))]
    [RequireComponent(typeof(MeshFilter))]
    [RequireComponent(typeof(MeshRenderer))]
    [RequireComponent(typeof(MeshCollider))]
    public sealed class RoomSurfacePulseEffect : MonoBehaviour
    {
        private static event Action GlobalPulseTriggered;

        [SerializeField] private float pulseDuration = 1.2f;
        [SerializeField] private float peakAlpha = 0.55f;

        private ARPlane _arPlane;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private MeshCollider _meshCollider;
        private MaterialPropertyBlock _propBlock;
        private Coroutine _pulseRoutine;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        /// <summary>
        /// Broadcasts a room-wide surface pulse to all active <see cref="ARPlane"/> surfaces.
        /// </summary>
        public static void TriggerGlobalPulse()
        {
            GlobalPulseTriggered?.Invoke();
        }

        private void Awake()
        {
            _arPlane = GetComponent<ARPlane>();
            _meshFilter = GetComponent<MeshFilter>();
            _meshRenderer = GetComponent<MeshRenderer>();
            _meshCollider = GetComponent<MeshCollider>();
            _propBlock = new MaterialPropertyBlock();

            int roomLayer = LayerMask.NameToLayer("RoomSurface");
            if (roomLayer >= 0)
            {
                gameObject.layer = roomLayer;
            }

            if (_meshRenderer != null)
            {
                _meshRenderer.enabled = false;
            }

            SyncColliderMesh();
        }

        private void OnEnable()
        {
            if (_arPlane != null)
            {
                _arPlane.boundaryChanged += OnBoundaryChanged;
            }

            GlobalPulseTriggered += HandleGlobalPulse;
            SyncColliderMesh();
        }

        private void OnDisable()
        {
            if (_arPlane != null)
            {
                _arPlane.boundaryChanged -= OnBoundaryChanged;
            }

            GlobalPulseTriggered -= HandleGlobalPulse;

            if (_pulseRoutine != null)
            {
                StopCoroutine(_pulseRoutine);
                _pulseRoutine = null;
            }
        }

        private void OnBoundaryChanged(ARPlaneBoundaryChangedEventArgs _)
        {
            SyncColliderMesh();
        }

        private void SyncColliderMesh()
        {
            if (_meshCollider != null && _meshFilter != null && _meshFilter.sharedMesh != null)
            {
                _meshCollider.sharedMesh = null;
                _meshCollider.sharedMesh = _meshFilter.sharedMesh;
            }
        }

        private void HandleGlobalPulse()
        {
            if (!gameObject.activeInHierarchy || _meshRenderer == null)
            {
                return;
            }

            if (_pulseRoutine != null)
            {
                StopCoroutine(_pulseRoutine);
            }

            _pulseRoutine = StartCoroutine(PulseRoutine());
        }

        private IEnumerator PulseRoutine()
        {
            _meshRenderer.enabled = true;
            float duration = Mathf.Max(0.2f, pulseDuration);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float alpha = Mathf.Lerp(peakAlpha, 0f, t);

                _meshRenderer.GetPropertyBlock(_propBlock);
                _propBlock.SetColor(BaseColorId, new Color(0.1f, 0.9f, 1f, alpha));
                _propBlock.SetColor(EmissionColorId, new Color(0.1f, 0.9f, 1f, 1f) * (1.8f * (1f - t)));
                _meshRenderer.SetPropertyBlock(_propBlock);

                yield return null;
            }

            _meshRenderer.enabled = false;
            _pulseRoutine = null;
        }
    }
}
