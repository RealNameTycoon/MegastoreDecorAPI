using HarmonyLib;
using MegastoreDecorAPI.Core;

namespace MegastoreDecorAPI.Patches
{
    [HarmonyPatch]
    public static class ProductPoolPatch
    {
        [HarmonyPatch(typeof(ProductPool), "GetAnyProductData")]
        [HarmonyPrefix]
        private static bool GetCustomAnyProductData(ProductType type, ref ProductData __result)
        {
            DecorData decor = DecorGameBridge.Get(type);
            if (decor == null)
            {
                if (DecorGameBridge.IsCustomProduct(type))
                {
                    __result = DecorGameBridge.CreateMissingDecorProductData((int)type);
                    return false;
                }

                return true;
            }

            __result = DecorGameBridge.CreateProductData(decor);
            return false;
        }

        [HarmonyPatch(typeof(ProductPool), "GetFurnitureData")]
        [HarmonyPrefix]
        private static bool GetCustomFurnitureData(FurnitureType type, ref ProductData __result)
        {
            DecorData decor = DecorGameBridge.Get(type);
            if (decor == null)
            {
                if (DecorGameBridge.IsCustomFurniture(type))
                {
                    __result = DecorGameBridge.CreateMissingDecorProductData((int)type);
                    return false;
                }

                return true;
            }

            __result = DecorGameBridge.CreateProductData(decor);
            return false;
        }

        [HarmonyPatch(typeof(ProductPool), "HasProductData")]
        [HarmonyPrefix]
        private static bool HasCustomProductData(ProductType type, ref bool __result)
        {
            if (!DecorGameBridge.IsCustomProduct(type))
            {
                return true;
            }

            __result = DecorGameBridge.Get(type) != null;
            return false;
        }
    }
}
