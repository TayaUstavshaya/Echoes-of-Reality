using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.OpenXR.Features.Meta;

#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace EchoesOfReality.Core
{
    /// <summary>
    /// Manages ARSession, floor plane height detection, Meta scene permission, and spatial UI anchoring.
    /// </summary>
    public sealed class MRSessionAnchorController : MonoBehaviour
    {
        private const string ScenePermission = "com.oculus.permission.USE_SCENE";

        [Header("AR Components")]
        [SerializeField] private ARSession arSession;
        [SerializeField] private ARPlaneManager arPlaneManager;
        [SerializeField] private ARAnchorManager arAnchorManager;

        [Header("Scene References")]
        [SerializeField] private Transform spatialUIRoot;
        [SerializeField] private Transform mainCameraTransform;
        [SerializeField] private GameLoopController gameLoopController;

        [Header("Anchor Placement")]
        [SerializeField] private float defaultUiDistanceMeters = 1.6f;
        [SerializeField] private float defaultUiHeightOffset = -0.05f;

        private DataPersistenceService _persistenceService;
        private ARAnchor _uiAnchor;
        private bool _hasFloorPlane;
        private BoxCollider _floorCollider;

        /// <summary>
        /// Gets the detected floor elevation in world space (defaults to 0 if no floor plane is tracked yet).
        /// </summary>
        public float FloorY { get; private set; }

        /// <summary>
        /// Raised whenever a floor plane updates <see cref="FloorY"/>.
        /// </summary>
        public event Action<float> FloorHeightUpdated;

        private void Awake()
        {
            if (arPlaneManager == null)
            {
                arPlaneManager = GetComponent<ARPlaneManager>();
            }

            if (arAnchorManager == null)
            {
                arAnchorManager = GetComponent<ARAnchorManager>();
            }

            if (mainCameraTransform == null && Camera.main != null)
            {
                mainCameraTransform = Camera.main.transform;
            }

            _persistenceService = gameLoopController != null
                ? gameLoopController.PersistenceService
                : new DataPersistenceService(Application.persistentDataPath);

            EnsureFloorCollider();
        }

        /// <summary>
        /// Creates an invisible bouncy floor collider at <see cref="FloorY"/> so dropped weapons and thrown
        /// grenades never fall through the floor (also on PC / Quest Link where no AR planes exist).
        /// </summary>
        private void EnsureFloorCollider()
        {
            if (_floorCollider == null)
            {
                var floorGo = new GameObject("VirtualFloorCollider");
                int roomLayer = LayerMask.NameToLayer("RoomSurface");
                if (roomLayer >= 0)
                {
                    floorGo.layer = roomLayer;
                }

                _floorCollider = floorGo.AddComponent<BoxCollider>();
                _floorCollider.size = new Vector3(40f, 0.4f, 40f);
                _floorCollider.sharedMaterial = new PhysicsMaterial("VirtualFloor")
                {
                    bounciness = 0.5f,
                    dynamicFriction = 0.4f,
                    staticFriction = 0.4f,
                    bounceCombine = PhysicsMaterialCombine.Maximum
                };
            }

            UpdateFloorColliderHeight();
        }

        private void UpdateFloorColliderHeight()
        {
            if (_floorCollider != null)
            {
                _floorCollider.transform.position = new Vector3(0f, FloorY - 0.2f, 0f);
            }
        }

        private void OnEnable()
        {
            if (arPlaneManager != null)
            {
                arPlaneManager.planesChanged += OnPlanesChanged;
            }
        }

        private void OnDisable()
        {
            if (arPlaneManager != null)
            {
                arPlaneManager.planesChanged -= OnPlanesChanged;
            }
        }

        private async void Start()
        {
            ConfigurePassthroughCamera();
            await RequestScenePermissionIfNeededAsync();
            await InitializeSpatialUIAnchorAsync();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (!pauseStatus)
            {
                RefreshFloorFromExistingPlanes();
            }
        }

        /// <summary>
        /// Triggers Meta Quest room recalibration (Space Setup / Scene Capture).
        /// </summary>
        /// <returns>True if the scene capture request was accepted by the subsystem.</returns>
        public bool RequestRoomRecalibration()
        {
            if (arSession == null || arSession.subsystem == null)
            {
                Debug.LogWarning("[MRSessionAnchorController] ARSession or subsystem is unavailable for scene capture.");
                return false;
            }

            if (arSession.subsystem is MetaOpenXRSessionSubsystem metaSubsystem)
            {
                return metaSubsystem.TryRequestSceneCapture();
            }

            Debug.LogWarning("[MRSessionAnchorController] Active ARSession subsystem is not MetaOpenXRSessionSubsystem.");
            return false;
        }

        /// <summary>
        /// Attempts to resolve an existing anchor matching the saved GUID in the current session.
        /// </summary>
        /// <param name="savedAnchorId">Persisted anchor GUID.</param>
        /// <returns>The resolved <see cref="ARAnchor"/> if tracked in the session; otherwise null.</returns>
        public Task<ARAnchor> TryLoadAnchorAsync(SerializableGuid savedAnchorId)
        {
            if (arAnchorManager == null || savedAnchorId == SerializableGuid.empty)
            {
                return Task.FromResult<ARAnchor>(null);
            }

            Guid targetGuid = savedAnchorId.guid;
            foreach (ARAnchor anchor in arAnchorManager.trackables)
            {
                if (anchor != null && (anchor.sessionId == targetGuid || anchor.trackableId.subId1 == BitConverter.ToUInt64(targetGuid.ToByteArray(), 0)))
                {
                    return Task.FromResult(anchor);
                }
            }

            return Task.FromResult<ARAnchor>(null);
        }

        private void ConfigurePassthroughCamera()
        {
            Camera cam = mainCameraTransform != null ? mainCameraTransform.GetComponent<Camera>() : Camera.main;
            if (cam == null)
            {
                return;
            }

            cam.clearFlags = CameraClearFlags.SolidColor;
            Color bg = cam.backgroundColor;
            bg.a = 0f;
            cam.backgroundColor = bg;
        }

        private Task RequestScenePermissionIfNeededAsync()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Permission.HasUserAuthorizedPermission(ScenePermission))
            {
                return Task.CompletedTask;
            }

            var tcs = new TaskCompletionSource<bool>();
            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => tcs.TrySetResult(true);
            callbacks.PermissionDenied += _ => tcs.TrySetResult(false);
            callbacks.PermissionDeniedAndDontAskAgain += _ => tcs.TrySetResult(false);

            Permission.RequestUserPermission(ScenePermission, callbacks);
            return tcs.Task;
#else
            return Task.CompletedTask;
#endif
        }

        private async Task InitializeSpatialUIAnchorAsync()
        {
            if (spatialUIRoot == null)
            {
                return;
            }

            // Wait up to ~0.5s for XR HMD tracking to settle above floor level before spawning UI.
            for (int i = 0; i < 30; i++)
            {
                await Task.Yield();
                if (mainCameraTransform != null && mainCameraTransform.position.y >= FloorY + 0.5f)
                {
                    break;
                }
            }

            if (TryGetComponent(out Unity.XR.CoreUtils.XROrigin xrOrigin))
            {
                if (mainCameraTransform != null && mainCameraTransform.position.y < FloorY + 0.75f)
                {
                    // Switch to Device origin when Floor height is unavailable (e.g. Editor / uncalibrated boundary)
                    // so CameraYOffset actually lifts Camera Offset instead of being forced to 0 by Floor mode.
                    xrOrigin.RequestedTrackingOriginMode = Unity.XR.CoreUtils.XROrigin.TrackingOriginMode.Device;
                    xrOrigin.CameraYOffset = 1.45f;
                    await Task.Yield();
                }
                else
                {
                    xrOrigin.RequestedTrackingOriginMode = Unity.XR.CoreUtils.XROrigin.TrackingOriginMode.Floor;
                }
            }

            bool uiBound = false;
            HashSet<SerializableGuid> savedIds = await _persistenceService.LoadAnchorIdsAsync();
            foreach (SerializableGuid id in savedIds)
            {
                ARAnchor loaded = await TryLoadAnchorAsync(id);
                if (loaded != null &&
                    loaded.transform.position.y >= FloorY + 0.75f &&
                    (mainCameraTransform == null ||
                     Mathf.Abs(loaded.transform.position.y - mainCameraTransform.position.y) <= 0.35f))
                {
                    _uiAnchor = loaded;
                    AttachSpatialUIToAnchor(_uiAnchor);
                    uiBound = true;
                    break;
                }
            }

            if (!uiBound)
            {
                Pose spawnPose = ComputeDefaultUIPose();
                CreateAndBindUIAnchor(spawnPose);

                if (_uiAnchor != null)
                {
                    Guid anchorGuid = _uiAnchor.sessionId != Guid.Empty ? _uiAnchor.sessionId : Guid.NewGuid();
                    byte[] bytes = anchorGuid.ToByteArray();
                    var serializableId = new SerializableGuid(
                        BitConverter.ToUInt64(bytes, 0),
                        BitConverter.ToUInt64(bytes, 8));

                    savedIds.Clear();
                    savedIds.Add(serializableId);
                    await _persistenceService.SaveAnchorIdsAsync(savedIds);
                }
            }

            var rack = FindObjectOfType<EchoesOfReality.Gameplay.WeaponRackController>();
            if (rack != null)
            {
                rack.ResetRackToStartingState(mainCameraTransform, FloorY);
            }
        }

        private Pose ComputeDefaultUIPose()
        {
            if (mainCameraTransform == null)
            {
                return new Pose(new Vector3(0f, 1.35f, defaultUiDistanceMeters), Quaternion.identity);
            }

            Vector3 flatForward = mainCameraTransform.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f)
            {
                flatForward = Vector3.forward;
            }
            flatForward.Normalize();

            Vector3 targetPos = mainCameraTransform.position + flatForward * defaultUiDistanceMeters;
            targetPos.y = Mathf.Clamp(mainCameraTransform.position.y + defaultUiHeightOffset, FloorY + 0.75f, FloorY + 1.90f);
            Quaternion targetRot = Quaternion.LookRotation(flatForward, Vector3.up);
            return new Pose(targetPos, targetRot);
        }

        private void CreateAndBindUIAnchor(Pose pose)
        {
            var anchorGo = new GameObject("SpatialUI_ARAnchor");
            anchorGo.transform.SetPositionAndRotation(pose.position, pose.rotation);

            if (arAnchorManager != null && arAnchorManager.subsystem != null)
            {
                _uiAnchor = anchorGo.AddComponent<ARAnchor>();
            }
            else
            {
                // Fallback root in Editor / XR Simulation when ARAnchorSubsystem is inactive.
                _uiAnchor = null;
            }

            Transform parentTransform = _uiAnchor != null ? _uiAnchor.transform : anchorGo.transform;
            spatialUIRoot.SetParent(parentTransform, false);
            spatialUIRoot.localPosition = Vector3.zero;
            spatialUIRoot.localRotation = Quaternion.identity;
        }

        private void AttachSpatialUIToAnchor(ARAnchor anchor)
        {
            if (anchor == null || spatialUIRoot == null)
            {
                return;
            }

            spatialUIRoot.SetParent(anchor.transform, false);
            spatialUIRoot.localPosition = Vector3.zero;
            spatialUIRoot.localRotation = Quaternion.identity;
        }

        /// <summary>
        /// Force-releases the spatial UI if grabbed and returns it to the default pose in front of the player.
        /// </summary>
        public void ResetSpatialUIToDefaultPose()
        {
            if (spatialUIRoot == null)
            {
                return;
            }

            if (spatialUIRoot.TryGetComponent(out UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable grab) &&
                grab.isSelected &&
                grab.interactionManager != null)
            {
                var selector = grab.firstInteractorSelecting;
                if (selector != null)
                {
                    grab.interactionManager.SelectExit(selector, grab);
                }
            }

            Pose pose = ComputeDefaultUIPose();
            if (_uiAnchor != null)
            {
                spatialUIRoot.SetParent(null, true);
                Destroy(_uiAnchor.gameObject);
                _uiAnchor = null;
                CreateAndBindUIAnchor(pose);
            }
            else if (spatialUIRoot.parent != null && spatialUIRoot.parent.name == "SpatialUI_ARAnchor")
            {
                spatialUIRoot.parent.SetPositionAndRotation(pose.position, pose.rotation);
                spatialUIRoot.localPosition = Vector3.zero;
                spatialUIRoot.localRotation = Quaternion.identity;
            }
            else
            {
                spatialUIRoot.SetPositionAndRotation(pose.position, pose.rotation);
            }
        }

        private void OnPlanesChanged(ARPlanesChangedEventArgs args)
        {
            List<ARPlane> added = args.added;
            for (int i = 0; i < added.Count; i++)
            {
                TryUpdateFloorHeight(added[i]);
            }

            List<ARPlane> updated = args.updated;
            for (int i = 0; i < updated.Count; i++)
            {
                TryUpdateFloorHeight(updated[i]);
            }
        }

        private void RefreshFloorFromExistingPlanes()
        {
            if (arPlaneManager == null)
            {
                return;
            }

            foreach (ARPlane plane in arPlaneManager.trackables)
            {
                TryUpdateFloorHeight(plane);
            }
        }

        private void TryUpdateFloorHeight(ARPlane plane)
        {
            if (plane == null || plane.classification != PlaneClassification.Floor)
            {
                return;
            }

            float y = plane.transform.position.y;
            if (!_hasFloorPlane || Mathf.Abs(FloorY - y) > 0.01f)
            {
                _hasFloorPlane = true;
                FloorY = y;
                UpdateFloorColliderHeight();
                FloorHeightUpdated?.Invoke(FloorY);
            }
        }
    }
}
