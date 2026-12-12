using System;
using System.Collections;
using EchoesOfReality.Core;
using UnityEngine;
using UnityEngine.UI;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Wave boss anomaly protected by an energy shield while any of its 3 <see cref="BossOrbitalCore"/>s remain active.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(AudioSource))]
    public sealed class WaveBoss : MonoBehaviour, IDamageable, IStasisAffectable
    {
        [Header("Stats & Rewards")]
        [SerializeField] private float maxHP = 240f;
        [SerializeField] private float coreHP = 45f;
        [SerializeField] private int scoreReward = 500;
        [SerializeField] private int shardReward = 60;
        [SerializeField] private float attackIntervalSeconds = 9f;
        [SerializeField] private float firstAttackDelaySeconds = 10f;
        [SerializeField] private float attackDamage = 30f;

        [Header("Shield & Orbital Cores")]
        [SerializeField] private GameObject shieldVisual;
        [SerializeField] private BossOrbitalCore[] orbitalCores;
        [SerializeField] private AudioClip shieldRicochetClip;
        [SerializeField] private AudioClip shieldDownClip;

        [Header("Motion & Visuals")]
        [SerializeField] private float driftAmplitude = 0.06f;
        [SerializeField] private float driftFrequency = 1.1f;
        [SerializeField] private float rotationSpeed = 22f;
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

        private AudioSource _hiddenHumSource;
        private bool _humPausedByCombat;
        private Action<Vector3, float> _projectileAttackCallback;

        private const float DefaultRevealDuration = 25f;
        private const float RevealStepSeconds = 0.1f;

        private static readonly int BaseColorShaderId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorShaderId = Shader.PropertyToID("_EmissionColor");

        private WaitForSeconds _cachedDefaultRevealWait;
        private WaitForSeconds _cachedRevealStepWait;
        private WaitForSeconds _cachedAttackWait;
        private WaitForSeconds _cachedFirstAttackWait;
        private WaitForSeconds _cachedStasisWait;
        private Coroutine _revealCoroutine;
        private Coroutine _attackCoroutine;
        private Coroutine _stasisCoroutine;
        private MaterialPropertyBlock _propBlock;
        private float _stasisSpeedMultiplier = 1f;
        private float _stasisPhase;

        private Transform _cameraTransform;
        private Vector3 _basePosition;
        private int _aliveCoreCount;
        private bool _permanentReveal;
        private Action<int, int> _awardCallback;
        private Action<float, Vector3> _attackPlayerCallback;
        private Action<WaveBoss> _onDefeatedCallback;

        /// <inheritdoc />
        public bool IsRevealed { get; private set; }

        /// <inheritdoc />
        public float CurrentHP { get; private set; }

        /// <summary>Gets whether the boss energy shield is still active.</summary>
        public bool IsShielded => _aliveCoreCount > 0;

        private void Awake()
        {
            _cachedDefaultRevealWait = new WaitForSeconds(DefaultRevealDuration);
            _cachedRevealStepWait = new WaitForSeconds(RevealStepSeconds);
            _cachedAttackWait = new WaitForSeconds(Mathf.Max(2f, attackIntervalSeconds));
            _cachedFirstAttackWait = new WaitForSeconds(Mathf.Max(0f, firstAttackDelaySeconds));
            _cachedStasisWait = new WaitForSeconds(3.0f);
            _propBlock = new MaterialPropertyBlock();

            if (targetRenderer == null) targetRenderer = GetComponentInChildren<Renderer>();
            if (spatialAudioSource == null) spatialAudioSource = GetComponent<AudioSource>();

            if (spatialAudioSource != null)
            {
                spatialAudioSource.spatialBlend = 1.0f;
                spatialAudioSource.playOnAwake = false;
            }

            if (Camera.main != null) _cameraTransform = Camera.main.transform;
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            _revealCoroutine = null;
            _attackCoroutine = null;
            _stasisCoroutine = null;
            _stasisSpeedMultiplier = 1f;
            HiddenAnomalyHumHelper.Stop(_hiddenHumSource, ref _humPausedByCombat);
            if (targetRenderer != null) targetRenderer.SetPropertyBlock(null);
        }

        private void Update()
        {
            bool paused = EchoesOfReality.Core.GameLoopController.IsCombatPaused;
            HiddenAnomalyHumHelper.SyncPause(_hiddenHumSource, IsRevealed, paused, ref _humPausedByCombat);
            if (paused) return;
            _stasisPhase += Time.deltaTime * driftFrequency * _stasisSpeedMultiplier;
            float yOffset = Mathf.Sin(_stasisPhase) * driftAmplitude;
            Vector3 pos = _basePosition;
            pos.y += yOffset;
            transform.position = pos;
            transform.Rotate(0f, rotationSpeed * _stasisSpeedMultiplier * Time.deltaTime, 0f, Space.Self);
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
            if (targetRenderer != null) targetRenderer.SetPropertyBlock(null);
            _stasisCoroutine = null;
        }

        private void LateUpdate()
        {
            if (healthBarCanvas != null && healthBarCanvas.gameObject.activeSelf && _cameraTransform != null)
            {
                healthBarCanvas.transform.rotation = _cameraTransform.rotation;
            }
        }

        /// <summary>
        /// Initializes the boss and all 3 orbital generator cores.
        /// </summary>
        public void Initialize(
            Vector3 spawnPosition,
            float hpScale,
            Transform cameraTransform,
            Action<int, int> onEliminated,
            Action<float, Vector3> onAttackPlayer,
            Action<WaveBoss> onDefeated)
        {
            _cameraTransform = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
            _basePosition = spawnPosition;
            transform.position = spawnPosition;

            maxHP = Mathf.Max(60f, 220f * hpScale);
            CurrentHP = maxHP;
            _awardCallback = onEliminated;
            _attackPlayerCallback = onAttackPlayer;
            _onDefeatedCallback = onDefeated;

            SetHiddenState();
            UpdateHealthBarVisual();

            _aliveCoreCount = orbitalCores != null ? orbitalCores.Length : 0;
            if (orbitalCores != null)
            {
                float step = 360f / Mathf.Max(1, orbitalCores.Length);
                for (int i = 0; i < orbitalCores.Length; i++)
                {
                    if (orbitalCores[i] != null)
                    {
                        orbitalCores[i].Initialize(this, i * step, coreHP * hpScale, _cameraTransform);
                    }
                }
            }

            if (shieldVisual != null) shieldVisual.SetActive(_aliveCoreCount > 0);

            if (_attackCoroutine != null) StopCoroutine(_attackCoroutine);
            _attackCoroutine = StartCoroutine(AttackRoutine());
        }

        /// <summary>
        /// Called by an orbital core when destroyed; drops the shield once all cores are down.
        /// </summary>
        public void NotifyCoreDestroyed()
        {
            _aliveCoreCount = Mathf.Max(0, _aliveCoreCount - 1);
            if (_aliveCoreCount == 0)
            {
                if (shieldVisual != null) shieldVisual.SetActive(false);
                if (spatialAudioSource != null && shieldDownClip != null)
                {
                    spatialAudioSource.PlayOneShot(shieldDownClip);
                }
            }
        }

        /// <summary>Assigns an optional projectile launcher used to fire dodgeable energy orbs toward the player.</summary>
        public void SetProjectileLauncher(Action<Vector3, float> launcher) => _projectileAttackCallback = launcher;

        /// <inheritdoc />
        public void Reveal(float duration)
        {
            bool wasRevealed = IsRevealed;
            bool permanent = duration <= 0f;

            IsRevealed = true;
            HiddenAnomalyHumHelper.Stop(_hiddenHumSource, ref _humPausedByCombat);
            if (targetRenderer != null && revealedMaterial != null) targetRenderer.sharedMaterial = revealedMaterial;
            if (healthBarCanvas != null) healthBarCanvas.gameObject.SetActive(true);
            SyncCoresReveal(true);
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

            if (_permanentReveal) return;

            if (_revealCoroutine != null) StopCoroutine(_revealCoroutine);
            _revealCoroutine = StartCoroutine(RevealRoutine(Mathf.Clamp(duration, 1f, 60f)));
        }

        /// <inheritdoc />
        public void TakeDamage(float damage)
        {
            if (!IsRevealed || CurrentHP <= 0f || damage <= 0f) return;

            // Boss hull is invulnerable while any orbital generator core is still alive.
            if (_aliveCoreCount > 0)
            {
                if (spatialAudioSource != null && shieldRicochetClip != null)
                {
                    spatialAudioSource.PlayOneShot(shieldRicochetClip);
                }
                return;
            }

            CurrentHP = Mathf.Max(0f, CurrentHP - damage);
            UpdateHealthBarVisual();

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

        private void SyncCoresReveal(bool revealed)
        {
            if (orbitalCores == null) return;
            for (int i = 0; i < orbitalCores.Length; i++)
            {
                if (orbitalCores[i] != null && orbitalCores[i].gameObject.activeSelf)
                {
                    orbitalCores[i].SyncRevealVisual(revealed);
                }
            }
        }

        private IEnumerator RevealRoutine(float duration)
        {
            if (Mathf.Approximately(duration, DefaultRevealDuration))
            {
                yield return _cachedDefaultRevealWait;
            }
            else
            {
                float rem = duration;
                while (rem > 0f)
                {
                    yield return _cachedRevealStepWait;
                    rem -= RevealStepSeconds;
                }
            }

            _revealCoroutine = null;
            SetHiddenState();
        }

        private IEnumerator AttackRoutine()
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

        private void SetHiddenState()
        {
            IsRevealed = false;
            _permanentReveal = false;
            if (targetRenderer != null && hiddenMaterial != null) targetRenderer.sharedMaterial = hiddenMaterial;
            if (healthBarCanvas != null) healthBarCanvas.gameObject.SetActive(false);
            SyncCoresReveal(false);
            HiddenAnomalyHumHelper.PlayIfHidden(
                transform,
                hiddenAmbientLoopClip,
                EchoesOfReality.Core.GameLoopController.IsCombatPaused,
                ref _hiddenHumSource,
                ref _humPausedByCombat);
        }

        private void UpdateHealthBarVisual()
        {
            if (healthFillImage == null) return;
            float ratio = maxHP > 0f ? Mathf.Clamp01(CurrentHP / maxHP) : 0f;
            healthFillImage.fillAmount = ratio;
            healthFillImage.color = Color.Lerp(new Color(1f, 0.2f, 0.2f), new Color(1f, 0.7f, 0.15f), ratio);
        }

        private void HandleEliminated()
        {
            StopAllCoroutines();
            _revealCoroutine = null;
            _attackCoroutine = null;
            HiddenAnomalyHumHelper.Stop(_hiddenHumSource, ref _humPausedByCombat);

            if (healthBarCanvas != null) healthBarCanvas.gameObject.SetActive(false);
            if (shieldVisual != null) shieldVisual.SetActive(false);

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
            _onDefeatedCallback?.Invoke(this);
        }
    }
}
