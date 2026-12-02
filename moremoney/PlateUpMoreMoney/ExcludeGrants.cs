using Kitchen;
using KitchenMods;
using Unity.Entities;

namespace PlateUpMoreMoney
{
    /// <summary>
    /// "Before" half of a bracket around a vanilla system that gives money which isn't earned
    /// (starting money, the minimum top-up): records SMoney.Amount. No RequireForUpdate, so it
    /// also records "no SMoney" and the "After" half can skip a newly created SMoney (that case is
    /// left to MultiplyEarnings' first-sighting rule).
    /// </summary>
    public abstract class MoneySnapshot : GenericSystemBase
    {
        private EntityQuery _money;

        /// <summary>SMoney.Amount at this system's last update, or int.MinValue if there was none.</summary>
        internal int Amount = int.MinValue;

        protected override void Initialise()
        {
            base.Initialise();
            _money = GetEntityQuery(ComponentType.ReadOnly<SMoney>());
        }

        protected int Read() => _money.IsEmptyIgnoreFilter
            ? int.MinValue
            : EntityManager.GetComponentData<SMoney>(_money.GetSingletonEntity()).Amount;

        protected override void OnUpdate() => Amount = Read();
    }

    /// <summary>
    /// "After" half: reads SMoney.Amount again and tells MultiplyEarnings to treat the change made by
    /// the bracketed system as already seen.
    /// </summary>
    public abstract class MoneyExclusion<TBefore> : MoneySnapshot where TBefore : MoneySnapshot
    {
        protected override void OnUpdate()
        {
            int before = World.GetOrCreateSystem<TBefore>().Amount;
            int after = Read();
            if (before != int.MinValue && after != int.MinValue && after != before)
                World.GetOrCreateSystem<MultiplyEarnings>().Exclude(after - before);
        }
    }

    [UpdateBefore(typeof(ProvideStartingMoney))]
    public class ExcludeStartingMoneyBefore : MoneySnapshot, IModSystem { }

    [UpdateAfter(typeof(ProvideStartingMoney))]
    public class ExcludeStartingMoneyAfter : MoneyExclusion<ExcludeStartingMoneyBefore>, IModSystem { }

    [UpdateBefore(typeof(GrantMinimumMoney))]
    public class ExcludeMinimumMoneyBefore : MoneySnapshot, IModSystem { }

    [UpdateAfter(typeof(GrantMinimumMoney))]
    public class ExcludeMinimumMoneyAfter : MoneyExclusion<ExcludeMinimumMoneyBefore>, IModSystem { }

    [UpdateBefore(typeof(ProvideTreatMoney))]
    public class ExcludeTreatMoneyBefore : MoneySnapshot, IModSystem { }

    [UpdateAfter(typeof(ProvideTreatMoney))]
    public class ExcludeTreatMoneyAfter : MoneyExclusion<ExcludeTreatMoneyBefore>, IModSystem { }
}
