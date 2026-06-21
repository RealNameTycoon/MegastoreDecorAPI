using HarmonyLib;
using MegastoreDecorAPI.Core;

namespace MegastoreDecorAPI.Patches
{
    [HarmonyPatch]
    internal static class PlacementStarterPatch
    {
        private const float CustomDecorInteractionDistance = 12f;

        [HarmonyPatch(typeof(Interactable), "GetInteractionDistance")]
        [HarmonyPostfix]
        private static void ExtendInteractionDistanceForCustomDecor(Interactable __instance, ref float __result)
        {
            PlacementStarter starter = __instance as PlacementStarter;
            if (starter == null)
            {
                return;
            }

            Furniture furniture = ReflectionUtils.GetField(starter, "parentFurniture") as Furniture;
            ModdedFurniture moddedFurniture = furniture as ModdedFurniture;
            if (moddedFurniture != null && moddedFurniture.Decor != null)
            {
                __result = CustomDecorInteractionDistance;
            }
        }
    }
}
