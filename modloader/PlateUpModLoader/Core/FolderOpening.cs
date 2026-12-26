using System;
using System.Collections.Generic;

namespace PlateUpModLoader.Core
{
    /// <summary>
    /// Whether this game may manage the mods, and the state to start from. Updater runs it on the worker,
    /// at the start and before every check while it is read-only, and only applies the result.
    /// </summary>
    public sealed class FolderOpening
    {
        /// <summary>Why nothing may be changed, for the player; null when this game manages the mods.</summary>
        public string ReadOnlyReason { get; private set; }
        /// <summary>Null when it can't be read. While read-only it is only for showing the list.</summary>
        public LoaderState State { get; private set; }
        /// <summary>What to write to the log.</summary>
        public List<string> Log { get; } = new List<string>();

        /// <param name="recover">Cleans up after a cut-off install. Only run when this game holds the lock.</param>
        /// <param name="lastReason">The reason before; the log only tells changes.</param>
        public static FolderOpening Open(ModsFolder folder, Action recover, string lastReason)
        {
            var opening = new FolderOpening();
            var reason = folder.TryLock(out var cause);
            try
            {
                if (reason == null)
                {
                    recover();
                    opening.State = folder.LoadState(out var setAside);
                    if (setAside) opening.Log.Add("The saved state was corrupt: kept as state.json.bad, starting afresh");
                }
                else if (LoaderState.TryParse(folder.ReadState(), out var state)) opening.State = state;
            }
            catch (Exception e)
            {
                // Another game's file that can't be read right now is no news: the reason is that game.
                if (reason == null)
                {
                    reason = e.Message;
                    cause = e.InnerException;
                }
            }
            if (reason != lastReason)
                opening.Log.Add(reason == null ? "The mods can be managed now" : "Read-only: " + reason + (cause == null ? "" : $" ({cause.Message})"));
            opening.ReadOnlyReason = reason;
            return opening;
        }
    }
}
