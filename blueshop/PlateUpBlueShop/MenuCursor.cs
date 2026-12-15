namespace PlateUpBlueShop
{
    /// <summary>List navigation for the picker: wrap-around cursor and a scroll window that follows it.</summary>
    public static class MenuCursor
    {
        public static int Move(int index, int delta, int count)
        {
            if (count <= 0)
                return 0;
            return ((index + delta) % count + count) % count;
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
