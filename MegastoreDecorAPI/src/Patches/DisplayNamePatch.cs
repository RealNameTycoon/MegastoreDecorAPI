using HarmonyLib;
using MegastoreDecorAPI.Core;
using TMPro;

namespace MegastoreDecorAPI.Patches
{
    [HarmonyPatch]
    public static class DisplayNamePatch
    {
        [HarmonyPatch(typeof(CartItem), "Repaint")]
        [HarmonyPostfix]
        private static void CartItemName(CartItem __instance, ProductType type)
        {
            SetProductName(__instance, "productNameText", type);
        }

        [HarmonyPatch(typeof(ShelfUI), "Repaint")]
        [HarmonyPostfix]
        private static void ShelfItemName(ShelfUI __instance, ProductData data)
        {
            if (data != null)
            {
                SetProductName(__instance, "productName", data.type);
            }
        }

        [HarmonyPatch(typeof(LoadingDockProductRow), "Repaint")]
        [HarmonyPostfix]
        private static void LoadingDockName(LoadingDockProductRow __instance, ProductType type)
        {
            SetProductName(__instance, "productNameText", type);
        }

        [HarmonyPatch(typeof(BoxContentRow), "Repaint")]
        [HarmonyPostfix]
        private static void BoxContentName(BoxContentRow __instance, ProductType type)
        {
            SetProductName(__instance, "productNameText", type);
        }

        [HarmonyPatch(typeof(BoxInfoWindow), "Open", new[] { typeof(ProductData), typeof(int) })]
        [HarmonyPostfix]
        private static void BoxInfoName(BoxInfoWindow __instance, ProductData data)
        {
            if (data != null)
            {
                SetProductName(__instance, "productName", data.type);
            }
        }

        private static void SetProductName(object instance, string fieldName, ProductType type)
        {
            DecorData decor = DecorGameBridge.Get(type);
            if (decor == null)
            {
                return;
            }

            TextMeshProUGUI text = ReflectionUtils.GetField(instance, fieldName) as TextMeshProUGUI;
            if (text != null)
            {
                text.text = decor.displayName;
            }
        }
    }
}
