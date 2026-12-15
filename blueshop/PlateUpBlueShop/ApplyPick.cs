using System.Collections.Generic;
using Kitchen;
using Kitchen.ShopBuilder;
using KitchenData;
using KitchenMods;
using Unity.Collections;
using Unity.Entities;

namespace PlateUpBlueShop
{
    /// <summary>
    /// The ECS side of the picker, on the host:
    /// - fills the menu's entries from the shop builder pool once a ping opened it;
    /// - asks the menu to close when the card is gone, no longer for sale, or the kitchen was left;
    /// - applies a pick to the card (appliance, price, shown info), keeping its IsCopy flag.
    /// </summary>
    public class ApplyPick : GenericSystemBase, IModSystem
    {
        private EntityQuery _options;
        private EntityQuery _discounts;
        private int _diagFrames; // DIAG

        protected override void Initialise()
        {
            base.Initialise();
            _options = GetEntityQuery(typeof(CShopBuilderOption));
            _discounts = GetEntityQuery(typeof(CGrantsShopDiscount));
        }

        protected override void OnUpdate()
        {
            PickerMenu.EnsureExists();
            if (!PickerBridge.IsBusy)
                return;

            Entity card = PickerBridge.Card;
            if (_diagFrames++ < 3)
                Mod.Log($"DIAG ApplyPick kitchen={Has<SKitchenMarker>()} exists={EntityManager.Exists(card)} bp={EntityManager.Exists(card) && Has<CApplianceBlueprint>(card)} sale={EntityManager.Exists(card) && Has<CForSale>(card)} open={PickerBridge.IsOpen} entries={PickerBridge.Entries?.Count}");
            if (!CardIsValid(card))
            {
                PickerBridge.Picked = null;
                if (PickerBridge.IsOpen)
                    PickerBridge.CloseRequested = true;
                return;
            }

            if (PickerBridge.IsOpen && PickerBridge.Entries == null)
            {
                PickerBridge.Entries = BuildEntries(card);
                Mod.Log($"DIAG built {PickerBridge.Entries.Count} entries");
                _diagFrames = 0;
            }

            if (PickerBridge.Picked is PickerEntry picked)
            {
                PickerBridge.Picked = null;
                Apply(card, picked);
            }
        }

        private bool CardIsValid(Entity card) =>
            Has<SKitchenMarker>()
            && EntityManager.Exists(card)
            && Has<CApplianceBlueprint>(card)
            && Has<CForSale>(card);

        private List<PickerEntry> BuildEntries(Entity card)
        {
            var pool = new List<PoolOption>();
            using (var options = _options.ToComponentDataArray<CShopBuilderOption>(Allocator.Temp))
            {
                foreach (var o in options)
                    pool.Add(new PoolOption
                    {
                        Appliance = o.Appliance,
                        Tags = (int)o.Tags,
                        IsRemoved = o.IsRemoved,
                        SellAsUpgrade = o.SellAsUpgrade,
                        IsStaple = o.Staple != ShopStapleType.NonStaple,
                    });
            }

            var allowed = new List<(int, string, int)>();
            foreach (int id in BlueprintRules.AllowedAppliances(pool))
                if (GameData.Main.TryGet<Appliance>(id, out var a) && !string.IsNullOrEmpty(a.Name))
                    allowed.Add((id, a.Name, a.PurchaseCost));

            var blueprint = GetComponent<CApplianceBlueprint>(card);
            int cardPrice = GetComponent<CForSale>(card).Price;
            int currentBase = GameData.Main.TryGet<Appliance>(blueprint.Appliance, out var current) ? current.PurchaseCost : 0;

            var entries = BlueprintRules.BuildEntries(allowed, cardPrice, currentBase, DiscountMultiplier());
            if (entries.Count == 0)
                Mod.Log("The blueprint pool is empty");
            return entries;
        }

        private float DiscountMultiplier()
        {
            float multiplier = 1f;
            using (var discounts = _discounts.ToComponentDataArray<CGrantsShopDiscount>(Allocator.Temp))
                foreach (var d in discounts)
                    multiplier *= 1f - d.Amount;
            return multiplier;
        }

        private void Apply(Entity card, PickerEntry picked)
        {
            var blueprint = GetComponent<CApplianceBlueprint>(card);
            int oldAppliance = blueprint.Appliance;
            blueprint.Appliance = picked.Appliance;
            EntityManager.SetComponentData(card, blueprint);
            EntityManager.SetComponentData(card, new CForSale { Price = picked.Price });
            if (Require(card, out CShowApplianceInfo info))
            {
                info.Appliance = picked.Appliance;
                info.Price = picked.Price;
                EntityManager.SetComponentData(card, info);
            }
            Mod.Log($"Changed {NameOf(oldAppliance)} to {picked.Name} for ${picked.Price}");
        }

        private static string NameOf(int applianceId) =>
            GameData.Main.TryGet<Appliance>(applianceId, out var a) ? a.Name : applianceId.ToString();
    }
}
