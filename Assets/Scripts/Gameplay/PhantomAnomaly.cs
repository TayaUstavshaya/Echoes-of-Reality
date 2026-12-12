using System;
using System.Collections;
using EchoesOfReality.Core;
using UnityEngine;
using UnityEngine.UI;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Behavioral archetypes for spatial anomalies.
    /// </summary>
    public enum AnomalyArchetype
    {
        Phantom = 0,
        Wraith = 1,
        Banshee = 2
    }

    /// <summary>
    /// Floating spectral anomaly implementing IDamageable, world-space health bar, hit flash, and player attack loop.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(AudioSource))]
    public sealed class PhantomAnomaly : MonoBehaviour, IDamageable, IStasisAffectable
    {
        private static readonly int BaseColorShaderId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorShaderId = Shader.PropertyToID("_EmissionColor");

        [Header("Archetype & Stats")]
        [SerializeField] private AnomalyArchetype archetype = AnomalyArchetype.Phantom;
        [SerializeField] private float maxHP = 50f;
        [SerializeField] private float hpMultiplier = 1.0f;
        [SerializeField] private int scoreReward = 100;
        [SerializeField] private int shardReward = 10;

        [Header("Attack")]
        [SerializeField] private float attackIntervalSeconds = 10f;
        [SerializeField] private float firstAttackDelaySeconds = 8f;
        [SerializeField] private float attackDamage = 18f;

        [Header("Motion")]
        [SerializeField] private float driftAmplitude = 0.08f;
        [SerializeField] private float driftFrequency = 1.6f;
        [SerializeField] private float rotationSpeed = 42f;
        [SerializeField] private float weaveRadius = 0.35f;
        [SerializeField] private float stalkSpeed = 0.22f;
        [SerializeField] private float minStalkDistance = 0.95f;

        [Header("Visuals & Health Bar")]
        [SerializeField] private Renderer targetRenderer;
        [SerializeField] private Material hiddenMaterial;
        [SerializeField] private Material revealedMaterial;
        [SerializeField] private Canvas healthBarCanvas;
        [SerializeField] private Image healthFillImage;
        [SerializeField] private ParticleSystem destroyParticles;
        [SerializeField] private AudioSource spatialAudioSource;
        [SerializeField] private AudioClip revealPingClip;
        [SerializeField] private AudioClip hitClip;
        [SerializeField] private AudioClip destroyClip;
        [SerializeField] private AudioClip hiddenAmbientLoopClip;

        private const float DefaultRevealDuration = 5.0f;
        private const float RevealStepSeconds = 0.1f;

        private WaitForSeconds _cachedDefaultRevealWait;
        private WaitForSeconds _cachedRevealStepWait;
        private WaitForSeconds _cachedHitFlashWait;
        private WaitForSeconds _cachedAttackWait;
        private WaitForSeconds _cachedFirstAttackWait;
        private WaitForSeconds _cachedStasisWait;
        private bool _permanentReveal;
        private float _stasisSpeedMultiplier = 1f;
        private float _stasisPhase;
        private Coroutine _stasisCoroutine;
        private Coroutine _revealCoroutine;
        private Coroutine _hitFlashCoroutine;
        private Coroutine _attackCoroutine;
        private MaterialPropertyBlock _propBlock;

        private Transform _cameraTransform;
        private Vector3 _baseLocalPosition;
        private float _driftPhase;
        private Action<PhantomAnomaly> _returnToPoolCallback;
        private Action<int, int> _awardCallback;
        private Action<float, Vector3> _attackPlayerCallback;
        private Action<Vector3, float> _projectileAttackCallback;
        private AudioSource _hiddenHumSource;
        private bool _humPausedByCombat;

        /// <inheritdoc />
        public bool IsRevealed { get; private set; }

        /// <inheritdoc />
        public float CurrentHP { get; private set; }

        public AnomalyArchetype Archetype => archetype;

        private void Awake()
        {
            _cachedDefaultRevealWait = new WaitForSeconds(DefaultRevealDuration);
            _cachedRevealStepWait = new WaitForSeconds(RevealStepSeconds);
            _cachedHitFlashWait = new WaitForSeconds(0.08f);
            _cachedAttackWait = new WaitForSeconds(Mathf.Max(2f, attackIntervalSeconds));
            _cachedFirstAttackWait = new WaitForSeconds(Mathf.Max(0f, firstAttackDelaySeconds));
            _cachedStasisWait = new WaitForSeconds(3.0f);
            _propBlock = new MaterialPropertyBlock();

            if (targetRenderer == null)
            {
                targetRenderer = GetComponentInChildren<Renderer>();
            }

            if (spatialAudioSource == null)
            {
                spatialAudioSource = GetComponent<AudioSource>();
            }

            if (spatialAudioSource != null)
            {
                spatialAudioSource.spatialBlend = 1.0f;
                spatialAudioSource.playOnAwake = false;
            }

            if (Camera.main != null)
            {
                _cameraTransform = Camera.main.transform;
            }
        }

        private void OnDisable()
        {
            StopAllAnomalyCoroutines();
        }

        private void Update()
        {
            bool paused = EchoesOfReality.Core.GameLoopController.IsCombatPaused;
            HiddenAnomalyHumHelper.SyncPause(_hiddenHumSource, IsRevealed, paused, ref _humPausedByCombat);
            if (paused) return;
            _stasisPhase += Time.deltaTime * driftFrequency * _stasisSpeedMultiplier;
            float t = _stasisPhase + _driftPhase;
            float yOffset = Mathf.Sin(t) * driftAmplitude;
            Vector3 pos = _baseLocalPosition;

            if (archetype == AnomalyArchetype.Wraith)
            {
                pos.x += Mathf.Cos(t * 0.85f) * weaveRadius;
                pos.z += Mathf.Sin(t * 1.15f) * weaveRadius;
            }
            else if (archetype == AnomalyArchetype.Banshee && _cameraTransform != null)
            {
                Vector3 toCam = _cameraTransform.position - _baseLocalPosition;
                toCam.y = 0f;
                float dist = toCam.magnitude;
                if (dist > minStalkDistance)
                {
                    float step = stalkSpeed * _stasisSpeedMultiplier * Time.deltaTime * (IsRevealed ? 1.35f : 0.65f);
                    _baseLocalPosition += (toCam / dist) * step;
                    pos = _baseLocalPosition;
                }
            }

            pos.y += yOffset;
            transform.position = pos;
            transform.Rotate(0f, rotationSpeed * _stasisSpeedMultiplier * Time.deltaTime, 0f, Space.Self);
        }

        private void LateUpdate()
        {
            if (healthBarCanvas != null && healthBarCanvas.gameObject.activeSelf && _cameraTransform != null)
            {
                healthBarCanvas.transform.rotation = _cameraTransform.rotation;
            }
        }

        /// <summary>
        /// Initializes the anomaly when retrieved from the object pool.
        /// </summary>
        public void Initialize(
            Vector3 spawnPosition,
            float baseWaveHP,
            Transform cameraTransform,
            Action<int, int> onEliminated,
            Action<float, Vector3> onAttackPlayer,
            Action<PhantomAnomaly> returnToPool)
        {
            _cameraTransform = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
            _baseLocalPosition = spawnPosition;
            _driftPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            transform.position = spawnPosition;

            maxHP = Mathf.Max(1f, baseWaveHP * Mathf.Max(0.25f, hpMultiplier));
            CurrentHP = maxHP;
            _awardCallback = onEliminated;
            _attackPlayerCallback = onAttackPlayer;
            _returnToPoolCallback = returnToPool;

            ClearPropertyBlock();
            SetHiddenState();
            UpdateHealthBarVisual();

            if (_attackCoroutine != null)
            {
                StopCoroutine(_attackCoroutine);
            }
            _attackCoroutine = StartCoroutine(AttackPlayerRoutine());
        }

        /// <summary>Assigns an optional projectile launcher used by Banshees to fire dodgeable energy orbs.</summary>
        public void SetProjectileLauncher(Action<Vector3, float> launcher) => _projectileAttackCallback = launcher;

        /// <inheritdoc />
        public void Reveal(float duration)
        {
            bool wasRevealed = IsRevealed;
            bool permanent = duration <= 0f;

            IsRevealed = true;
            HiddenAnomalyHumHelper.Stop(_hiddenHumSource, ref _humPausedByCombat);
            ApplyMaterial(revealedMaterial);
            UpdateHealthBarVisibility(true);
            UpdateHealthBarVisual();

            if (!wasRevealed && spatialAudioSource != null && revealPingClip != null)
            {
                spatialAudioSource.PlayOneShot(revealPingClip);
            }

            if (permanent)
            {
                _permanentReveal = true;
                if (_revealCoroutine != null)
                {
                    StopCoroutine(_revealCoroutine);
                    _revealCoroutine = null;
                }
                return;
            }

            if (_permanentReveal)
            {
                return;
            }

            float clampedDuration = Mathf.Clamp(duration, 1.0f, 60.0f);
            if (_revealCoroutine != null)
            {
                StopCoroutine(_revealCoroutine);
            }

            _revealCoroutine = StartCoroutine(RevealDurationRoutine(clampedDuration));
        }

        /// <inheritdoc />
        public void TakeDamage(float damage)
        {
            if (!IsRevealed || CurrentHP <= 0f || damage <= 0f)
            {
                return;
            }

            CurrentHP = Mathf.Max(0f, CurrentHP - damage);
            UpdateHealthBarVisual();
            TriggerHitFlash();

            if (CurrentHP > 0f)
            {
                if (spatialAudioSource != null && hitClip != null)
                {
                    spatialAudioSource.PlayOneShot(hitClip);
                }
                return;
            }

            HandleEliminated();
        }

        private IEnumerator RevealDurationRoutine(float duration)
        {
            if (Mathf.Approximately(duration, DefaultRevealDuration))
            {
                yield return _cachedDefaultRevealWait;
            }
            else
            {
                float remaining = duration;
                while (remaining > 0f)
                {
                    yield return _cachedRevealStepWait;
                    remaining -= RevealStepSeconds;
                }
            }

            _revealCoroutine = null;
            SetHiddenState();
        }

        private IEnumerator AttackPlayerRoutine()
        {
            yield return _cachedFirstAttackWait;
            while (CurrentHP > 0f)
            {
                yield return _cachedAttackWait;
                if (CurrentHP > 0f && !EchoesOfReality.Core.GameLoopController.IsCombatPaused)
                {
                    if (_projectileAttackCallback != null)
                    {
                        _projectileAttackCallback.Invoke(transform.position, attackDamage);
                    }
                    else
                    {
                        _attackPlayerCallback?.Invoke(attackDamage, transform.position);
                    }
                }
            }
        }

        private void TriggerHitFlash()
        {
            if (targetRenderer == null) return;
            if (_hitFlashCoroutine != null)
            {
                StopCoroutine(_hitFlashCoroutine);
            }
            _hitFlashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        private IEnumerator HitFlashRoutine()
        {
            _propBlock.SetColor(BaseColorShaderId, Color.white);
            _propBlock.SetColor(EmissionColorShaderId, Color.white * 3.5f);
            targetRenderer.SetPropertyBlock(_propBlock);

            yield return _cachedHitFlashWait;

            ClearPropertyBlock();
            _hitFlashCoroutine = null;
        }

        private void ClearPropertyBlock()
        {
            if (targetRenderer != null)
            {
                targetRenderer.SetPropertyBlock(null);
            }
        }

        private void SetHiddenState()
        {
            IsRevealed = false;
            _permanentReveal = false;
            ApplyMaterial(hiddenMaterial);
            UpdateHealthBarVisibility(false);
            HiddenAnomalyHumHelper.PlayIfHidden(
                transform,
                hiddenAmbientLoopClip,
                EchoesOfReality.Core.GameLoopController.IsCombatPaused,
                ref _hiddenHumSource,
                ref _humPausedByCombat);
        }

        private void ApplyMaterial(Material mat)
        {
            if (targetRenderer != null && mat != null)
            {
                targetRenderer.sharedMaterial = mat;
            }
        }

        private void UpdateHealthBarVisibility(bool visible)
        {
            if (healthBarCanvas != null)
            {
                healthBarCanvas.gameObject.SetActive(visible);
            }
        }

        private void UpdateHealthBarVisual()
        {
            if (healthFillImage == null) return;
            float ratio = maxHP > 0f ? Mathf.Clamp01(CurrentHP / maxHP) : 0f;
            healthFillImage.fillAmount = ratio;
            healthFillImage.color = Color.Lerp(new Color(1f, 0.2f, 0.2f), new Color(0.15f, 0.95f, 0.55f), ratio);
        }

        /// <inheritdoc />
        public void ApplyStasis(float durationSeconds)
        {
            if (CurrentHP <= 0f) return;
            if (_stasisCoroutine != null) StopCoroutine(_stasisCoroutine);
            _stasisCoroutine = StartCoroutine(StasisRoutine());
        }

        private IEnumerator StasisRoutine()
        {
            _stasisSpeedMultiplier = 0.3f;
            if (targetRenderer != null)
            {
                _propBlock.SetColor(BaseColorShaderId, new Color(0.45f, 0.88f, 1.0f, 1.0f));
                _propBlock.SetColor(EmissionColorShaderId, new Color(0.25f, 0.85f, 1.0f, 1.0f) * 2.2f);
                targetRenderer.SetPropertyBlock(_propBlock);
            }

            yield return _cachedStasisWait;

            _stasisSpeedMultiplier = 1f;
            ClearPropertyBlock();
            _stasisCoroutine = null;
        }

        private void StopAllAnomalyCoroutines()
        {
            if (_revealCoroutine != null) { StopCoroutine(_revealCoroutine); _revealCoroutine = null; }
            if (_hitFlashCoroutine != null) { StopCoroutine(_hitFlashCoroutine); _hitFlashCoroutine = null; }
            if (_attackCoroutine != null) { StopCoroutine(_attackCoroutine); _attackCoroutine = null; }
            if (_stasisCoroutine != null) { StopCoroutine(_stasisCoroutine); _stasisCoroutine = null; }
            _stasisSpeedMultiplier = 1f;
            HiddenAnomalyHumHelper.Stop(_hiddenHumSource, ref _humPausedByCombat);
        }

        private void HandleEliminated()
        {
            StopAllAnomalyCoroutines();
            ClearPropertyBlock();
            UpdateHealthBarVisibility(false);

            if (destroyParticles != null)
            {
                destroyParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                destroyParticles.transform.position = transform.position;
                destroyParticles.Play();
            }

            if (destroyClip != null)
            {
                AudioSource.PlayClipAtPoint(destroyClip, transform.position);
            }

            _awardCallback?.Invoke(scoreReward, shardReward);
            _returnToPoolCallback?.Invoke(this);
        }
    }
}
