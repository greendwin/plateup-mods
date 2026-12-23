using Kitchen;
using KitchenMods;
using Unity.Entities;

namespace PlateUpKeepGarage
{
    /// <summary>
    /// Lets crates still waiting in the inbox queue when HQ is left queue up again on the next visit.
    ///
    /// The inbox shows one crate at a time. Vanilla SetUpItems marks the others CInInboxQueue and skips
    /// marked crates when it fills the queue. The queue itself lives on the inbox entity, which is
    /// destroyed with the scene, but the mark stays on the crate, so the crate would be in no queue and
    /// stay hidden until the game is restarted. HQ keeps running during the transition fade, so with two
    /// returned crates the second one always hit this.
    ///
    /// Runs just before ClearScene destroys the inboxes, like vanilla CleanUpItems.
    /// </summary>
    // The mod loader reads UpdateInGroup from here to pick the group.
    [UpdateInGroup(typeof(GameTransitionsCleanupGroup))]
    [UpdateBefore(typeof(ClearScene))]
    public class RequeueInboxCrates : FranchiseCleanupSystem, IModSystem
    {
        private EntityQuery _queued;

        protected override void Initialise()
        {
            base.Initialise();
            _queued = GetEntityQuery(typeof(CPersistentItem), typeof(SetUpItems.CInInboxQueue));
        }

        protected override void OnUpdate() =>
            EntityManager.RemoveComponent<SetUpItems.CInInboxQueue>(_queued);
    }
}
