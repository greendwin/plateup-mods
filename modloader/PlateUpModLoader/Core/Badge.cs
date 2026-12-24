namespace PlateUpModLoader.Core
{
    /// <summary>What needs the player's attention: words for the window, a coloured star for the pause-menu button.</summary>
    public static class Badge
    {
        public const string MenuName = "Mod Loader";

        /// <summary>For the window's title; null when there is nothing to say.</summary>
        public static string Pending(int newCount, bool restartPending)
        {
            string offers = newCount > 0 ? newCount + " new" : null;
            string restart = restartPending ? "restart to apply" : null;
            return offers != null && restart != null ? offers + ", " + restart : offers ?? restart;
        }

        /// <summary>The pause-menu button, in TextMeshPro markup: an amber star for a restart, a blue one for new mods.</summary>
        public static string MenuLabel(int newCount, bool restartPending)
        {
            if (restartPending) return MenuName + "<color=#FFC24D>*</color>";
            return newCount > 0 ? MenuName + "<color=#78BFFF>*</color>" : MenuName;
        }
    }
}
