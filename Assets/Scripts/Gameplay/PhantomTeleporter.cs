using System;
using System.Collections;
using EchoesOfReality.Core;
using UnityEngine;
using UnityEngine.UI;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Spectral teleporter anomaly: on non-lethal damage while revealed, blinks out and teleports behind or to
    /// the side of the player with a 3D spatial audio cue.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(AudioSource))]
    public sealed class PhantomTeleporter : MonoBehaviour, IDamageable, IStasisAffectable
    {
        private static readonly int BaseColorShaderId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorShaderId = Shader.PropertyToID("_EmissionColor");

        [Header("Stats & Rewards")]
        [SerializeField] private float maxHP = 60f;
        [SerializeField] private int scoreReward = 180;
        [SerializeField] private int shardReward = 20;
        [SerializeField] private float attackIntervalSeconds = 10f;
        [SerializeField] private float firstAttackDelaySeconds = 9f;
        [SerializeField] private float attackDamage = 20f;

        [Header("Teleport Bounds")]
        [SerializeField] private Vector2 teleportRadiusRange = new Vector2(1.5f, 2.3f);
        [SerializeField] private Vector2 heightBoundsFromFloor = new Vector2(1.0f, 2.1f);
        [SerializeField] private float blinkDurationSeconds = 0.14f;

        [Header("Motion & Visuals")]
        [SerializeField] private float driftAmplitude = 0.07f;
        [SerializeField] private float driftFrequency = 2.0f;
        [SerializeField] private float rotationSpeed = 65f;
        [SerializeField] private Renderer targetRenderer;
        [SerializeField] private Material hiddenMaterial;
        [SerializeField] private Material revealedMaterial;
        [SerializeField] private Canvas healthBarCanvas;
        [SerializeField] private Image healthFillImage;
        [SerializeField] private ParticleSystem teleportParticles;
        [SerializeField] private ParticleSystem destroyParticles;
        [SerializeField] private AudioSource spatialAudioSource;
        [SerializeField] private AudioClip revealPingClip;
        [SerializeField] private AudioClip teleportPulseClip;
        [SerializeField] private AudioClip destroyClip;
        [SerializeField] private AudioClip hiddenAmbientLoopClip;

        private AudioSource _hiddenHumSource;
        private bool _humPausedByCombat;

        private const float DefaultRevealDuration = 25f;
        private const float RevealStepSeconds = 0.1f;

        private WaitForSeconds _cachedDefaultRevealWait;
        private WaitForSeconds _cachedRevealStepWait;
        private WaitForSeconds _cachedBlinkWait;
        private WaitForSeconds _cachedAttackWait;
        private WaitForSeconds _cachedFirstAttackWait;
        private WaitForSeconds _cachedStasisWait;
        private Coroutine _revealCoroutine;
        private Coroutine _blinkCoroutine;
        private Coroutine _attackCoroutine;
        private Coroutine _stasisCoroutine;
        private MaterialPropertyBlock _propBlock;

        private Collider _collider;
        private Transform _cameraTransform;
        private Func<float> _floorYProvider;
        private Vector3 _basePosition;
        private float _driftPhase;
        private float _stasisPhase;
        private float _stasisSpeedMultiplier = 1f;
        private bool _isStasisLocked;
        private bool _permanentReveal;
        private Action<int, int> _awardCallback;
        private Action<float, Vector3> _attackPlayerCallback;
        private Action<PhantomTeleporter> _returnToPoolCallback;

        /// <inheritdoc />
        public bool IsRevealed { get; private set; }

        /// <inheritdoc />
        public float CurrentHP { get; private set; }

        private void Awake()
        {
            _cachedDefaultRevealWait = new WaitForSeconds(DefaultRevealDuration);
            _cachedRevealStepWait = new WaitForSeconds(RevealStepSeconds);
            _cachedBlinkWait = new WaitForSeconds(blinkDurationSeconds);
            _cachedAttackWait = new WaitForSeconds(Mathf.Max(2f, attackIntervalSeconds));
            _cachedFirstAttackWait = new WaitForSeconds(Mathf.Max(0f, firstAttackDelaySeconds));
            _cachedStasisWait = new WaitForSeconds(3.0f);
            _propBlock = new MaterialPropertyBlock();

            _collider = GetComponent<Collider>();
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
            _blinkCoroutine = null;
            _attackCoroutine = null;
            _stasisCoroutine = null;
            _stasisSpeedMultiplier = 1f;
            _isStasisLocked = false;
            HiddenAnomalyHumHelper.Stop(_hiddenHumSource, ref _humPausedByCombat);
            if (targetRenderer != null) targetRenderer.SetPropertyBlock(null);
        }

        private void Update()
        {
            bool paused = EchoesOfReality.Core.GameLoopController.IsCombatPaused;
            HiddenAnomalyHumHelper.SyncPause(_hiddenHumSource, IsRevealed, paused, ref _humPausedByCombat);
            if (paused) return;
            _stasisPhase += Time.deltaTime * driftFrequency * _stasisSpeedMultiplier;
            float yOffset = Mathf.Sin(_stasisPhase + _driftPhase) * driftAmplitude;
            Vector3 pos = _basePosition;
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
        /// Initializes the teleporter anomaly when retrieved from the object pool.
        /// </summary>
        public void Initialize(
            Vector3 spawnPosition,
            float hp,
            Transform cameraTransform,
            Func<float> floorYProvider,
            Action<int, int> onEliminated,
            Action<float, Vector3> onAttackPlayer,
            Action<PhantomTeleporter> returnToPool)
        {
            _cameraTransform = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
            _floorYProvider = floorYProvider;
            _basePosition = spawnPosition;
            _driftPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            transform.position = spawnPosition;

            maxHP = Mathf.Max(1f, hp);
            CurrentHP = maxHP;
            _awardCallback = onEliminated;
            _attackPlayerCallback = onAttackPlayer;
            _returnToPoolCallback = returnToPool;

            if (targetRenderer != null) targetRenderer.enabled = true;
            if (_collider != null) _collider.enabled = true;

            SetHiddenState();
            UpdateHealthBarVisual();

            if (_attackCoroutine != null) StopCoroutine(_attackCoroutine);
            _attackCoroutine = StartCoroutine(AttackRoutine());
        }

        /// <inheritdoc />
        public void Reveal(float duration)
        {
            bool wasRevealed = IsRevealed;
            bool permanent = duration <= 0f;

            IsRevealed = true;
            HiddenAnomalyHumHelper.Stop(_hiddenHumSource, ref _humPausedByCombat);
            if (targetRenderer != null && revealedMaterial != null) targetRenderer.sharedMaterial = revealedMaterial;
            if (healthBarCanvas != null) healthBarCanvas.gameObject.SetActive(true);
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

            CurrentHP = Mathf.Max(0f, CurrentHP - damage);
            UpdateHealthBarVisual();

            if (CurrentHP > 0f)
            {
                if (!_isStasisLocked)
                {
                    if (_blinkCoroutine != null) StopCoroutine(_blinkCoroutine);
                    _blinkCoroutine = StartCoroutine(TeleportBlinkRoutine());
                }
                return;
            }

            HandleEliminated();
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
            _isStasisLocked = true;
            if (targetRenderer != null)
            {
                _propBlock.SetColor(BaseColorShaderId, new Color(0.45f, 0.88f, 1.0f, 1.0f));
                _propBlock.SetColor(EmissionColorShaderId, new Color(0.25f, 0.85f, 1.0f, 1.0f) * 2.2f);
                targetRenderer.SetPropertyBlock(_propBlock);
            }

            yield return _cachedStasisWait;

            _stasisSpeedMultiplier = 1f;
            _isStasisLocked = false;
            if (targetRenderer != null) targetRenderer.SetPropertyBlock(null);
            _stasisCoroutine = null;
        }

        private IEnumerator TeleportBlinkRoutine()
        {
            if (teleportParticles != null)
            {
                teleportParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                teleportParticles.transform.position = transform.position;
                teleportParticles.Play();
            }

            if (targetRenderer != null) targetRenderer.enabled = false;
            if (_collider != null) _collider.enabled = false;

            yield return _cachedBlinkWait;

            _basePosition = ComputeBehindOrSidePosition();
            transform.position = _basePosition;

            if (targetRenderer != null) targetRenderer.enabled = true;
            if (_collider != null) _collider.enabled = true;

            if (teleportParticles != null)
            {
                teleportParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                teleportParticles.transform.position = transform.position;
                teleportParticles.Play();
            }

            if (spatialAudioSource != null && teleportPulseClip != null)
            {
                spatialAudioSource.PlayOneShot(teleportPulseClip);
            }

            _blinkCoroutine = null;
        }

        private Vector3 ComputeBehindOrSidePosition()
        {
            Vector3 camPos = _cameraTransform != null ? _cameraTransform.position : Vector3.zero;
            Vector3 flatFwd = _cameraTransform != null ? _cameraTransform.forward : Vector3.forward;
            flatFwd.y = 0f;
            if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;
            flatFwd.Normalize();

            // 105..255 degrees from forward => reliably behind or to the sides of the player.
            float angleDeg = UnityEngine.Random.Range(105f, 255f);
            Vector3 dir = Quaternion.AngleAxis(angleDeg, Vector3.up) * flatFwd;
            float radius = UnityEngine.Random.Range(teleportRadiusRange.x, teleportRadiusRange.y);

            float floorY = _floorYProvider != null ? _floorYProvider() : 0f;
            float minY = floorY + heightBoundsFromFloor.x;
            float maxY = floorY + heightBoundsFromFloor.y;
            float y = Mathf.Clamp(camPos.y + UnityEngine.Random.Range(-0.25f, 0.30f), minY, maxY);

            return new Vector3(camPos.x + dir.x * radius, y, camPos.z + dir.z * radius);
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
                    _attackPlayerCallback?.Invoke(attackDamage, transform.position);
                }
            }
        }

        private void SetHiddenState()
        {
            IsRevealed = false;
            _permanentReveal = false;
            if (targetRenderer != null && hiddenMaterial != null) targetRenderer.sharedMaterial = hiddenMaterial;
            if (healthBarCanvas != null) healthBarCanvas.gameObject.SetActive(false);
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
            healthFillImage.color = Color.Lerp(new Color(1f, 0.2f, 0.2f), new Color(0.15f, 0.9f, 1f), ratio);
        }

        private void HandleEliminated()
        {
            StopAllCoroutines();
            _revealCoroutine = null;
            _blinkCoroutine = null;
            _attackCoroutine = null;
            HiddenAnomalyHumHelper.Stop(_hiddenHumSource, ref _humPausedByCombat);

            if (healthBarCanvas != null) healthBarCanvas.gameObject.SetActive(false);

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
