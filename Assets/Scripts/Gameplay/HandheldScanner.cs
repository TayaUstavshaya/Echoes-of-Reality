using System;
using System.Collections;
using EchoesOfReality.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Grabbable handheld environment scanner. Pressing the trigger while holding it emits a wide pulse that
    /// permanently reveals every anomaly currently present on the level (new spawns must be scanned again).
    /// </summary>
    [RequireComponent(typeof(UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable))]
    public sealed class HandheldScanner : MonoBehaviour
    {
        [Header("Rack")]
        [SerializeField] private Transform rackSlotTransform;
        [SerializeField] private float returnToRackDelaySeconds = 4f;

        [Header("Scan")]
        [SerializeField] private float scanRadius = 9f;
        [SerializeField] private float cooldownSeconds = 4f;
        [SerializeField] private LayerMask anomalyLayerMask;

        [Header("Visuals & Audio")]
        [SerializeField] private Transform pulseWaveVisual;
        [SerializeField] private float waveVisualDuration = 0.9f;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip scanClip;
        [SerializeField] private AudioClip grabClip;
        [SerializeField] private AudioClip dropClip;

        private readonly Collider[] _overlapBuffer = new Collider[64];
        private UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable _grab;
        private Rigidbody _rigidbody;
        private XRBaseController _holdingController;
        private Transform _rayAttach;
        private Transform _handAttach;
        private WaitForSeconds _tickWait;
        private WaitForSeconds _returnWait;
        private Coroutine _cooldownCoroutine;
        private Coroutine _waveCoroutine;
        private Coroutine _returnCoroutine;
        private bool _isHeld;
        private bool _onCooldown;
        private bool _suppressDetachPhysics;
        private Vector3 _prevHeldPos;
        private Vector3 _smoothedThrowVelocity;

        public bool IsHeld => _isHeld;
        public bool IsReady => !_onCooldown;
        public event Action<bool> CooldownStateChanged;
        public event Action ScanTriggered;

        private void Awake()
        {
            _grab = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (_grab != null)
            {
                _grab.retainTransformParent = false;
            }
            _rigidbody = GetComponent<Rigidbody>();
            _tickWait = new WaitForSeconds(0.05f);
            _returnWait = new WaitForSeconds(returnToRackDelaySeconds);

            if (anomalyLayerMask.value == 0)
            {
                int layer = LayerMask.NameToLayer("Anomaly");
                if (layer >= 0) anomalyLayerMask = 1 << layer;
            }

            if (pulseWaveVisual != null) pulseWaveVisual.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            _grab.selectEntered.AddListener(OnSelectEntered);
            _grab.selectExited.AddListener(OnSelectExited);
            _grab.activated.AddListener(OnActivated);
        }

        private void OnDisable()
        {
            _grab.selectEntered.RemoveListener(OnSelectEntered);
            _grab.selectExited.RemoveListener(OnSelectExited);
            _grab.activated.RemoveListener(OnActivated);
            StopAllCoroutines();
            _cooldownCoroutine = null;
            _waveCoroutine = null;
            _returnCoroutine = null;
            _onCooldown = false;
            _isHeld = false;
            _holdingController = null;
        }

        private void Update()
        {
            if (_isHeld)
            {
                GrabAttachSnap.Apply(_rayAttach, _handAttach);
                if (Time.deltaTime > 0.0001f)
                {
                    Vector3 instantVel = (transform.position - _prevHeldPos) / Time.deltaTime;
                    _smoothedThrowVelocity = Vector3.Lerp(_smoothedThrowVelocity, instantVel, 0.35f);
                    _prevHeldPos = transform.position;
                }
            }
        }

        /// <summary>Assigns the rack slot used for returning the device.</summary>
        public void SetRackSlot(Transform slot) => rackSlotTransform = slot;

        /// <summary>Puts the device back onto its rack slot.</summary>
        public void SnapToRackSlot()
        {
            if (rackSlotTransform == null || _isHeld) return;
            if (_rigidbody != null)
            {
                if (!_rigidbody.isKinematic)
                {
                    _rigidbody.linearVelocity = Vector3.zero;
                    _rigidbody.angularVelocity = Vector3.zero;
                    _rigidbody.isKinematic = true;
                }
                _rigidbody.useGravity = false;
            }
            transform.SetParent(rackSlotTransform, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }

        /// <summary>
        /// Force-releases the scanner if held, resets cooldown/visuals, and snaps it back to its rack slot.
        /// </summary>
        public void ForceResetToRackSlot()
        {
            if (_grab != null && _grab.isSelected && _grab.interactionManager != null)
            {
                _suppressDetachPhysics = true;
                try
                {
                    var selector = _grab.firstInteractorSelecting;
                    if (selector != null)
                    {
                        _grab.interactionManager.SelectExit(selector, _grab);
                    }
                }
                finally
                {
                    _suppressDetachPhysics = false;
                }
            }

            StopAllCoroutines();
            _cooldownCoroutine = null;
            _waveCoroutine = null;
            _returnCoroutine = null;

            _isHeld = false;
            _holdingController = null;
            _rayAttach = null;
            _handAttach = null;
            _onCooldown = false;

            if (pulseWaveVisual != null)
            {
                pulseWaveVisual.gameObject.SetActive(false);
            }

            CooldownStateChanged?.Invoke(true);
            SnapToRackSlot();
        }

        /// <summary>Emits the scan pulse if the cooldown allows.</summary>
        public void TriggerScan()
        {
            if (!_isHeld || _onCooldown) return;

            _onCooldown = true;
            CooldownStateChanged?.Invoke(false);
            if (_cooldownCoroutine != null) StopCoroutine(_cooldownCoroutine);
            _cooldownCoroutine = StartCoroutine(CooldownRoutine());

            if (audioSource != null && scanClip != null) audioSource.PlayOneShot(scanClip);
            if (_holdingController != null) _holdingController.SendHapticImpulse(0.5f, 0.2f);

            if (pulseWaveVisual != null)
            {
                if (_waveCoroutine != null) StopCoroutine(_waveCoroutine);
                _waveCoroutine = StartCoroutine(WaveRoutine());
            }

            RoomSurfacePulseEffect.TriggerGlobalPulse();
            ScanTriggered?.Invoke();

            int count = Physics.OverlapSphereNonAlloc(
                transform.position, scanRadius, _overlapBuffer, anomalyLayerMask, QueryTriggerInteraction.Collide);

            for (int i = 0; i < count; i++)
            {
                Collider col = _overlapBuffer[i];
                if (col != null)
                {
                    IDamageable target = col.GetComponentInParent<IDamageable>();
                    if (target != null)
                    {
                        // 0 = permanent reveal for everything that exists right now.
                        target.Reveal(0f);
                    }
                }
                _overlapBuffer[i] = null;
            }
        }

        private void OnActivated(ActivateEventArgs args) => TriggerScan();

        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            _isHeld = true;
            _prevHeldPos = transform.position;
            _smoothedThrowVelocity = Vector3.zero;
            if (_returnCoroutine != null)
            {
                StopCoroutine(_returnCoroutine);
                _returnCoroutine = null;
            }

            _holdingController = args.interactorObject.transform.GetComponentInParent<XRBaseController>();
            GrabAttachSnap.Resolve(args.interactorObject, args.interactableObject, out _rayAttach, out _handAttach);
            GrabAttachSnap.Apply(_rayAttach, _handAttach);

            if (audioSource != null && grabClip != null) audioSource.PlayOneShot(grabClip);
        }

        private void OnSelectExited(SelectExitEventArgs args)
        {
            _isHeld = false;
            _holdingController = null;
            _rayAttach = null;
            _handAttach = null;

            if (_suppressDetachPhysics)
            {
                return;
            }

            if (audioSource != null && dropClip != null) audioSource.PlayOneShot(dropClip);

            if (gameObject.activeInHierarchy)
            {
                StartCoroutine(EnablePhysicsNextFrame());
                if (rackSlotTransform != null)
                {
                    if (_returnCoroutine != null) StopCoroutine(_returnCoroutine);
                    _returnCoroutine = StartCoroutine(ReturnRoutine());
                }
            }
        }

        private IEnumerator EnablePhysicsNextFrame()
        {
            yield return null;
            if (!_isHeld && _rigidbody != null)
            {
                _rigidbody.isKinematic = false;
                _rigidbody.useGravity = true;
                _rigidbody.linearVelocity = Vector3.ClampMagnitude(_smoothedThrowVelocity * 1.25f, 12f);
                _rigidbody.WakeUp();
            }
        }

        private IEnumerator ReturnRoutine()
        {
            yield return _returnWait;
            SnapToRackSlot();
            _returnCoroutine = null;
        }

        private IEnumerator CooldownRoutine()
        {
            float remaining = cooldownSeconds;
            while (remaining > 0f)
            {
                yield return _tickWait;
                remaining -= 0.05f;
            }
            _onCooldown = false;
            _cooldownCoroutine = null;
            CooldownStateChanged?.Invoke(true);
        }

        private IEnumerator WaveRoutine()
        {
            pulseWaveVisual.gameObject.SetActive(true);
            float elapsed = 0f;
            float maxScale = scanRadius * 2f;
            while (elapsed < waveVisualDuration)
            {
                elapsed += Time.deltaTime;
                float s = Mathf.Lerp(0.1f, maxScale, Mathf.Clamp01(elapsed / waveVisualDuration));
                pulseWaveVisual.localScale = new Vector3(s, s, s);
                yield return null;
            }
            pulseWaveVisual.gameObject.SetActive(false);
            _waveCoroutine = null;
        }
    }
}
