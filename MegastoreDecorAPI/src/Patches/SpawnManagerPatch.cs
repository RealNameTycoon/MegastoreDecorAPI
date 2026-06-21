using HarmonyLib;
using MegastoreDecorAPI.Core;

namespace MegastoreDecorAPI.Patches
{
    [HarmonyPatch]
    public static class SpawnManagerPatch
    {
        [HarmonyPatch(typeof(ProductPool), "Awake")]
        [HarmonyPostfix]
        private static void InjectProductData(ProductPool __instance)
        {
            DecorGameBridge.InjectProductPool(__instance);
        }

        [HarmonyPatch(typeof(FurniturePool), "GetFurniture")]
        [HarmonyPrefix]
        private static bool GetCustomFurnitureInstance(FurniturePool __instance, FurnitureType type, ref Furniture __result)
        {
            if (DecorGameBridge.IsCustomFurniture(type))
            {
                DecorGameBridge.InjectFurniturePool(__instance);
                __result = DecorGameBridge.CreateCustomFurnitureInstance(__instance, type);
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(SpawnManager), "Initialize")]
        [HarmonyPrefix]
        private static void EnsurePoolsBeforeSaveLoad()
        {
            DecorGameBridge.InjectProductPool(SingletonBehaviour<ProductPool>.Instance);
            DecorGameBridge.InjectFurniturePool(SingletonBehaviour<FurniturePool>.Instance);
            DecorGameBridge.CleanupMissingCustomFurnitureData();
        }

        [HarmonyPatch(typeof(SpawnManager), "Initialize")]
        [HarmonyPostfix]
        private static void InitializeSavedCustomFurniture(SpawnManager __instance)
        {
            DecorGameBridge.InitializeSavedFurniture(__instance);
        }
    }
}
