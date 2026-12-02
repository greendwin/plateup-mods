using Kitchen;
using KitchenData;
using KitchenMods;
using Unity.Collections;
using Unity.Entities;

namespace PlateUpNoRush
{
    /// <summary>
    /// Keeps the queue's patience timer from running out.
    ///
    /// Vanilla UpdateQueuePatience drains the CPatience on the SQueueMarker singleton while customers wait
    /// at the front door, and when it drops below zero it resets the timer and creates a CLoseLifeEvent.
    /// This system runs just before it and lifts an almost-empty timer to PatienceFloor.Queue, more than
    /// this frame's drain, so the bar drains and then sits at empty without ever costing a life.
    ///
    /// Runs in the simulation, i.e. on the host; clients only see the result.
    /// </summary>
    [UpdateBefore(typeof(UpdateQueuePatience))]
    public class HoldQueuePatience : GenericSystemBase, IModSystem
    {
        private EntityQuery _marker;
        private EntityQuery _players;
        private EntityQuery _boosts;
        private bool _loggedFirst;

        /// <summary>Floor the queue timer was lifted to this frame (0 = not lifted); read by CapQueuePatience.</summary>
        internal float HeldFloor;

        protected override void Initialise()
        {
            base.Initialise();
            _marker = GetEntityQuery(ComponentType.ReadOnly<SQueueMarker>(), ComponentType.ReadWrite<CPatience>());
            _players = GetEntityQuery(ComponentType.ReadOnly<CPlayer>());
            _boosts = GetEntityQuery(ComponentType.ReadOnly<UpdateQueuePatience.CQueuePatienceBoost>());
            RequireForUpdate(_marker);
        }

        protected override void OnUpdate()
        {
            HeldFloor = 0f;
            if (GameData.Main == null) return;

            Entity marker = _marker.GetSingletonEntity();
            var patience = EntityManager.GetComponentData<CPatience>(marker);
            if (!patience.Active) return;

            // Negative boosts add drain in vanilla (num6 -= boost); positive ones only reduce it.
            float extraDrain = 0f;
            using (var boosts = _boosts.ToComponentDataArray<UpdateQueuePatience.CQueuePatienceBoost>(Allocator.Temp))
            {
                foreach (var b in boosts)
                    if (b.Seconds < 0f) extraDrain -= b.Seconds;
            }

            float playerFactor = DifficultyHelpers.PatiencePlayerCountModifier(_players.CalculateEntityCount());
            float floor = PatienceFloor.Queue(Time.DeltaTime, patience.LastUpdateRate, playerFactor, extraDrain,
                GameData.Main.Difficulty.QueuePatienceTime);
            if (patience.RemainingTime >= floor) return;

            patience.RemainingTime = floor;
            EntityManager.SetComponentData(marker, patience);
            HeldFloor = floor;
            if (!_loggedFirst)
            {
                _loggedFirst = true;
                Mod.Log("Held queue patience at zero; further holds are not logged");
            }
        }
    }

    /// <summary>
    /// Runs after UpdateQueuePatience and puts a timer HoldQueuePatience lifted back to
    /// PatienceFloor.Minimum, so the bar stays empty even when the floor was larger than the real drain.
    /// A timer vanilla reset meanwhile (inactive, or back to full) is left alone.
    /// </summary>
    [UpdateAfter(typeof(UpdateQueuePatience))]
    public class CapQueuePatience : GenericSystemBase, IModSystem
    {
        private HoldQueuePatience _hold;
        private EntityQuery _marker;

        protected override void Initialise()
        {
            base.Initialise();
            _hold = World.GetOrCreateSystem<HoldQueuePatience>();
            _marker = GetEntityQuery(ComponentType.ReadOnly<SQueueMarker>(), ComponentType.ReadWrite<CPatience>());
            RequireForUpdate(_marker);
        }

        protected override void OnUpdate()
        {
            float floor = _hold.HeldFloor;
            _hold.HeldFloor = 0f;
            if (floor <= 0f) return;

            Entity marker = _marker.GetSingletonEntity();
            var patience = EntityManager.GetComponentData<CPatience>(marker);
            if (!patience.Active || patience.RemainingTime > floor) return;
            patience.RemainingTime = PatienceFloor.Minimum;
            EntityManager.SetComponentData(marker, patience);
        }
    }
}
