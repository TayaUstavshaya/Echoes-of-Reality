using EchoesOfReality.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Drives Oculus Hand Animator Grip and Trigger blend parameters from XR controller input,
    /// or directly animates all 15 individual finger bones from bare-hand <see cref="XRHand"/> tracking.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class HandAnimatorController : MonoBehaviour
    {
        private struct FingerBones
        {
            public Transform Bone1;
            public Transform Bone2;
            public Transform Bone3;
            public Quaternion Rest1;
            public Quaternion Rest2;
            public Quaternion Rest3;
        }

        private static readonly int GripHash = Animator.StringToHash("Grip");
        private static readonly int TriggerHash = Animator.StringToHash("Trigger");

        [Header("Input References")]
        [SerializeField] private ActionBasedController controller;
        [SerializeField] private UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor[] interactors;

        [Header("Smoothing")]
        [SerializeField] private float blendSpeed = 14f;
        [SerializeField] private float weaponGripValue = 0.92f;
        [SerializeField] private float skeletonBlendSpeed = 60f;

        private Animator _animator;
        private float _currentGrip;
        private float _currentTrigger;
        private bool _isHoldingWeapon;
        private bool _useHandTrackingOverride;
        private float _overrideGrip;
        private float _overrideTrigger;

        private FingerBones _thumb;
        private FingerBones _index;
        private FingerBones _middle;
        private FingerBones _ring;
        private FingerBones _pinky;
        private bool _isRightHand;
        private bool _bonesCached;
        private bool _isSkeletonMode;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            if (controller == null)
            {
                controller = GetComponentInParent<ActionBasedController>();
            }
            CacheFingerBones();
        }

        private void OnEnable()
        {
            if (interactors == null) return;
            for (int i = 0; i < interactors.Length; i++)
            {
                if (interactors[i] != null)
                {
                    interactors[i].selectEntered.AddListener(OnSelectChanged);
                    interactors[i].selectExited.AddListener(OnSelectExited);
                }
            }
        }

        private void OnDisable()
        {
            if (interactors == null) return;
            for (int i = 0; i < interactors.Length; i++)
            {
                if (interactors[i] != null)
                {
                    interactors[i].selectEntered.RemoveListener(OnSelectChanged);
                    interactors[i].selectExited.RemoveListener(OnSelectExited);
                }
            }

            ClearTrackedHandSkeleton();
        }

        /// <summary>
        /// Enables or disables direct bare-hand animation values overriding XR controller input actions.
        /// </summary>
        public void SetHandTrackingOverride(bool active, float grip, float trigger)
        {
            _useHandTrackingOverride = active;
            _overrideGrip = Mathf.Clamp01(grip);
            _overrideTrigger = Mathf.Clamp01(trigger);
        }

        /// <summary>
        /// Drives all 15 individual finger bones on the Oculus hand model directly from <see cref="XRHand"/> joints.
        /// </summary>
        public void ApplyTrackedHandSkeleton(XRHand hand, HandGestureRecognizer recognizer)
        {
            if (!hand.isTracked || recognizer == null)
            {
                return;
            }

            if (!_bonesCached)
            {
                CacheFingerBones();
            }

            _isSkeletonMode = true;
            if (_animator != null && _animator.enabled)
            {
                _animator.enabled = false;
            }

            ApplyFinger(
                hand,
                recognizer,
                XRHandJointID.IndexMetacarpal,
                XRHandJointID.IndexProximal,
                XRHandJointID.IndexIntermediate,
                XRHandJointID.IndexDistal,
                XRHandJointID.IndexTip,
                _index);

            ApplyFinger(
                hand,
                recognizer,
                XRHandJointID.MiddleMetacarpal,
                XRHandJointID.MiddleProximal,
                XRHandJointID.MiddleIntermediate,
                XRHandJointID.MiddleDistal,
                XRHandJointID.MiddleTip,
                _middle);

            ApplyFinger(
                hand,
                recognizer,
                XRHandJointID.RingMetacarpal,
                XRHandJointID.RingProximal,
                XRHandJointID.RingIntermediate,
                XRHandJointID.RingDistal,
                XRHandJointID.RingTip,
                _ring);

            ApplyFinger(
                hand,
                recognizer,
                XRHandJointID.LittleMetacarpal,
                XRHandJointID.LittleProximal,
                XRHandJointID.LittleIntermediate,
                XRHandJointID.LittleDistal,
                XRHandJointID.LittleTip,
                _pinky);

            if (recognizer.TryGetThumbBendAngles(hand, out float thumbMcp, out float thumbIp, out float opp))
            {
                float oppYaw = opp * (_isRightHand ? -22f : 22f);
                if (_thumb.Bone1 != null)
                {
                    _thumb.Bone1.localRotation = _thumb.Rest1 * Quaternion.Euler(0f, oppYaw, -(thumbMcp - 10f) * 0.75f);
                }
                if (_thumb.Bone2 != null)
                {
                    _thumb.Bone2.localRotation = Quaternion.Euler(0f, 0f, -thumbIp * 0.65f);
                }
                if (_thumb.Bone3 != null)
                {
                    _thumb.Bone3.localRotation = Quaternion.Euler(0f, 0f, -thumbIp * 0.55f);
                }
            }
        }

        /// <summary>
        /// Restores Animator-driven Touch Controller posing after bare-hand tracking ends.
        /// </summary>
        public void ClearTrackedHandSkeleton()
        {
            if (!_isSkeletonMode)
            {
                return;
            }

            _isSkeletonMode = false;
            if (_animator != null && !_animator.enabled)
            {
                _animator.enabled = true;
            }
        }

        private void Update()
        {
            if (_isSkeletonMode || _animator == null) return;

            float targetGrip;
            float targetTrigger;
            if (_useHandTrackingOverride)
            {
                targetGrip = _isHoldingWeapon ? weaponGripValue : _overrideGrip;
                targetTrigger = _overrideTrigger;
            }
            else
            {
                if (controller == null) return;
                targetGrip = _isHoldingWeapon ? weaponGripValue : ReadActionFloat(controller.selectActionValue.action, controller.selectAction.action);
                targetTrigger = ReadActionFloat(controller.activateActionValue.action, controller.activateAction.action);
            }

            float step = blendSpeed * Time.deltaTime;
            _currentGrip = Mathf.MoveTowards(_currentGrip, targetGrip, step);
            _currentTrigger = Mathf.MoveTowards(_currentTrigger, targetTrigger, step);

            _animator.SetFloat(GripHash, _currentGrip);
            _animator.SetFloat(TriggerHash, _currentTrigger);
        }

        private void CacheFingerBones()
        {
            _bonesCached = true;
            SkinnedMeshRenderer[] skinnedMeshes = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinnedMeshes.Length; i++)
            {
                if (skinnedMeshes[i] != null)
                {
                    skinnedMeshes[i].updateWhenOffscreen = true;
                }
            }

            Transform[] children = GetComponentsInChildren<Transform>(true);
            _isRightHand = FindBoneByName(children, "hands:b_r_index1") != null;
            string side = _isRightHand ? "r" : "l";

            _thumb = CacheFingerSet(children, $"hands:b_{side}_thumb");
            _index = CacheFingerSet(children, $"hands:b_{side}_index");
            _middle = CacheFingerSet(children, $"hands:b_{side}_middle");
            _ring = CacheFingerSet(children, $"hands:b_{side}_ring");
            _pinky = CacheFingerSet(children, $"hands:b_{side}_pinky");
        }

        private static FingerBones CacheFingerSet(Transform[] all, string prefix)
        {
            var fb = new FingerBones
            {
                Bone1 = FindBoneByName(all, prefix + "1"),
                Bone2 = FindBoneByName(all, prefix + "2"),
                Bone3 = FindBoneByName(all, prefix + "3")
            };
            if (fb.Bone1 != null) fb.Rest1 = fb.Bone1.localRotation;
            if (fb.Bone2 != null) fb.Rest2 = fb.Bone2.localRotation;
            if (fb.Bone3 != null) fb.Rest3 = fb.Bone3.localRotation;
            return fb;
        }

        private static Transform FindBoneByName(Transform[] all, string boneName)
        {
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == boneName)
                {
                    return all[i];
                }
            }
            return null;
        }

        private static void ApplyFinger(
            XRHand hand,
            HandGestureRecognizer recognizer,
            XRHandJointID metacarpal,
            XRHandJointID proximal,
            XRHandJointID intermediate,
            XRHandJointID distal,
            XRHandJointID tip,
            FingerBones bones)
        {
            if (!recognizer.TryGetFingerBendAngles(hand, metacarpal, proximal, intermediate, distal, tip, out FingerBendAngles angles))
            {
                return;
            }

            if (bones.Bone1 != null)
            {
                bones.Bone1.localRotation = bones.Rest1 * Quaternion.Euler(0f, 0f, -(angles.McpDeg - 12f));
            }
            if (bones.Bone2 != null)
            {
                bones.Bone2.localRotation = Quaternion.Euler(0f, 0f, -angles.PipDeg);
            }
            if (bones.Bone3 != null)
            {
                bones.Bone3.localRotation = Quaternion.Euler(0f, 0f, -angles.DipDeg);
            }
        }

        private void OnSelectChanged(SelectEnterEventArgs args)
        {
            if (args.interactableObject != null &&
                args.interactableObject.transform.GetComponent<BlasterController>() != null)
            {
                _isHoldingWeapon = true;
            }
        }

        private void OnSelectExited(SelectExitEventArgs args)
        {
            if (args.interactableObject != null &&
                args.interactableObject.transform.GetComponent<BlasterController>() != null)
            {
                _isHoldingWeapon = false;
            }
        }

        private static float ReadActionFloat(InputAction valueAction, InputAction buttonAction)
        {
            if (valueAction != null && valueAction.enabled)
            {
                return Mathf.Clamp01(valueAction.ReadValue<float>());
            }

            if (buttonAction != null && buttonAction.enabled)
            {
                return buttonAction.IsPressed() ? 1f : 0f;
            }

            return 0f;
        }
    }
}
