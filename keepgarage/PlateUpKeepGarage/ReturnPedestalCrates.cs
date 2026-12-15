using System.Collections.Generic;
using Kitchen;
using KitchenData;
using KitchenMods;
using Unity.Collections;
using Unity.Entities;

namespace PlateUpKeepGarage
{
    /// <summary>
    /// Gives back the garage crates that vanilla BeginRestaurant uses up when a run starts.
    ///
    /// Every HQ frame it records the CUpgrade crates sitting on the loadout pedestals. On the frame
    /// BeginRestaurant deletes them (it turns them into starting items, which still arrive as day-one
    /// parcels) and starts the transition to the kitchen, it recreates each deleted crate as a bare
    /// CUpgrade + CPersistThroughSceneChanges entity, the same thing a save load creates. Vanilla
    /// GrantUpgrades turns it back into a crate and SetUpItems files it into the garage inbox, since it
    /// has no slot. It has no position, so DestroyDuplicatedCrates leaves it alone.
    ///
    /// Only crates that were really destroyed are returned: a crate lifted off by hand, a plant
    /// (vanilla keeps it) or a speedrun start (no delete) give nothing back.
    ///
    /// "Destroyed" means the entity no longer has CUpgrade, not that it no longer exists: crates in
    /// HQ have a view, and CLinkedView is a system-state component, so DestroyEntity leaves the entity
    /// alive with only CLinkedView until the view system cleans it up a frame or more later.
    ///
    /// Runs in the simulation, i.e. on the host.
    /// </summary>
    // Before GrantLevelUpgrades: it re-creates any level reward no CUpgrade holds, so it must see
    // the returned copy, or a level-reward crate would come back twice.
    [UpdateAfter(typeof(BeginRestaurant))]
    [UpdateBefore(typeof(GrantLevelUpgrades))]
    public class ReturnPedestalCrates : GenericSystemBase, IModSystem
    {
        private EntityQuery _pedestals;
        private List<SeenCrate> _seen = new List<SeenCrate>();

        protected override void Initialise()
        {
            base.Initialise();
            RequireSingletonForUpdate<SFranchiseMarker>();
            _pedestals = GetEntityQuery(typeof(CItemHolder), typeof(CItemPedestal));
        }

        protected override void OnUpdate()
        {
            bool inTransition = TryGetSingleton<SPerformSceneTransition>(out var transition);
            bool runStarting = inTransition && transition.NextScene == SceneType.Kitchen;

            var toReturn = CrateReturn.ToReturn(_seen,
                c => IsStillACrate(new Entity { Index = c.EntityIndex, Version = c.EntityVersion }),
                runStarting);
            foreach (var crate in toReturn)
            {
                Entity e = EntityManager.CreateEntity();
                EntityManager.AddComponentData(e, new CUpgrade { ID = crate.UpgradeId, IsFromLevel = crate.IsFromLevel });
                EntityManager.AddComponent<CPersistThroughSceneChanges>(e);
                Mod.Log($"Returned {NameOf(crate.UpgradeId)} to the garage");
            }

            _seen.Clear();
            if (inTransition)
                return;

            using var holders = _pedestals.ToComponentDataArray<CItemHolder>(Allocator.Temp);
            foreach (var holder in holders)
            {
                Entity item = holder.HeldItem;
                if (item == Entity.Null || !EntityManager.Exists(item) || !EntityManager.HasComponent<CUpgrade>(item))
                    continue;
                var upgrade = EntityManager.GetComponentData<CUpgrade>(item);
                _seen.Add(new SeenCrate
                {
                    EntityIndex = item.Index,
                    EntityVersion = item.Version,
                    UpgradeId = upgrade.ID,
                    IsFromLevel = upgrade.IsFromLevel,
                });
            }
        }

        private bool IsStillACrate(Entity e) =>
            EntityManager.Exists(e) && EntityManager.HasComponent<CUpgrade>(e);

        private static string NameOf(int id) =>
            GameData.Main != null && GameData.Main.TryGet<Appliance>(id, out var appliance) && appliance != null
                ? appliance.Name
                : id.ToString();
    }
}
