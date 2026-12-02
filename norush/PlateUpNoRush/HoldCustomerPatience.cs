using System.Collections.Generic;
using Kitchen;
using KitchenMods;
using Unity.Collections;
using Unity.Entities;

namespace PlateUpNoRush
{
    /// <summary>
    /// Keeps seated customer groups from running out of patience.
    ///
    /// Vanilla UpdateCustomerImpatience drains each group's CPatience (clamped at 0); at &lt;= 0 the group
    /// gets CGroupStartLeaving and a CLoseLifeEvent is created (or its table breaks with DestroyTableIfLeave).
    /// This system runs just before it and lifts an almost-empty timer to PatienceFloor.Customer, more than
    /// this frame's drain, so the bar drains and then sits at empty while the group stays.
    ///
    /// Runs in the simulation, i.e. on the host; clients only see the result.
    /// </summary>
    // After CustomersOnFireLosePatience: it also drains patience, so it must not run between this guard
    // and UpdateCustomerImpatience.
    [UpdateAfter(typeof(CustomersOnFireLosePatience))]
    [UpdateBefore(typeof(UpdateCustomerImpatience))]
    public class HoldCustomerPatience : GenericSystemBase, IModSystem
    {
        private EntityQuery _groups;
        private EntityQuery _players;
        private bool _loggedFirst;

        /// <summary>Groups lifted this frame and their floor; read by CapCustomerPatience.</summary>
        internal readonly List<(Entity Entity, float Floor)> Held = new List<(Entity, float)>();

        protected override void Initialise()
        {
            base.Initialise();
            _groups = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<CCustomerGroup>(),
                    ComponentType.ReadWrite<CPatience>(),
                    ComponentType.ReadOnly<CCustomerSettings>(),
                },
                None = new[]
                {
                    ComponentType.ReadOnly<CGroupLeaving>(),
                    ComponentType.ReadOnly<CGroupStartLeaving>(),
                },
            });
            _players = GetEntityQuery(ComponentType.ReadOnly<CPlayer>());
            RequireForUpdate(_groups);
        }

        protected override void OnUpdate()
        {
            Held.Clear();
            float dt = Time.DeltaTime;
            float playerFactor = DifficultyHelpers.PatiencePlayerCountModifier(_players.CalculateEntityCount());

            using (var entities = _groups.ToEntityArray(Allocator.Temp))
            {
                foreach (var e in entities)
                {
                    var patience = EntityManager.GetComponentData<CPatience>(e);
                    if (!patience.Active) continue;

                    float phaseSeconds = EntityManager.GetComponentData<CCustomerSettings>(e).Patience[patience.Reason];
                    if (phaseSeconds <= 0f) continue;

                    float floor = PatienceFloor.Customer(dt, playerFactor, phaseSeconds);
                    if (patience.RemainingTime >= floor) continue;

                    patience.RemainingTime = floor;
                    EntityManager.SetComponentData(e, patience);
                    Held.Add((e, floor));
                    if (!_loggedFirst)
                    {
                        _loggedFirst = true;
                        Mod.Log("Held customer patience at zero; further holds are not logged");
                    }
                }
            }
        }
    }

    /// <summary>
    /// Runs after UpdateCustomerImpatience and puts every timer HoldCustomerPatience lifted back to
    /// PatienceFloor.Minimum, so the bar stays empty even when the floor was larger than the real drain
    /// (e.g. after a frame hitch). A timer vanilla raised meanwhile (patience reset) is above its floor and
    /// is left alone.
    /// </summary>
    [UpdateAfter(typeof(UpdateCustomerImpatience))]
    public class CapCustomerPatience : GenericSystemBase, IModSystem
    {
        private HoldCustomerPatience _hold;

        protected override void Initialise()
        {
            base.Initialise();
            _hold = World.GetOrCreateSystem<HoldCustomerPatience>();
        }

        protected override void OnUpdate()
        {
            foreach (var (e, floor) in _hold.Held)
            {
                if (!EntityManager.Exists(e) || !EntityManager.HasComponent<CPatience>(e)) continue;
                var patience = EntityManager.GetComponentData<CPatience>(e);
                if (!patience.Active || patience.RemainingTime > floor) continue;
                patience.RemainingTime = PatienceFloor.Minimum;
                EntityManager.SetComponentData(e, patience);
            }
            _hold.Held.Clear();
        }
    }
}
