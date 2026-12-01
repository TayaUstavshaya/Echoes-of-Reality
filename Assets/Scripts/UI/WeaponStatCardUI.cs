using EchoesOfReality.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EchoesOfReality.UI
{
    /// <summary>
    /// World Space holographic stat card above each weapon pedestal.
    /// Automatically faces the player's camera and highlights on hover or weapon grab.
    /// </summary>
    public sealed class WeaponStatCardUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private WeaponType weaponType;
        [SerializeField] private GameLoopController gameLoopController;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Image backgroundImage;

        [Header("Text Elements")]
        [SerializeField] private TMP_Text weaponNameText;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private TMP_Text statusText;

        [Header("Stat Fill Bars")]
        [SerializeField] private Image damageFillBar;
        [SerializeField] private Image fireRateFillBar;
        [SerializeField] private Image coolingEffectFillBar;
        [SerializeField] private TMP_Text coolingEffectLabel;

        [Header("Action Button")]
        [SerializeField] private Button actionButton;
        [SerializeField] private TMP_Text actionButtonLabel;

        [Header("Highlight Settings")]
        [SerializeField] private float idleAlpha = 0.78f;
        [SerializeField] private float activeAlpha = 1.0f;
        [SerializeField] private float fadeSpeed = 8f;

        private Transform _cameraTransform;
        private float _targetAlpha;
        private bool _isHighlighted;

        private void Awake()
        {
            if (Camera.main != null)
            {
                _cameraTransform = Camera.main.transform;
            }

            _targetAlpha = idleAlpha;
            if (canvasGroup != null)
            {
                canvasGroup.alpha = idleAlpha;
            }
        }

        private void OnEnable()
        {
            if (gameLoopController != null)
            {
                gameLoopController.OnWeaponsChanged += RefreshCard;
                gameLoopController.OnUpgradesChanged += RefreshCard;
                gameLoopController.OnShardsChanged += HandleShardsChanged;
                gameLoopController.OnStateChanged += HandleStateChanged;
            }

            if (actionButton != null)
            {
                actionButton.onClick.AddListener(OnActionButtonClicked);
            }

            RefreshCard();
        }

        private void OnDisable()
        {
            if (gameLoopController != null)
            {
                gameLoopController.OnWeaponsChanged -= RefreshCard;
                gameLoopController.OnUpgradesChanged -= RefreshCard;
                gameLoopController.OnShardsChanged -= HandleShardsChanged;
                gameLoopController.OnStateChanged -= HandleStateChanged;
            }

            if (actionButton != null)
            {
                actionButton.onClick.RemoveListener(OnActionButtonClicked);
            }
        }

        private void LateUpdate()
        {
            if (_cameraTransform == null)
            {
                if (Camera.main != null) _cameraTransform = Camera.main.transform;
                else return;
            }

            Vector3 dir = transform.position - _cameraTransform.position;
            if (dir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }

            if (canvasGroup != null && !Mathf.Approximately(canvasGroup.alpha, _targetAlpha))
            {
                canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, _targetAlpha, fadeSpeed * Time.deltaTime);
            }
        }

        /// <summary>
        /// Configures the card for a specific weapon and game loop controller.
        /// </summary>
        public void Initialize(WeaponType type, GameLoopController loop)
        {
            weaponType = type;
            gameLoopController = loop;
            RefreshCard();
        }

        /// <summary>
        /// Highlights or unhighlights the holographic stat card on hover or grab.
        /// </summary>
        public void SetHighlighted(bool highlighted)
        {
            _isHighlighted = highlighted;
            _targetAlpha = highlighted ? activeAlpha : idleAlpha;

            if (backgroundImage != null)
            {
                WeaponDefinition def = WeaponCatalog.Get(weaponType);
                Color c = highlighted
                    ? Color.Lerp(new Color(0.04f, 0.12f, 0.2f, 0.88f), def.BeamColor, 0.18f)
                    : new Color(0.03f, 0.08f, 0.14f, 0.72f);
                c.a = highlighted ? 0.88f : 0.72f;
                backgroundImage.color = c;
            }
        }

        /// <summary>
        /// Updates all labels, level badge, stat fill bars, and purchase status from <see cref="WeaponCatalog"/>.
        /// </summary>
        public void RefreshCard()
        {
            WeaponDefinition def = WeaponCatalog.Get(weaponType);

            int dmgLevel = gameLoopController != null ? gameLoopController.GetUpgradeLevel(UpgradeType.Damage) : 0;
            int cdLevel = gameLoopController != null ? gameLoopController.GetUpgradeLevel(UpgradeType.Cooldown) : 0;
            int displayLevel = Mathf.Clamp(1 + dmgLevel, 1, 5);

            if (weaponNameText != null)
            {
                weaponNameText.text = def.DisplayName;
                weaponNameText.color = def.BeamColor;
            }

            if (levelText != null)
            {
                levelText.SetText("LVL {0}", displayLevel);
            }

            float dmgMult = 1f + dmgLevel * 0.18f;
            float effectiveDmg = weaponType == WeaponType.PlasmaShotgun
                ? def.BaseDamage * 6f * dmgMult
                : def.BaseDamage * dmgMult;
            if (damageFillBar != null)
            {
                damageFillBar.fillAmount = Mathf.Clamp01(effectiveDmg / 95f);
            }

            float effectiveCooldown = Mathf.Max(0.05f, def.BaseCooldown * (1f - cdLevel * 0.08f));
            if (fireRateFillBar != null)
            {
                // Normalize fire rate: 0.10s -> 1.0, 0.55s -> ~0.2
                fireRateFillBar.fillAmount = Mathf.Clamp01(0.11f / effectiveCooldown);
            }

            if (coolingEffectFillBar != null)
            {
                if (weaponType == WeaponType.StasisBeam)
                {
                    coolingEffectFillBar.fillAmount = 0.90f; // 3.0s stasis slow effect
                    if (coolingEffectLabel != null) coolingEffectLabel.text = "Effect: 3.0s Stasis";
                }
                else
                {
                    coolingEffectFillBar.fillAmount = Mathf.Clamp01(1f - (def.HeatPerShot / 40f));
                    if (coolingEffectLabel != null) coolingEffectLabel.text = "Cooling";
                }
            }

            bool owned = gameLoopController != null && gameLoopController.IsWeaponUnlocked(weaponType);
            bool equipped = owned && gameLoopController != null && gameLoopController.EquippedWeapon == weaponType;

            if (statusText != null)
            {
                if (owned)
                {
                    statusText.text = equipped ? "EQUIPPED" : "OWNED";
                    statusText.color = new Color(0.25f, 1f, 0.55f);
                }
                else
                {
                    statusText.text = $"COST: {def.ShardCost} SHARDS";
                    statusText.color = new Color(1f, 0.82f, 0.25f);
                }
            }

            if (actionButton != null)
            {
                bool canBuy = gameLoopController != null &&
                              gameLoopController.EnergyShards >= def.ShardCost &&
                              gameLoopController.CurrentState == GameState.ShopPhase;
                actionButton.interactable = owned || canBuy;
            }

            if (actionButtonLabel != null)
            {
                if (owned)
                {
                    actionButtonLabel.text = equipped ? "EQUIPPED" : "EQUIP";
                }
                else
                {
                    actionButtonLabel.text = $"BUY ({def.ShardCost})";
                }
            }

            SetHighlighted(_isHighlighted);
        }

        private void OnActionButtonClicked()
        {
            if (gameLoopController != null)
            {
                gameLoopController.BuyOrEquipWeapon(weaponType);
                RefreshCard();
            }
        }

        private void HandleStateChanged(GameState _) => RefreshCard();
        private void HandleShardsChanged(int _) => RefreshCard();
    }
}
