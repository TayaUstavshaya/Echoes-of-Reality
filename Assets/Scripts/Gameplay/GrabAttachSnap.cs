using UnityEngine;


namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Helper that pulls an item grabbed by a far ray interactor straight into the player's palm,
    /// without enabling global force-grab (so UI panels and racks can still be moved at a distance).
    /// </summary>
    public static class GrabAttachSnap
    {
        /// <summary>
        /// Resolves the ray attach transform and the controller's HandAttachPoint when the interactor is a ray.
        /// </summary>
        public static void Resolve(
            UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor interactor,
            UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable interactable,
            out Transform rayAttach,
            out Transform handAttach)
        {
            rayAttach = null;
            handAttach = null;

            if (!(interactor is UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor ray))
            {
                return;
            }

            rayAttach = ray.GetAttachTransform(interactable);
            Transform controller = ray.transform.parent;
            handAttach = controller != null ? controller.Find("HandAttachPoint") : null;
        }

        /// <summary>
        /// Moves the ray attach point onto the hand attach point.
        /// </summary>
        public static void Apply(Transform rayAttach, Transform handAttach)
        {
            if (rayAttach != null && handAttach != null)
            {
                rayAttach.SetPositionAndRotation(handAttach.position, handAttach.rotation);
            }
        }
    }
}
