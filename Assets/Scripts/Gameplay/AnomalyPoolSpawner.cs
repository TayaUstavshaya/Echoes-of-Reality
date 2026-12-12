using System;
using System.Collections.Generic;
using EchoesOfReality.Core;
using UnityEngine;
using UnityEngine.Pool;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Spawns and recycles Phantom, Wraith, Banshee, Teleporter, and WaveBoss anomalies using <see cref="ObjectPool{T}"/>.
    /// </summary>
    public sealed class AnomalyPoolSpawner : MonoBehaviour
    {
        [Header("Archetype Prefabs")]
        [SerializeField] private PhantomAnomaly anomalyPrefab;
        [SerializeField] private PhantomAnomaly wraithPrefab;
        [SerializeField] private PhantomAnomaly bansheePrefab;
        [SerializeField] private PhantomTeleporter teleporterPrefab;
        [SerializeField] private WaveBoss bossPrefab;
        [SerializeField] private int defaultPoolCapacity = 8;
        [SerializeField] private int maxPoolSize = 24;

        [Header("Spawn Bounds")]
        [SerializeField] private Vector2 spawnRadiusRange = new Vector2(1.5f, 2.3f);
        [SerializeField] private Vector2 heightOffsetFromFloor = new Vector2(1.0f, 2.1f);

        [Header("Scene References")]
        [SerializeField] private Transform mainCameraTransform;
        [SerializeField] private MRSessionAnchorController anchorController;
        [SerializeField] private GameLoopController gameLoopController;
        [SerializeField] private PowerUpPoolSpawner powerUpSpawner;
        [SerializeField] private EnemyProjectilePool projectilePool;
        [SerializeField] private SpawnRiftPortalPool spawnRiftPool;

        private ObjectPool<PhantomAnomaly> _phantomPool;
        private ObjectPool<PhantomAnomaly> _wraithPool;
        private ObjectPool<PhantomAnomaly> _bansheePool;
        private ObjectPool<PhantomTeleporter> _teleporterPool;
        private readonly List<PhantomAnomaly> _activeAnomalies = new List<PhantomAnomaly>(32);
        private readonly List<PhantomTeleporter> _activeTeleporters = new List<PhantomTeleporter>(16);
        private WaveBoss _activeBossInstance;

        public int ActiveCount => _activeAnomalies.Count + _activeTeleporters.Count + (_activeBossInstance != null && _activeBossInstance.gameObject.activeSelf ? 1 : 0);

        public event Action AllWaveAnomaliesCleared;
        public event Action<float, Vector3> PlayerDamaged;

        private void Awake()
        {
            if (mainCameraTransform == null && Camera.main != null)
            {
                mainCameraTransform = Camera.main.transform;
            }

            if (projectilePool == null) projectilePool = FindFirstObjectByType<EnemyProjectilePool>(FindObjectsInactive.Include);
            if (spawnRiftPool == null) spawnRiftPool = FindFirstObjectByType<SpawnRiftPortalPool>(FindObjectsInactive.Include);

            _phantomPool = CreatePool(anomalyPrefab);
            _wraithPool = CreatePool(wraithPrefab != null ? wraithPrefab : anomalyPrefab);
            _bansheePool = CreatePool(bansheePrefab != null ? bansheePrefab : anomalyPrefab);

            if (teleporterPrefab != null)
            {
                _teleporterPool = new ObjectPool<PhantomTeleporter>(
                    createFunc: () =>
                    {
                        PhantomTeleporter inst = Instantiate(teleporterPrefab, transform);
                        inst.gameObject.SetActive(false);
                        return inst;
                    },
                    actionOnGet: t => t.gameObject.SetActive(true),
                    actionOnRelease: t => t.gameObject.SetActive(false),
                    actionOnDestroy: t => { if (t != null) Destroy(t.gameObject); },
                    collectionCheck: false,
                    defaultCapacity: 4,
                    maxSize: 12
                );
            }
        }

        private void OnDestroy()
        {
            _phantomPool?.Dispose();
            _wraithPool?.Dispose();
            _bansheePool?.Dispose();
            _teleporterPool?.Dispose();
        }

        /// <summary>
        /// Spawns an Endless-mode wave (spawns a <see cref="WaveBoss"/> every 5th wave).
        /// </summary>
        public void SpawnWave(int count, float anomalyBaseHP = 40f, int waveNumber = 1)
        {
            if (anomalyPrefab == null)
            {
                Debug.LogError("[AnomalyPoolSpawner] Missing anomalyPrefab reference.");
                return;
            }

            bool spawnBoss = bossPrefab != null && waveNumber > 0 && waveNumber % 5 == 0;
            if (spawnBoss)
            {
                SpawnBoss(1f + (waveNumber - 5) * 0.1f);
                count = Mathf.Max(1, count / 2);
            }

            for (int i = 0; i < count; i++)
            {
                if (_teleporterPool != null && waveNumber >= 2 && i % 4 == 3)
                {
                    SpawnTeleporter(anomalyBaseHP);
                    continue;
                }

                ObjectPool<PhantomAnomaly> pool = SelectPoolForSpawn(i, waveNumber);
                SpawnRegular(pool, anomalyBaseHP);
            }
        }

        /// <summary>
        /// Spawns a Campaign level wave according to the <see cref="LevelDefinition"/>.
        /// </summary>
        public void SpawnCampaignWave(LevelDefinition level, int waveNumber)
        {
            if (anomalyPrefab == null)
            {
                Debug.LogError("[AnomalyPoolSpawner] Missing anomalyPrefab reference.");
                return;
            }

            int count = level.BaseEnemies + Mathf.Max(0, waveNumber - 1);
            float hp = level.BaseHP + Mathf.Max(0, waveNumber - 1) * 10f;

            bool isFinalWave = waveNumber >= level.WaveCount;
            if (level.HasBossOnFinalWave && isFinalWave && bossPrefab != null)
            {
                SpawnBoss(1.0f);
                count = Mathf.Max(1, count - 2);
            }

            for (int i = 0; i < count; i++)
            {
                if (level.IncludeTeleporter && _teleporterPool != null && i % 3 == 2)
                {
                    SpawnTeleporter(hp);
                    continue;
                }

                ObjectPool<PhantomAnomaly> pool = _phantomPool;
                if (level.IncludeBanshee && i % 4 == 3 && bansheePrefab != null) pool = _bansheePool;
                else if (i % 2 == 1 && wraithPrefab != null) pool = _wraithPool;

                SpawnRegular(pool, hp);
            }
        }

        /// <summary>
        /// Immediately returns all active anomalies, teleporters, and boss back to inactive/pool state.
        /// </summary>
        public void DespawnAllActive()
        {
            for (int i = _activeAnomalies.Count - 1; i >= 0; i--)
            {
                PhantomAnomaly anomaly = _activeAnomalies[i];
                _activeAnomalies.RemoveAt(i);
                if (anomaly != null && anomaly.gameObject.activeSelf)
                {
                    GetPoolForArchetype(anomaly.Archetype).Release(anomaly);
                }
            }

            for (int i = _activeTeleporters.Count - 1; i >= 0; i--)
            {
                PhantomTeleporter tp = _activeTeleporters[i];
                _activeTeleporters.RemoveAt(i);
                if (tp != null && tp.gameObject.activeSelf && _teleporterPool != null)
                {
                    _teleporterPool.Release(tp);
                }
            }

            if (_activeBossInstance != null && _activeBossInstance.gameObject.activeSelf)
            {
                _activeBossInstance.gameObject.SetActive(false);
            }

            projectilePool?.DespawnAllActive();
            spawnRiftPool?.DespawnAllActive();
        }

        private void SpawnRegular(ObjectPool<PhantomAnomaly> pool, float hp)
        {
            Vector3 spawnPos = ComputeSafeSpawnPosition();
            PhantomAnomaly instance = pool.Get();
            instance.Initialize(
                spawnPos,
                hp,
                mainCameraTransform,
                HandleAnomalyReward,
                HandlePlayerAttacked,
                ReleaseAnomaly
            );
            instance.SetProjectileLauncher(
                instance.Archetype == AnomalyArchetype.Banshee && projectilePool != null
                    ? LaunchBansheeProjectile
                    : (Action<Vector3, float>)null);
            _activeAnomalies.Add(instance);

            Color riftColor = instance.Archetype == AnomalyArchetype.Banshee
                ? new Color(1.0f, 0.25f, 0.48f, 1f)
                : (instance.Archetype == AnomalyArchetype.Wraith
                    ? new Color(0.66f, 0.28f, 1.0f, 1f)
                    : new Color(0.16f, 0.94f, 1.0f, 1f));
            spawnRiftPool?.PlaySpawnRift(spawnPos, instance.transform, riftColor, 1.0f);
        }

        private void SpawnTeleporter(float hp)
        {
            Vector3 spawnPos = ComputeSafeSpawnPosition();
            PhantomTeleporter tp = _teleporterPool.Get();
            tp.Initialize(
                spawnPos,
                hp * 1.15f,
                mainCameraTransform,
                GetFloorY,
                HandleAnomalyReward,
                HandlePlayerAttacked,
                ReleaseTeleporter
            );
            _activeTeleporters.Add(tp);
            spawnRiftPool?.PlaySpawnRift(spawnPos, tp.transform, new Color(0.92f, 0.28f, 1.0f, 1f), 1.05f);
        }

        private void SpawnBoss(float hpScale)
        {
            if (_activeBossInstance == null)
            {
                _activeBossInstance = Instantiate(bossPrefab, transform);
            }

            Vector3 fwd = mainCameraTransform != null ? mainCameraTransform.forward : Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();

            Vector3 center = mainCameraTransform != null ? mainCameraTransform.position : Vector3.zero;
            float floorY = GetFloorY();
            Vector3 bossPos = center + fwd * 2.2f;
            bossPos.y = Mathf.Clamp(center.y + 0.1f, floorY + 1.1f, floorY + 2.0f);

            _activeBossInstance.gameObject.SetActive(true);
            _activeBossInstance.Initialize(
                bossPos,
                hpScale,
                mainCameraTransform,
                HandleAnomalyReward,
                HandlePlayerAttacked,
                HandleBossDefeated
            );
            _activeBossInstance.SetProjectileLauncher(projectilePool != null ? LaunchBossProjectile : (Action<Vector3, float>)null);
            spawnRiftPool?.PlaySpawnRift(bossPos, _activeBossInstance.transform, new Color(1.0f, 0.65f, 0.14f, 1f), 1.75f);
        }

        private void LaunchBansheeProjectile(Vector3 origin, float damage)
        {
            if (projectilePool != null)
            {
                projectilePool.LaunchProjectile(origin, mainCameraTransform, 1.65f, damage, HandlePlayerAttacked);
            }
            else
            {
                HandlePlayerAttacked(damage, origin);
            }
        }

        private void LaunchBossProjectile(Vector3 origin, float damage)
        {
            if (projectilePool != null)
            {
                projectilePool.LaunchProjectile(origin, mainCameraTransform, 1.95f, damage, HandlePlayerAttacked);
            }
            else
            {
                HandlePlayerAttacked(damage, origin);
            }
        }

        private float GetFloorY() => anchorController != null ? anchorController.FloorY : 0f;

        private ObjectPool<PhantomAnomaly> CreatePool(PhantomAnomaly prefab)
        {
            return new ObjectPool<PhantomAnomaly>(
                createFunc: () =>
                {
                    PhantomAnomaly instance = Instantiate(prefab, transform);
                    instance.gameObject.SetActive(false);
                    return instance;
                },
                actionOnGet: a => a.gameObject.SetActive(true),
                actionOnRelease: a => a.gameObject.SetActive(false),
                actionOnDestroy: a => { if (a != null) Destroy(a.gameObject); },
                collectionCheck: false,
                defaultCapacity: defaultPoolCapacity,
                maxSize: maxPoolSize
            );
        }

        private ObjectPool<PhantomAnomaly> SelectPoolForSpawn(int index, int waveNumber)
        {
            if (waveNumber <= 1)
            {
                return (index % 3 == 2 && wraithPrefab != null) ? _wraithPool : _phantomPool;
            }

            int mod = index % 4;
            if (mod == 1 && wraithPrefab != null) return _wraithPool;
            if (mod == 3 && bansheePrefab != null) return _bansheePool;
            return _phantomPool;
        }

        private ObjectPool<PhantomAnomaly> GetPoolForArchetype(AnomalyArchetype archetype)
        {
            switch (archetype)
            {
                case AnomalyArchetype.Wraith: return _wraithPool;
                case AnomalyArchetype.Banshee: return _bansheePool;
                default: return _phantomPool;
            }
        }

        private Vector3 ComputeSafeSpawnPosition()
        {
            Vector3 center = mainCameraTransform != null ? mainCameraTransform.position : Vector3.zero;
            float angleRad = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float radius = UnityEngine.Random.Range(spawnRadiusRange.x, spawnRadiusRange.y);

            float floorY = GetFloorY();
            float minY = floorY + heightOffsetFromFloor.x;
            float maxY = floorY + heightOffsetFromFloor.y;
            float y = Mathf.Clamp(center.y + UnityEngine.Random.Range(-0.25f, 0.35f), minY, maxY);

            return new Vector3(
                center.x + Mathf.Cos(angleRad) * radius,
                y,
                center.z + Mathf.Sin(angleRad) * radius
            );
        }

        private void HandleAnomalyReward(int scoreReward, int shardReward)
        {
            if (gameLoopController != null)
            {
                gameLoopController.AddReward(scoreReward, shardReward);
            }
        }

        private void HandlePlayerAttacked(float damage, Vector3 attackerWorldPos) =>
            PlayerDamaged?.Invoke(damage, attackerWorldPos);

        private void ReleaseAnomaly(PhantomAnomaly anomaly)
        {
            if (anomaly == null) return;
            Vector3 deathPos = anomaly.transform.position;
            _activeAnomalies.Remove(anomaly);
            GetPoolForArchetype(anomaly.Archetype).Release(anomaly);
            powerUpSpawner?.TrySpawnDrop(deathPos);
            CheckAllCleared();
        }

        private void ReleaseTeleporter(PhantomTeleporter teleporter)
        {
            if (teleporter == null) return;
            Vector3 deathPos = teleporter.transform.position;
            _activeTeleporters.Remove(teleporter);
            _teleporterPool?.Release(teleporter);
            powerUpSpawner?.TrySpawnDrop(deathPos);
            CheckAllCleared();
        }

        private void HandleBossDefeated(WaveBoss boss)
        {
            if (boss != null)
            {
                Vector3 deathPos = boss.transform.position;
                boss.gameObject.SetActive(false);
                powerUpSpawner?.TrySpawnDrop(deathPos);
            }
            CheckAllCleared();
        }

        private void CheckAllCleared()
        {
            if (ActiveCount == 0)
            {
                AllWaveAnomaliesCleared?.Invoke();
            }
        }
    }
}
