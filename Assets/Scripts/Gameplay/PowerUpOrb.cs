using System;
using System.Collections;
using EchoesOfReality.Core;
using UnityEngine;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Categories of shootable power-up orbs dropped by defeated anomalies.
    /// </summary>
    public enum PowerUpType
    {
        Cooling = 0,
        Shield = 1,
        Repair = 2
    }

    /// <summary>
    /// Shootable floating bonus orb implementing <see cref="IDamageable"/> and managed by <see cref="PowerUpPoolSpawner"/>.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class PowerUpOrb : MonoBehaviour, IDamageable
    {
        private static readonly int BaseColorShaderId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorShaderId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private float lifetimeSeconds = 12f;
        [SerializeField] private float bobAmplitude = 0.06f;
        [SerializeField] private float bobFrequency = 2.4f;
        [SerializeField] private Renderer orbRenderer;
        [SerializeField] private AudioClip pickupClip;

        private WaitForSeconds _cachedLifetimeWait;
        private Coroutine _lifetimeCoroutine;
        private MaterialPropertyBlock _propBlock;
        private Vector3 _basePosition;
        private PowerUpType _type;
        private Action<PowerUpType> _onPickedUp;
        private Action<PowerUpOrb> _returnToPool;

        /// <inheritdoc />
        public bool IsRevealed => true;

        /// <inheritdoc />
        public float CurrentHP { get; private set; } = 1f;

        private void Awake()
        {
            _cachedLifetimeWait = new WaitForSeconds(lifetimeSeconds);
            _propBlock = new MaterialPropertyBlock();
            if (orbRenderer == null) orbRenderer = GetComponentInChildren<Renderer>();
        }

        private void OnDisable()
        {
            if (_lifetimeCoroutine != null)
            {
                StopCoroutine(_lifetimeCoroutine);
                _lifetimeCoroutine = null;
            }
        }

        private void Update()
        {
            Vector3 pos = _basePosition;
            pos.y += Mathf.Sin(Time.time * bobFrequency) * bobAmplitude;
            transform.position = pos;
            transform.Rotate(0f, 80f * Time.deltaTime, 0f, Space.Self);
        }

        /// <summary>Initializes the orb when retrieved from the pool.</summary>
        public void Initialize(
            Vector3 position,
            PowerUpType type,
            AudioClip clip,
            Action<PowerUpType> onPickedUp,
            Action<PowerUpOrb> returnToPool)
        {
            _basePosition = position;
            transform.position = position;
            _type = type;
            if (clip != null) pickupClip = clip;
            _onPickedUp = onPickedUp;
            _returnToPool = returnToPool;
            CurrentHP = 1f;

            ApplyColorForType(type);

            if (_lifetimeCoroutine != null) StopCoroutine(_lifetimeCoroutine);
            _lifetimeCoroutine = StartCoroutine(LifetimeRoutine());
        }

        /// <inheritdoc />
        public void Reveal(float duration) { }

        /// <inheritdoc />
        public void TakeDamage(float damage)
        {
            if (CurrentHP <= 0f) return;
            CurrentHP = 0f;

            if (_lifetimeCoroutine != null)
            {
                StopCoroutine(_lifetimeCoroutine);
                _lifetimeCoroutine = null;
            }

            if (pickupClip != null) AudioSource.PlayClipAtPoint(pickupClip, transform.position);
            _onPickedUp?.Invoke(_type);
            _returnToPool?.Invoke(this);
        }

        private IEnumerator LifetimeRoutine()
        {
            yield return _cachedLifetimeWait;
            _lifetimeCoroutine = null;
            _returnToPool?.Invoke(this);
        }

        private void ApplyColorForType(PowerUpType type)
        {
            if (orbRenderer == null) return;
            Color c;
            switch (type)
            {
                case PowerUpType.Cooling:
                    c = new Color(0.15f, 0.75f, 1.0f, 1f);
                    break;
                case PowerUpType.Shield:
                    c = new Color(1.0f, 0.85f, 0.15f, 1f);
                    break;
                default:
                    c = new Color(0.15f, 0.95f, 0.45f, 1f);
                    break;
            }

            _propBlock.SetColor(BaseColorShaderId, c);
            _propBlock.SetColor(EmissionColorShaderId, c * 2.4f);
            orbRenderer.SetPropertyBlock(_propBlock);
        }
    }
}
