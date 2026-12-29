using HarmonyLib;
using KingdomBorders.Core;
using SandBox.ViewModelCollection.Nameplate;

namespace KingdomBorders.Patches;

// KB-FEATURE: town names hidden above a camera height | gate: setting:TownNameplateHideHeight | Postfix: vanilla decides first, then towns are switched off
[HarmonyPatch(typeof(SettlementNameplateVM), "DetermineIsVisibleOnMap")]
internal class SettlementNameplateVMPatch
{
    private static readonly AccessTools.FieldRef<SettlementNameplateVM, bool> BindIsVisibleOnMap =
        AccessTools.FieldRefAccess<SettlementNameplateVM, bool>("_bindIsVisibleOnMap");

    private static volatile bool _hide;

    // Once per frame from SubModule: keeps the settings off the TWParallel worker threads, where vanilla calls the target.
    internal static void Update(float cameraHeight)
    {
        int limit = ModSettings.TownNameplateHideHeight;
        _hide = limit > 0 && cameraHeight > limit;
    }

    private static void Postfix(SettlementNameplateVM __instance)
    {
        if (!_hide || __instance?.Settlement == null || !__instance.Settlement.IsTown) return;
        BindIsVisibleOnMap(__instance) = false;
    }
}
