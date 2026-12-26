using HarmonyLib;
using UnityEngine;

namespace BetterSupermarketTogether;

// Capture existing local UI lifetimes rather than scanning scene objects in Update.
[HarmonyPatch(typeof(LogisticsDesk),"ManualEnable")]
internal static class PartnerLogistics
{
    private static void Postfix(LogisticsDesk __instance)=>BetterSupermarketPlugin.Instance?.Companion?.PartnerDesk(__instance.canvasOBJ);
}
[HarmonyPatch(typeof(StatisticsDesk),"ManualEnable")]
internal static class PartnerStats
{
    private static void Postfix(StatisticsDesk __instance)=>BetterSupermarketPlugin.Instance?.Companion?.PartnerDesk(__instance.canvasOBJ);
}
[HarmonyPatch(typeof(OrderingDevice),"OnEnable")]
internal static class PartnerShopping
{
    private static void Postfix(OrderingDevice __instance)=>BetterSupermarketPlugin.Instance?.Companion?.PartnerDesk(__instance.canvasOBJ);
}
[HarmonyPatch(typeof(ManufacturingDesk),"EnableBehaviour")]
internal static class PartnerProduction
{
    private static void Postfix(ManufacturingDesk __instance)=>BetterSupermarketPlugin.Instance?.Companion?.PartnerDesk(__instance.canvasOBJ);
}
[HarmonyPatch(typeof(Builder_Main),"Update")]
internal static class PartnerBuilding
{
    private static void Postfix(Builder_Main __instance)
    {
        if(__instance.canvasBuilderOBJ!=null && __instance.canvasBuilderOBJ.activeInHierarchy)
            BetterSupermarketPlugin.Instance?.Companion?.PartnerBuilder(__instance.canvasBuilderOBJ);
    }
}
[HarmonyPatch(typeof(Data_Container),"AddItemToCheckout")]
internal static class PartnerCheckout
{
    private static void Postfix(Data_Container __instance)=>BetterSupermarketPlugin.Instance?.Companion?.PartnerScan(__instance);
}
[HarmonyPatch(typeof(DemolishableManager),"CmdDemolishItem")]
internal static class PartnerDemolition
{
    private static void Postfix()=>BetterSupermarketPlugin.Instance?.Companion?.PartnerRubble();
}
