using Kitchen;
using KitchenMods;
using Unity.Entities;

namespace PlateUpMoreMoney
{
    /// <summary>
    /// Multiplies every increase of the restaurant's money by Mod.Ratio.
    ///
    /// Remembers the last SMoney.Amount it saw (the baseline). When the amount has risen, it adds
    /// (ratio - 1) x the rise on top, carrying the fractional part, so every income source is covered,
    /// including other mods'. Decreases (spending) are never touched.
    ///
    /// No bonus is given when SMoney first appears or its entity changes (save load, new run, and
    /// also each full save, which moves entities): that only sets the baseline. Starting money,
    /// Halloween treat money and the minimum top-up are removed from the rise through Exclude
    /// (see ExcludeGrants). The watcher must not run between a bracket's Before and After, or the
    /// grant would be multiplied before it is excluded, so it is ordered before every Before.
    ///
    /// Runs in the simulation, i.e. on the host; clients only see the result.
    /// </summary>
    [UpdateBefore(typeof(ExcludeStartingMoneyBefore))]
    [UpdateBefore(typeof(ExcludeMinimumMoneyBefore))]
    [UpdateBefore(typeof(ExcludeTreatMoneyBefore))]
    public class MultiplyEarnings : GenericSystemBase, IModSystem
    {
        private EntityQuery _money;
        private Entity _moneyEntity = Entity.Null;
        private int _baseline;
        private float _remainder;
        private bool _loggedFirst;

        protected override void Initialise()
        {
            base.Initialise();
            _money = GetEntityQuery(ComponentType.ReadWrite<SMoney>());
        }

        protected override void OnUpdate()
        {
            if (_money.IsEmptyIgnoreFilter)
            {
                _moneyEntity = Entity.Null;
                return;
            }

            Entity entity = _money.GetSingletonEntity();
            int amount = EntityManager.GetComponentData<SMoney>(entity).Amount;

            if (entity != _moneyEntity)
            {
                _moneyEntity = entity;
                _baseline = amount;
                _remainder = 0f;
                return;
            }

            int delta = amount - _baseline;
            int bonus = Earnings.Bonus(delta, Mod.Ratio, ref _remainder);
            if (bonus != 0)
            {
                amount += bonus;
                EntityManager.SetComponentData(entity, new SMoney { Amount = amount });
                if (!_loggedFirst)
                {
                    _loggedFirst = true;
                    Mod.Log($"Multiplied earnings: +{delta} became +{delta + bonus}; further ones are not logged");
                }
            }
            _baseline = amount;
        }

        /// <summary>Treats a money change made by another system as already seen, so it isn't multiplied.</summary>
        internal void Exclude(int change)
        {
            if (_moneyEntity == Entity.Null) return;
            _baseline += change;
        }
    }
}
