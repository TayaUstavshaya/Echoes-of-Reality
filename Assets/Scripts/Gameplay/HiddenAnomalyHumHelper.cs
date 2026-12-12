using UnityEngine;

namespace EchoesOfReality.Gameplay
{
    /// <summary>
    /// Shared helper managing spatial 3D ambient whisper loops for unscanned anomalies
    /// so players can locate invisible targets by ear in Mixed Reality.
    /// </summary>
    internal static class HiddenAnomalyHumHelper
    {
        public static void PlayIfHidden(
            Transform owner,
            AudioClip clip,
            bool isCombatPaused,
            ref AudioSource humSource,
            ref bool pausedByCombat)
        {
            pausedByCombat = false;
            if (owner == null || clip == null)
            {
                return;
            }

            if (humSource == null)
            {
                var go = new GameObject("HiddenAmbientHumAudio");
                go.transform.SetParent(owner, false);
                humSource = go.AddComponent<AudioSource>();
                humSource.playOnAwake = false;
                humSource.loop = true;
                humSource.spatialBlend = 1.0f;
                humSource.rolloffMode = AudioRolloffMode.Logarithmic;
                humSource.minDistance = 0.6f;
                humSource.maxDistance = 6.5f;
                humSource.volume = 0.28f;
            }

            humSource.clip = clip;
            humSource.pitch = Random.Range(0.92f, 1.08f);
            if (!isCombatPaused && owner.gameObject.activeInHierarchy && !humSource.isPlaying)
            {
                humSource.Play();
            }
        }

        public static void Stop(AudioSource humSource, ref bool pausedByCombat)
        {
            pausedByCombat = false;
            if (humSource != null && humSource.isPlaying)
            {
                humSource.Stop();
            }
        }

        public static void SyncPause(AudioSource humSource, bool isRevealed, bool isCombatPaused, ref bool pausedByCombat)
        {
            if (humSource == null || isRevealed)
            {
                return;
            }

            if (isCombatPaused)
            {
                if (humSource.isPlaying)
                {
                    humSource.Pause();
                    pausedByCombat = true;
                }
            }
            else if (pausedByCombat)
            {
                pausedByCombat = false;
                humSource.UnPause();
            }
        }
    }
}
