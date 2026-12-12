using System;
using System.Collections;
using EchoesOfReality.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Left-hand echolocation scanner using non-allocating sphere overlap to reveal nearby anomalies.
    /// </summary>
    public sealed class EcholocationScanner : MonoBehaviour
    {
        [Header("Input")]
        [SerializeField] private InputActionReference scanPulseAction;

        [Header("Scanner Settings")]
        [SerializeField] private float scanRadius = 3.0f;
        [SerializeField] private float revealDuration = 5.0f;
        [SerializeField] private float cooldownSeconds = 2.0f;
        [SerializeField] private LayerMask anomalyLayerMask;

        [Header("Visuals & Audio")]
        [SerializeField] private Transform pulseWaveVisual;
        [SerializeField] private float waveVisualDuration = 0.45f;
        [SerializeField] private AudioSource scannerAudioSource;
        [SerializeField] private AudioClip pulseCastClip;

        private readonly Collider[] _overlapBuffer = new Collider[32];
        private WaitForSeconds _cooldownStepWait;
        private Coroutine _cooldownCoroutine;
        private Coroutine _waveCoroutine;
        private Vector3 _defaultWaveLocalPos;
        private bool _isOnCooldown;
        private bool _combatActive;

        public bool IsReady => !_isOnCooldown;
        public event Action<bool> CooldownStateChanged;
        public event Action ScanTriggered;

        private void Awake()
        {
            _cooldownStepWait = new WaitForSeconds(0.05f);

            if (anomalyLayerMask.value == 0)
            {
                int layer = LayerMask.NameToLayer("Anomaly");
                if (layer >= 0)
                {
                    anomalyLayerMask = 1 << layer;
                }
            }

            if (pulseWaveVisual != null)
            {
                _defaultWaveLocalPos = pulseWaveVisual.localPosition;
                pulseWaveVisual.gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (scanPulseAction != null && scanPulseAction.action != null)
            {
                scanPulseAction.action.Enable();
                scanPulseAction.action.performed += OnScanPerformed;
            }
        }

        private void OnDisable()
        {
            if (scanPulseAction != null && scanPulseAction.action != null)
            {
                scanPulseAction.action.performed -= OnScanPerformed;
            }

            StopAllCoroutines();
            _cooldownCoroutine = null;
            _waveCoroutine = null;
            _isOnCooldown = false;
            CooldownStateChanged?.Invoke(true);
        }

        public void SetCombatActive(bool active) => _combatActive = active;

        public void SetScanRadius(float radius) => scanRadius = Mathf.Clamp(radius, 2.5f, 4.0f);

        /// <summary>
        /// Triggers an echolocation pulse if the scanner is ready.
        /// </summary>
        public void TriggerScanPulse()
        {
            if (!_combatActive || _isOnCooldown)
            {
                return;
            }

            if (pulseWaveVisual != null)
            {
                pulseWaveVisual.localPosition = _defaultWaveLocalPos;
            }
            ExecuteScanPulseAt(transform.position, scanRadius);
        }

        /// <summary>
        /// Triggers an echolocation pulse from a bare-hand palm gesture at the given world position.
        /// </summary>
        public void TriggerScanPulseFromGesture(Vector3 worldOrigin, bool isPaused)
        {
            if (_isOnCooldown || isPaused)
            {
                return;
            }

            if (pulseWaveVisual != null)
            {
                pulseWaveVisual.position = worldOrigin;
            }
            ExecuteScanPulseAt(worldOrigin, Mathf.Max(scanRadius, 5.5f));
        }

        private void ExecuteScanPulseAt(Vector3 worldOrigin, float radius)
        {
            if (isActiveAndEnabled && gameObject.activeInHierarchy)
            {
                _isOnCooldown = true;
                CooldownStateChanged?.Invoke(false);

                if (_cooldownCoroutine != null) StopCoroutine(_cooldownCoroutine);
                _cooldownCoroutine = StartCoroutine(CooldownRoutine());

                if (pulseWaveVisual != null)
                {
                    if (_waveCoroutine != null) StopCoroutine(_waveCoroutine);
                    _waveCoroutine = StartCoroutine(PulseWaveVisualRoutine());
                }
            }
            else
            {
                _isOnCooldown = false;
                CooldownStateChanged?.Invoke(true);
            }

            if (scannerAudioSource != null && pulseCastClip != null &&
                scannerAudioSource.enabled && scannerAudioSource.gameObject.activeInHierarchy)
            {
                scannerAudioSource.PlayOneShot(pulseCastClip);
            }

            RoomSurfacePulseEffect.TriggerGlobalPulse();
            ScanTriggered?.Invoke();

            int hitCount = Physics.OverlapSphereNonAlloc(
                worldOrigin,
                radius,
                _overlapBuffer,
                anomalyLayerMask,
                QueryTriggerInteraction.Collide
            );

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _overlapBuffer[i];
                if (col != null)
                {
                    IDamageable damageable = col.GetComponentInParent<IDamageable>();
                    if (damageable != null)
                    {
                        damageable.Reveal(revealDuration);
                    }
                }
                _overlapBuffer[i] = null;
            }
        }

        private void OnScanPerformed(InputAction.CallbackContext ctx) => TriggerScanPulse();

        private IEnumerator CooldownRoutine()
        {
            float remaining = cooldownSeconds;
            while (remaining > 0f)
            {
                yield return _cooldownStepWait;
                remaining -= 0.05f;
            }

            _isOnCooldown = false;
            _cooldownCoroutine = null;
            CooldownStateChanged?.Invoke(true);
        }

        private IEnumerator PulseWaveVisualRoutine()
        {
            pulseWaveVisual.gameObject.SetActive(true);
            float elapsed = 0f;
            float maxScale = scanRadius * 2f;

            while (elapsed < waveVisualDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / waveVisualDuration);
                float s = Mathf.Lerp(0.1f, maxScale, t);
                pulseWaveVisual.localScale = new Vector3(s, s, s);
                yield return null;
            }

            pulseWaveVisual.gameObject.SetActive(false);
            _waveCoroutine = null;
        }
    }
}
