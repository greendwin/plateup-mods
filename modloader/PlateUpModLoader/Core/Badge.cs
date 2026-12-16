namespace PlateUpModLoader.Core
{
    /// <summary>Text of the pause-menu button.</summary>
    public static class Badge
    {
        public static string Label(int newCount, bool restartPending)
        {
            if (newCount <= 0 && !restartPending) return "Mods";
            if (newCount <= 0) return "Mods (restart to apply)";
            if (!restartPending) return $"Mods ({newCount} new)";
            return $"Mods ({newCount} new, restart to apply)";
        }
    }
}
