using HarmonyLib;
using MegastoreDecorAPI.Core;

namespace MegastoreDecorAPI.Patches
{
    [HarmonyPatch]
    public static class BoxPatch
    {
        [HarmonyPatch(typeof(Box), "UnBoxFurniture")]
        [HarmonyPrefix]
        private static bool UnboxCustomFurniture(Box __instance)
        {
            if (!DecorGameBridge.TryUnboxCustomFurniture(__instance))
            {
                return true;
            }

            return false;
        }
    }
}
