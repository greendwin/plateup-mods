using System.Collections.Generic;
using Kitchen;
using KitchenData;
using KitchenMods;
using Unity.Collections;
using Unity.Entities;

namespace PlateUpNoMess
{
    /// <summary>
    /// Prevents floor messes that slow players down.
    ///
    /// Every floor mess (customers eating, CCausesSpills appliances, the Halloween constant-mess
    /// trick) is requested by creating an entity with CMessRequest + CPosition; the vanilla
    /// CreateNewMesses system turns one request per frame into a floor appliance. This system runs
    /// just before it and destroys requests whose mess appliance has CSlowPlayer with Factor &lt; 1.
    /// Beneficial floors (e.g. AssetReference.BuffedFloor) are left alone.
    ///
    /// Runs in the simulation, i.e. on the host; clients only see the result.
    /// </summary>
    [UpdateBefore(typeof(CreateNewMesses))]
    public class NoFloorMess : GenericSystemBase, IModSystem
    {
        private EntityQuery _requests;
        private readonly Dictionary<int, bool> _slowCache = new Dictionary<int, bool>();
        private bool _loggedFirst;

        protected override void Initialise()
        {
            base.Initialise();
            _requests = GetEntityQuery(ComponentType.ReadOnly<CMessRequest>());
            RequireForUpdate(_requests);
        }

        protected override void OnUpdate()
        {
            using (var entities = _requests.ToEntityArray(Allocator.Temp))
            {
                foreach (var e in entities)
                {
                    var request = EntityManager.GetComponentData<CMessRequest>(e);
                    // CreateNewMesses treats ID 0 as the default customer mess.
                    int id = request.ID == 0 ? AssetReference.CustomerMess : request.ID;
                    if (!IsSlowing(id)) continue;

                    EntityManager.DestroyEntity(e);
                    if (!_loggedFirst)
                    {
                        _loggedFirst = true;
                        Mod.Log($"Blocked floor mess (appliance {id}); further blocks are not logged");
                    }
                }
            }
        }

        private bool IsSlowing(int id)
        {
            if (_slowCache.TryGetValue(id, out bool slow)) return slow;

            slow = false;
            if (GameData.Main != null && GameData.Main.TryGet<Appliance>(id, out var appliance)
                && appliance.Properties != null)
            {
                foreach (var prop in appliance.Properties)
                {
                    if (prop is CSlowPlayer s && s.Factor < 1f)
                    {
                        slow = true;
                        break;
                    }
                }
            }
            else
            {
                // Unknown appliance: let the game handle it rather than guess.
                Mod.Log($"Mess appliance {id} not found in GameData, leaving it alone");
            }

            _slowCache[id] = slow;
            return slow;
        }
    }
}
