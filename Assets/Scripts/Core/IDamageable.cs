namespace EchoesOfReality.Core
{
    /// <summary>
    /// Contract for spatial targets that can be revealed by echolocation and damaged by the blaster.
    /// </summary>
    public interface IDamageable
    {
        /// <summary>
        /// Gets a value indicating whether the target is currently revealed and vulnerable to damage.
        /// </summary>
        bool IsRevealed { get; }

        /// <summary>
        /// Gets the current health points of the target.
        /// </summary>
        float CurrentHP { get; }

        /// <summary>
        /// Reveals the target for the specified duration in seconds, making it visible and vulnerable.
        /// </summary>
        /// <param name="duration">Reveal duration in seconds.</param>
        void Reveal(float duration);

        /// <summary>
        /// Applies damage to the target if it is currently revealed.
        /// </summary>
        /// <param name="damage">Damage amount to apply.</param>
        void TakeDamage(float damage);
    }
}
