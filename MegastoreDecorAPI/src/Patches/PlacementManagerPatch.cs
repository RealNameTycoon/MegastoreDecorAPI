using HarmonyLib;
using MegastoreDecorAPI.Core;

namespace MegastoreDecorAPI.Patches
{
    [HarmonyPatch]
    internal static class PlacementManagerPatch
    {
        [HarmonyPatch(typeof(PlacementManager), "Update")]
        [HarmonyPrefix]
        private static bool LetFreeplaceControlModdedFurniture()
        {
            return !ModdedFreeplaceController.IsActive;
        }

        [HarmonyPatch(typeof(PlacementManager), "RotateWheel")]
        [HarmonyPrefix]
        private static bool SkipRotateWheelDuringFreeplaceScrollControls()
        {
            return !DecorEditorController.IsEditing && !ModdedFreeplaceController.IsUsingScrollControl;
        }

        [HarmonyPatch(typeof(PlacementManager), "Place")]
        [HarmonyPrefix]
        private static bool PlaceModdedFurnitureWhenOnlyCollisionBlocked(PlacementManager __instance)
        {
            Moveable moveable = ReflectionUtils.GetField(__instance, "objectToMove") as Moveable;
            if (moveable == null)
            {
                return true;
            }

            ModdedFurniture furniture = moveable.MovedObject as ModdedFurniture;
            if (furniture == null || furniture.Decor == null || furniture.Decor.isWallDecoration)
            {
                return true;
            }

            if (moveable.IsValid)
            {
                return true;
            }

            object validLayerObject = ReflectionUtils.GetField(moveable, "isInValidLayer");
            bool isInValidLayer = validLayerObject is bool && (bool)validLayerObject;
            if (!moveable.IsStationary || !isInValidLayer)
            {
                return true;
            }

            MegastoreDecorAPI.LogDebug("Placing modded floor decor while ignoring collision-only validation block: " + furniture.Decor.displayName);
            ReflectionUtils.Invoke(__instance, "PlaceMoveable", false);
            return false;
        }
    }
}
