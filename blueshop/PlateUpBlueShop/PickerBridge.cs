using System.Collections.Generic;
using Unity.Entities;

namespace PlateUpBlueShop
{
    /// <summary>
    /// The only state shared between the ECS systems and the IMGUI menu. Everything runs on Unity's
    /// main thread, so plain static fields are enough.
    ///
    /// Lifecycle: PingOpensPicker sets IsOpen, PlayerId, Card and CurrentAppliance. ApplyPick fills
    /// Entries on its next update. The menu activates once Entries is set. On a pick, the menu sets
    /// Picked and closes. ApplyPick applies Picked to the card and clears it. ApplyPick sets
    /// CloseRequested when the card disappears or the kitchen is left.
    /// </summary>
    internal static class PickerBridge
    {
        public static bool IsOpen;
        public static int PlayerId;
        public static Entity Card;
        public static int CurrentAppliance;
        public static List<PickerEntry> Entries;
        public static PickerEntry? Picked;
        public static bool CloseRequested;

        /// <summary>A menu is open or a pick is waiting to be applied; no new menu may open.</summary>
        public static bool IsBusy => IsOpen || Picked.HasValue;

        public static void Open(int playerId, Entity card, int currentAppliance)
        {
            IsOpen = true;
            PlayerId = playerId;
            Card = card;
            CurrentAppliance = currentAppliance;
            Entries = null;
            Picked = null;
            CloseRequested = false;
        }

        /// <summary>Called by the menu when it closes. Keeps Card and Picked for ApplyPick.</summary>
        public static void MarkClosed()
        {
            IsOpen = false;
            Entries = null;
            CloseRequested = false;
        }
    }
}
