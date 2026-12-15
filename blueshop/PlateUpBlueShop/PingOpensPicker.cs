using Kitchen;
using KitchenData;
using KitchenMods;
using Unity.Entities;

namespace PlateUpBlueShop
{
    /// <summary>
    /// A real ping (Notify) on an opened, for-sale, changeable blueprint card opens the picker for the
    /// local player who pinged it.
    ///
    /// Runs before ShowPingedApplianceInfo, which (with the default RequirePingForBlueprintInfo = false)
    /// turns a mere Look at a blueprint into a Notify. Here the attempt still has its original type, so
    /// looking never opens the menu. Performing marks the attempt Performed, which makes the vanilla
    /// popup system skip it, so a real ping shows the menu instead of the popup.
    /// </summary>
    [UpdateBefore(typeof(ShowPingedApplianceInfo))]
    public class PingOpensPicker : InteractionSystem, IModSystem
    {
        private CApplianceBlueprint _blueprint;
        private int _playerId;

        protected override InteractionType RequiredType => InteractionType.Notify;

        protected override InteractionMode RequiredMode => InteractionMode.Appliances;

        protected override bool IsPossible(ref InteractionData data)
        {
            if (PickerBridge.IsBusy || !Has<SKitchenMarker>())
                return false;
            if (!Require(data.Target, out _blueprint) || !Require(data.Target, out CForSale sale))
                return false;
            if (!GameData.Main.TryGet<Appliance>(_blueprint.Appliance, out var appliance))
                return false;
            if (!BlueprintRules.IsChangeable(sale.Price, (int)appliance.ShoppingTags))
                return false;
            if (!Require(data.Interactor, out CPlayer player) || !IsLocal(player.ID))
                return false;
            _playerId = player.ID;
            return true;
        }

        protected override void Perform(ref InteractionData data)
        {
            PickerBridge.Open(_playerId, data.Target, _blueprint.Appliance);
        }

        private static bool IsLocal(int playerId)
        {
            try
            {
                return Players.Main.Get(playerId).IsLocalUser;
            }
            catch
            {
                return false;
            }
        }
    }
}
