using System;
using System.Collections.Generic;
using EchoesOfReality.Core;
using EchoesOfReality.UI;
using UnityEngine;
using UnityEngine.Pool;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Object pool managing dodgeable and shootable enemy projectiles in Mixed Reality.
    /// </summary>
    public sealed class EnemyProjectilePool : MonoBehaviour
    {
        [SerializeField] private GameLoopController gameLoopController;
        [SerializeField] private Material orbMaterial;
        [SerializeField] private AudioClip launchClip;
        [SerializeField] private AudioClip interceptClip;
        [SerializeField] private int defaultCapacity = 8;
        [SerializeField] private int maxSize = 20;

        private ObjectPool<EnemyProjectile> _pool;
        private readonly List<EnemyProjectile> _active = new List<EnemyProjectile>(16);
        private ParticleSystem _interceptBurst;
        private int _anomalyLayer = -1;

        private void Awake()
        {
            if (gameLoopController == null)
            {
                gameLoopController = FindFirstObjectByType<GameLoopController>(FindObjectsInactive.Include);
            }

            _anomalyLayer = LayerMask.NameToLayer("Anomaly");
            EnsureInterceptBurstParticles();

            _pool = new ObjectPool<EnemyProjectile>(
                createFunc: CreateProjectile,
                actionOnGet: p => p.gameObject.SetActive(true),
                actionOnRelease: p =>
                {
                    _active.Remove(p);
                    p.gameObject.SetActive(false);
                },
                actionOnDestroy: p => { if (p != null) Destroy(p.gameObject); },
                collectionCheck: false,
                defaultCapacity: defaultCapacity,
                maxSize: maxSize);
        }

        private void OnDestroy()
        {
            _pool?.Dispose();
        }

        /// <summary>
        /// Spawns and fires an enemy energy orb toward the target head camera.
        /// </summary>
        public void LaunchProjectile(
            Vector3 origin,
            Transform headCamera,
            float speed,
            float damage,
            Action<float, Vector3> onHitPlayer)
        {
            if (_pool == null || headCamera == null)
            {
                onHitPlayer?.Invoke(damage, origin);
                return;
            }

            if (launchClip != null)
            {
                AudioSource.PlayClipAtPoint(launchClip, origin, 0.75f);
            }

            EnemyProjectile orb = _pool.Get();
            _active.Add(orb);
            orb.Launch(
                origin,
                headCamera.position,
                speed,
                damage,
                headCamera,
                onHitPlayer,
                HandleProjectileIntercepted,
                ReleaseProjectile);
        }

        /// <summary>
        /// Returns all in-flight projectiles back to the pool cleanly on wave/round end.
        /// </summary>
        public void DespawnAllActive()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                EnemyProjectile p = _active[i];
                if (p != null && p.gameObject.activeSelf && _pool != null)
                {
                    _pool.Release(p);
                }
            }
            _active.Clear();
        }

        private void HandleProjectileIntercepted(Vector3 hitPos)
        {
            if (interceptClip != null)
            {
                AudioSource.PlayClipAtPoint(interceptClip, hitPos, 0.85f);
            }

            if (_interceptBurst != null)
            {
                _interceptBurst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                _interceptBurst.transform.position = hitPos;
                _interceptBurst.Play();
            }

            gameLoopController?.AddReward(50, 5);
            FloatingCombatTextPool.Instance?.SpawnStatus(
                hitPos + Vector3.up * 0.14f,
                "INTERCEPTED! +50",
                new Color(0.28f, 0.96f, 1f, 1f),
                1.05f);
        }

        private void ReleaseProjectile(EnemyProjectile orb)
        {
            if (orb != null && orb.gameObject.activeSelf && _pool != null)
            {
                _pool.Release(orb);
            }
        }

        private EnemyProjectile CreateProjectile()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "EnemyEnergyOrb";
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * 0.13f;
            if (_anomalyLayer >= 0)
            {
                go.layer = _anomalyLayer;
            }

            Renderer coreRend = go.GetComponent<Renderer>();
            if (coreRend != null && orbMaterial != null)
            {
                coreRend.sharedMaterial = orbMaterial;
            }

            SphereCollider col = go.GetComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 1.15f;

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "OrbHaloRing";
            ring.transform.SetParent(go.transform, false);
            ring.transform.localScale = new Vector3(1.55f, 0.08f, 1.55f);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            if (_anomalyLayer >= 0) ring.layer = _anomalyLayer;
            Destroy(ring.GetComponent<Collider>());
            Renderer ringRend = ring.GetComponent<Renderer>();
            if (ringRend != null && orbMaterial != null)
            {
                ringRend.sharedMaterial = orbMaterial;
            }

            var proj = go.AddComponent<EnemyProjectile>();
            proj.SetRingVisual(ring.transform);
            go.SetActive(false);
            return proj;
        }

        private void EnsureInterceptBurstParticles()
        {
            var go = new GameObject("ProjectileInterceptVfx");
            go.transform.SetParent(transform, false);
            _interceptBurst = go.AddComponent<ParticleSystem>();
            _interceptBurst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _interceptBurst.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.35f;
            main.startLifetime = 0.28f;
            main.startSpeed = 2.0f;
            main.startSize = 0.03f;
            main.startColor = new Color(1f, 0.28f, 0.72f, 1f);

            var em = _interceptBurst.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });

            var shape = _interceptBurst.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.06f;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null && orbMaterial != null)
            {
                rend.sharedMaterial = orbMaterial;
            }
        }
    }
}
