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
        [SerializeField] private TMP_Text roleDescriptionText;
        [SerializeField] private TMP_Text statusText;

        [Header("Stat Fill Bars")]
        [SerializeField] private Image damageFillBar;
        [SerializeField] private TMP_Text damageValueText;
        [SerializeField] private Image fireRateFillBar;
        [SerializeField] private TMP_Text fireRateValueText;
        [SerializeField] private Image coolingEffectFillBar;
        [SerializeField] private TMP_Text coolingEffectLabel;
        [SerializeField] private TMP_Text coolingValueText;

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

            CleanupDuplicateLabels();

            if (weaponNameText != null)
            {
                weaponNameText.textWrappingMode = TextWrappingModes.NoWrap;
                weaponNameText.enableAutoSizing = true;
                weaponNameText.fontSizeMin = 15f;
                weaponNameText.fontSizeMax = 22f;
            }

            if (roleDescriptionText != null)
            {
                roleDescriptionText.fontSize = 13.5f;
                roleDescriptionText.textWrappingMode = TextWrappingModes.Normal;
            }

            if (coolingEffectLabel != null)
            {
                coolingEffectLabel.textWrappingMode = TextWrappingModes.NoWrap;
                Vector2 sz = coolingEffectLabel.rectTransform.sizeDelta;
                if (sz.x < 118f)
                {
                    coolingEffectLabel.rectTransform.sizeDelta = new Vector2(118f, sz.y);
                }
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

            GameLocalization.OnLanguageChanged += HandleLanguageChanged;
            RefreshCard();
        }

        private void OnDisable()
        {
            GameLocalization.OnLanguageChanged -= HandleLanguageChanged;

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
                weaponNameText.text = GameLocalization.GetWeaponName(weaponType);
                weaponNameText.color = def.BeamColor;
            }

            if (levelText != null)
            {
                levelText.SetText(GameLocalization.IsRussian ? "УР. {0}" : "LVL {0}", displayLevel);
            }

            if (roleDescriptionText != null)
            {
                roleDescriptionText.text = GameLocalization.GetWeaponRoleSummary(weaponType);
            }

            UpdateRowLabel("Damage_Label", GameLocalization.T("Damage", "Урон"));
            UpdateRowLabel("Fire Rate_Label", GameLocalization.T("Fire Rate", "Скорость"));

            float dmgMult = 1f + dmgLevel * 0.18f;
            float effectiveDmg = weaponType == WeaponType.PlasmaShotgun
                ? def.BaseDamage * 6f * dmgMult
                : def.BaseDamage * dmgMult;
            if (damageFillBar != null)
            {
                damageFillBar.fillAmount = Mathf.Clamp01(effectiveDmg / 95f);
            }
            if (damageValueText != null)
            {
                if (weaponType == WeaponType.PlasmaShotgun)
                {
                    int pelletDmg = Mathf.RoundToInt(def.BaseDamage * dmgMult);
                    damageValueText.SetText("6x{0}", pelletDmg);
                }
                else
                {
                    damageValueText.SetText(GameLocalization.IsRussian ? "{0} УРН" : "{0} DMG", Mathf.RoundToInt(effectiveDmg));
                }
            }

            float effectiveCooldown = Mathf.Max(0.05f, def.BaseCooldown * (1f - cdLevel * 0.08f));
            if (fireRateFillBar != null)
            {
                // Normalize fire rate: 0.10s -> 1.0, 0.55s -> ~0.2
                fireRateFillBar.fillAmount = Mathf.Clamp01(0.11f / effectiveCooldown);
            }
            if (fireRateValueText != null)
            {
                float shotsPerSec = 1f / effectiveCooldown;
                bool isAuto = weaponType == WeaponType.RapidRepeater || weaponType == WeaponType.StasisBeam;
                string perSec = GameLocalization.T("/s", "/с");
                string autoTag = GameLocalization.T(" AUTO", " АВТО");
                fireRateValueText.text = isAuto ? $"{shotsPerSec:F1}{perSec}{autoTag}" : $"{shotsPerSec:F1}{perSec}";
            }

            if (coolingEffectFillBar != null)
            {
                if (weaponType == WeaponType.StasisBeam)
                {
                    coolingEffectFillBar.fillAmount = 0.90f; // 3.0s stasis slow effect
                    if (coolingEffectLabel != null) coolingEffectLabel.text = GameLocalization.T("Stasis", "Стазис");
                    if (coolingValueText != null) coolingValueText.text = GameLocalization.T("3.0s Slow", "3.0с стазис");
                }
                else
                {
                    coolingEffectFillBar.fillAmount = Mathf.Clamp01(1f - (def.HeatPerShot / 40f));
                    if (coolingEffectLabel != null) coolingEffectLabel.text = GameLocalization.T("Cooling", "Охлажд.");
                    if (coolingValueText != null) coolingValueText.text = GameLocalization.GetWeaponSpecialTrait(weaponType);
                }
            }

            bool owned = gameLoopController != null && gameLoopController.IsWeaponUnlocked(weaponType);
            bool equipped = owned && gameLoopController != null && gameLoopController.EquippedWeapon == weaponType;

            if (statusText != null)
            {
                if (owned)
                {
                    statusText.text = equipped
                        ? GameLocalization.T("EQUIPPED", "В РУКАХ")
                        : GameLocalization.T("OWNED", "ОТКРЫТО");
                    statusText.color = new Color(0.25f, 1f, 0.55f);
                }
                else
                {
                    statusText.text = GameLocalization.IsRussian
                        ? $"ЦЕНА: {def.ShardCost} ОСК."
                        : $"COST: {def.ShardCost} SHARDS";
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
                    actionButtonLabel.text = equipped
                        ? GameLocalization.T("EQUIPPED", "В РУКАХ")
                        : GameLocalization.T("EQUIP", "ВЗЯТЬ");
                }
                else
                {
                    actionButtonLabel.text = GameLocalization.IsRussian
                        ? $"КУПИТЬ ({def.ShardCost})"
                        : $"BUY ({def.ShardCost})";
                }
            }

            SetHighlighted(_isHighlighted);
        }

        private void HandleLanguageChanged(GameLanguage _) => RefreshCard();

        private void UpdateRowLabel(string childName, string labelText)
        {
            Transform child = transform.Find(childName);
            if (child == null) return;
            TMP_Text tmp = child.GetComponent<TMP_Text>();
            if (tmp != null)
            {
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.text = labelText;
            }
        }

        private void CleanupDuplicateLabels()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform child = transform.GetChild(i);
                TMP_Text childTmp = child.GetComponent<TMP_Text>();
                switch (child.name)
                {
                    case "RoleDescription":
                        if (roleDescriptionText != null && childTmp != roleDescriptionText) Destroy(child.gameObject);
                        break;
                    case "DamageValue":
                        if (damageValueText != null && childTmp != damageValueText) Destroy(child.gameObject);
                        break;
                    case "FireRateValue":
                        if (fireRateValueText != null && childTmp != fireRateValueText) Destroy(child.gameObject);
                        break;
                    case "CoolingValue":
                        if (coolingValueText != null && childTmp != coolingValueText) Destroy(child.gameObject);
                        break;
                }
            }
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
