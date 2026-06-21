using HarmonyLib;
using MegastoreDecorAPI.Core;

namespace MegastoreDecorAPI.Patches
{
    [HarmonyPatch]
    internal static class FurniturePatch
    {
        [HarmonyPatch(typeof(Furniture), "SavePosition")]
        [HarmonyPostfix]
        private static void SaveCustomDecorInstanceScale(Furniture __instance)
        {
            ModdedFurniture moddedFurniture = __instance as ModdedFurniture;
            if (moddedFurniture != null && moddedFurniture.Decor != null)
            {
                moddedFurniture.SaveInstanceScale();
                moddedFurniture.SaveFreeplaceState();
            }
        }
    }
}
