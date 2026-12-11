using EchoesOfReality.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Movement constraint modes for <see cref="UprightSmoothGrabTransformer"/>.
    /// </summary>
    public enum ConstrainedGrabMode
    {
        /// <summary>
        /// Keeps the object strictly upright and slides smoothly across the room horizontally
        /// with clamped vertical adjustment relative to the floor.
        /// </summary>
        UprightLevelSlide = 0,

        /// <summary>
        /// Moves the object smoothly by its center around the player camera within a clamped orbit radius,
        /// keeping it upright and facing the player.
        /// </summary>
        OrbitalAroundPlayer = 1
    }

    /// <summary>
    /// Grab transformer that prevents tilting or flipping when grabbing racks, stands, or spatial menus,
    /// enabling smooth level sliding or centered orbital repositioning around the player.
    /// </summary>
    public sealed class UprightSmoothGrabTransformer : XRBaseGrabTransformer
    {
        [Header("Mode & References")]
        [SerializeField] private ConstrainedGrabMode movementMode = ConstrainedGrabMode.UprightLevelSlide;
        [SerializeField] private MRSessionAnchorController anchorController;
        [SerializeField] private bool facePlayerHorizontally = true;
        [SerializeField] private bool forwardFacesAwayFromPlayer = true;

        [Header("Level Slide Settings")]
        [SerializeField] private float verticalSensitivity = 0.65f;
        [SerializeField] private float minHeightAboveFloor = 0.72f;
        [SerializeField] private float maxHeightAboveFloor = 1.48f;

        [Header("Orbital Menu Settings")]
        [SerializeField] private float minOrbitRadius = 1.0f;
        [SerializeField] private float maxOrbitRadius = 2.4f;
        [SerializeField] private float minVerticalOffsetFromEye = -0.55f;
        [SerializeField] private float maxVerticalOffsetFromEye = 0.55f;

        private Transform _cameraTransform;
        private bool _hasGrabSnapshot;
        private Vector3 _grabStartObjectPos;
        private Vector3 _grabStartInteractorPos;
        private Vector3 _grabAttachToCenter;
        private float _grabStartYaw;

        /// <inheritdoc />
        protected override RegistrationMode registrationMode => RegistrationMode.SingleAndMultiple;

        private void Awake()
        {
            if (Camera.main != null)
            {
                _cameraTransform = Camera.main.transform;
            }

            if (anchorController == null)
            {
                anchorController = FindObjectOfType<MRSessionAnchorController>();
            }
        }

        private void OnEnable()
        {
            EnforceOnGrabInteractable();
        }

        /// <summary>
        /// Ensures an <see cref="UprightSmoothGrabTransformer"/> is attached, configured, and registered on <paramref name="target"/>.
        /// </summary>
        public static UprightSmoothGrabTransformer EnsureConfigured(
            GameObject target,
            ConstrainedGrabMode mode,
            MRSessionAnchorController anchor,
            bool facePlayer,
            bool forwardAway,
            float vertSensitivity,
            float minHeight,
            float maxHeight,
            float minRadius,
            float maxRadius)
        {
            if (target == null) return null;

            var t = target.GetComponent<UprightSmoothGrabTransformer>();
            if (t == null)
            {
                t = target.AddComponent<UprightSmoothGrabTransformer>();
            }

            t.Configure(mode, anchor, facePlayer, forwardAway, vertSensitivity, minHeight, maxHeight, minRadius, maxRadius);
            t.EnforceOnGrabInteractable();
            return t;
        }

        /// <summary>
        /// Disables default free grab transformers on the sibling <see cref="XRGrabInteractable"/> and
        /// enables smooth position/rotation tracking driven strictly by this transformer.
        /// </summary>
        public void EnforceOnGrabInteractable()
        {
            if (!TryGetComponent(out UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable grab))
            {
                return;
            }

            grab.addDefaultGrabTransformers = false;
            grab.trackPosition = true;
            grab.smoothPosition = true;
            grab.smoothPositionAmount = 10f;
            grab.trackRotation = true;
            grab.smoothRotation = true;
            grab.smoothRotationAmount = 10f;
            grab.throwOnDetach = false;

            grab.ClearSingleGrabTransformers();
            grab.ClearMultipleGrabTransformers();
            grab.AddSingleGrabTransformer(this);
            grab.AddMultipleGrabTransformer(this);
        }

        /// <summary>
        /// Configures constraint parameters programmatically.
        /// </summary>
        public void Configure(
            ConstrainedGrabMode mode,
            MRSessionAnchorController anchor,
            bool facePlayer,
            bool forwardAway,
            float vertSensitivity,
            float minHeight,
            float maxHeight,
            float minRadius,
            float maxRadius)
        {
            movementMode = mode;
            anchorController = anchor;
            facePlayerHorizontally = facePlayer;
            forwardFacesAwayFromPlayer = forwardAway;
            verticalSensitivity = vertSensitivity;
            minHeightAboveFloor = minHeight;
            maxHeightAboveFloor = maxHeight;
            minOrbitRadius = minRadius;
            maxOrbitRadius = maxRadius;
        }

        /// <inheritdoc />
        public override void OnGrab(UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable grabInteractable)
        {
            _hasGrabSnapshot = false;
            if (grabInteractable != null)
            {
                Vector3 e = grabInteractable.transform.eulerAngles;
                _grabStartYaw = e.y;
            }
        }

        /// <inheritdoc />
        public override void OnGrabCountChanged(UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable grabInteractable, Pose targetPose, Vector3 localScale)
        {
            _hasGrabSnapshot = false;
        }

        /// <inheritdoc />
        public override void Process(
            UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable grabInteractable,
            XRInteractionUpdateOrder.UpdatePhase updatePhase,
            ref Pose targetPose,
            ref Vector3 localScale)
        {
            if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic &&
                updatePhase != XRInteractionUpdateOrder.UpdatePhase.OnBeforeRender)
            {
                return;
            }

            if (grabInteractable.interactorsSelecting.Count == 0)
            {
                return;
            }

            UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor interactor = grabInteractable.interactorsSelecting[0];
            Vector3 currentInteractorPos = interactor.GetAttachTransform(grabInteractable).position;

            if (!_hasGrabSnapshot)
            {
                _grabStartObjectPos = grabInteractable.transform.position;
                _grabStartInteractorPos = currentInteractorPos;
                _grabAttachToCenter = _grabStartObjectPos - _grabStartInteractorPos;
                _grabStartYaw = grabInteractable.transform.eulerAngles.y;
                _hasGrabSnapshot = true;
            }

            if (_cameraTransform == null && Camera.main != null)
            {
                _cameraTransform = Camera.main.transform;
            }

            if (movementMode == ConstrainedGrabMode.UprightLevelSlide)
            {
                Vector3 delta = currentInteractorPos - _grabStartInteractorPos;
                float floorY = anchorController != null ? anchorController.FloorY : 0f;
                float clampedY = Mathf.Clamp(
                    _grabStartObjectPos.y + delta.y * verticalSensitivity,
                    floorY + minHeightAboveFloor,
                    floorY + maxHeightAboveFloor);

                targetPose.position = new Vector3(
                    _grabStartObjectPos.x + delta.x,
                    clampedY,
                    _grabStartObjectPos.z + delta.z);
                targetPose.rotation = ComputeUprightRotation(targetPose.position);
            }
            else
            {
                Vector3 desiredPos = currentInteractorPos + _grabAttachToCenter;

                if (_cameraTransform != null)
                {
                    Vector3 camPos = _cameraTransform.position;
                    Vector3 flatFromCam = new Vector3(desiredPos.x - camPos.x, 0f, desiredPos.z - camPos.z);
                    if (flatFromCam.sqrMagnitude < 0.0004f)
                    {
                        flatFromCam = new Vector3(_cameraTransform.forward.x, 0f, _cameraTransform.forward.z);
                        if (flatFromCam.sqrMagnitude < 0.0004f)
                        {
                            flatFromCam = Vector3.forward;
                        }
                    }

                    float radius = Mathf.Clamp(flatFromCam.magnitude, minOrbitRadius, maxOrbitRadius);
                    Vector3 flatDir = flatFromCam.normalized;
                    float targetY = Mathf.Clamp(
                        desiredPos.y,
                        camPos.y + minVerticalOffsetFromEye,
                        camPos.y + maxVerticalOffsetFromEye);

                    targetPose.position = new Vector3(
                        camPos.x + flatDir.x * radius,
                        targetY,
                        camPos.z + flatDir.z * radius);
                    targetPose.rotation = forwardFacesAwayFromPlayer
                        ? Quaternion.LookRotation(flatDir, Vector3.up)
                        : Quaternion.LookRotation(-flatDir, Vector3.up);
                }
                else
                {
                    targetPose.position = desiredPos;
                    targetPose.rotation = Quaternion.Euler(0f, _grabStartYaw, 0f);
                }
            }
        }

        private Quaternion ComputeUprightRotation(Vector3 worldPos)
        {
            if (facePlayerHorizontally && _cameraTransform != null)
            {
                Vector3 flatFromCam = new Vector3(
                    worldPos.x - _cameraTransform.position.x,
                    0f,
                    worldPos.z - _cameraTransform.position.z);

                if (flatFromCam.sqrMagnitude > 0.0004f)
                {
                    Vector3 forward = forwardFacesAwayFromPlayer ? flatFromCam.normalized : -flatFromCam.normalized;
                    return Quaternion.LookRotation(forward, Vector3.up);
                }
            }

            return Quaternion.Euler(0f, _grabStartYaw, 0f);
        }
    }
}
