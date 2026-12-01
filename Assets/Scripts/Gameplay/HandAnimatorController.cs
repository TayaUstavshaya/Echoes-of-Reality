using EchoesOfReality.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Drives Oculus Hand Animator Grip and Trigger blend parameters from XR controller input and held-weapon state.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class HandAnimatorController : MonoBehaviour
    {
        private static readonly int GripHash = Animator.StringToHash("Grip");
        private static readonly int TriggerHash = Animator.StringToHash("Trigger");

        [Header("Input References")]
        [SerializeField] private ActionBasedController controller;
        [SerializeField] private XRBaseControllerInteractor[] interactors;

        [Header("Smoothing")]
        [SerializeField] private float blendSpeed = 14f;
        [SerializeField] private float weaponGripValue = 0.92f;

        private Animator _animator;
        private float _currentGrip;
        private float _currentTrigger;
        private bool _isHoldingWeapon;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            if (controller == null)
            {
                controller = GetComponentInParent<ActionBasedController>();
            }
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
        }

        private void Update()
        {
            if (_animator == null || controller == null) return;

            float targetGrip = _isHoldingWeapon ? weaponGripValue : ReadActionFloat(controller.selectActionValue.action, controller.selectAction.action);
            float targetTrigger = ReadActionFloat(controller.activateActionValue.action, controller.activateAction.action);

            float step = blendSpeed * Time.deltaTime;
            _currentGrip = Mathf.MoveTowards(_currentGrip, targetGrip, step);
            _currentTrigger = Mathf.MoveTowards(_currentTrigger, targetTrigger, step);

            _animator.SetFloat(GripHash, _currentGrip);
            _animator.SetFloat(TriggerHash, _currentTrigger);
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
