namespace PlateUpModLoader.Core
{
    /// <summary>List navigation for the mod window: wrap-around cursor and a scroll window that follows it.</summary>
    public static class MenuCursor
    {
        public static int Move(int index, int delta, int count)
        {
            if (count <= 0)
                return 0;
            return ((index + delta) % count + count) % count;
        }

        /// <summary>Moves without wrapping: auto-repeat stops at the ends of the list.</summary>
        public static int Clamp(int index, int delta, int count)
        {
            if (count <= 0)
                return 0;
            int next = index + delta;
            return next < 0 ? 0 : next >= count ? count - 1 : next;
        }

        /// <summary>Smallest change to <paramref name="top"/> that keeps <paramref name="index"/> visible.</summary>
        public static int ScrollTop(int index, int top, int visible)
        {
            if (index < top)
                return index;
            if (index >= top + visible)
                return index - visible + 1;
            return top;
        }
    }
}
