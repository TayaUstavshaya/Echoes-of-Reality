using System.Collections;
using EchoesOfReality.Core;
using EchoesOfReality.UI;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Levitating holographic weapon display on a pedestal with 1.5s hold-to-materialize purchase,
    /// instant equip for owned weapons, and XRGrabInteractable inspection with return-to-pedestal.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable))]
    public sealed class WeaponPedestalSlot : MonoBehaviour
    {
        [Header("Slot Configuration")]
        [SerializeField] private WeaponType weaponType = WeaponType.PulsePistol;
        [SerializeField] private GameLoopController gameLoopController;
        [SerializeField] private WeaponStatCardUI statCardUI;

        [Header("Levitation & Return")]
        [SerializeField] private float levitationAmplitude = 0.035f;
        [SerializeField] private float levitationFrequency = 1.6f;
        [SerializeField] private float rotationSpeed = 28f;
        [SerializeField] private float returnDuration = 0.35f;

        [Header("Materialization (1.5s Charge)")]
        [SerializeField] private float materializeDuration = 1.5f;
        [SerializeField] private Material lockedHoloMaterial;
        [SerializeField] private Image progressRingImage;
        [SerializeField] private LineRenderer energyBeamLine;
        [SerializeField] private ParticleSystem materializeParticles;
        [SerializeField] private AudioSource pedestalAudioSource;
        [SerializeField] private AudioClip chargeTickClip;
        [SerializeField] private AudioClip materializeCompleteClip;

        private UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable _grabInteractable;
        private Rigidbody _rigidbody;
        private Renderer[] _weaponRenderers;
        private Material[][] _unlockedMaterials;

        private Vector3 _restLocalPosition;
        private Quaternion _restLocalRotation;
        private bool _isGrabbed;
        private bool _isReturning;
        private bool _isCharging;
        private float _chargeElapsed;
        private float _phaseOffset;
        private Coroutine _returnRoutine;
        private UnityEngine.XR.Interaction.Toolkit.Interactors.IXRInteractor _chargingInteractor;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _rigidbody.isKinematic = true;
            _rigidbody.useGravity = false;

            _grabInteractable = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            _grabInteractable.throwOnDetach = false;

            if (gameLoopController == null)
            {
                gameLoopController = FindObjectOfType<GameLoopController>(true);
            }

            _restLocalPosition = transform.localPosition;
            _restLocalRotation = transform.localRotation;
            _phaseOffset = Random.Range(0f, Mathf.PI * 2f);

            CacheRendererMaterials();

            if (progressRingImage != null)
            {
                progressRingImage.fillAmount = 0f;
            }

            if (energyBeamLine != null)
            {
                energyBeamLine.enabled = false;
            }
        }

        private void OnEnable()
        {
            if (_grabInteractable != null)
            {
                _grabInteractable.selectEntered.AddListener(OnSelectEntered);
                _grabInteractable.selectExited.AddListener(OnSelectExited);
                _grabInteractable.hoverEntered.AddListener(OnHoverEntered);
                _grabInteractable.hoverExited.AddListener(OnHoverExited);
                _grabInteractable.activated.AddListener(OnActivated);
                _grabInteractable.deactivated.AddListener(OnDeactivated);
            }

            if (gameLoopController != null)
            {
                gameLoopController.OnWeaponsChanged += RefreshVisualState;
            }

            RefreshVisualState();
        }

        private void OnDisable()
        {
            if (_grabInteractable != null)
            {
                _grabInteractable.selectEntered.RemoveListener(OnSelectEntered);
                _grabInteractable.selectExited.RemoveListener(OnSelectExited);
                _grabInteractable.hoverEntered.RemoveListener(OnHoverEntered);
                _grabInteractable.hoverExited.RemoveListener(OnHoverExited);
                _grabInteractable.activated.RemoveListener(OnActivated);
                _grabInteractable.deactivated.RemoveListener(OnDeactivated);
            }

            if (gameLoopController != null)
            {
                gameLoopController.OnWeaponsChanged -= RefreshVisualState;
            }

            if (_returnRoutine != null)
            {
                StopCoroutine(_returnRoutine);
                _returnRoutine = null;
            }

            CancelCharging();
        }

        private void Update()
        {
            if (_isCharging)
            {
                UpdateMaterializationCharge();
            }

            if (_isGrabbed || _isReturning)
            {
                return;
            }

            float speedMult = _isCharging ? Mathf.Lerp(1f, 8f, Mathf.Clamp01(_chargeElapsed / materializeDuration)) : 1f;
            float bobY = Mathf.Sin(Time.time * levitationFrequency + _phaseOffset) * levitationAmplitude;
            transform.localPosition = new Vector3(_restLocalPosition.x, _restLocalPosition.y + bobY, _restLocalPosition.z);
            transform.Rotate(Vector3.up, rotationSpeed * speedMult * Time.deltaTime, Space.Self);
        }

        /// <summary>
        /// Initializes references and records the pedestal rest pose.
        /// </summary>
        public void Initialize(WeaponType type, GameLoopController loop, WeaponStatCardUI card)
        {
            weaponType = type;
            gameLoopController = loop;
            statCardUI = card;
            _restLocalPosition = transform.localPosition;
            _restLocalRotation = transform.localRotation;
            RefreshVisualState();
        }

        /// <summary>
        /// Updates the weapon's visual appearance (translucent blue hologram when locked, full color when owned).
        /// </summary>
        public void RefreshVisualState()
        {
            bool unlocked = gameLoopController != null && gameLoopController.IsWeaponUnlocked(weaponType);
            if (_weaponRenderers == null || _unlockedMaterials == null)
            {
                return;
            }

            for (int i = 0; i < _weaponRenderers.Length; i++)
            {
                Renderer r = _weaponRenderers[i];
                if (r == null) continue;

                if (unlocked || lockedHoloMaterial == null)
                {
                    r.sharedMaterials = _unlockedMaterials[i];
                }
                else
                {
                    Material[] holoArr = new Material[_unlockedMaterials[i].Length];
                    for (int m = 0; m < holoArr.Length; m++)
                    {
                        holoArr[m] = lockedHoloMaterial;
                    }
                    r.sharedMaterials = holoArr;
                }
            }
        }

        private void CacheRendererMaterials()
        {
            _weaponRenderers = GetComponentsInChildren<Renderer>(true);
            _unlockedMaterials = new Material[_weaponRenderers.Length][];
            for (int i = 0; i < _weaponRenderers.Length; i++)
            {
                _unlockedMaterials[i] = _weaponRenderers[i].sharedMaterials;
            }
        }

        private void OnSelectEntered(SelectEnterEventArgs _)
        {
            _isGrabbed = true;
            _isReturning = false;
            if (_returnRoutine != null)
            {
                StopCoroutine(_returnRoutine);
                _returnRoutine = null;
            }

            if (statCardUI != null)
            {
                statCardUI.SetHighlighted(true);
            }

            if (gameLoopController != null && gameLoopController.IsWeaponUnlocked(weaponType))
            {
                gameLoopController.BuyOrEquipWeapon(weaponType);
                statCardUI?.RefreshCard();
            }
        }

        private void OnSelectExited(SelectExitEventArgs _)
        {
            _isGrabbed = false;
            CancelCharging();

            if (_returnRoutine != null)
            {
                StopCoroutine(_returnRoutine);
            }

            _returnRoutine = StartCoroutine(ReturnToPedestalRoutine());

            if (statCardUI != null)
            {
                statCardUI.SetHighlighted(false);
            }
        }

        private void OnHoverEntered(HoverEnterEventArgs _)
        {
            if (statCardUI != null)
            {
                statCardUI.SetHighlighted(true);
            }
        }

        private void OnHoverExited(HoverExitEventArgs _)
        {
            CancelCharging();
            if (!_isGrabbed && statCardUI != null)
            {
                statCardUI.SetHighlighted(false);
            }
        }

        private void OnActivated(ActivateEventArgs args)
        {
            if (gameLoopController == null) return;

            if (gameLoopController.IsWeaponUnlocked(weaponType))
            {
                gameLoopController.BuyOrEquipWeapon(weaponType);
                statCardUI?.RefreshCard();
                SendHaptic(args.interactorObject, 0.45f, 0.08f);
                return;
            }

            WeaponDefinition def = WeaponCatalog.Get(weaponType);
            if (gameLoopController.EnergyShards < def.ShardCost)
            {
                SendHaptic(args.interactorObject, 0.25f, 0.15f);
                return;
            }

            _isCharging = true;
            _chargeElapsed = 0f;
            _chargingInteractor = args.interactorObject;

            if (energyBeamLine != null)
            {
                energyBeamLine.enabled = true;
            }

            if (pedestalAudioSource != null && chargeTickClip != null)
            {
                pedestalAudioSource.clip = chargeTickClip;
                pedestalAudioSource.loop = true;
                pedestalAudioSource.pitch = 0.8f;
                pedestalAudioSource.Play();
            }
        }

        private void OnDeactivated(DeactivateEventArgs _)
        {
            CancelCharging();
        }

        private void UpdateMaterializationCharge()
        {
            _chargeElapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(_chargeElapsed / Mathf.Max(0.1f, materializeDuration));

            if (progressRingImage != null)
            {
                progressRingImage.fillAmount = progress;
            }

            if (energyBeamLine != null && _chargingInteractor != null)
            {
                Transform attach = _chargingInteractor.GetAttachTransform(_grabInteractable);
                energyBeamLine.SetPosition(0, attach != null ? attach.position : transform.position);
                energyBeamLine.SetPosition(1, transform.position);
            }

            if (pedestalAudioSource != null && pedestalAudioSource.isPlaying)
            {
                pedestalAudioSource.pitch = Mathf.Lerp(0.8f, 1.85f, progress);
            }

            SendHaptic(_chargingInteractor, Mathf.Lerp(0.12f, 0.85f, progress), 0.05f);

            if (progress >= 1f)
            {
                CompleteMaterialization();
            }
        }

        private void CompleteMaterialization()
        {
            UnityEngine.XR.Interaction.Toolkit.Interactors.IXRInteractor interactor = _chargingInteractor;
            CancelCharging();

            if (gameLoopController != null && gameLoopController.BuyOrEquipWeapon(weaponType))
            {
                RefreshVisualState();
                statCardUI?.RefreshCard();

                if (materializeParticles != null)
                {
                    materializeParticles.Play();
                }

                if (pedestalAudioSource != null && materializeCompleteClip != null)
                {
                    pedestalAudioSource.loop = false;
                    pedestalAudioSource.pitch = 1f;
                    pedestalAudioSource.PlayOneShot(materializeCompleteClip);
                }

                SendHaptic(interactor, 0.95f, 0.2f);
            }
        }

        private void CancelCharging()
        {
            _isCharging = false;
            _chargeElapsed = 0f;
            _chargingInteractor = null;

            if (progressRingImage != null)
            {
                progressRingImage.fillAmount = 0f;
            }

            if (energyBeamLine != null)
            {
                energyBeamLine.enabled = false;
            }

            if (pedestalAudioSource != null && pedestalAudioSource.loop && pedestalAudioSource.isPlaying)
            {
                pedestalAudioSource.Stop();
                pedestalAudioSource.loop = false;
                pedestalAudioSource.pitch = 1f;
            }
        }

        private static void SendHaptic(UnityEngine.XR.Interaction.Toolkit.Interactors.IXRInteractor interactor, float amplitude, float duration)
        {
            if (interactor is UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor controllerInteractor)
            {
                controllerInteractor.SendHapticImpulse(amplitude, duration);
            }
        }

        private IEnumerator ReturnToPedestalRoutine()
        {
            _isReturning = true;
            Vector3 startPos = transform.localPosition;
            Quaternion startRot = transform.localRotation;
            float duration = Mathf.Max(0.05f, returnDuration);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                transform.localPosition = Vector3.Lerp(startPos, _restLocalPosition, t);
                transform.localRotation = Quaternion.Slerp(startRot, _restLocalRotation, t);
                yield return null;
            }

            transform.localPosition = _restLocalPosition;
            transform.localRotation = _restLocalRotation;
            _isReturning = false;
            _returnRoutine = null;
        }
    }
}
