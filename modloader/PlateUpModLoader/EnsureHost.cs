using Kitchen;
using KitchenMods;

namespace PlateUpModLoader
{
    /// <summary>
    /// Keeps the host object alive: objects made in PostActivate don't survive the game's loading,
    /// so the host is (re)created on demand from ECS, like Blue Shop's ApplyPick does.
    /// </summary>
    public class EnsureHost : GenericSystemBase, IModSystem
    {
        protected override void OnUpdate()
        {
            LoaderHost.EnsureExists();
        }
    }
}
