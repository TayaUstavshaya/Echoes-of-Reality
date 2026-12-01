namespace EchoesOfReality.Core
{
    /// <summary>
    /// Contract for enemies that can be slowed and locked out of teleporting by the Stasis Beam.
    /// </summary>
    public interface IStasisAffectable
    {
        /// <summary>
        /// Applies stasis for the specified duration in seconds (70% slow, blocks teleport, icy highlight).
        /// </summary>
        /// <param name="durationSeconds">Duration of the stasis effect.</param>
        void ApplyStasis(float durationSeconds);
    }
}
