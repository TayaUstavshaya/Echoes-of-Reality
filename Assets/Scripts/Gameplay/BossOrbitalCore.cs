using System;
using EchoesOfReality.Core;
using UnityEngine;
using UnityEngine.UI;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Orbital shield generator core circling <see cref="WaveBoss"/>. Must be destroyed to drop the boss shield.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class BossOrbitalCore : MonoBehaviour, IDamageable
    {
        [Header("Stats")]
        [SerializeField] private float maxHP = 45f;
        [SerializeField] private float orbitRadius = 0.65f;
        [SerializeField] private float orbitSpeedDeg = 75f;
        [SerializeField] private float orbitHeightOffset = 0.0f;

        [Header("Visuals & Audio")]
        [SerializeField] private Renderer coreRenderer;
        [SerializeField] private Material hiddenMaterial;
        [SerializeField] private Material revealedMaterial;
        [SerializeField] private Image healthFillImage;
        [SerializeField] private Canvas healthBarCanvas;
        [SerializeField] private ParticleSystem destroyParticles;
        [SerializeField] private AudioClip hitClip;
        [SerializeField] private AudioClip destroyClip;

        private WaveBoss _ownerBoss;
        private Transform _cameraTransform;
        private float _orbitAngleDeg;

        /// <inheritdoc />
        public bool IsRevealed => _ownerBoss == null || _ownerBoss.IsRevealed;

        /// <inheritdoc />
        public float CurrentHP { get; private set; }

        private void Awake()
        {
            if (coreRenderer == null) coreRenderer = GetComponentInChildren<Renderer>();
            if (Camera.main != null) _cameraTransform = Camera.main.transform;
        }

        private void Update()
        {
            if (_ownerBoss == null) return;

            _orbitAngleDeg = (_orbitAngleDeg + orbitSpeedDeg * Time.deltaTime) % 360f;
            float rad = _orbitAngleDeg * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(Mathf.Cos(rad) * orbitRadius, orbitHeightOffset, Mathf.Sin(rad) * orbitRadius);
            transform.position = _ownerBoss.transform.position + offset;
            transform.Rotate(0f, 120f * Time.deltaTime, 0f, Space.Self);
        }

        private void LateUpdate()
        {
            if (healthBarCanvas != null && healthBarCanvas.gameObject.activeSelf && _cameraTransform != null)
            {
                healthBarCanvas.transform.rotation = _cameraTransform.rotation;
            }
        }

        /// <summary>
        /// Initializes the orbital core for a boss encounter.
        /// </summary>
        public void Initialize(WaveBoss boss, float startAngleDeg, float coreHP, Transform cameraTransform)
        {
            _ownerBoss = boss;
            _orbitAngleDeg = startAngleDeg;
            _cameraTransform = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
            maxHP = Mathf.Max(1f, coreHP);
            CurrentHP = maxHP;

            gameObject.SetActive(true);
            SyncRevealVisual(boss != null && boss.IsRevealed);
            UpdateHealthBar();
        }

        /// <summary>
        /// Synchronizes core material and health bar visibility with the parent boss reveal state.
        /// </summary>
        public void SyncRevealVisual(bool revealed)
        {
            if (coreRenderer != null)
            {
                coreRenderer.sharedMaterial = revealed ? revealedMaterial : hiddenMaterial;
            }

            if (healthBarCanvas != null)
            {
                healthBarCanvas.gameObject.SetActive(revealed);
            }
        }

        /// <inheritdoc />
        public void Reveal(float duration)
        {
            if (_ownerBoss != null)
            {
                _ownerBoss.Reveal(duration);
            }
        }

        /// <inheritdoc />
        public void TakeDamage(float damage)
        {
            if (!IsRevealed || CurrentHP <= 0f || damage <= 0f) return;

            CurrentHP = Mathf.Max(0f, CurrentHP - damage);
            UpdateHealthBar();

            if (CurrentHP > 0f)
            {
                if (hitClip != null) AudioSource.PlayClipAtPoint(hitClip, transform.position);
                return;
            }

            if (destroyParticles != null)
            {
                destroyParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                destroyParticles.transform.position = transform.position;
                destroyParticles.Play();
            }

            if (destroyClip != null) AudioSource.PlayClipAtPoint(destroyClip, transform.position);

            gameObject.SetActive(false);
            _ownerBoss?.NotifyCoreDestroyed();
        }

        private void UpdateHealthBar()
        {
            if (healthFillImage == null) return;
            float ratio = maxHP > 0f ? Mathf.Clamp01(CurrentHP / maxHP) : 0f;
            healthFillImage.fillAmount = ratio;
        }
    }
}
