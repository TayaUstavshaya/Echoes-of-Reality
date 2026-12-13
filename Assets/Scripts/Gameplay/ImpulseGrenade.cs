using System.Collections;
using EchoesOfReality.Core;
using EchoesOfReality.UI;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Throwable Mixed Reality Impulse Grenade that physically bounces off real-world AR surfaces
    /// (tables, floors, walls) before detonating to reveal and damage all nearby anomalies.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable))]
    public sealed class ImpulseGrenade : MonoBehaviour
    {
        [Header("Blast Settings")]
        [SerializeField] private float blastRadius = 1.8f;
        [SerializeField] private float blastDamage = 45f;
        [SerializeField] private float playerSelfDamage = 25f;
        [SerializeField] private float fuseSeconds = 1.6f;
        [SerializeField] private float respawnSeconds = 1.5f;
        [SerializeField] private LayerMask anomalyLayerMask;

        [Header("References & Audio")]
        [SerializeField] private GameLoopController gameLoopController;
        [SerializeField] private MRSessionAnchorController anchorController;
        [SerializeField] private Transform rackSlotTransform;
        [SerializeField] private Renderer[] grenadeRenderers;
        [SerializeField] private Collider grenadeCollider;
        [SerializeField] private ParticleSystem blastParticles;
        [SerializeField] private AudioSource spatialAudioSource;
        [SerializeField] private AudioClip bounceClip;
        [SerializeField] private AudioClip explosionClip;

        [Header("Throw Physics")]
        [SerializeField] private float throwVelocityMultiplier = 1.45f;
        [SerializeField] private float maxThrowSpeed = 14f;

        private readonly Collider[] _hitBuffer = new Collider[32];
        private readonly IDamageable[] _damagedTargets = new IDamageable[32];
        private Rigidbody _rigidbody;
        private UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable _grabInteractable;
        private WaitForSeconds _fuseWait;
        private WaitForSeconds _respawnWait;
        private Coroutine _fuseRoutine;
        private Coroutine _respawnRoutine;
        private bool _isHeld;
        private bool _isArmed;
        private bool _detonated;
        private bool _suppressDetachPhysics;
        private int _bounceCount;
        private float _lastBounceTime;
        private Vector3 _prevPosition;
        private Vector3 _smoothedVelocity;
        private Transform _rayAttach;
        private Transform _handAttach;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _grabInteractable = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            _grabInteractable.throwOnDetach = false;

            if (gameLoopController == null)
            {
                gameLoopController = FindObjectOfType<GameLoopController>();
            }

            if (anchorController == null)
            {
                anchorController = FindObjectOfType<MRSessionAnchorController>();
            }

            _fuseWait = new WaitForSeconds(Mathf.Max(0.2f, fuseSeconds));
            _respawnWait = new WaitForSeconds(Mathf.Max(0.5f, respawnSeconds));

            if (anomalyLayerMask.value == 0)
            {
                int layer = LayerMask.NameToLayer("Anomaly");
                if (layer >= 0) anomalyLayerMask = 1 << layer;
            }

            if (grenadeRenderers == null || grenadeRenderers.Length == 0)
            {
                grenadeRenderers = GetComponentsInChildren<Renderer>(true);
            }

            if (grenadeCollider == null)
            {
                grenadeCollider = GetComponent<Collider>();
            }

            if (spatialAudioSource != null)
            {
                spatialAudioSource.spatialBlend = 1.0f;
                spatialAudioSource.playOnAwake = false;
            }

            if (gameLoopController == null || gameLoopController.GrenadeCount > 0)
            {
                SnapToRackSlot();
            }
            else
            {
                SetVisualsActive(false);
            }
        }

        private void OnEnable()
        {
            if (_grabInteractable != null)
            {
                _grabInteractable.selectEntered.AddListener(OnSelectEntered);
                _grabInteractable.selectExited.AddListener(OnSelectExited);
            }

            if (gameLoopController != null)
            {
                gameLoopController.OnGrenadesChanged += HandleGrenadesChanged;
                gameLoopController.OnStateChanged += HandleGameStateChanged;
            }
        }

        private void OnDisable()
        {
            if (_grabInteractable != null)
            {
                _grabInteractable.selectEntered.RemoveListener(OnSelectEntered);
                _grabInteractable.selectExited.RemoveListener(OnSelectExited);
            }

            if (gameLoopController != null)
            {
                gameLoopController.OnGrenadesChanged -= HandleGrenadesChanged;
                gameLoopController.OnStateChanged -= HandleGameStateChanged;
            }

            StopAllCoroutines();
            _isHeld = false;
            _fuseRoutine = null;
            _respawnRoutine = null;
        }

        private void Update()
        {
            if (_isHeld)
            {
                GrabAttachSnap.Apply(_rayAttach, _handAttach);
                if (Time.deltaTime > 0.0001f)
                {
                    Vector3 instantVel = (transform.position - _prevPosition) / Time.deltaTime;
                    _smoothedVelocity = Vector3.Lerp(_smoothedVelocity, instantVel, 0.35f);
                    _prevPosition = transform.position;
                }
            }
        }

        private void FixedUpdate()
        {
            if (!_isArmed || _detonated || _rigidbody == null || _rigidbody.isKinematic)
            {
                return;
            }

            float floorY = anchorController != null ? anchorController.FloorY : 0f;
            float minCenterY = floorY - 0.05f;
            if (transform.position.y <= minCenterY && _rigidbody.linearVelocity.y < 0f)
            {
                Vector3 p = transform.position;
                p.y = minCenterY;
                transform.position = p;

                Vector3 v = _rigidbody.linearVelocity;
                v.y = -v.y * 0.58f;
                v.x *= 0.85f;
                v.z *= 0.85f;
                _rigidbody.linearVelocity = v;

                RegisterBounce(false);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!_isArmed || _isHeld || _detonated)
            {
                return;
            }

            RegisterBounce(collision.collider.GetComponentInParent<IDamageable>() != null);
        }

        private void RegisterBounce(bool hitEnemy)
        {
            if (!hitEnemy && Time.time - _lastBounceTime < 0.08f)
            {
                return;
            }
            _lastBounceTime = Time.time;

            _bounceCount++;
            if (spatialAudioSource != null && bounceClip != null)
            {
                spatialAudioSource.PlayOneShot(bounceClip, 0.85f);
            }

            if (_bounceCount >= 2 || hitEnemy)
            {
                Detonate();
            }
        }

        private void HandleGrenadesChanged(int newCount)
        {
            if (_isHeld || _isArmed)
            {
                return;
            }

            if (newCount > 0)
            {
                if (_respawnRoutine == null &&
                    (_detonated || (grenadeCollider != null && !grenadeCollider.enabled)))
                {
                    SnapToRackSlot();
                }
            }
            else
            {
                if (_respawnRoutine != null)
                {
                    StopCoroutine(_respawnRoutine);
                    _respawnRoutine = null;
                }
                SetVisualsActive(false);
            }
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (state == GameState.MainMenu &&
                !_isHeld &&
                !_isArmed &&
                (gameLoopController == null || gameLoopController.GrenadeCount > 0))
            {
                SnapToRackSlot();
            }
        }

        /// <summary>
        /// Assigns the rack slot transform where the grenade respawns after detonation.
        /// </summary>
        public void SetRackSlot(Transform slot)
        {
            rackSlotTransform = slot;
        }

        /// <summary>
        /// Snaps the grenade back to its rack slot in a ready, un-armed state.
        /// </summary>
        public void SnapToRackSlot()
        {
            _isHeld = false;
            _isArmed = false;
            _detonated = false;
            _bounceCount = 0;
            _smoothedVelocity = Vector3.zero;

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

            SetVisualsActive(true);

            if (rackSlotTransform != null)
            {
                transform.SetParent(rackSlotTransform, false);
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
            }
        }

        /// <summary>
        /// Force-releases the grenade if held, stops fuse/respawn timers, and returns it to the rack.
        /// </summary>
        public void ForceResetToRackSlot(bool showOnRack = true)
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
            _fuseRoutine = null;
            _respawnRoutine = null;

            if (showOnRack)
            {
                SnapToRackSlot();
            }
            else
            {
                _isHeld = false;
                _isArmed = false;
                _detonated = false;
                _bounceCount = 0;
                _smoothedVelocity = Vector3.zero;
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
                SetVisualsActive(false);
            }
        }

        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (_respawnRoutine != null)
            {
                StopCoroutine(_respawnRoutine);
                _respawnRoutine = null;
            }

            if (_fuseRoutine != null)
            {
                StopCoroutine(_fuseRoutine);
                _fuseRoutine = null;
            }

            _isHeld = true;
            _isArmed = false;
            _detonated = false;
            _bounceCount = 0;
            _prevPosition = transform.position;
            _smoothedVelocity = Vector3.zero;

            GrabAttachSnap.Resolve(args.interactorObject, args.interactableObject, out _rayAttach, out _handAttach);
            GrabAttachSnap.Apply(_rayAttach, _handAttach);
        }

        private void OnSelectExited(SelectExitEventArgs _)
        {
            _isHeld = false;
            _rayAttach = null;
            _handAttach = null;
            if (_suppressDetachPhysics || _detonated) return;

            transform.SetParent(null, true);
            _bounceCount = 0;

            if (gameObject.activeInHierarchy)
            {
                StartFuse();
                StartCoroutine(EnableThrowPhysicsNextFrame());
            }
        }

        internal void ArmFromHandGesture()
        {
            if (_isHeld && !_detonated && gameObject.activeInHierarchy)
            {
                StartFuse();
            }
        }

        private void StartFuse()
        {
            if (_isArmed) return;
            _isArmed = true;
            _fuseRoutine = StartCoroutine(FuseRoutine());
        }

        private IEnumerator EnableThrowPhysicsNextFrame()
        {
            yield return null;
            if (_isArmed && !_detonated && _rigidbody != null)
            {
                _rigidbody.isKinematic = false;
                _rigidbody.useGravity = true;
                Vector3 launchVel = Vector3.ClampMagnitude(_smoothedVelocity * throwVelocityMultiplier, maxThrowSpeed);
                _rigidbody.linearVelocity = launchVel;
                _rigidbody.WakeUp();
            }
        }

        private IEnumerator FuseRoutine()
        {
            yield return _fuseWait;
            _fuseRoutine = null;
            if (_isArmed && !_detonated)
            {
                Detonate();
            }
        }

        private void Detonate()
        {
            if (_detonated) return;
            _detonated = true;
            _isArmed = false;

            if (_isHeld && _grabInteractable != null && _grabInteractable.isSelected &&
                _grabInteractable.interactionManager != null)
            {
                _grabInteractable.interactionManager.SelectExit(_grabInteractable.firstInteractorSelecting, _grabInteractable);
            }

            if (_fuseRoutine != null)
            {
                StopCoroutine(_fuseRoutine);
                _fuseRoutine = null;
            }

            int hitCount = Physics.OverlapSphereNonAlloc(
                transform.position,
                blastRadius,
                _hitBuffer,
                anomalyLayerMask,
                QueryTriggerInteraction.Collide);

            int damagedCount = 0;
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _hitBuffer[i];
                if (col == null) continue;
                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (target == null || !target.IsRevealed) continue;

                bool duplicate = false;
                for (int j = 0; j < damagedCount; j++)
                {
                    if (ReferenceEquals(_damagedTargets[j], target))
                    {
                        duplicate = true;
                        break;
                    }
                }
                if (duplicate) continue;

                if (damagedCount < _damagedTargets.Length)
                {
                    _damagedTargets[damagedCount++] = target;
                }
                FloatingCombatTextPool.Instance?.SpawnDamage(col.bounds.center + Vector3.up * 0.16f, Mathf.RoundToInt(blastDamage), true);
                target.TakeDamage(blastDamage);
            }

            Camera cam = Camera.main;
            if (cam != null && gameLoopController != null)
            {
                Vector3 camPos = cam.transform.position;
                float floorY = anchorController != null ? anchorController.FloorY : 0f;
                Vector3 closestPlayerPoint = new Vector3(
                    camPos.x,
                    Mathf.Clamp(transform.position.y, floorY, camPos.y),
                    camPos.z);
                if (Vector3.Distance(transform.position, closestPlayerPoint) <= blastRadius)
                {
                    gameLoopController.ApplyDamageToPlayer(playerSelfDamage, transform.position);
                }
            }

            if (blastParticles != null)
            {
                blastParticles.Play();
            }

            if (spatialAudioSource != null && explosionClip != null)
            {
                spatialAudioSource.PlayOneShot(explosionClip);
            }

            if (_rigidbody != null)
            {
                _rigidbody.linearVelocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
                _rigidbody.isKinematic = true;
                _rigidbody.useGravity = false;
            }

            SetVisualsActive(false);

            if (gameLoopController != null &&
                (gameLoopController.CurrentState == GameState.ActiveWave ||
                 gameLoopController.CurrentState == GameState.ShopPhase))
            {
                gameLoopController.ConsumeGrenade();
            }

            if (gameObject.activeInHierarchy &&
                (gameLoopController == null || gameLoopController.GrenadeCount > 0))
            {
                _respawnRoutine = StartCoroutine(RespawnRoutine());
            }
        }

        private IEnumerator RespawnRoutine()
        {
            yield return _respawnWait;
            _respawnRoutine = null;
            SnapToRackSlot();
        }

        private void SetVisualsActive(bool active)
        {
            if (grenadeRenderers != null)
            {
                for (int i = 0; i < grenadeRenderers.Length; i++)
                {
                    if (grenadeRenderers[i] != null)
                    {
                        grenadeRenderers[i].enabled = active;
                    }
                }
            }

            if (grenadeCollider != null)
            {
                grenadeCollider.enabled = active;
            }
        }
    }
}
