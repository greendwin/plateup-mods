using System;
using System.Globalization;
using System.IO;
using KitchenMods;
using UnityEngine;

namespace PlateUpMoreMoney
{
    /// <summary>
    /// Entry point. The game's mod loader (KitchenMods) instantiates every IModInitializer
    /// and injects every IModSystem found in the DLL; this class reads the ratio from
    /// PlateUpMoreMoney.cfg next to the DLL (creating it if missing) and logs that the mod loaded.
    /// </summary>
    public partial class Mod : IModInitializer
    {
        public const string Name = "PlateUp More Money";
        // Version is generated from version.txt (see GenerateVersionConst in the csproj).

        /// <summary>Earned money is multiplied by this. Set once at startup.</summary>
        internal static float Ratio = RatioConfig.DefaultRatio;

        public void PostActivate(KitchenMods.Mod mod)
        {
            Ratio = LoadRatio();
            Log($"{Name} {Version} loaded, ratio {Format(Ratio)}");
        }

        public void PreInject() { }

        public void PostInject() { }

        private static float LoadRatio()
        {
            string path = RatioConfig.FileName;
            try
            {
                string dir = RatioConfig.ResolveDirectory(typeof(Mod).Assembly.Location,
                    Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Mods", "PlateUpMoreMoney")));
                path = Path.Combine(dir, RatioConfig.FileName);

                if (!File.Exists(path))
                {
                    Directory.CreateDirectory(dir); // e.g. a Workshop install has no <GameDir>/Mods/PlateUpMoreMoney
                    File.WriteAllText(path, RatioConfig.DefaultFileText);
                }

                if (RatioConfig.TryParse(File.ReadAllText(path), out float ratio))
                    return ratio;
                Log($"Invalid or missing Ratio in {path}, using {Format(RatioConfig.DefaultRatio)}");
            }
            catch (Exception e)
            {
                Log($"Could not read {path} ({e.Message}), using {Format(RatioConfig.DefaultRatio)}");
            }
            return RatioConfig.DefaultRatio;
        }

        private static string Format(float value) => value.ToString(CultureInfo.InvariantCulture);

        internal static void Log(string msg) => Debug.Log($"[{Name}] {msg}");
    }
}
