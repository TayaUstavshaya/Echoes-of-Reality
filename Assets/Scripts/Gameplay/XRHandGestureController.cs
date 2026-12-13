using System.Collections.Generic;
using EchoesOfReality.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Drives tracked hand models, hand grabbing and activation, UI pinch, and combat gestures.
    /// </summary>
    public sealed class XRHandGestureController : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private GameLoopController gameLoopController;
        [SerializeField] private WeaponRackController weaponRack;
        [SerializeField] private EcholocationScanner echolocationScanner;
        [SerializeField] private Transform trackingOriginSpace;

        [Header("Controllers & Hand Animators")]
        [SerializeField] private ActionBasedController leftController;
        [SerializeField] private ActionBasedController rightController;
        [SerializeField] private UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor leftRayInteractor;
        [SerializeField] private UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor rightRayInteractor;
        [SerializeField] private HandAnimatorController leftHandAnimator;
        [SerializeField] private HandAnimatorController rightHandAnimator;

        [Header("Audio")]
        [SerializeField] private AudioSource gestureAudioSource;
        [SerializeField] private AudioClip summonWeaponClip;

        [Header("Gesture Timing")]
        [SerializeField] private float scanHoldSeconds = 0.22f;
        [SerializeField] private float pauseHoldSeconds = 0.25f;
        [SerializeField] private float fingerGunHoldSeconds = 0.30f;
        [SerializeField] private float summonCooldownSeconds = 1.6f;
        [SerializeField] private float dismissPalmHoldSeconds = 0.45f;
        [SerializeField] private float autoFireMinInterval = 0.18f;
        [SerializeField] private float handLostGraceSeconds = 0.45f;

        private const float UiClickDebounceSeconds = 0.22f;
        private const float ProximityGrabRadius = 0.18f;

        private enum IndexTriggerState { Unarmed, Ready, Pressed }

        private sealed class HandInteractionState
        {
            public bool GripClosed;
            public bool Pinching;
            public float NextUiClickTime;
            public Slider ActiveSlider;
            public XRGrabInteractable HeldItem;
            public IndexTriggerState Trigger;
            public float NextAutoFireTime;
        }

        private static readonly List<XRHandSubsystem> s_Subsystems = new List<XRHandSubsystem>(2);
        private static readonly Quaternion RightHandModelInverseOffset = Quaternion.Euler(0f, 0f, 90f);
        private static readonly Quaternion LeftHandModelInverseOffset = Quaternion.Euler(0f, 0f, -90f);

        private readonly HandGestureRecognizer _recognizer = new HandGestureRecognizer();
        private readonly Collider[] _proximityGrabBuffer = new Collider[32];
        private readonly HandInteractionState _leftInteraction = new HandInteractionState();
        private readonly HandInteractionState _rightInteraction = new HandInteractionState();
        private readonly ActivateEventArgs _activateArgs = new ActivateEventArgs();
        private XRHandSubsystem _handSubsystem;
        private bool _subscribedToSubsystem;
        private float _nextSubsystemLookupTime;

        private Transform _rightHandWeaponMount;
        private ParticleSystem _summonBurstParticles;
        private PointerEventData _pointerEventData;

        private bool _leftTrackingOverridden;
        private bool _rightTrackingOverridden;
        private float _leftLostTimer;
        private float _rightLostTimer;

        private float _leftPalmTimer;
        private bool _leftPalmLatched;
        private float _leftPauseTimer;
        private bool _leftPauseLatched;
        private bool _leftMiddlePinching;
        private float _fingerGunTimer;
        private bool _fingerGunLatched;
        private float _nextSummonTime;
        private float _rightDismissTimer;

        private void Awake()
        {
            DisableInputModalityManager();

            if (gameLoopController == null) gameLoopController = FindObjectOfType<GameLoopController>(true);
            if (weaponRack == null) weaponRack = FindObjectOfType<WeaponRackController>(true);
            if (echolocationScanner == null) echolocationScanner = FindObjectOfType<EcholocationScanner>(true);

            if (trackingOriginSpace == null)
            {
                if (TryGetComponent(out Unity.XR.CoreUtils.XROrigin xrOrigin) &&
                    xrOrigin.CameraFloorOffsetObject != null)
                {
                    trackingOriginSpace = xrOrigin.CameraFloorOffsetObject.transform;
                }
                else
                {
                    trackingOriginSpace = transform;
                }
            }

            ResolveControllersAndAnimators();
            EnsureControllersActive();

            if (gestureAudioSource == null)
            {
                gestureAudioSource = gameObject.AddComponent<AudioSource>();
                gestureAudioSource.spatialBlend = 0.5f;
                gestureAudioSource.playOnAwake = false;
            }

            CreateRightHandWeaponMount();
        }

        private void DisableInputModalityManager()
        {
            var modalityManagers = FindObjectsOfType<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>(true);
            for (int i = 0; i < modalityManagers.Length; i++)
            {
                if (modalityManagers[i] != null && modalityManagers[i].enabled)
                {
                    modalityManagers[i].enabled = false;
                }
            }
        }

        private void EnsureControllersActive()
        {
            if (leftController != null && !leftController.gameObject.activeSelf)
            {
                leftController.gameObject.SetActive(true);
            }

            if (rightController != null && !rightController.gameObject.activeSelf)
            {
                rightController.gameObject.SetActive(true);
            }
        }

        private void OnEnable()
        {
            if (gameLoopController != null)
            {
                gameLoopController.OnStateChanged += HandleGameStateChanged;
            }

            if (_handSubsystem != null && _handSubsystem.running)
            {
                SubscribeHandSubsystem(_handSubsystem);
            }
        }

        private void OnDisable()
        {
            UnsubscribeHandSubsystem();

            if (gameLoopController != null)
            {
                gameLoopController.OnStateChanged -= HandleGameStateChanged;
            }

            ReleaseHandGrab(leftRayInteractor, _leftInteraction);
            ReleaseHandGrab(rightRayInteractor, _rightInteraction);
            RestoreControllerTracking(leftController, leftHandAnimator, ref _leftTrackingOverridden);
            RestoreControllerTracking(rightController, rightHandAnimator, ref _rightTrackingOverridden);
            weaponRack?.DismissHandSummonedWeapon(gameLoopController);
            ResetGestureTimers();
        }

        private void Update()
        {
            bool handsAvailable = EnsureRunningSubsystem();
            XRHand leftHand = handsAvailable ? _handSubsystem.leftHand : default;
            XRHand rightHand = handsAvailable ? _handSubsystem.rightHand : default;

            UpdateControllerHandPose(
                leftHand,
                leftController,
                leftHandAnimator,
                LeftHandModelInverseOffset,
                ref _leftTrackingOverridden,
                ref _leftLostTimer);

            UpdateControllerHandPose(
                rightHand,
                rightController,
                rightHandAnimator,
                RightHandModelInverseOffset,
                ref _rightTrackingOverridden,
                ref _rightLostTimer);

            ProcessHandInteraction(leftHand, leftController, leftRayInteractor, _leftInteraction,
                _recognizer.GetIndexFingerPose(leftHand), _leftTrackingOverridden, handOccupied: false);

            bool leftBusy = _leftInteraction.GripClosed || (leftRayInteractor != null && leftRayInteractor.hasSelection);
            ProcessLeftHandScanGesture(leftHand, leftBusy);
            ProcessLeftHandPauseGesture(leftHand, leftBusy);
            ProcessRightHandGestures(rightHand);
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (state == GameState.ShopPhase)
            {
                _leftInteraction.NextUiClickTime = Time.unscaledTime + 1.0f;
                _rightInteraction.NextUiClickTime = Time.unscaledTime + 1.0f;
            }

            if (state == GameState.ShopPhase || state == GameState.RoundEnd)
            {
                weaponRack?.DismissHandSummonedWeapon(gameLoopController);
                _rightDismissTimer = 0f;
            }
        }

        private void ResolveControllersAndAnimators()
        {
            Transform leftRoot = trackingOriginSpace.Find("Left Controller");
            if (leftRoot == null) leftRoot = transform.Find("Camera Offset/Left Controller");
            Transform rightRoot = trackingOriginSpace.Find("Right Controller");
            if (rightRoot == null) rightRoot = transform.Find("Camera Offset/Right Controller");

            if (leftController == null && leftRoot != null)
            {
                leftController = leftRoot.GetComponent<ActionBasedController>();
            }
            if (rightController == null && rightRoot != null)
            {
                rightController = rightRoot.GetComponent<ActionBasedController>();
            }
            if (leftRayInteractor == null && leftRoot != null)
            {
                leftRayInteractor = leftRoot.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor>(true);
            }
            if (rightRayInteractor == null && rightRoot != null)
            {
                rightRayInteractor = rightRoot.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor>(true);
            }
            if (leftHandAnimator == null && leftRoot != null)
            {
                leftHandAnimator = leftRoot.GetComponentInChildren<HandAnimatorController>(true);
            }
            if (rightHandAnimator == null && rightRoot != null)
            {
                rightHandAnimator = rightRoot.GetComponentInChildren<HandAnimatorController>(true);
            }
        }

        private bool EnsureRunningSubsystem()
        {
            if (_handSubsystem != null && _handSubsystem.running)
            {
                SubscribeHandSubsystem(_handSubsystem);
                return true;
            }

            if (Time.unscaledTime < _nextSubsystemLookupTime)
            {
                return false;
            }

            UnsubscribeHandSubsystem();
            _nextSubsystemLookupTime = Time.unscaledTime + 0.5f;
            _handSubsystem = null;
            s_Subsystems.Clear();
            SubsystemManager.GetSubsystems(s_Subsystems);

            for (int i = 0; i < s_Subsystems.Count; i++)
            {
                XRHandSubsystem sub = s_Subsystems[i];
                if (sub != null && sub.running)
                {
                    _handSubsystem = sub;
                    SubscribeHandSubsystem(sub);
                    break;
                }
            }

            return _handSubsystem != null;
        }

        private void SubscribeHandSubsystem(XRHandSubsystem sub)
        {
            if (_subscribedToSubsystem || sub == null)
            {
                return;
            }

            sub.updatedHands += OnHandsUpdated;
            _subscribedToSubsystem = true;
        }

        private void UnsubscribeHandSubsystem()
        {
            if (_subscribedToSubsystem && _handSubsystem != null)
            {
                _handSubsystem.updatedHands -= OnHandsUpdated;
            }
            _subscribedToSubsystem = false;
        }

        private void OnHandsUpdated(
            XRHandSubsystem subsystem,
            XRHandSubsystem.UpdateSuccessFlags updateSuccessFlags,
            XRHandSubsystem.UpdateType updateType)
        {
            if (updateType != XRHandSubsystem.UpdateType.BeforeRender || subsystem == null)
            {
                return;
            }

            if ((updateSuccessFlags & XRHandSubsystem.UpdateSuccessFlags.LeftHandRootPose) != 0)
            {
                ApplyHandPoseImmediate(subsystem.leftHand, leftController, LeftHandModelInverseOffset, ref _leftTrackingOverridden);
            }

            if ((updateSuccessFlags & XRHandSubsystem.UpdateSuccessFlags.RightHandRootPose) != 0)
            {
                ApplyHandPoseImmediate(subsystem.rightHand, rightController, RightHandModelInverseOffset, ref _rightTrackingOverridden);
            }
        }

        private void UpdateControllerHandPose(
            XRHand hand,
            ActionBasedController controller,
            HandAnimatorController handAnimator,
            Quaternion rotOffset,
            ref bool isOverridden,
            ref float lostTimer)
        {
            if (!hand.isTracked)
            {
                if (isOverridden)
                {
                    lostTimer += Time.unscaledDeltaTime;
                    if (lostTimer >= handLostGraceSeconds)
                    {
                        lostTimer = 0f;
                        RestoreControllerTracking(controller, handAnimator, ref isOverridden);
                    }
                }
                return;
            }

            lostTimer = 0f;
            ApplyHandPoseImmediate(hand, controller, rotOffset, ref isOverridden);

            if (handAnimator != null)
            {
                handAnimator.ApplyTrackedHandSkeleton(hand, _recognizer);
            }
        }

        private void ApplyHandPoseImmediate(
            XRHand hand,
            ActionBasedController controller,
            Quaternion rotOffset,
            ref bool isOverridden)
        {
            if (!hand.isTracked)
            {
                return;
            }

            if (controller != null)
            {
                if (!controller.gameObject.activeSelf)
                {
                    controller.gameObject.SetActive(true);
                }

                controller.enableInputTracking = false;
                controller.hideControllerModel = false;
                if (_recognizer.TryGetPalmPose(hand, out Pose palmPose))
                {
                    Quaternion nextRot = palmPose.rotation * rotOffset;
                    Vector3 nextPos = palmPose.position;
                    controller.transform.SetLocalPositionAndRotation(nextPos, nextRot);
                    XRControllerState state = controller.currentControllerState;
                    if (state != null)
                    {
                        state.position = nextPos;
                        state.rotation = nextRot;
                        state.inputTrackingState = UnityEngine.XR.InputTrackingState.Position |
                                                   UnityEngine.XR.InputTrackingState.Rotation;
                    }
                }
            }

            isOverridden = true;
        }

        private static void RestoreControllerTracking(
            ActionBasedController controller,
            HandAnimatorController handAnimator,
            ref bool isOverridden)
        {
            if (!isOverridden) return;
            isOverridden = false;

            if (controller != null)
            {
                controller.enableInputTracking = true;
            }

            if (handAnimator != null)
            {
                handAnimator.ClearTrackedHandSkeleton();
                handAnimator.SetHandTrackingOverride(false, 0f, 0f);
            }
        }

        private bool ProcessHandInteraction(
            XRHand hand,
            ActionBasedController controller,
            XRRayInteractor rayInteractor,
            HandInteractionState input,
            IndexFingerPose indexPose,
            bool trackingGraceActive,
            bool handOccupied)
        {
            if (!hand.isTracked)
            {
                input.Pinching = false;
                input.ActiveSlider = null;
                input.Trigger = IndexTriggerState.Unarmed;
                if (!trackingGraceActive)
                {
                    input.GripClosed = false;
                    ReleaseHandGrab(rayInteractor, input);
                }
                return false;
            }

            RaycastResult uiHit = default;
            bool hoveringUi = rayInteractor != null &&
                              rayInteractor.TryGetCurrentUIRaycastResult(out uiHit) &&
                              uiHit.gameObject != null;
            bool wasPinching = input.Pinching;
            input.Pinching = _recognizer.IsIndexPinch(hand, wasPinching);
            if (!input.Pinching) input.ActiveSlider = null;

            bool wasClosed = input.GripClosed;
            input.GripClosed = _recognizer.IsGripClosed(hand, wasClosed);

            if (input.HeldItem != null && rayInteractor != null && rayInteractor.IsSelecting(input.HeldItem))
            {
                if (input.GripClosed)
                {
                    ActivateHeldItem(rayInteractor, input, indexPose);
                }
                else
                {
                    ReleaseHandGrab(rayInteractor, input);
                }
                return hoveringUi;
            }

            input.HeldItem = null;
            if (handOccupied || rayInteractor == null || rayInteractor.hasSelection)
            {
                return hoveringUi;
            }

            input.Trigger = IndexTriggerState.Unarmed;
            if (input.GripClosed && !wasClosed && indexPose == IndexFingerPose.Extended &&
                TryGrabItem(hand, controller, rayInteractor, input, hoveringUi))
            {
                return hoveringUi;
            }

            if (hoveringUi && !input.GripClosed)
            {
                ProcessUiPinch(input, uiHit, input.Pinching && !wasPinching);
            }

            return hoveringUi;
        }

        private void ProcessUiPinch(HandInteractionState input, RaycastResult uiHit, bool pinchDown)
        {
            if (pinchDown && Time.unscaledTime >= input.NextUiClickTime)
            {
                input.NextUiClickTime = Time.unscaledTime + UiClickDebounceSeconds;
                Slider slider = uiHit.gameObject.GetComponentInParent<Slider>();
                if (slider != null && slider.IsInteractable())
                {
                    input.ActiveSlider = slider;
                    UpdateSliderFromWorldPoint(slider, uiHit.worldPosition);
                }
                else
                {
                    ExecuteUiClick(uiHit);
                }
            }
            else if (input.Pinching && input.ActiveSlider != null)
            {
                UpdateSliderFromWorldPoint(input.ActiveSlider, uiHit.worldPosition);
            }
        }

        private bool TryGrabItem(
            XRHand hand,
            ActionBasedController controller,
            XRRayInteractor rayInteractor,
            HandInteractionState input,
            bool hoveringUi)
        {
            var manager = rayInteractor.interactionManager;
            if (manager == null || !rayInteractor.isActiveAndEnabled) return false;

            XRGrabInteractable target = FindProximityInteractable(hand, controller, rayInteractor);
            if (target == null && !hoveringUi &&
                rayInteractor.TryGetCurrent3DRaycastHit(out RaycastHit hit) && hit.collider != null)
            {
                var aimedItem = hit.collider.GetComponentInParent<XRGrabInteractable>();
                if (CanGrab(rayInteractor, aimedItem)) target = aimedItem;
            }

            if (target == null) return false;

            // Force Grab lets movable items snap to the palm while racks and panels retain their constrained movement.
            bool magnetize = target.GetComponent<UprightSmoothGrabTransformer>() == null;
            bool previousForceGrab = rayInteractor.useForceGrab;
            try
            {
                rayInteractor.useForceGrab = magnetize || previousForceGrab;
                manager.SelectEnter((IXRSelectInteractor)rayInteractor, target);
            }
            finally
            {
                rayInteractor.useForceGrab = previousForceGrab;
            }

            if (!rayInteractor.IsSelecting(target)) return false;

            if (magnetize)
            {
                GrabAttachSnap.Resolve(rayInteractor, target, out Transform rayAttach, out Transform handAttach);
                GrabAttachSnap.Apply(rayAttach, handAttach);
            }

            input.HeldItem = target;
            input.ActiveSlider = null;
            input.Trigger = IndexTriggerState.Ready;
            return true;
        }

        private XRGrabInteractable FindProximityInteractable(
            XRHand hand, ActionBasedController controller, XRRayInteractor rayInteractor)
        {
            Vector3 palmWorldPos;
            if (_recognizer.TryGetPalmPose(hand, out Pose palmPose))
            {
                palmWorldPos = trackingOriginSpace != null
                    ? trackingOriginSpace.TransformPoint(palmPose.position)
                    : palmPose.position;
            }
            else if (controller != null)
            {
                palmWorldPos = controller.transform.position;
            }
            else
            {
                return null;
            }

            int hitCount = Physics.OverlapSphereNonAlloc(
                palmWorldPos, ProximityGrabRadius, _proximityGrabBuffer, ~0, QueryTriggerInteraction.Collide);

            XRGrabInteractable bestTarget = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _proximityGrabBuffer[i];
                if (col == null) continue;

                var candidate = col.GetComponentInParent<XRGrabInteractable>();
                if (!CanGrab(rayInteractor, candidate) || candidate.GetComponentInChildren<Canvas>(true) != null ||
                    candidate.GetComponentInParent<Canvas>() != null)
                {
                    continue;
                }

                float dist = Vector3.Distance(palmWorldPos, col.ClosestPoint(palmWorldPos));
                bool isEquipment = candidate.GetComponent<BlasterController>() != null ||
                                   candidate.GetComponent<ImpulseGrenade>() != null ||
                                   candidate.GetComponent<MedkitItem>() != null ||
                                   candidate.GetComponent<HandheldScanner>() != null;
                float score = isEquipment ? dist - 0.05f : dist;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestTarget = candidate;
                }
            }

            return bestTarget;
        }

        private static bool CanGrab(XRRayInteractor rayInteractor, XRGrabInteractable target)
        {
            return target != null && target.isActiveAndEnabled && !target.isSelected &&
                   rayInteractor.interactionManager.IsSelectPossible(rayInteractor, target);
        }

        private static bool UpdateIndexTrigger(HandInteractionState input, IndexFingerPose pose)
        {
            if (pose == IndexFingerPose.Untracked)
            {
                input.Trigger = IndexTriggerState.Unarmed;
            }
            else if (pose == IndexFingerPose.Extended)
            {
                input.Trigger = IndexTriggerState.Ready;
            }
            else if (pose == IndexFingerPose.Curled && input.Trigger == IndexTriggerState.Ready)
            {
                input.Trigger = IndexTriggerState.Pressed;
                return true;
            }

            return false;
        }

        private void ActivateHeldItem(XRRayInteractor rayInteractor, HandInteractionState input, IndexFingerPose indexPose)
        {
            bool pressed = UpdateIndexTrigger(input, indexPose);
            if (!pressed && input.Trigger != IndexTriggerState.Pressed) return;

            XRGrabInteractable item = input.HeldItem;
            if (item.TryGetComponent(out BlasterController blaster))
            {
                FireHeldBlaster(blaster, input, pressed);
            }
            else if (pressed)
            {
                if (item.TryGetComponent(out ImpulseGrenade grenade))
                {
                    grenade.ArmFromHandGesture();
                }
                else
                {
                    // Dispatch the same activation event as the controller trigger.
                    IXRActivateInteractable activatable = item;
                    _activateArgs.interactorObject = rayInteractor;
                    _activateArgs.interactableObject = activatable;
                    activatable.OnActivated(_activateArgs);
                    _activateArgs.interactorObject = null;
                    _activateArgs.interactableObject = null;
                }
            }
        }

        private void FireHeldBlaster(BlasterController blaster, HandInteractionState input, bool pressed)
        {
            bool automatic = blaster.WeaponType == WeaponType.RapidRepeater || blaster.WeaponType == WeaponType.StasisBeam;
            if (!blaster.IsOverheated && (pressed || (automatic && input.Trigger == IndexTriggerState.Pressed &&
                Time.time >= input.NextAutoFireTime)))
            {
                blaster.FireRaycast();
                input.NextAutoFireTime = Time.time + autoFireMinInterval;
            }
        }

        private void ExecuteUiClick(RaycastResult uiHit)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null) return;

            if (_pointerEventData == null)
            {
                _pointerEventData = new PointerEventData(eventSystem);
            }

            _pointerEventData.Reset();
            _pointerEventData.button = PointerEventData.InputButton.Left;
            _pointerEventData.pointerCurrentRaycast = uiHit;
            _pointerEventData.position = uiHit.screenPosition;

            ExecuteEvents.ExecuteHierarchy(uiHit.gameObject, _pointerEventData, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(uiHit.gameObject, _pointerEventData, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(uiHit.gameObject, _pointerEventData, ExecuteEvents.pointerClickHandler);
        }

        private static void UpdateSliderFromWorldPoint(Slider slider, Vector3 worldPos)
        {
            if (slider == null) return;
            RectTransform rt = slider.GetComponent<RectTransform>();
            if (rt == null) return;

            Vector3 localPt = rt.InverseTransformPoint(worldPos);
            float normalized = Mathf.InverseLerp(rt.rect.xMin, rt.rect.xMax, localPt.x);
            slider.normalizedValue = Mathf.Clamp01(normalized);
        }

        private static void ReleaseHandGrab(XRRayInteractor rayInteractor, HandInteractionState input)
        {
            XRGrabInteractable item = input.HeldItem;
            input.HeldItem = null;
            input.Trigger = IndexTriggerState.Unarmed;
            if (item != null && rayInteractor != null && rayInteractor.interactionManager != null &&
                rayInteractor.IsSelecting(item))
            {
                rayInteractor.interactionManager.SelectExit((IXRSelectInteractor)rayInteractor, item);
            }
        }

        private void ProcessLeftHandScanGesture(XRHand leftHand, bool isGrabbing)
        {
            if (isGrabbing || !leftHand.isTracked || !_recognizer.IsOpenPalm(leftHand))
            {
                _leftPalmTimer = 0f;
                _leftPalmLatched = false;
                return;
            }

            _leftPalmTimer += Time.unscaledDeltaTime;
            if (_leftPalmTimer >= scanHoldSeconds && !_leftPalmLatched)
            {
                _leftPalmLatched = true;
                Vector3 worldOrigin = leftController != null
                    ? leftController.transform.position
                    : transform.position;
                bool isPaused = gameLoopController != null && gameLoopController.IsPaused;
                echolocationScanner?.TriggerScanPulseFromGesture(worldOrigin, isPaused);
            }
        }

        private void ProcessLeftHandPauseGesture(XRHand leftHand, bool isGrabbing)
        {
            GameState state = gameLoopController != null ? gameLoopController.CurrentState : GameState.MainMenu;
            bool canPauseState = state == GameState.ActiveWave || state == GameState.ShopPhase;

            if (isGrabbing || !canPauseState || !leftHand.isTracked)
            {
                _leftPauseTimer = 0f;
                _leftPauseLatched = false;
                _leftMiddlePinching = false;
                return;
            }

            _leftMiddlePinching = _recognizer.IsMiddlePinch(leftHand, _leftMiddlePinching);
            bool pauseGestureHeld = _leftMiddlePinching || _recognizer.IsPeaceSign(leftHand);
            if (pauseGestureHeld)
            {
                _leftPauseTimer += Time.unscaledDeltaTime;
                if (_leftPauseTimer >= pauseHoldSeconds && !_leftPauseLatched)
                {
                    _leftPauseLatched = true;
                    gameLoopController?.TogglePause();
                }
            }
            else
            {
                _leftPauseTimer = 0f;
                _leftPauseLatched = false;
            }
        }

        private void ProcessRightHandGestures(XRHand rightHand)
        {
            BlasterController previouslySummoned = weaponRack != null ? weaponRack.HandSummonedWeapon : null;
            IndexFingerPose indexPose = _recognizer.GetIndexFingerPose(rightHand);
            bool hoveringUi = ProcessHandInteraction(rightHand, rightController, rightRayInteractor, _rightInteraction,
                indexPose, _rightTrackingOverridden, handOccupied: previouslySummoned != null);

            if (!rightHand.isTracked)
            {
                _fingerGunTimer = 0f;
                _fingerGunLatched = false;
                _rightDismissTimer = 0f;
                if (previouslySummoned != null && !_rightTrackingOverridden)
                {
                    weaponRack.DismissHandSummonedWeapon(gameLoopController);
                }
                return;
            }

            GameState state = gameLoopController != null ? gameLoopController.CurrentState : GameState.MainMenu;
            bool canSummonState = state == GameState.ActiveWave || state == GameState.MainMenu;

            if (canSummonState && !hoveringUi && !_rightInteraction.GripClosed &&
                (rightRayInteractor == null || !rightRayInteractor.hasSelection) &&
                Time.time >= _nextSummonTime && _recognizer.IsPeaceSign(rightHand))
            {
                _fingerGunTimer += Time.unscaledDeltaTime;
                if (_fingerGunTimer >= fingerGunHoldSeconds && !_fingerGunLatched)
                {
                    _fingerGunLatched = true;
                    _nextSummonTime = Time.time + summonCooldownSeconds;

                    BlasterController summoned = weaponRack?.SummonRandomWeaponToHand(_rightHandWeaponMount, gameLoopController);
                    if (summoned != null)
                    {
                        if (_summonBurstParticles != null)
                        {
                            _summonBurstParticles.Play();
                        }

                        if (gestureAudioSource != null && summonWeaponClip != null)
                        {
                            gestureAudioSource.PlayOneShot(summonWeaponClip, 0.85f);
                        }
                    }
                }
            }
            else
            {
                _fingerGunTimer = 0f;
                _fingerGunLatched = false;
            }

            BlasterController heldSummoned = weaponRack != null ? weaponRack.HandSummonedWeapon : null;
            if (heldSummoned == null)
            {
                _rightDismissTimer = 0f;
                return;
            }

            if (heldSummoned != previouslySummoned)
            {
                _rightInteraction.Trigger = IndexTriggerState.Unarmed;
            }
            bool pressed = UpdateIndexTrigger(_rightInteraction, indexPose);
            FireHeldBlaster(heldSummoned, _rightInteraction, pressed);

            if (_recognizer.IsOpenPalm(rightHand))
            {
                _rightDismissTimer += Time.unscaledDeltaTime;
                if (_rightDismissTimer >= dismissPalmHoldSeconds)
                {
                    _rightDismissTimer = 0f;
                    weaponRack.DismissHandSummonedWeapon(gameLoopController);
                }
            }
            else
            {
                _rightDismissTimer = 0f;
            }
        }

        private void CreateRightHandWeaponMount()
        {
            Transform parentTransform = rightController != null ? rightController.transform : trackingOriginSpace;
            var mountGo = new GameObject("RightHandWeaponMount");
            mountGo.transform.SetParent(parentTransform, false);
            mountGo.transform.localPosition = new Vector3(0f, 0.048f, 0.015f);
            mountGo.transform.localRotation = Quaternion.identity;
            _rightHandWeaponMount = mountGo.transform;

            var psGo = new GameObject("SummonBurstParticles");
            psGo.transform.SetParent(_rightHandWeaponMount, false);
            _summonBurstParticles = psGo.AddComponent<ParticleSystem>();
            _summonBurstParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _summonBurstParticles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.35f;
            main.startLifetime = 0.4f;
            main.startSpeed = 1.1f;
            main.startSize = 0.025f;
            main.startColor = new Color(0.15f, 0.95f, 1f, 1f);

            var emission = _summonBurstParticles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });

            var shape = _summonBurstParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.05f;
        }

        private void ResetGestureTimers()
        {
            _leftPalmTimer = 0f;
            _leftPalmLatched = false;
            _leftPauseTimer = 0f;
            _leftPauseLatched = false;
            _leftMiddlePinching = false;
            _fingerGunTimer = 0f;
            _fingerGunLatched = false;
            _rightDismissTimer = 0f;
            _leftInteraction.Pinching = false;
            _rightInteraction.Pinching = false;
            _leftInteraction.GripClosed = false;
            _rightInteraction.GripClosed = false;
            _leftInteraction.ActiveSlider = null;
            _rightInteraction.ActiveSlider = null;
            _leftLostTimer = 0f;
            _rightLostTimer = 0f;
        }
    }
}
