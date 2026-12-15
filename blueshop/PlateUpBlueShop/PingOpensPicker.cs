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

        // DIAG: temporary tracing of why a ping is rejected.
        protected override bool ShouldAct(ref InteractionData interaction_data)
        {
            bool r = base.ShouldAct(ref interaction_data);
            if (interaction_data.Attempt.Type == InteractionType.Notify)
                Mod.Log($"DIAG ShouldAct type={interaction_data.Attempt.Type} mode={interaction_data.Attempt.Mode} held={interaction_data.Attempt.IsHeld} result={interaction_data.Attempt.Result} -> {r}");
            return r;
        }

        protected override bool IsPossible(ref InteractionData data)
        {
            bool notify = data.Attempt.Type == InteractionType.Notify;
            if (PickerBridge.IsBusy || !Has<SKitchenMarker>())
                return Diag(notify, $"busy={PickerBridge.IsBusy} kitchen={Has<SKitchenMarker>()}");
            if (!Require(data.Target, out _blueprint) || !Require(data.Target, out CForSale sale))
                return Diag(notify, $"not a for-sale blueprint (bp={Has<CApplianceBlueprint>(data.Target)} sale={Has<CForSale>(data.Target)})");
            if (!GameData.Main.TryGet<Appliance>(_blueprint.Appliance, out var appliance))
                return Diag(notify, $"unknown appliance {_blueprint.Appliance}");
            if (!BlueprintRules.IsChangeable(sale.Price, (int)appliance.ShoppingTags))
                return Diag(notify, $"not changeable price={sale.Price} tags={appliance.ShoppingTags}");
            if (!Require(data.Interactor, out CPlayer player) || !IsLocal(player.ID))
                return Diag(notify, $"not local player");
            _playerId = player.ID;
            Mod.Log("DIAG possible");
            return true;
        }

        private static bool Diag(bool notify, string why)
        {
            if (notify)
                Mod.Log("DIAG rejected: " + why);
            return false;
        }

        protected override void Perform(ref InteractionData data)
        {
            Mod.Log("DIAG perform");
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
