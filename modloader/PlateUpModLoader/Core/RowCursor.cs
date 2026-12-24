namespace PlateUpModLoader.Core
{
    /// <summary>Keeps the selected command valid when a row's commands change after one runs.</summary>
    public static class RowCursor
    {
        public static int ClampAction(int action, int commandCount) => MenuCursor.Clamp(action, 0, commandCount);
    }
}
