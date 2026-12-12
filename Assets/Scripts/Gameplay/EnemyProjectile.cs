using System;
using EchoesOfReality.Core;
using EchoesOfReality.UI;
using UnityEngine;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Dodgeable and shootable energy orb launched toward the player's head by Banshee and WaveBoss anomalies.
    /// Players can physically lean/duck out of its trajectory or shoot it out of the air for bonus points.
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public sealed class EnemyProjectile : MonoBehaviour, IDamageable
    {
        private Vector3 _startPos;
        private Vector3 _travelDir;
        private float _speed;
        private float _damage;
        private float _elapsed;
        private float _minDistToHead;
        private bool _active;
        private Transform _headCamera;
        private Transform _ringVisual;
        private Action<float, Vector3> _onHitPlayer;
        private Action<Vector3> _onIntercepted;
        private Action<EnemyProjectile> _releaseCallback;

        /// <inheritdoc />
        public bool IsRevealed => true;

        /// <inheritdoc />
        public float CurrentHP { get; private set; } = 1f;

        /// <summary>Assigns the rotating outer ring visual transform.</summary>
        public void SetRingVisual(Transform ring) => _ringVisual = ring;

        /// <summary>
        /// Fires the orb along a fixed straight line toward the player's head position at launch time.
        /// </summary>
        public void Launch(
            Vector3 startPos,
            Vector3 targetHeadPos,
            float speed,
            float damage,
            Transform headCamera,
            Action<float, Vector3> onHitPlayer,
            Action<Vector3> onIntercepted,
            Action<EnemyProjectile> releaseCallback)
        {
            _startPos = startPos;
            Vector3 toHead = targetHeadPos - startPos;
            _travelDir = toHead.sqrMagnitude > 0.0001f ? toHead.normalized : Vector3.back;
            _speed = Mathf.Max(0.8f, speed);
            _damage = Mathf.Max(1f, damage);
            _elapsed = 0f;
            _minDistToHead = float.MaxValue;
            CurrentHP = 1f;
            _headCamera = headCamera;
            _onHitPlayer = onHitPlayer;
            _onIntercepted = onIntercepted;
            _releaseCallback = releaseCallback;
            _active = true;

            transform.position = startPos;
            transform.rotation = Quaternion.LookRotation(_travelDir, Vector3.up);
        }

        private void OnDisable()
        {
            _active = false;
        }

        private void Update()
        {
            if (!_active || GameLoopController.IsCombatPaused)
            {
                return;
            }

            float dt = Time.deltaTime;
            _elapsed += dt;
            transform.position += _travelDir * (_speed * dt);

            if (_ringVisual != null)
            {
                _ringVisual.Rotate(0f, 0f, 320f * dt, Space.Self);
            }

            if (_headCamera == null && Camera.main != null)
            {
                _headCamera = Camera.main.transform;
            }

            if (_headCamera != null)
            {
                Vector3 headPos = _headCamera.position;
                float dist = Vector3.Distance(transform.position, headPos);
                if (dist < _minDistToHead)
                {
                    _minDistToHead = dist;
                }

                if (dist <= 0.24f)
                {
                    _active = false;
                    _onHitPlayer?.Invoke(_damage, _startPos);
                    _releaseCallback?.Invoke(this);
                    return;
                }

                float pastHead = Vector3.Dot(transform.position - headPos, _travelDir);
                if (pastHead > 0.65f)
                {
                    if (_minDistToHead < 0.95f)
                    {
                        FloatingCombatTextPool.Instance?.SpawnStatus(
                            transform.position + Vector3.up * 0.08f,
                            "DODGED!",
                            new Color(0.25f, 1f, 0.72f, 1f),
                            0.95f);
                    }
                    _active = false;
                    _releaseCallback?.Invoke(this);
                    return;
                }
            }

            if (_elapsed >= 4.5f)
            {
                _active = false;
                _releaseCallback?.Invoke(this);
            }
        }

        /// <inheritdoc />
        public void Reveal(float duration)
        {
        }

        /// <inheritdoc />
        public void TakeDamage(float damage)
        {
            if (!_active || damage <= 0f)
            {
                return;
            }

            _active = false;
            CurrentHP = 0f;
            _onIntercepted?.Invoke(transform.position);
            _releaseCallback?.Invoke(this);
        }
    }
}
