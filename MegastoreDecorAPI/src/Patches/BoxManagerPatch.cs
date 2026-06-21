using HarmonyLib;
using MegastoreDecorAPI.Core;
using UnityEngine;

namespace MegastoreDecorAPI.Patches
{
    [HarmonyPatch]
    public static class BoxManagerPatch
    {
        [HarmonyPatch(typeof(BoxManager), "Initialize")]
        [HarmonyPrefix]
        private static void CleanupMissingCustomBoxes(BoxManager __instance)
        {
            DecorGameBridge.CleanupMissingCustomBoxData(__instance);
        }

        [HarmonyPatch(typeof(BoxManager), "SpawnBox", new[] { typeof(FurnitureType), typeof(Vector3), typeof(Vector3), typeof(int) })]
        [HarmonyPrefix]
        private static bool SpawnCustomFurnitureBox(BoxManager __instance, FurnitureType type, Vector3 position, Vector3 eulerRotation, ref Box __result)
        {
            if (!DecorGameBridge.IsCustomFurniture(type))
            {
                return true;
            }

            __result = DecorGameBridge.SpawnCustomFurnitureBox(__instance, type, position, eulerRotation);
            return false;
        }
    }
}
