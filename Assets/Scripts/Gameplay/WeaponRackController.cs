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
        [SerializeField] private Transform shotgunSlot;
        [SerializeField] private Transform stasisSlot;

        [Header("Weapon Instances")]
        [SerializeField] private BlasterController pulsePistol;
        [SerializeField] private BlasterController rapidRepeater;
        [SerializeField] private BlasterController heavyRailBlaster;
        [SerializeField] private BlasterController plasmaShotgun;
        [SerializeField] private BlasterController stasisBeam;

        [Header("Handheld Scanner & Consumables")]
        [SerializeField] private Transform scannerSlot;
        [SerializeField] private HandheldScanner handheldScanner;
        [SerializeField] private ImpulseGrenade impulseGrenade;
        [SerializeField] private MedkitItem medkitItem;

        private readonly BlasterController[] _summonCandidates = new BlasterController[5];
        private BlasterController _handSummonedWeapon;

        /// <summary>
        /// Gets the weapon currently summoned into the player's bare right hand, or null if none.
        /// </summary>
        public BlasterController HandSummonedWeapon => _handSummonedWeapon;

        public event System.Action AnyWeaponHitTarget;
        public event System.Action AnyWeaponMissedTarget;

        private void Awake()
        {
            if (impulseGrenade == null)
            {
                impulseGrenade = FindObjectOfType<ImpulseGrenade>(true);
            }

            if (medkitItem == null)
            {
                medkitItem = FindObjectOfType<MedkitItem>(true);
            }

            BindWeapon(pulsePistol, pistolSlot);
            BindWeapon(rapidRepeater, repeaterSlot);
            BindWeapon(heavyRailBlaster, railSlot);
            BindWeapon(plasmaShotgun, shotgunSlot);
            BindWeapon(stasisBeam, stasisSlot);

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
                minHeight: 0.55f,
                maxHeight: 1.48f,
                minRadius: 1.0f,
                maxRadius: 2.4f);
        }

        private void OnEnable()
        {
            SubscribeWeapon(pulsePistol, true);
            SubscribeWeapon(rapidRepeater, true);
            SubscribeWeapon(heavyRailBlaster, true);
            SubscribeWeapon(plasmaShotgun, true);
            SubscribeWeapon(stasisBeam, true);
        }

        private void OnDisable()
        {
            SubscribeWeapon(pulsePistol, false);
            SubscribeWeapon(rapidRepeater, false);
            SubscribeWeapon(heavyRailBlaster, false);
            SubscribeWeapon(plasmaShotgun, false);
            SubscribeWeapon(stasisBeam, false);
        }

        /// <summary>Activates the 5-second cooling buff on all weapons.</summary>
        public void ActivateCoolingAll()
        {
            pulsePistol?.ActivateCoolingBuff();
            rapidRepeater?.ActivateCoolingBuff();
            heavyRailBlaster?.ActivateCoolingBuff();
            plasmaShotgun?.ActivateCoolingBuff();
            stasisBeam?.ActivateCoolingBuff();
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
        public void RefreshUnlockedWeapons(
            bool hasPistol,
            bool hasRepeater,
            bool hasRail,
            bool hasShotgun,
            bool hasStasis,
            WeaponType equipped)
        {
            SetWeaponVisible(pulsePistol, hasPistol);
            SetWeaponVisible(rapidRepeater, hasRepeater);
            SetWeaponVisible(heavyRailBlaster, hasRail);
            SetWeaponVisible(plasmaShotgun, hasShotgun);
            SetWeaponVisible(stasisBeam, hasStasis);
        }

        /// <summary>
        /// Applies shop damage, fire-rate, and cooling multipliers across all weapons.
        /// </summary>
        public void ApplyUpgradeMultipliers(float damageMultiplier, float cooldownMultiplier, float coolingMultiplier = 1f)
        {
            pulsePistol?.ApplyUpgradeMultipliers(damageMultiplier, cooldownMultiplier, coolingMultiplier);
            rapidRepeater?.ApplyUpgradeMultipliers(damageMultiplier, cooldownMultiplier, coolingMultiplier);
            heavyRailBlaster?.ApplyUpgradeMultipliers(damageMultiplier, cooldownMultiplier, coolingMultiplier);
            plasmaShotgun?.ApplyUpgradeMultipliers(damageMultiplier, cooldownMultiplier, coolingMultiplier);
            stasisBeam?.ApplyUpgradeMultipliers(damageMultiplier, cooldownMultiplier, coolingMultiplier);
        }

        /// <summary>
        /// Updates beam laser intensity across all weapons.
        /// </summary>
        public void SetLaserIntensity(float intensity)
        {
            pulsePistol?.SetLaserIntensity(intensity);
            rapidRepeater?.SetLaserIntensity(intensity);
            heavyRailBlaster?.SetLaserIntensity(intensity);
            plasmaShotgun?.SetLaserIntensity(intensity);
            stasisBeam?.SetLaserIntensity(intensity);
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

            if (plasmaShotgun != null && plasmaShotgun.IsHeld)
            {
                plasmaShotgun.SetActiveWeaponMode(mode);
                return;
            }

            if (stasisBeam != null && stasisBeam.IsHeld)
            {
                stasisBeam.SetActiveWeaponMode(mode);
                return;
            }

            if (pulsePistol != null)
            {
                pulsePistol.SetActiveWeaponMode(mode);
            }
        }

        /// <summary>
        /// Enables or disables weapon firing across all weapons.
        /// </summary>
        public void SetWeaponsCombatActive(bool active)
        {
            pulsePistol?.SetCombatActive(active);
            rapidRepeater?.SetCombatActive(active);
            heavyRailBlaster?.SetCombatActive(active);
            plasmaShotgun?.SetCombatActive(active);
            stasisBeam?.SetCombatActive(active);
        }

        /// <summary>
        /// Summons a random unlocked/owned blaster from the rack into the player's bare-hand mount transform.
        /// </summary>
        public BlasterController SummonRandomWeaponToHand(Transform handMount, GameLoopController gameLoop)
        {
            if (handMount == null) return null;

            int count = 0;
            TryAddSummonCandidate(pulsePistol, WeaponType.PulsePistol, gameLoop, ref count);
            TryAddSummonCandidate(rapidRepeater, WeaponType.RapidRepeater, gameLoop, ref count);
            TryAddSummonCandidate(heavyRailBlaster, WeaponType.HeavyRailBlaster, gameLoop, ref count);
            TryAddSummonCandidate(plasmaShotgun, WeaponType.PlasmaShotgun, gameLoop, ref count);
            TryAddSummonCandidate(stasisBeam, WeaponType.StasisBeam, gameLoop, ref count);
            if (count == 0) return null;

            if (count == 1 && _handSummonedWeapon == _summonCandidates[0])
            {
                return _handSummonedWeapon;
            }

            int index = Random.Range(0, count);
            BlasterController chosen = _summonCandidates[index];
            if (count > 1 && chosen == _handSummonedWeapon)
            {
                index = (index + 1 + Random.Range(0, count - 1)) % count;
                chosen = _summonCandidates[index];
            }

            DismissHandSummonedWeapon(gameLoop);

            chosen.AttachToHandMount(handMount);
            _handSummonedWeapon = chosen;
            return chosen;
        }

        private void TryAddSummonCandidate(
            BlasterController candidate,
            WeaponType slotType,
            GameLoopController gameLoop,
            ref int count)
        {
            if (candidate == null || (candidate.IsHeld && !candidate.IsHandSummoned)) return;

            bool unlockedInSession = gameLoop == null || gameLoop.IsWeaponUnlocked(slotType);
            bool presentOnRackOrHand = candidate.gameObject.activeSelf || candidate.IsHandSummoned;
            if (unlockedInSession && presentOnRackOrHand && count < _summonCandidates.Length)
            {
                _summonCandidates[count++] = candidate;
            }
        }

        /// <summary>
        /// Dismisses the currently hand-summoned weapon back onto its weapon rack slot.
        /// </summary>
        public void DismissHandSummonedWeapon(GameLoopController gameLoop)
        {
            if (_handSummonedWeapon == null) return;

            BlasterController current = _handSummonedWeapon;
            _handSummonedWeapon = null;
            current.DetachFromHandMount();
            if (gameLoop != null && !gameLoop.IsWeaponUnlocked(current.WeaponType))
            {
                current.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Force-returns all blasters, handheld scanner, and impulse grenade back onto their rack slots.
        /// </summary>
        public void ResetEquipmentForNewRound()
        {
            DismissHandSummonedWeapon(null);
            pulsePistol?.ForceResetToRackSlot();
            rapidRepeater?.ForceResetToRackSlot();
            heavyRailBlaster?.ForceResetToRackSlot();
            plasmaShotgun?.ForceResetToRackSlot();
            stasisBeam?.ForceResetToRackSlot();
            handheldScanner?.ForceResetToRackSlot();
            if (impulseGrenade != null)
            {
                impulseGrenade.ForceResetToRackSlot(true);
            }
            if (medkitItem != null)
            {
                medkitItem.ForceResetToRackSlot(true);
            }
        }

        /// <summary>
        /// Resets the weapon rack table to its default starting pose in front of the player and resets all equipment.
        /// </summary>
        public void ResetRackToStartingState(Transform referenceCamera = null, float floorY = 0f)
        {
            if (TryGetComponent(out UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable rackGrab) &&
                rackGrab.isSelected &&
                rackGrab.interactionManager != null)
            {
                var selector = rackGrab.firstInteractorSelecting;
                if (selector != null)
                {
                    rackGrab.interactionManager.SelectExit(selector, rackGrab);
                }
            }

            if (referenceCamera != null)
            {
                Vector3 flatForward = referenceCamera.forward;
                flatForward.y = 0f;
                if (flatForward.sqrMagnitude < 0.001f)
                {
                    flatForward = Vector3.forward;
                }
                flatForward.Normalize();

                Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward);
                Vector3 pos = referenceCamera.position + flatForward * 0.92f + flatRight * 0.45f;
                pos.y = Mathf.Clamp(referenceCamera.position.y - 0.42f, floorY + 0.62f, floorY + 1.15f);
                Quaternion rot = Quaternion.LookRotation(flatForward, Vector3.up) * Quaternion.Euler(0f, -25f, 0f);
                transform.SetPositionAndRotation(pos, rot);
            }

            ResetEquipmentForNewRound();
        }

        private static void BindWeapon(BlasterController weapon, Transform slot)
        {
            if (weapon == null || slot == null) return;
            weapon.SetRackSlot(slot);
            weapon.SnapToRackSlot();
        }

        private static void SetWeaponVisible(BlasterController weapon, bool visible)
        {
            if (weapon == null || weapon.IsHandSummoned) return;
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
