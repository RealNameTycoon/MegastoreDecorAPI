using HarmonyLib;
using MegastoreDecorAPI.Core;

namespace MegastoreDecorAPI.Patches
{
    /// <summary>
    /// Patches to ensure customers don't try to buy modded furniture.
    /// </summary>
    [HarmonyPatch]
    public static class StockManagerPatch
    {
        /// <summary>
        /// Filter out Modded group shelves from customer selection.
        /// </summary>
        [HarmonyPatch(typeof(StockManager), "GetRandomShelf")]
        [HarmonyPostfix]
        private static void FilterModdedShelvesPostfix(ref Shelf __result, Customer customer)
        {
            try
            {
                // If the result is a shelf with Modded group products, return null
                if (__result != null && __result.ContainedType != ProductType.NONE)
                {
                    ProductData productData = SingletonBehaviour<ProductPool>.Instance.GetProductData(__result.ContainedType);
                    if (productData != null && productData.productGroup == ProductGroupExtensions.MODDED)
                    {
                        // This is a Modded shelf - customers shouldn't use it
                        __result = null;
                    }
                }
            }
            catch (System.Exception e)
            {
                MegastoreDecorAPI.Log.LogError(string.Format("Error in FilterModdedShelvesPostfix: {0}", e.Message));
            }
        }
    }
}