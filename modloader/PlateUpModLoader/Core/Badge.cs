namespace PlateUpModLoader.Core
{
    /// <summary>What needs the player's attention, in words for the window.</summary>
    public static class Badge
    {
        /// <summary>For the window's title; null when there is nothing to say.</summary>
        public static string Pending(int newCount, bool restartPending)
        {
            string offers = newCount > 0 ? newCount + " new" : null;
            string restart = restartPending ? "restart to apply" : null;
            return offers != null && restart != null ? offers + ", " + restart : offers ?? restart;
        }
    }
}
