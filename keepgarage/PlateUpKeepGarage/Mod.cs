using KitchenMods;
using UnityEngine;

namespace PlateUpKeepGarage
{
    /// <summary>
    /// Entry point. The game's mod loader (KitchenMods) instantiates every IModInitializer
    /// and injects every IModSystem found in the DLL; this class only logs that the mod loaded.
    /// </summary>
    public partial class Mod : IModInitializer
    {
        public const string Name = "PlateUp Keep Garage";
        // Version is generated from version.txt (see GenerateVersionConst in the csproj).

        public void PostActivate(KitchenMods.Mod mod)
        {
            Log($"{Name} {Version} loaded");
        }

        public void PreInject() { }

        public void PostInject() { }

        internal static void Log(string msg) => Debug.Log($"[{Name}] {msg}");
    }
}
