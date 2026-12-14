using System.Collections;
using EchoesOfReality.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Grabbable 3D upgrade crystal module that hovers near the Upgrade Synthesis Reactor.
    /// Dropping it into the reactor (or touching the active blaster) purchases the upgrade and respawns the next tier.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable))]
    public sealed class UpgradeCrystalModule : MonoBehaviour
    {
        [Header("Upgrade Configuration")]
        [SerializeField] private UpgradeType upgradeType = UpgradeType.Damage;
        [SerializeField] private GameLoopController gameLoopController;
        [SerializeField] private Renderer crystalRenderer;
        [SerializeField] private Collider crystalCollider;
        [SerializeField] private TMP_Text labelText;
        [SerializeField] private Transform labelBillboardRoot;
        [SerializeField] private Transform reactorTarget;
        [SerializeField] private UpgradeReactorBowl reactorBowl;

        [Header("Upgrade Card UI")]
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private Button buyButton;
        [SerializeField] private TMP_Text buyButtonLabel;

        [Header("Visuals & Audio")]
        [SerializeField] private Color activeColor = new Color(1f, 0.25f, 0.25f, 1f);
        [SerializeField] private Color unaffordableColor = new Color(0.28f, 0.14f, 0.14f, 0.65f);
        [SerializeField] private float bobAmplitude = 0.025f;
        [SerializeField] private float rotationSpeed = 42f;
        [SerializeField] private float returnDuration = 0.35f;

        private UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable _grabInteractable;
        private Rigidbody _rigidbody;
        private MaterialPropertyBlock _propBlock;
        private Vector3 _restLocalPosition;
        private Quaternion _restLocalRotation;
        private Vector3 _restLocalScale;
        private bool _isGrabbed;
        private bool _isConsumed;
        private Coroutine _routine;
        private WaitForSeconds _respawnWait;
        private Transform _cameraTransform;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _rigidbody.isKinematic = true;
            _rigidbody.useGravity = false;

            _grabInteractable = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            _grabInteractable.throwOnDetach = false;

            _propBlock = new MaterialPropertyBlock();
            _respawnWait = new WaitForSeconds(1.0f);

            _restLocalPosition = transform.localPosition;
            _restLocalRotation = transform.localRotation;
            _restLocalScale = transform.localScale;

            if (Camera.main != null)
            {
                _cameraTransform = Camera.main.transform;
            }

            CleanupDuplicateDescriptionLabels();

            if (descriptionText != null)
            {
                descriptionText.fontSize = 13f;
                descriptionText.textWrappingMode = TextWrappingModes.Normal;
            }
        }

        private void CleanupDuplicateDescriptionLabels()
        {
            if (labelBillboardRoot == null) return;
            for (int i = labelBillboardRoot.childCount - 1; i >= 0; i--)
            {
                Transform child = labelBillboardRoot.GetChild(i);
                if (child.name == "DescriptionLabel" &&
                    descriptionText != null &&
                    child.GetComponent<TMP_Text>() != descriptionText)
                {
                    Destroy(child.gameObject);
                }
            }
        }

        private void OnEnable()
        {
            if (_grabInteractable != null)
            {
                _grabInteractable.selectEntered.AddListener(OnSelectEntered);
                _grabInteractable.selectExited.AddListener(OnSelectExited);
                _grabInteractable.activated.AddListener(OnActivated);
            }

            if (gameLoopController != null)
            {
                gameLoopController.OnShardsChanged += HandleRefresh;
                gameLoopController.OnUpgradesChanged += RefreshVisuals;
            }

            if (buyButton != null)
            {
                buyButton.onClick.AddListener(OnBuyButtonClicked);
            }

            GameLocalization.OnLanguageChanged += HandleLanguageChanged;
            RefreshVisuals();
        }

        private void OnDisable()
        {
            GameLocalization.OnLanguageChanged -= HandleLanguageChanged;

            if (_grabInteractable != null)
            {
                _grabInteractable.selectEntered.RemoveListener(OnSelectEntered);
                _grabInteractable.selectExited.RemoveListener(OnSelectExited);
                _grabInteractable.activated.RemoveListener(OnActivated);
            }

            if (gameLoopController != null)
            {
                gameLoopController.OnShardsChanged -= HandleRefresh;
                gameLoopController.OnUpgradesChanged -= RefreshVisuals;
            }

            if (buyButton != null)
            {
                buyButton.onClick.RemoveListener(OnBuyButtonClicked);
            }

            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }
        }

        private void Update()
        {
            if (!_isGrabbed && !_isConsumed && _routine == null)
            {
                float bob = Mathf.Sin(Time.time * 2.1f + (int)upgradeType) * bobAmplitude;
                transform.localPosition = new Vector3(_restLocalPosition.x, _restLocalPosition.y + bob, _restLocalPosition.z);
                transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.Self);
            }

            Transform billboard = labelBillboardRoot != null
                ? labelBillboardRoot
                : (labelText != null ? labelText.transform : null);

            if (billboard != null)
            {
                if (_cameraTransform == null && Camera.main != null) _cameraTransform = Camera.main.transform;
                if (_cameraTransform != null)
                {
                    Vector3 dir = billboard.position - _cameraTransform.position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.0001f)
                    {
                        billboard.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    }
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!_isGrabbed || _isConsumed) return;

            if (other.GetComponentInParent<BlasterController>() != null)
            {
                TryConsumeWithReactorFeedback();
            }
        }

        /// <summary>
        /// Attempts to purchase the upgrade and plays reactor visual/audio feedback.
        /// </summary>
        public bool TryConsumeWithReactorFeedback()
        {
            bool ok = TryConsumeIntoReactor();
            if (reactorBowl != null)
            {
                reactorBowl.PlayFeedback(ok);
            }
            return ok;
        }

        /// <summary>
        /// Attempts to purchase the upgrade when placed into the reactor bowl or touched to the blaster.
        /// </summary>
        public bool TryConsumeIntoReactor()
        {
            if (_isConsumed || gameLoopController == null)
            {
                return false;
            }

            if (!gameLoopController.CanAffordUpgrade(upgradeType))
            {
                return false;
            }

            if (!gameLoopController.BuyUpgrade(upgradeType))
            {
                return false;
            }

            _isConsumed = true;
            _isGrabbed = false;

            if (_grabInteractable != null && _grabInteractable.isSelected && _grabInteractable.interactionManager != null)
            {
                _grabInteractable.interactionManager.CancelInteractableSelection((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)_grabInteractable);
            }

            if (_routine != null)
            {
                StopCoroutine(_routine);
            }

            _routine = StartCoroutine(RespawnCrystalRoutine());
            return true;
        }

        /// <summary>
        /// Updates crystal glow color (bright vs dim) and floating label text.
        /// </summary>
        public void RefreshVisuals()
        {
            bool canAfford = gameLoopController != null && gameLoopController.CanAffordUpgrade(upgradeType);
            int level = gameLoopController != null ? gameLoopController.GetUpgradeLevel(upgradeType) : 0;
            int maxLevel = gameLoopController != null ? gameLoopController.Progression.maxUpgradeLevel : 4;
            bool maxed = level >= maxLevel;

            if (crystalRenderer != null)
            {
                if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
                Color c = (canAfford && !maxed) ? activeColor : unaffordableColor;
                crystalRenderer.GetPropertyBlock(_propBlock);
                _propBlock.SetColor(BaseColorId, c);
                _propBlock.SetColor(EmissionColorId, (canAfford && !maxed) ? c * 2.2f : c * 0.25f);
                crystalRenderer.SetPropertyBlock(_propBlock);
            }

            string title = GameLocalization.GetUpgradeName(upgradeType);

            int cost = gameLoopController != null ? gameLoopController.GetUpgradeCost(upgradeType) : 20;

            if (labelText != null)
            {
                if (buyButton != null)
                {
                    labelText.text = title;
                }
                else
                {
                    labelText.text = maxed
                        ? $"{title}\n[MAX]"
                        : (GameLocalization.IsRussian ? $"{title}\n{cost} ОСК." : $"{title}\n{cost} SHARDS");
                }

                labelText.color = (canAfford && !maxed) ? Color.white : new Color(0.95f, 0.45f, 0.45f);
            }

            if (levelText != null)
            {
                levelText.text = GameLocalization.IsRussian ? $"УР. {level}/{maxLevel}" : $"LVL {level}/{maxLevel}";
            }

            if (descriptionText != null)
            {
                descriptionText.text = BuildDescriptionText(level, maxed);
            }

            if (buyButton != null)
            {
                buyButton.interactable = canAfford && !maxed;
            }

            if (buyButtonLabel != null)
            {
                buyButtonLabel.text = maxed
                    ? GameLocalization.T("MAX", "МАКС")
                    : (GameLocalization.IsRussian ? $"КУПИТЬ ({cost})" : $"BUY ({cost})");
            }
        }

        private void HandleLanguageChanged(GameLanguage _) => RefreshVisuals();

        private string BuildDescriptionText(int level, bool maxed)
        {
            WaveProgressionCalculator prog = gameLoopController != null ? gameLoopController.Progression : null;
            int curHp = Mathf.RoundToInt(
                gameLoopController != null ? gameLoopController.MaxPlayerHP : GameSessionLogic.DefaultMaxPlayerHP);
            return GameLocalization.GetUpgradeDescription(upgradeType, level, maxed, prog, curHp);
        }

        private void OnBuyButtonClicked()
        {
            if (!_isConsumed)
            {
                TryConsumeWithReactorFeedback();
            }
        }

        private void HandleRefresh(int _) => RefreshVisuals();

        private void OnActivated(ActivateEventArgs _)
        {
            if (!_isConsumed)
            {
                TryConsumeWithReactorFeedback();
            }
        }

        private void OnSelectEntered(SelectEnterEventArgs _)
        {
            _isGrabbed = true;
            if (_routine != null && !_isConsumed)
            {
                StopCoroutine(_routine);
                _routine = null;
            }
        }

        private void OnSelectExited(SelectExitEventArgs _)
        {
            _isGrabbed = false;
            if (!_isConsumed && reactorTarget != null &&
                Vector3.Distance(transform.position, reactorTarget.position) <= 0.35f)
            {
                if (TryConsumeWithReactorFeedback())
                {
                    return;
                }
            }

            if (!_isConsumed)
            {
                if (_routine != null) StopCoroutine(_routine);
                _routine = StartCoroutine(ReturnToRestRoutine());
            }
        }

        private IEnumerator ReturnToRestRoutine()
        {
            Vector3 startPos = transform.localPosition;
            Quaternion startRot = transform.localRotation;
            float elapsed = 0f;
            float duration = Mathf.Max(0.05f, returnDuration);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                transform.localPosition = Vector3.Lerp(startPos, _restLocalPosition, t);
                transform.localRotation = Quaternion.Slerp(startRot, _restLocalRotation, t);
                yield return null;
            }

            transform.localPosition = _restLocalPosition;
            transform.localRotation = _restLocalRotation;
            _routine = null;
        }

        private IEnumerator RespawnCrystalRoutine()
        {
            if (crystalRenderer != null) crystalRenderer.enabled = false;
            if (crystalCollider != null) crystalCollider.enabled = false;
            if (labelBillboardRoot != null) labelBillboardRoot.gameObject.SetActive(false);
            else if (labelText != null) labelText.enabled = false;

            yield return _respawnWait;

            transform.localPosition = _restLocalPosition;
            transform.localRotation = _restLocalRotation;
            transform.localScale = Vector3.zero;

            if (crystalRenderer != null) crystalRenderer.enabled = true;
            if (crystalCollider != null) crystalCollider.enabled = true;
            if (labelBillboardRoot != null) labelBillboardRoot.gameObject.SetActive(true);
            else if (labelText != null) labelText.enabled = true;

            RefreshVisuals();

            float elapsed = 0f;
            const float popDuration = 0.25f;
            while (elapsed < popDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / popDuration);
                transform.localScale = _restLocalScale * t;
                yield return null;
            }

            transform.localScale = _restLocalScale;
            _isConsumed = false;
            _routine = null;
        }
    }
}
