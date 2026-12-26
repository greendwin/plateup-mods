namespace PlateUpBlueShop
{
    public enum MenuStep { None, Free, Activate, Close }
    public enum CardStep { None, Abandon, Fill, Apply }
    public enum PingStep { Ignore, Open, Swallow }

    /// <summary>
    /// When the picker opens and closes: the decisions of PickerMenu, ApplyPick and PingOpensPicker,
    /// which only carry them out.
    /// </summary>
    public static class PickerFlow
    {
        /// <param name="active">The menu is on screen and holds the player's lock.</param>
        /// <param name="ownerPresent">False once the pinging player signed out or their controller is
        /// unplugged: nobody could press Back, and the menu would block every other ping.</param>
        /// <returns>Free: the card went away before the menu showed, so there is nothing to close.</returns>
        public static MenuStep Menu(bool active, bool isOpen, bool closeRequested, bool hasEntries, bool ownerPresent)
        {
            if (active)
                return closeRequested || !isOpen || !ownerPresent ? MenuStep.Close : MenuStep.None;
            if (!isOpen)
                return MenuStep.None;
            if (closeRequested)
                return MenuStep.Free;
            return hasEntries ? MenuStep.Activate : MenuStep.None;
        }

        /// <returns>Abandon: the card is gone, so drop the pick and ask the menu to close.</returns>
        public static CardStep Card(bool isOpen, bool hasPick, bool cardValid, bool hasEntries)
        {
            if (!isOpen && !hasPick)
                return CardStep.None;
            if (!cardValid)
                return CardStep.Abandon;
            if (hasPick)
                return CardStep.Apply;
            return hasEntries ? CardStep.None : CardStep.Fill;
        }

        /// <returns>Swallow: the picker is busy; do nothing, but don't let the vanilla popup show either.</returns>
        public static PingStep Ping(bool changeableCard, bool localPlayer, bool busy)
        {
            if (!changeableCard || !localPlayer)
                return PingStep.Ignore;
            return busy ? PingStep.Swallow : PingStep.Open;
        }
    }
}
