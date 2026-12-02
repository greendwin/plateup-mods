using UnityEngine;

namespace PlateUpNoRush
{
    /// <summary>
    /// The lowest RemainingTime a patience timer may enter a vanilla update with. Each floor is at least
    /// twice the most that update can subtract this frame, so vanilla's "&lt; 0" / "&lt;= 0" check never
    /// fires and the bar reads as empty.
    /// </summary>
    internal static class PatienceFloor
    {
        public const float Minimum = 1e-4f;

        /// <summary>
        /// UpdateQueuePatience subtracts (dt - boostSeconds) * rate * playerFactor, where
        /// rate = darkness(2) * weather(≤2) * patienceBoost(≤1) / QueuePatienceTime * queueLength(≤5) / factor.
        /// LastUpdateRate is last frame's rate, already including the CQueueModifier factor.
        /// </summary>
        public static float Queue(float dt, float lastUpdateRate, float playerFactor, float extraDrainSeconds,
            float queuePatienceTime)
        {
            float worstRate = 2f * 2f / queuePatienceTime * 5f;
            float rate = Mathf.Max(lastUpdateRate, worstRate);
            return Mathf.Max(Minimum, 2f * (dt + extraDrainSeconds) * rate * playerFactor);
        }

        /// <summary>
        /// UpdateCustomerImpatience subtracts dt * mul * playerFactor / phaseSeconds, where mul ≤ 4
        /// (customers watched in their room).
        /// </summary>
        public static float Customer(float dt, float playerFactor, float phaseSeconds)
        {
            return Mathf.Max(Minimum, 2f * dt * 4f * playerFactor / phaseSeconds);
        }
    }
}
