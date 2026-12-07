using EchoesOfReality.Core;
using UnityEngine;
using UnityEngine.Pool;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Manages an <see cref="ObjectPool{T}"/> of shootable <see cref="PowerUpOrb"/> bonuses dropped on enemy kills.
    /// </summary>
    public sealed class PowerUpPoolSpawner : MonoBehaviour
    {
        [Header("Drop Settings")]
        [SerializeField, Range(0f, 1f)] private float dropChance = 0.25f;
        [SerializeField] private Vector2 safeRadiusRange = new Vector2(1.5f, 2.3f);
        [SerializeField] private Vector2 heightBoundsFromFloor = new Vector2(1.0f, 2.1f);
        [SerializeField] private AudioClip pickupClip;

        [Header("Scene References")]
        [SerializeField] private Transform mainCameraTransform;
        [SerializeField] private MRSessionAnchorController anchorController;
        [SerializeField] private GameLoopController gameLoopController;
        [SerializeField] private Material orbMaterial;

        private readonly System.Collections.Generic.List<PowerUpOrb> _activeOrbs = new System.Collections.Generic.List<PowerUpOrb>(8);
        private ObjectPool<PowerUpOrb> _pool;
        private int _anomalyLayer;

        private void Awake()
        {
            if (mainCameraTransform == null && Camera.main != null)
            {
                mainCameraTransform = Camera.main.transform;
            }

            _anomalyLayer = LayerMask.NameToLayer("Anomaly");
            if (_anomalyLayer < 0) _anomalyLayer = 0;

            _pool = new ObjectPool<PowerUpOrb>(
                createFunc: CreateOrbInstance,
                actionOnGet: o => o.gameObject.SetActive(true),
                actionOnRelease: o => o.gameObject.SetActive(false),
                actionOnDestroy: o => { if (o != null) Destroy(o.gameObject); },
                collectionCheck: false,
                defaultCapacity: 4,
                maxSize: 12
            );
        }

        private void OnDestroy()
        {
            _pool?.Dispose();
        }

        /// <summary>
        /// With 25% probability, spawns a floating power-up orb near the eliminated anomaly's location.
        /// </summary>
        public void TrySpawnDrop(Vector3 deathPosition)
        {
            if (UnityEngine.Random.value > dropChance) return;

            Vector3 spawnPos = ClampToSafeRadius(deathPosition);
            PowerUpType randomType = (PowerUpType)UnityEngine.Random.Range(0, 3);
            PowerUpOrb orb = _pool.Get();
            _activeOrbs.Add(orb);
            orb.Initialize(spawnPos, randomType, pickupClip, HandleOrbPickedUp, ReleaseOrb);
        }

        /// <summary>
        /// Releases all currently active power-up orbs back to the object pool.
        /// </summary>
        public void DespawnAllActive()
        {
            for (int i = _activeOrbs.Count - 1; i >= 0; i--)
            {
                PowerUpOrb orb = _activeOrbs[i];
                if (orb != null && orb.gameObject.activeSelf)
                {
                    _pool.Release(orb);
                }
            }
            _activeOrbs.Clear();
        }

        private Vector3 ClampToSafeRadius(Vector3 sourcePos)
        {
            Vector3 center = mainCameraTransform != null ? mainCameraTransform.position : Vector3.zero;
            Vector3 offset = sourcePos - center;
            offset.y = 0f;
            float dist = offset.magnitude;
            if (dist < 0.01f) offset = Vector3.forward;
            else offset /= dist;

            float clampedDist = Mathf.Clamp(dist, safeRadiusRange.x, safeRadiusRange.y);
            float floorY = anchorController != null ? anchorController.FloorY : 0f;
            float y = Mathf.Clamp(sourcePos.y, floorY + heightBoundsFromFloor.x, floorY + heightBoundsFromFloor.y);

            return new Vector3(center.x + offset.x * clampedDist, y, center.z + offset.z * clampedDist);
        }

        private PowerUpOrb CreateOrbInstance()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "PowerUpOrb";
            go.transform.SetParent(transform, false);
            go.transform.localScale = new Vector3(0.20f, 0.20f, 0.20f);
            go.layer = _anomalyLayer;

            var col = go.GetComponent<SphereCollider>();
            col.radius = 0.75f;
            col.isTrigger = true;

            var rend = go.GetComponent<Renderer>();
            if (rend != null && orbMaterial != null) rend.sharedMaterial = orbMaterial;

            var orb = go.AddComponent<PowerUpOrb>();
            go.SetActive(false);
            return orb;
        }

        private void HandleOrbPickedUp(PowerUpType type)
        {
            if (gameLoopController == null) return;
            switch (type)
            {
                case PowerUpType.Cooling:
                    gameLoopController.ActivateWeaponCooling(5.0f);
                    break;
                case PowerUpType.Shield:
                    gameLoopController.GrantShield();
                    break;
                case PowerUpType.Repair:
                    if (gameLoopController.CurrentPlayerHP >= gameLoopController.MaxPlayerHP - 0.5f)
                    {
                        gameLoopController.GrantMedkit();
                    }
                    else
                    {
                        gameLoopController.RepairPlayer(25f);
                    }
                    break;
            }
        }

        private void ReleaseOrb(PowerUpOrb orb)
        {
            _activeOrbs.Remove(orb);
            if (orb != null && orb.gameObject.activeSelf)
            {
                _pool.Release(orb);
            }
        }
    }
}
