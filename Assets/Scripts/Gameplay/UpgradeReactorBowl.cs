using UnityEngine;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Central Upgrade Synthesis Reactor bowl on the WeaponArsenalStand.
    /// Triggers upgrade purchase, particle burst, and 3D synthesis audio when a crystal module enters.
    /// </summary>
    public sealed class UpgradeReactorBowl : MonoBehaviour
    {
        [SerializeField] private ParticleSystem synthesisParticles;
        [SerializeField] private AudioSource reactorAudioSource;
        [SerializeField] private AudioClip synthesisSuccessClip;
        [SerializeField] private AudioClip synthesisFailClip;

        private void Awake()
        {
            if (reactorAudioSource != null)
            {
                reactorAudioSource.spatialBlend = 1.0f;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            UpgradeCrystalModule crystal = other.GetComponentInParent<UpgradeCrystalModule>();
            if (crystal == null)
            {
                return;
            }

            PlayFeedback(crystal.TryConsumeIntoReactor());
        }

        /// <summary>
        /// Plays synthesis particle burst and 3D audio feedback for an upgrade attempt.
        /// </summary>
        public void PlayFeedback(bool success)
        {
            if (success)
            {
                if (synthesisParticles != null)
                {
                    synthesisParticles.Play();
                }

                if (reactorAudioSource != null && synthesisSuccessClip != null)
                {
                    reactorAudioSource.PlayOneShot(synthesisSuccessClip);
                }
            }
            else if (reactorAudioSource != null && synthesisFailClip != null)
            {
                reactorAudioSource.PlayOneShot(synthesisFailClip);
            }
        }
    }
}
