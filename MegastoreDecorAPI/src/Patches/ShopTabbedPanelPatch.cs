using HarmonyLib;
using MegastoreDecorAPI.Core;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace MegastoreDecorAPI.Patches
{
    [HarmonyPatch]
    internal static class ShopTabbedPanelPatch
    {
        [HarmonyPatch(typeof(ShopTabbedPanel), "ApplyFilter")]
        [HarmonyPostfix]
        private static void ShowOnlyFurnitureTabForDecorPacks(ShopTabbedPanel __instance, ProductGroup productGroup)
        {
            bool isDecorPack = productGroup == ProductGroupExtensions.MODDED;
            IList windows = GetBaseField(__instance, "windows") as IList;
            IList buttons = GetBaseField(__instance, "buttons") as IList;
            if (windows == null || buttons == null)
            {
                return;
            }

            int shelvesIndex = -1;
            for (int i = 0; i < windows.Count; i++)
            {
                if (windows[i] is ShelvesWindow)
                {
                    shelvesIndex = i;
                    break;
                }
            }

            if (shelvesIndex < 0)
            {
                return;
            }

            for (int i = 0; i < buttons.Count; i++)
            {
                Button button = buttons[i] as Button;
                if (button != null)
                {
                    bool enabled = !isDecorPack || i == shelvesIndex;
                    button.gameObject.SetActive(true);
                    button.interactable = enabled;
                    SetButtonVisualEnabled(button.gameObject, enabled);
                }
            }

            if (isDecorPack)
            {
                __instance.SelectButton(shelvesIndex, instant: true);
            }
        }

        private static object GetBaseField(object instance, string fieldName)
        {
            FieldInfo field = typeof(TabbedPanel).GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            return field == null ? null : field.GetValue(instance);
        }

        private static void SetButtonVisualEnabled(GameObject buttonObject, bool enabled)
        {
            CanvasGroup canvasGroup = buttonObject.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = buttonObject.AddComponent<CanvasGroup>();
            }

            canvasGroup.alpha = enabled ? 1f : 0.42f;
        }
    }
}
