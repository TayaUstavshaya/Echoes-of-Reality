using System.Collections;
using EchoesOfReality.Core;
using EchoesOfReality.UI;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Tactile Mixed Reality Medkit mounted on the weapon rack. Can be activated via trigger
    /// or by bringing the grabbed kit to the player's chest/torso to restore HP.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable))]
    public sealed class MedkitItem : MonoBehaviour
    {
        [Header("Heal Settings")]
        [SerializeField] private float respawnSeconds = 1.2f;
        [SerializeField] private float chestUseRadius = 0.42f;
        [SerializeField] private float chestHoldSeconds = 0.25f;

        [Header("References & Audio")]
        [SerializeField] private GameLoopController gameLoopController;
        [SerializeField] private Transform rackSlotTransform;
        [SerializeField] private Renderer[] medkitRenderers;
        [SerializeField] private Collider medkitCollider;
        [SerializeField] private ParticleSystem healParticles;
        [SerializeField] private AudioSource spatialAudioSource;
        [SerializeField] private AudioClip healClip;
        [SerializeField] private AudioClip rejectClip;

        private Rigidbody _rigidbody;
        private UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable _grabInteractable;
        private Transform _headCamera;
        private WaitForSeconds _respawnWait;
        private Coroutine _respawnRoutine;
        private UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor _holdingInteractor;
        private Transform _rayAttach;
        private Transform _handAttach;
        private bool _isHeld;
        private bool _consumedThisGrab;
        private float _chestHoldTimer;
        private float _nextRejectTime;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _grabInteractable = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            _grabInteractable.throwOnDetach = false;

            if (gameLoopController == null)
            {
                gameLoopController = FindObjectOfType<GameLoopController>(true);
            }

            if (Camera.main != null)
            {
                _headCamera = Camera.main.transform;
            }

            if (medkitRenderers == null || medkitRenderers.Length == 0)
            {
                medkitRenderers = GetComponentsInChildren<Renderer>(true);
            }

            if (medkitCollider == null)
            {
                medkitCollider = GetComponent<Collider>();
            }

            if (spatialAudioSource != null)
            {
                spatialAudioSource.spatialBlend = 1.0f;
                spatialAudioSource.playOnAwake = false;
            }

            _respawnWait = new WaitForSeconds(Mathf.Max(0.2f, respawnSeconds));
            EnsureHealParticles();

            if (gameLoopController == null || gameLoopController.MedkitCount > 0)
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
                _grabInteractable.activated.AddListener(OnActivated);
            }

            if (gameLoopController != null)
            {
                gameLoopController.OnMedkitsChanged += HandleMedkitsChanged;
                gameLoopController.OnStateChanged += HandleGameStateChanged;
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

            if (gameLoopController != null)
            {
                gameLoopController.OnMedkitsChanged -= HandleMedkitsChanged;
                gameLoopController.OnStateChanged -= HandleGameStateChanged;
            }

            StopRespawnCoroutine();
            _isHeld = false;
            _holdingInteractor = null;
            _rayAttach = null;
            _handAttach = null;
            _consumedThisGrab = false;
            _chestHoldTimer = 0f;
        }

        private void Update()
        {
            if (!_isHeld || _consumedThisGrab)
            {
                return;
            }

            GrabAttachSnap.Apply(_rayAttach, _handAttach);

            if (_headCamera == null && Camera.main != null)
            {
                _headCamera = Camera.main.transform;
            }

            if (_headCamera == null)
            {
                return;
            }

            Vector3 chestCenter = _headCamera.position - Vector3.up * 0.12f;
            bool inChestZone = Vector3.Distance(transform.position, chestCenter) <= chestUseRadius ||
                               (_handAttach != null && Vector3.Distance(_handAttach.position, chestCenter) <= chestUseRadius);
            if (inChestZone)
            {
                _chestHoldTimer += Time.unscaledDeltaTime;
                if (_chestHoldTimer >= chestHoldSeconds)
                {
                    _chestHoldTimer = 0f;
                    TryActivateMedkit();
                }
            }
            else
            {
                _chestHoldTimer = 0f;
            }
        }

        /// <summary>
        /// Forces the medkit back onto its weapon rack slot cleanly for new rounds or resets.
        /// </summary>
        public void ForceResetToRackSlot(bool clearStockCheck = false)
        {
            StopRespawnCoroutine();
            _isHeld = false;
            _consumedThisGrab = false;
            _chestHoldTimer = 0f;
            ReleaseCurrentGrab();

            bool hasStock = clearStockCheck || gameLoopController == null || gameLoopController.MedkitCount > 0;
            if (hasStock)
            {
                SnapToRackSlot();
            }
            else
            {
                SetVisualsActive(false);
            }
        }

        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            _isHeld = true;
            _consumedThisGrab = false;
            _chestHoldTimer = 0f;
            _holdingInteractor = args.interactorObject;
            StopRespawnCoroutine();

            GrabAttachSnap.Resolve(args.interactorObject, args.interactableObject, out _rayAttach, out _handAttach);
            GrabAttachSnap.Apply(_rayAttach, _handAttach);

            if (_rigidbody != null)
            {
                _rigidbody.isKinematic = true;
                _rigidbody.useGravity = false;
            }
        }

        private void OnSelectExited(SelectExitEventArgs args)
        {
            _isHeld = false;
            _holdingInteractor = null;
            _rayAttach = null;
            _handAttach = null;
            _chestHoldTimer = 0f;

            if (_consumedThisGrab)
            {
                _consumedThisGrab = false;
                return;
            }

            if (gameLoopController == null || gameLoopController.MedkitCount > 0)
            {
                SnapToRackSlot();
            }
            else
            {
                SetVisualsActive(false);
            }
        }

        private void OnActivated(ActivateEventArgs args)
        {
            if (_isHeld && !_consumedThisGrab)
            {
                TryActivateMedkit();
            }
        }

        private void HandleMedkitsChanged(int count)
        {
            if (_isHeld)
            {
                return;
            }

            if (count > 0)
            {
                if (_respawnRoutine == null && (medkitCollider == null || !medkitCollider.enabled))
                {
                    SnapToRackSlot();
                }
            }
            else
            {
                StopRespawnCoroutine();
                SetVisualsActive(false);
            }
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (state == GameState.MainMenu || state == GameState.RoundEnd)
            {
                ForceResetToRackSlot(state == GameState.MainMenu);
            }
        }

        private void TryActivateMedkit()
        {
            if (gameLoopController == null)
            {
                return;
            }

            if (!gameLoopController.UseMedkit())
            {
                if (Time.unscaledTime >= _nextRejectTime)
                {
                    _nextRejectTime = Time.unscaledTime + 0.8f;
                    if (spatialAudioSource != null && rejectClip != null &&
                        spatialAudioSource.enabled && spatialAudioSource.gameObject.activeInHierarchy)
                    {
                        spatialAudioSource.PlayOneShot(rejectClip, 0.7f);
                    }
                    SendHaptic(0.25f, 0.08f);
                }
                return;
            }

            _consumedThisGrab = true;

            if (spatialAudioSource != null && healClip != null &&
                spatialAudioSource.enabled && spatialAudioSource.gameObject.activeInHierarchy)
            {
                spatialAudioSource.PlayOneShot(healClip, 1.0f);
            }

            if (healParticles != null)
            {
                healParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                healParticles.transform.position = transform.position;
                healParticles.Play();
            }

            FloatingCombatTextPool.Instance?.SpawnStatus(
                transform.position + Vector3.up * 0.14f,
                "+50 HP",
                new Color(0.16f, 1.0f, 0.48f, 1.0f),
                1.05f);

            SendHaptic(0.75f, 0.22f);
            ReleaseCurrentGrab();
            SetVisualsActive(false);

            if (gameLoopController.MedkitCount > 0 && isActiveAndEnabled && gameObject.activeInHierarchy)
            {
                StopRespawnCoroutine();
                _respawnRoutine = StartCoroutine(RespawnRoutine());
            }
        }

        private void SendHaptic(float amplitude, float duration)
        {
            if (_holdingInteractor is UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor controllerInteractor)
            {
                controllerInteractor.SendHapticImpulse(amplitude, duration);
            }
        }

        private void ReleaseCurrentGrab()
        {
            if (_grabInteractable != null &&
                _grabInteractable.isSelected &&
                _grabInteractable.interactionManager != null)
            {
                var selector = _grabInteractable.firstInteractorSelecting;
                if (selector != null)
                {
                    _grabInteractable.interactionManager.SelectExit(selector, _grabInteractable);
                }
            }
        }

        private void SnapToRackSlot()
        {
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

        private void SetVisualsActive(bool active)
        {
            if (medkitRenderers != null)
            {
                for (int i = 0; i < medkitRenderers.Length; i++)
                {
                    if (medkitRenderers[i] != null)
                    {
                        medkitRenderers[i].enabled = active;
                    }
                }
            }

            if (medkitCollider != null)
            {
                medkitCollider.enabled = active;
            }
        }

        private void StopRespawnCoroutine()
        {
            if (_respawnRoutine != null)
            {
                StopCoroutine(_respawnRoutine);
                _respawnRoutine = null;
            }
        }

        private IEnumerator RespawnRoutine()
        {
            yield return _respawnWait;
            _respawnRoutine = null;
            if (gameLoopController == null || gameLoopController.MedkitCount > 0)
            {
                SnapToRackSlot();
            }
        }

        private void EnsureHealParticles()
        {
            if (healParticles != null) return;

            var go = new GameObject("MedkitHealParticles");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.6f;
            main.startLifetime = 0.55f;
            main.startSpeed = 1.4f;
            main.startSize = 0.032f;
            main.gravityModifier = -0.35f;
            main.startColor = new Color(0.16f, 1.0f, 0.48f, 1f);

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 24) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;

            var psRend = go.GetComponent<ParticleSystemRenderer>();
            if (psRend != null && medkitRenderers != null && medkitRenderers.Length > 0 && medkitRenderers[0] != null)
            {
                Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (particleShader == null) particleShader = Shader.Find("Particles/Standard Unlit");
                if (particleShader != null)
                {
                    var pMat = new Material(particleShader);
                    pMat.SetColor("_BaseColor", new Color(0.18f, 1f, 0.50f, 1f));
                    psRend.sharedMaterial = pMat;
                }
            }

            healParticles = ps;
        }
    }
}
