using HarmonyLib;
using MegastoreDecorAPI.Core;

namespace MegastoreDecorAPI.Patches
{
    [HarmonyPatch]
    public static class OrderManagerPatch
    {
        [HarmonyPatch(typeof(OrderManager), "CanAddOrder")]
        [HarmonyPrefix]
        private static void EnsurePoolsForOrderValidation()
        {
            DecorGameBridge.InjectProductPool(SingletonBehaviour<ProductPool>.Instance);
            DecorGameBridge.InjectFurniturePool(SingletonBehaviour<FurniturePool>.Instance);
        }

        [HarmonyPatch(typeof(OrderManager), "AddOrder")]
        [HarmonyPrefix]
        private static void EnsurePoolsForOrderCreation()
        {
            DecorGameBridge.InjectProductPool(SingletonBehaviour<ProductPool>.Instance);
            DecorGameBridge.InjectFurniturePool(SingletonBehaviour<FurniturePool>.Instance);
        }
    }
}
