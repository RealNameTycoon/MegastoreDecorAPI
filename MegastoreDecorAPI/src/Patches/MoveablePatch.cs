using HarmonyLib;
using MegastoreDecorAPI.Core;

namespace MegastoreDecorAPI.Patches
{
    [HarmonyPatch]
    internal static class MoveablePatch
    {
        [HarmonyPatch(typeof(Moveable), "OnTriggerEnter")]
        [HarmonyPrefix]
        private static bool IgnoreCollisionEnterForModdedFloorDecor(Moveable __instance)
        {
            return !ShouldIgnorePhysicalCollisions(__instance);
        }

        [HarmonyPatch(typeof(Moveable), "OnTriggerExit")]
        [HarmonyPrefix]
        private static bool IgnoreCollisionExitForModdedFloorDecor(Moveable __instance)
        {
            return !ShouldIgnorePhysicalCollisions(__instance);
        }

        [HarmonyPatch(typeof(Moveable), "get_IsValid")]
        [HarmonyPostfix]
        private static void ValidateModdedFloorDecorByFloorOnly(Moveable __instance, ref bool __result)
        {
            if (!ShouldIgnorePhysicalCollisions(__instance))
            {
                return;
            }

            object validLayerObject = ReflectionUtils.GetField(__instance, "isInValidLayer");
            bool isInValidLayer = validLayerObject is bool && (bool)validLayerObject;
            __result = __instance.IsStationary && isInValidLayer;
        }

        [HarmonyPatch(typeof(Moveable), "OnPlacementEnded")]
        [HarmonyPostfix]
        private static void SolidifyModdedDecorAfterPlacement(Moveable __instance, bool isCanceled)
        {
            ModdedFurniture furniture = __instance != null ? __instance.MovedObject as ModdedFurniture : null;
            if (furniture == null)
            {
                return;
            }

            DecorGameBridge.SetGhostLook(furniture, ghost: false);
            DecorGameBridge.RestoreMoveableSolidMaterials(furniture);
            DecorGameBridge.SetPlacedCollision(furniture, placed: !isCanceled);
            ModdedFreeplaceController.EndCurrentPlacement(!isCanceled);
        }

        private static bool ShouldIgnorePhysicalCollisions(Moveable moveable)
        {
            if (moveable == null)
            {
                return false;
            }

            ModdedFurniture furniture = moveable.MovedObject as ModdedFurniture;
            return furniture != null && furniture.Decor != null && !furniture.Decor.isWallDecoration;
        }
    }
}
