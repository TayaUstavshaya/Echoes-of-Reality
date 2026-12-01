using System.Threading.Tasks;
using EchoesOfReality.Core;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Interaction.Toolkit;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Anchors the holographic <c>WeaponArsenalStand</c> in the player's room using
    /// <see cref="ARAnchorManager.TryAddAnchorAsync"/> and persists its pose in JSON via <see cref="DataPersistenceService"/>.
    /// </summary>
    public sealed class WeaponArsenalAnchor : MonoBehaviour
    {
        [Header("AR & Persistence References")]
        [SerializeField] private ARAnchorManager arAnchorManager;
        [SerializeField] private MRSessionAnchorController sessionAnchorController;
        [SerializeField] private GameLoopController gameLoopController;
        [SerializeField] private Transform mainCameraTransform;

        [Header("Placement & Visibility")]
        [SerializeField] private float defaultDistanceMeters = 1.70f;
        [SerializeField] private float defaultAngleOffsetDeg = 0f;
        [SerializeField] private XRGrabInteractable standGrabHandle;
        [SerializeField] private GameObject standContentRoot;

        private DataPersistenceService _persistenceService;
        private ARAnchor _currentAnchor;

        private void Awake()
        {
            if (mainCameraTransform == null && Camera.main != null)
            {
                mainCameraTransform = Camera.main.transform;
            }

            if (arAnchorManager == null)
            {
                arAnchorManager = FindObjectOfType<ARAnchorManager>();
            }

            if (sessionAnchorController == null)
            {
                sessionAnchorController = FindObjectOfType<MRSessionAnchorController>();
            }

            if (gameLoopController == null)
            {
                gameLoopController = FindObjectOfType<GameLoopController>();
            }

            _persistenceService = gameLoopController != null
                ? gameLoopController.PersistenceService
                : new DataPersistenceService(Application.persistentDataPath);

            if (standContentRoot != null)
            {
                bool inShop = gameLoopController != null && gameLoopController.CurrentState == GameState.ShopPhase;
                standContentRoot.SetActive(inShop);
            }
        }

        private void OnEnable()
        {
            if (standGrabHandle != null)
            {
                standGrabHandle.selectExited.AddListener(OnStandReleased);
            }

            if (gameLoopController != null)
            {
                gameLoopController.OnStateChanged += HandleGameStateChanged;
                HandleGameStateChanged(gameLoopController.CurrentState);
            }
        }

        private void OnDisable()
        {
            if (standGrabHandle != null)
            {
                standGrabHandle.selectExited.RemoveListener(OnStandReleased);
            }

            if (gameLoopController != null)
            {
                gameLoopController.OnStateChanged -= HandleGameStateChanged;
            }
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (standContentRoot != null)
            {
                standContentRoot.SetActive(state == GameState.ShopPhase);
            }
        }

        private async void Start()
        {
            await Task.Yield();
            await RestoreOrCreateStandAnchorAsync();
        }

        /// <summary>
        /// Anchors the stand at its current world pose via <see cref="ARAnchorManager.TryAddAnchorAsync"/>
        /// and saves the pose to JSON.
        /// </summary>
        public async Task AnchorAtCurrentPoseAsync()
        {
            Pose currentPose = new Pose(transform.position, transform.rotation);
            string guidStr = string.Empty;

            if (arAnchorManager != null && arAnchorManager.subsystem != null && arAnchorManager.subsystem.running)
            {
                if (_currentAnchor != null)
                {
                    transform.SetParent(null, true);
                    Destroy(_currentAnchor.gameObject);
                    _currentAnchor = null;
                }

                var anchorGo = new GameObject("WeaponArsenalARAnchor");
                anchorGo.transform.SetPositionAndRotation(currentPose.position, currentPose.rotation);
                _currentAnchor = anchorGo.AddComponent<ARAnchor>();
                if (_currentAnchor != null)
                {
                    guidStr = _currentAnchor.trackableId.ToString();
                    transform.SetParent(_currentAnchor.transform, true);
                }
            }

            if (_persistenceService != null)
            {
                ArsenalStandPose saved = ArsenalStandPose.FromUnityPose(currentPose, guidStr);
                await _persistenceService.SaveArsenalStandPoseAsync(saved);
            }
        }

        private async Task RestoreOrCreateStandAnchorAsync()
        {
            if (_persistenceService != null)
            {
                ArsenalStandPose saved = await _persistenceService.LoadArsenalStandPoseAsync();
                if (saved.hasPose && saved.layoutVersion >= 3)
                {
                    Pose pose = saved.ToUnityPose();
                    transform.SetPositionAndRotation(pose.position, pose.rotation);
                    await AnchorAtCurrentPoseAsync();
                    return;
                }
            }

            Pose defaultPose = ComputeDefaultFloorPose();
            transform.SetPositionAndRotation(defaultPose.position, defaultPose.rotation);
            await AnchorAtCurrentPoseAsync();
        }

        private Pose ComputeDefaultFloorPose()
        {
            float floorY = sessionAnchorController != null ? sessionAnchorController.FloorY : 0f;
            if (mainCameraTransform == null)
            {
                return new Pose(new Vector3(0.95f, floorY, 1.35f), Quaternion.Euler(0f, -150f, 0f));
            }

            Vector3 flatForward = mainCameraTransform.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f)
            {
                flatForward = Vector3.forward;
            }
            flatForward.Normalize();

            Vector3 dir = Quaternion.Euler(0f, defaultAngleOffsetDeg, 0f) * flatForward;
            Vector3 pos = mainCameraTransform.position + dir * defaultDistanceMeters;
            pos.y = floorY;

            Vector3 lookToPlayer = mainCameraTransform.position - pos;
            lookToPlayer.y = 0f;
            Quaternion rot = lookToPlayer.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(lookToPlayer.normalized, Vector3.up)
                : Quaternion.identity;

            return new Pose(pos, rot);
        }

        private async void OnStandReleased(SelectExitEventArgs _)
        {
            // Keep upright on release and anchor at new floor/table height.
            Vector3 euler = transform.eulerAngles;
            transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
            await AnchorAtCurrentPoseAsync();
        }
    }
}
