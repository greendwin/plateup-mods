using System;

namespace PlateUpMoreMoney
{
    /// <summary>Pure money math (no Unity types, unit-tested).</summary>
    public static class Earnings
    {
        /// <summary>
        /// Extra money to add on top of an increase of <paramref name="delta"/> so the total
        /// increase becomes delta × ratio. The fractional part is carried in
        /// <paramref name="remainder"/> so fractional ratios are exact over time.
        /// Decreases (spending) never get a bonus, and a ratio below 1 never takes away
        /// more than the increase itself.
        /// </summary>
        public static int Bonus(int delta, float ratio, ref float remainder)
        {
            if (delta <= 0) return 0;
            double exact = (double)delta * (ratio - 1) + remainder;
            int bonus = (int)Math.Floor(exact);
            if (bonus < -delta)
            {
                bonus = -delta;
                remainder = 0;
                return bonus;
            }
            remainder = (float)(exact - bonus);
            return bonus;
        }
    }
}
