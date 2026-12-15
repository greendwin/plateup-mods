namespace PlateUpBlueShop
{
    /// <summary>When an active picker menu must close.</summary>
    public static class MenuLifecycle
    {
        /// <param name="ownerPresent">False once the pinging player is no longer an input player (e.g. a
        /// platform sign-out): nobody could press Back, and the panel would block every other ping.</param>
        public static bool ShouldClose(bool closeRequested, bool isOpen, bool ownerPresent) =>
            closeRequested || !isOpen || !ownerPresent;
    }
}
