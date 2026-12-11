using System.Collections;
using EchoesOfReality.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Grabbable energy blaster supporting XRGrabInteractable pickup, aiming laser sight, raycast hit registration,
    /// ricochet/hit particle feedback, overheat, and automatic return to its rack slot when dropped.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    [RequireComponent(typeof(UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable))]
    public sealed class BlasterController : MonoBehaviour
    {
        [Header("Weapon Identity")]
        [SerializeField] private WeaponType weaponType = WeaponType.PulsePistol;
        [SerializeField] private Transform rackSlotTransform;
        [SerializeField] private float returnToRackDelaySeconds = 3.0f;

        [Header("Optional Input Fallback")]
        [SerializeField] private InputActionReference fireBlasterAction;
        [SerializeField] private Transform muzzleOrigin;

        [Header("Weapon Stats")]
        [SerializeField] private float damage = 25f;
        [SerializeField] private float fireCooldown = 0.24f;
        [SerializeField] private float maxRange = 22f;
        [SerializeField] private LayerMask anomalyLayerMask;
        [SerializeField] private LayerMask roomSurfaceLayerMask;

        [Header("Overheat")]
        [SerializeField] private float heatCapacity = 100f;
        [SerializeField] private float heatPerShot = 16f;
        [SerializeField] private float coolRatePerSecond = 35f;

        [Header("Shotgun & Stasis")]
        [SerializeField] private int shotgunPelletCount = 6;
        [SerializeField] private float shotgunSpreadDegrees = 9f;
        [SerializeField] private float stasisDurationSeconds = 3.0f;

        [Header("Visuals, Audio & Haptics")]
        [SerializeField] private LineRenderer beamRenderer;
        [SerializeField] private LineRenderer aimSightRenderer;
        [SerializeField] private float beamFlashDuration = 0.08f;
        [SerializeField] private Color beamBaseColor = new Color(0.15f, 0.95f, 1.0f, 1.0f);
        [SerializeField] private ParticleSystem ricochetVfx;
        [SerializeField] private ParticleSystem hitImpactVfx;
        [SerializeField] private AudioSource blasterAudioSource;
        [SerializeField] private AudioClip fireClip;
        [SerializeField] private AudioClip ricochetClip;
        [SerializeField] private AudioClip overheatClip;
        [SerializeField] private AudioClip grabClip;
        [SerializeField] private AudioClip dropClip;
        [SerializeField] private float hitHapticAmplitude = 0.7f;
        [SerializeField] private float hitHapticDuration = 0.12f;

        private UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable _grabInteractable;
        private Rigidbody _rigidbody;
        private XRBaseController _holdingController;
        private Transform _rayAttach;
        private Transform _handAttach;
        private bool _isHeld;
        private bool _combatActive = true;

        private float _baseDamage;
        private float _baseCooldown;
        private float _currentHeat;
        private float _laserIntensity = 1.0f;
        private bool _isOverheated;
        private bool _isCoolingDownFire;
        private int _lastFiredFrame = -1;

        private Vector3 _prevHeldPosition;
        private Vector3 _smoothedThrowVelocity;

        private WaitForSeconds _beamFlashWait;
        private WaitForSeconds _stepTickWait;
        private WaitForSeconds _returnRackWait;
        private WaitForSeconds _coolingBuffWait;
        private Coroutine _beamCoroutine;
        private Coroutine _fireCooldownCoroutine;
        private Coroutine _heatCoolCoroutine;
        private Coroutine _returnToRackCoroutine;
        private Coroutine _coolingBuffCoroutine;
        private LineRenderer[] _shotgunTracers;
        private float _damageMultiplier = 1f;
        private float _cooldownMultiplier = 1f;
        private bool _infiniteCoolingActive;
        private WeaponType _initialWeaponType;
        private bool _suppressDetachPhysics;
        private bool _isHandSummoned;
        private float _nextOverheatClipTime;

        public WeaponType WeaponType => weaponType;
        public bool IsHeld => _isHeld;
        public bool IsHandSummoned => _isHandSummoned;
        public bool IsOverheated => _isOverheated;

        public event System.Action ShotHitTarget;
        public event System.Action ShotMissedTarget;

        private void Awake()
        {
            _beamFlashWait = new WaitForSeconds(beamFlashDuration);
            _stepTickWait = new WaitForSeconds(0.05f);
            _returnRackWait = new WaitForSeconds(returnToRackDelaySeconds);
            _coolingBuffWait = new WaitForSeconds(5.0f);

            _grabInteractable = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (_grabInteractable != null)
            {
                _grabInteractable.retainTransformParent = false;
            }
            _rigidbody = GetComponent<Rigidbody>();
            _initialWeaponType = weaponType;

            ApplyCatalogDefaults();

            if (beamRenderer == null)
            {
                beamRenderer = GetComponent<LineRenderer>();
            }

            if (anomalyLayerMask.value == 0)
            {
                int layer = LayerMask.NameToLayer("Anomaly");
                if (layer >= 0)
                {
                    anomalyLayerMask = 1 << layer;
                }
            }

            if (roomSurfaceLayerMask.value == 0)
            {
                int roomLayer = LayerMask.NameToLayer("RoomSurface");
                if (roomLayer >= 0)
                {
                    roomSurfaceLayerMask = 1 << roomLayer;
                }
            }

            if (beamRenderer != null)
            {
                beamRenderer.enabled = false;
                beamRenderer.positionCount = 2;
                beamRenderer.useWorldSpace = true;
            }

            InitShotgunTracerPool();

            if (aimSightRenderer != null)
            {
                aimSightRenderer.enabled = false;
                aimSightRenderer.positionCount = 2;
                aimSightRenderer.useWorldSpace = true;
            }

            EnsureProceduralFeedbackParticles();
        }

        private void OnEnable()
        {
            if (_grabInteractable != null)
            {
                _grabInteractable.selectEntered.AddListener(OnSelectEntered);
                _grabInteractable.selectExited.AddListener(OnSelectExited);
                _grabInteractable.activated.AddListener(OnActivated);
            }

            if (fireBlasterAction != null && fireBlasterAction.action != null)
            {
                fireBlasterAction.action.Enable();
                fireBlasterAction.action.performed += OnFireActionPerformed;
            }
        }

        private void OnDisable()
        {
            if (_grabInteractable != null)
            {
                _grabInteractable.selectEntered.RemoveListener(OnSelectEntered);
                _grabInteractable.selectExited.RemoveListener(OnSelectExited);
                _grabInteractable.activated.RemoveListener(OnActivated);
            }

            if (fireBlasterAction != null && fireBlasterAction.action != null)
            {
                fireBlasterAction.action.performed -= OnFireActionPerformed;
            }

            StopAllCoroutines();
            _beamCoroutine = null;
            _fireCooldownCoroutine = null;
            _heatCoolCoroutine = null;
            _returnToRackCoroutine = null;
            _isCoolingDownFire = false;
            _isHeld = false;
            _isHandSummoned = false;
            _holdingController = null;

            if (beamRenderer != null) beamRenderer.enabled = false;
            if (aimSightRenderer != null) aimSightRenderer.enabled = false;
            SetShotgunTracersEnabled(false);
        }

        private void Update()
        {
            if (_isHeld)
            {
                GrabAttachSnap.Apply(_rayAttach, _handAttach);
                if (Time.deltaTime > 0.0001f)
                {
                    Vector3 instantVel = (transform.position - _prevHeldPosition) / Time.deltaTime;
                    _smoothedThrowVelocity = Vector3.Lerp(_smoothedThrowVelocity, instantVel, 0.35f);
                    _prevHeldPosition = transform.position;
                }
            }

            if (!_isHeld || aimSightRenderer == null)
            {
                return;
            }

            Transform origin = muzzleOrigin != null ? muzzleOrigin : transform;
            Vector3 startPos = origin.position;
            Vector3 dir = origin.forward;
            Vector3 endPos = startPos + dir * maxRange;

            if (Physics.Raycast(startPos, dir, out RaycastHit hit, maxRange, anomalyLayerMask | roomSurfaceLayerMask, QueryTriggerInteraction.Collide))
            {
                endPos = hit.point;
            }

            aimSightRenderer.SetPosition(0, startPos);
            aimSightRenderer.SetPosition(1, endPos);
        }

        public void SetRackSlot(Transform slot)
        {
            rackSlotTransform = slot;
        }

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
        /// Force-releases the weapon if held, clears heat/cooldowns/tracers, restores its default mode,
        /// and snaps it back to its weapon rack slot.
        /// </summary>
        public void ForceResetToRackSlot()
        {
            if (_grabInteractable != null && _grabInteractable.isSelected && _grabInteractable.interactionManager != null)
            {
                _suppressDetachPhysics = true;
                try
                {
                    var selector = _grabInteractable.firstInteractorSelecting;
                    if (selector != null)
                    {
                        _grabInteractable.interactionManager.SelectExit(selector, _grabInteractable);
                    }
                }
                finally
                {
                    _suppressDetachPhysics = false;
                }
            }

            StopAllCoroutines();
            _beamCoroutine = null;
            _fireCooldownCoroutine = null;
            _heatCoolCoroutine = null;
            _returnToRackCoroutine = null;
            _coolingBuffCoroutine = null;

            _isHeld = false;
            _isHandSummoned = false;
            _holdingController = null;
            _rayAttach = null;
            _handAttach = null;
            _currentHeat = 0f;
            _isOverheated = false;
            _isCoolingDownFire = false;
            _infiniteCoolingActive = false;
            _damageMultiplier = 1f;
            _cooldownMultiplier = 1f;

            if (beamRenderer != null) beamRenderer.enabled = false;
            if (aimSightRenderer != null) aimSightRenderer.enabled = false;
            SetShotgunTracersEnabled(false);

            if (_grabInteractable != null) _grabInteractable.enabled = true;

            SetActiveWeaponMode(_initialWeaponType);
            SnapToRackSlot();
        }

        /// <summary>
        /// Summons and mounts this blaster directly onto a bare-hand mount transform.
        /// </summary>
        public void AttachToHandMount(Transform mount)
        {
            if (mount == null) return;

            if (_grabInteractable != null && _grabInteractable.isSelected && _grabInteractable.interactionManager != null)
            {
                _suppressDetachPhysics = true;
                try
                {
                    var selector = _grabInteractable.firstInteractorSelecting;
                    if (selector != null)
                    {
                        _grabInteractable.interactionManager.SelectExit(selector, _grabInteractable);
                    }
                }
                finally
                {
                    _suppressDetachPhysics = false;
                }
            }

            if (_grabInteractable != null)
            {
                _grabInteractable.enabled = false;
            }

            if (_returnToRackCoroutine != null)
            {
                StopCoroutine(_returnToRackCoroutine);
                _returnToRackCoroutine = null;
            }

            _isHandSummoned = true;
            _isHeld = true;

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

            transform.SetParent(mount, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;

            if (aimSightRenderer != null)
            {
                aimSightRenderer.enabled = true;
            }

            PlayClip(grabClip);
        }

        /// <summary>
        /// Detaches this blaster from a bare-hand mount and returns it to its weapon rack slot.
        /// </summary>
        public void DetachFromHandMount()
        {
            if (!_isHandSummoned) return;
            _isHandSummoned = false;
            _isHeld = false;

            if (aimSightRenderer != null)
            {
                aimSightRenderer.enabled = false;
            }

            if (_grabInteractable != null)
            {
                _grabInteractable.enabled = true;
            }

            SnapToRackSlot();
        }

        public void SetCombatActive(bool active)
        {
            _combatActive = active;
        }

        public void ApplyUpgradeMultipliers(float damageMultiplier, float cooldownMultiplier)
        {
            _damageMultiplier = damageMultiplier;
            _cooldownMultiplier = cooldownMultiplier;
            damage = Mathf.Max(1f, _baseDamage * damageMultiplier);
            fireCooldown = Mathf.Max(0.05f, _baseCooldown * cooldownMultiplier);
        }

        /// <summary>
        /// Switches the active firing mode on this blaster using <see cref="WeaponCatalog"/>.
        /// </summary>
        public void SetActiveWeaponMode(WeaponType mode)
        {
            weaponType = mode;
            ApplyCatalogDefaults();
            ApplyUpgradeMultipliers(_damageMultiplier, _cooldownMultiplier);
            SetLaserIntensity(_laserIntensity);
        }

        public void SetLaserIntensity(float intensity)
        {
            _laserIntensity = Mathf.Clamp(intensity, 0.25f, 2.0f);
            Color scaled = beamBaseColor * _laserIntensity;
            scaled.a = beamBaseColor.a;

            if (beamRenderer != null)
            {
                beamRenderer.startColor = scaled;
                beamRenderer.endColor = scaled;
            }

            if (_shotgunTracers != null)
            {
                for (int i = 0; i < _shotgunTracers.Length; i++)
                {
                    if (_shotgunTracers[i] != null)
                    {
                        _shotgunTracers[i].startColor = scaled;
                        _shotgunTracers[i].endColor = scaled;
                    }
                }
            }
        }

        /// <summary>
        /// Fires a raycast along the barrel (+Z) when held by the player.
        /// </summary>
        public void FireRaycast()
        {
            if (!_isHeld || !_combatActive || _isCoolingDownFire)
            {
                return;
            }

            if (_lastFiredFrame == Time.frameCount)
            {
                return;
            }
            _lastFiredFrame = Time.frameCount;

            if (_isOverheated)
            {
                if (Time.time >= _nextOverheatClipTime)
                {
                    _nextOverheatClipTime = Time.time + 0.45f;
                    PlayClip(overheatClip);
                }
                return;
            }

            _isCoolingDownFire = true;
            if (_fireCooldownCoroutine != null)
            {
                StopCoroutine(_fireCooldownCoroutine);
            }
            _fireCooldownCoroutine = StartCoroutine(FireCooldownRoutine());

            AddHeat(heatPerShot);
            PlayClip(fireClip);

            Transform originTransform = muzzleOrigin != null ? muzzleOrigin : transform;
            Vector3 startPos = originTransform.position;
            Vector3 direction = originTransform.forward;

            if (weaponType == WeaponType.PlasmaShotgun)
            {
                FireShotgunFan(startPos, direction, originTransform.right, originTransform.up);
                return;
            }

            Vector3 endPos = startPos + direction * maxRange;
            bool hitValid = false;
            int rayMask = anomalyLayerMask | roomSurfaceLayerMask;
            if (Physics.Raycast(startPos, direction, out RaycastHit hit, maxRange, rayMask, QueryTriggerInteraction.Collide))
            {
                endPos = hit.point;
                hitValid = ProcessHit(hit);
            }

            if (hitValid) ShotHitTarget?.Invoke();
            else ShotMissedTarget?.Invoke();

            ShowBeamFlash(startPos, endPos);
        }

        /// <summary>Resets overheat immediately and disables heat buildup for 5 seconds.</summary>
        public void ActivateCoolingBuff()
        {
            _currentHeat = 0f;
            _isOverheated = false;
            if (!gameObject.activeInHierarchy) return;
            if (_coolingBuffCoroutine != null) StopCoroutine(_coolingBuffCoroutine);
            _coolingBuffCoroutine = StartCoroutine(CoolingBuffRoutine());
        }

        private IEnumerator CoolingBuffRoutine()
        {
            _infiniteCoolingActive = true;
            yield return _coolingBuffWait;
            _infiniteCoolingActive = false;
            _coolingBuffCoroutine = null;
        }

        private void FireShotgunFan(Vector3 startPos, Vector3 forward, Vector3 right, Vector3 up)
        {
            float maxOffset = Mathf.Tan(shotgunSpreadDegrees * 0.5f * Mathf.Deg2Rad);
            bool anyHit = false;
            int count = _shotgunTracers != null ? _shotgunTracers.Length : shotgunPelletCount;

            for (int i = 0; i < count; i++)
            {
                Vector2 rand = UnityEngine.Random.insideUnitCircle * maxOffset;
                Vector3 dir = (forward + right * rand.x + up * rand.y).normalized;
                Vector3 endPos = startPos + dir * maxRange;

                if (Physics.Raycast(startPos, dir, out RaycastHit hit, maxRange, anomalyLayerMask | roomSurfaceLayerMask, QueryTriggerInteraction.Collide))
                {
                    endPos = hit.point;
                    if (ProcessHit(hit, sendHaptic: false))
                    {
                        anyHit = true;
                    }
                }

                if (_shotgunTracers != null && i < _shotgunTracers.Length && _shotgunTracers[i] != null)
                {
                    _shotgunTracers[i].SetPosition(0, startPos);
                    _shotgunTracers[i].SetPosition(1, endPos);
                }
            }

            if (anyHit)
            {
                SendHaptic(hitHapticAmplitude, hitHapticDuration);
                ShotHitTarget?.Invoke();
            }
            else
            {
                ShotMissedTarget?.Invoke();
            }

            ShowShotgunTracersFlash();
        }

        private bool ProcessHit(RaycastHit hit, bool sendHaptic = true)
        {
            if (((1 << hit.collider.gameObject.layer) & roomSurfaceLayerMask.value) != 0)
            {
                PlayClip(ricochetClip);
                TriggerImpactVfx(ricochetVfx, hit.point, hit.normal);
                if (sendHaptic) SendHaptic(0.2f, 0.05f);
                return false;
            }

            IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
            if (target == null) return false;

            if (target is WaveBoss boss && boss.IsShielded)
            {
                target.TakeDamage(damage);
                TriggerImpactVfx(ricochetVfx, hit.point, hit.normal);
                if (sendHaptic) SendHaptic(0.2f, 0.05f);
                return false;
            }

            if (target.IsRevealed)
            {
                target.TakeDamage(damage);
                if (weaponType == WeaponType.StasisBeam)
                {
                    IStasisAffectable stasisTarget = hit.collider.GetComponentInParent<IStasisAffectable>();
                    stasisTarget?.ApplyStasis(stasisDurationSeconds);
                }
                TriggerImpactVfx(hitImpactVfx, hit.point, hit.normal);
                if (sendHaptic) SendHaptic(hitHapticAmplitude, hitHapticDuration);
                return true;
            }

            PlayClip(ricochetClip);
            TriggerImpactVfx(ricochetVfx, hit.point, hit.normal);
            if (sendHaptic) SendHaptic(0.2f, 0.05f);
            return false;
        }

        private void InitShotgunTracerPool()
        {
            int count = Mathf.Max(1, shotgunPelletCount);
            _shotgunTracers = new LineRenderer[count];
            Material mat = beamRenderer != null ? beamRenderer.sharedMaterial : null;
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("ShotgunTracer_" + i);
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.startWidth = 0.006f;
                lr.endWidth = 0.003f;
                lr.positionCount = 2;
                lr.useWorldSpace = true;
                lr.enabled = false;
                if (mat != null) lr.sharedMaterial = mat;
                _shotgunTracers[i] = lr;
            }
        }

        private void SetShotgunTracersEnabled(bool state)
        {
            if (_shotgunTracers == null) return;
            for (int i = 0; i < _shotgunTracers.Length; i++)
            {
                if (_shotgunTracers[i] != null) _shotgunTracers[i].enabled = state;
            }
        }

        private void ShowShotgunTracersFlash()
        {
            if (_beamCoroutine != null) StopCoroutine(_beamCoroutine);
            _beamCoroutine = StartCoroutine(ShotgunTracersRoutine());
        }

        private IEnumerator ShotgunTracersRoutine()
        {
            SetShotgunTracersEnabled(true);
            yield return _beamFlashWait;
            SetShotgunTracersEnabled(false);
            _beamCoroutine = null;
        }

        private void ApplyCatalogDefaults()
        {
            WeaponDefinition def = WeaponCatalog.Get(weaponType);
            _baseDamage = def.BaseDamage;
            _baseCooldown = def.BaseCooldown;
            damage = def.BaseDamage;
            fireCooldown = def.BaseCooldown;
            heatPerShot = def.HeatPerShot;
            maxRange = def.MaxRange;
            beamBaseColor = def.BeamColor;
        }

        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            _isHeld = true;
            _prevHeldPosition = transform.position;
            _smoothedThrowVelocity = Vector3.zero;
            if (_returnToRackCoroutine != null)
            {
                StopCoroutine(_returnToRackCoroutine);
                _returnToRackCoroutine = null;
            }

            _holdingController = args.interactorObject.transform.GetComponentInParent<XRBaseController>();
            GrabAttachSnap.Resolve(args.interactorObject, args.interactableObject, out _rayAttach, out _handAttach);
            GrabAttachSnap.Apply(_rayAttach, _handAttach);
            if (aimSightRenderer != null)
            {
                aimSightRenderer.enabled = true;
            }

            PlayClip(grabClip);
        }

        private void OnSelectExited(SelectExitEventArgs args)
        {
            _isHeld = false;
            _isHandSummoned = false;
            _holdingController = null;
            _rayAttach = null;
            _handAttach = null;
            if (aimSightRenderer != null)
            {
                aimSightRenderer.enabled = false;
            }

            if (_suppressDetachPhysics)
            {
                return;
            }

            PlayClip(dropClip);

            if (gameObject.activeInHierarchy)
            {
                StartCoroutine(EnableDropPhysicsNextFrame());
                if (rackSlotTransform != null)
                {
                    if (_returnToRackCoroutine != null) StopCoroutine(_returnToRackCoroutine);
                    _returnToRackCoroutine = StartCoroutine(ReturnToRackRoutine());
                }
            }
        }

        private IEnumerator EnableDropPhysicsNextFrame()
        {
            // Wait one frame so XRGrabInteractable completes its detach state restore first.
            yield return null;
            if (!_isHeld && _rigidbody != null)
            {
                _rigidbody.isKinematic = false;
                _rigidbody.useGravity = true;
                _rigidbody.linearVelocity = Vector3.ClampMagnitude(_smoothedThrowVelocity * 1.25f, 12f);
                _rigidbody.WakeUp();
            }
        }

        private void OnActivated(ActivateEventArgs args) => FireRaycast();

        private void OnFireActionPerformed(InputAction.CallbackContext ctx)
        {
            if (!_isHeld) return;

            if (ctx.control != null && ctx.control.device is UnityEngine.InputSystem.XR.XRController)
            {
                // XR controllers fire via XRGrabInteractable.activated strictly for the holding hand.
                return;
            }

            FireRaycast();
        }

        private IEnumerator ReturnToRackRoutine()
        {
            yield return _returnRackWait;
            SnapToRackSlot();
            _returnToRackCoroutine = null;
        }

        private void AddHeat(float amount)
        {
            if (_infiniteCoolingActive)
            {
                _currentHeat = 0f;
                _isOverheated = false;
                return;
            }

            _currentHeat = Mathf.Min(heatCapacity, _currentHeat + amount);
            if (_currentHeat >= heatCapacity)
            {
                _isOverheated = true;
                PlayClip(overheatClip);
            }

            if (_heatCoolCoroutine == null)
            {
                _heatCoolCoroutine = StartCoroutine(HeatDissipationRoutine());
            }
        }

        private void TriggerImpactVfx(ParticleSystem ps, Vector3 hitPoint, Vector3 hitNormal)
        {
            if (ps == null) return;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.transform.SetPositionAndRotation(hitPoint, Quaternion.LookRotation(hitNormal));
            ps.Play();
        }

        private void SendHaptic(float amplitude, float duration)
        {
            if (_holdingController != null)
            {
                _holdingController.SendHapticImpulse(amplitude, duration);
            }
        }

        private void ShowBeamFlash(Vector3 startPos, Vector3 endPos)
        {
            if (beamRenderer == null) return;
            beamRenderer.SetPosition(0, startPos);
            beamRenderer.SetPosition(1, endPos);

            if (_beamCoroutine != null) StopCoroutine(_beamCoroutine);
            _beamCoroutine = StartCoroutine(BeamFlashRoutine());
        }

        private IEnumerator BeamFlashRoutine()
        {
            beamRenderer.enabled = true;
            yield return _beamFlashWait;
            beamRenderer.enabled = false;
            _beamCoroutine = null;
        }

        private IEnumerator FireCooldownRoutine()
        {
            float remaining = fireCooldown;
            while (remaining > 0f)
            {
                yield return _stepTickWait;
                remaining -= 0.05f;
            }
            _isCoolingDownFire = false;
            _fireCooldownCoroutine = null;
        }

        private IEnumerator HeatDissipationRoutine()
        {
            while (_currentHeat > 0f)
            {
                yield return _stepTickWait;
                _currentHeat = Mathf.Max(0f, _currentHeat - coolRatePerSecond * 0.05f);
                if (_isOverheated && _currentHeat <= heatCapacity * 0.35f)
                {
                    _isOverheated = false;
                }
            }

            _isOverheated = false;
            _heatCoolCoroutine = null;
        }

        private void PlayClip(AudioClip clip)
        {
            if (blasterAudioSource != null && clip != null)
            {
                blasterAudioSource.PlayOneShot(clip);
            }
        }

        private void EnsureProceduralFeedbackParticles()
        {
            if (ricochetVfx == null)
            {
                ricochetVfx = CreateBurstParticles("RicochetVfx", new Color(1.0f, 0.55f, 0.1f, 1f), 10);
            }

            if (hitImpactVfx == null)
            {
                hitImpactVfx = CreateBurstParticles("HitImpactVfx", beamBaseColor, 14);
            }
        }

        private ParticleSystem CreateBurstParticles(string goName, Color color, int count)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.35f;
            main.startLifetime = 0.25f;
            main.startSpeed = 1.8f;
            main.startSize = 0.025f;
            main.startColor = color;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var psRend = go.GetComponent<ParticleSystemRenderer>();
            if (psRend != null && beamRenderer != null)
            {
                psRend.sharedMaterial = beamRenderer.sharedMaterial;
            }
            return ps;
        }
    }
}
