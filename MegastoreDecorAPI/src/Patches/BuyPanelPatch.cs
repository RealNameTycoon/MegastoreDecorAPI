using HarmonyLib;
using MegastoreDecorAPI.Core;

namespace MegastoreDecorAPI.Patches
{
    [HarmonyPatch]
    public static class BuyPanelPatch
    {
        [HarmonyPatch(typeof(BuyPanel), "AddItemToCart")]
        [HarmonyPrefix]
        private static void EnsureCustomPools(ProductType type)
        {
            if (!DecorGameBridge.IsCustomProduct(type))
            {
                return;
            }

            DecorGameBridge.InjectProductPool(SingletonBehaviour<ProductPool>.Instance);
            DecorGameBridge.InjectFurniturePool(SingletonBehaviour<FurniturePool>.Instance);
        }
    }
}
