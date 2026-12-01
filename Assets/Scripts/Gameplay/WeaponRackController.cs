using EchoesOfReality.Core;
using UnityEngine;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Manages the physical Armory Weapon Rack with grabbable weapons that unlock as the player buys them in the shop.
    /// </summary>
    public sealed class WeaponRackController : MonoBehaviour
    {
        [Header("Weapon Pedestal Slots")]
        [SerializeField] private Transform pistolSlot;
        [SerializeField] private Transform repeaterSlot;
        [SerializeField] private Transform railSlot;

        [Header("Weapon Instances")]
        [SerializeField] private BlasterController pulsePistol;
        [SerializeField] private BlasterController rapidRepeater;
        [SerializeField] private BlasterController heavyRailBlaster;

        [Header("Handheld Scanner")]
        [SerializeField] private Transform scannerSlot;
        [SerializeField] private HandheldScanner handheldScanner;

        public event System.Action AnyWeaponHitTarget;
        public event System.Action AnyWeaponMissedTarget;

        private void Awake()
        {
            BindWeapon(pulsePistol, pistolSlot);
            BindWeapon(rapidRepeater, repeaterSlot);
            BindWeapon(heavyRailBlaster, railSlot);

            if (handheldScanner != null && scannerSlot != null)
            {
                handheldScanner.SetRackSlot(scannerSlot);
                handheldScanner.SnapToRackSlot();
            }
        }

        private void Start()
        {
            Vector3 e = transform.eulerAngles;
            transform.rotation = Quaternion.Euler(0f, e.y, 0f);
            UprightSmoothGrabTransformer.EnsureConfigured(
                gameObject,
                ConstrainedGrabMode.UprightLevelSlide,
                FindObjectOfType<MRSessionAnchorController>(),
                facePlayer: false,
                forwardAway: true,
                vertSensitivity: 0.65f,
                minHeight: 0.72f,
                maxHeight: 1.48f,
                minRadius: 1.0f,
                maxRadius: 2.4f);
        }

        private void OnEnable()
        {
            SubscribeWeapon(pulsePistol, true);
            SubscribeWeapon(rapidRepeater, true);
            SubscribeWeapon(heavyRailBlaster, true);
        }

        private void OnDisable()
        {
            SubscribeWeapon(pulsePistol, false);
            SubscribeWeapon(rapidRepeater, false);
            SubscribeWeapon(heavyRailBlaster, false);
        }

        /// <summary>Activates the 5-second cooling buff on all weapons.</summary>
        public void ActivateCoolingAll()
        {
            pulsePistol?.ActivateCoolingBuff();
            rapidRepeater?.ActivateCoolingBuff();
            heavyRailBlaster?.ActivateCoolingBuff();
        }

        private void SubscribeWeapon(BlasterController w, bool sub)
        {
            if (w == null) return;
            if (sub)
            {
                w.ShotHitTarget += HandleHit;
                w.ShotMissedTarget += HandleMiss;
            }
            else
            {
                w.ShotHitTarget -= HandleHit;
                w.ShotMissedTarget -= HandleMiss;
            }
        }

        private void HandleHit() => AnyWeaponHitTarget?.Invoke();
        private void HandleMiss() => AnyWeaponMissedTarget?.Invoke();

        /// <summary>
        /// Shows unlocked weapons on their rack slots and snaps unheld ones into place.
        /// </summary>
        public void RefreshUnlockedWeapons(bool hasPistol, bool hasRepeater, bool hasRail, WeaponType equipped)
        {
            SetWeaponVisible(pulsePistol, hasPistol);
            SetWeaponVisible(rapidRepeater, hasRepeater);
            SetWeaponVisible(heavyRailBlaster, hasRail);
        }

        /// <summary>
        /// Applies shop damage and fire-rate multipliers across all weapons.
        /// </summary>
        public void ApplyUpgradeMultipliers(float damageMultiplier, float cooldownMultiplier)
        {
            pulsePistol?.ApplyUpgradeMultipliers(damageMultiplier, cooldownMultiplier);
            rapidRepeater?.ApplyUpgradeMultipliers(damageMultiplier, cooldownMultiplier);
            heavyRailBlaster?.ApplyUpgradeMultipliers(damageMultiplier, cooldownMultiplier);
        }

        /// <summary>
        /// Updates beam laser intensity across all weapons.
        /// </summary>
        public void SetLaserIntensity(float intensity)
        {
            pulsePistol?.SetLaserIntensity(intensity);
            rapidRepeater?.SetLaserIntensity(intensity);
            heavyRailBlaster?.SetLaserIntensity(intensity);
        }

        /// <summary>
        /// Switches the active firing mode on whichever weapon is currently held (or the starter pistol).
        /// </summary>
        public void SetActiveWeaponMode(WeaponType mode)
        {
            if (rapidRepeater != null && rapidRepeater.IsHeld)
            {
                rapidRepeater.SetActiveWeaponMode(mode);
                return;
            }

            if (heavyRailBlaster != null && heavyRailBlaster.IsHeld)
            {
                heavyRailBlaster.SetActiveWeaponMode(mode);
                return;
            }

            pulsePistol?.SetActiveWeaponMode(mode);
        }

        /// <summary>
        /// Enables or disables weapon firing across all weapons.
        /// </summary>
        public void SetWeaponsCombatActive(bool active)
        {
            pulsePistol?.SetCombatActive(active);
            rapidRepeater?.SetCombatActive(active);
            heavyRailBlaster?.SetCombatActive(active);
        }

        private static void BindWeapon(BlasterController weapon, Transform slot)
        {
            if (weapon == null || slot == null) return;
            weapon.SetRackSlot(slot);
            weapon.SnapToRackSlot();
        }

        private static void SetWeaponVisible(BlasterController weapon, bool visible)
        {
            if (weapon == null) return;
            if (weapon.gameObject.activeSelf != visible)
            {
                weapon.gameObject.SetActive(visible);
            }
            if (visible && !weapon.IsHeld)
            {
                weapon.SnapToRackSlot();
            }
        }
    }
}
