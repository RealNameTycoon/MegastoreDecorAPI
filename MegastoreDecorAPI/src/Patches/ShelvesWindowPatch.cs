using HarmonyLib;
using MegastoreDecorAPI.Core;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace MegastoreDecorAPI.Patches
{
    [HarmonyPatch]
    public static class ShelvesWindowPatch
    {
        [HarmonyPatch(typeof(ShelvesWindow), "RefreshShelves")]
        [HarmonyPostfix]
        private static void RefreshShelvesPostfix(ShelvesWindow __instance)
        {
            try
            {
                FieldInfo currentFilterField = typeof(ShelvesWindow).GetField("currentFilter", BindingFlags.NonPublic | BindingFlags.Instance);
                if (currentFilterField == null) return;

                ProductGroup currentFilter = (ProductGroup)currentFilterField.GetValue(__instance);

                if (currentFilter != ProductGroupExtensions.MODDED)
                {
                    return;
                }

                DecorGameBridge.InjectProductPool(SingletonBehaviour<ProductPool>.Instance);
                DecorGameBridge.InjectFurniturePool(SingletonBehaviour<FurniturePool>.Instance);

                FieldInfo shelfUIsField = typeof(ShelvesWindow).GetField("shelfUIs", BindingFlags.NonPublic | BindingFlags.Instance);
                if (shelfUIsField == null) return;

                List<ShelfUI> shelfUIs = (List<ShelfUI>)shelfUIsField.GetValue(__instance);
                if (shelfUIs == null) return;

                string selectedPackId = DecorPackRegistry.SelectedPackId;
                List<DecorData> decorations = DecorRegistry.GetCatalogEntriesByMod(selectedPackId);
                for (int i = decorations.Count - 1; i >= 0; i--)
                {
                    if (decorations[i] == null)
                    {
                        decorations.RemoveAt(i);
                    }
                }
                decorations.Sort(CompareDecorations);

                for (int i = 0; i < decorations.Count && i < shelfUIs.Count; i++)
                {
                    ShelfUI shelfUI = shelfUIs[i];
                    if (shelfUI == null) continue;

                    DecorData decor = decorations[i];

                    ProductData productData = DecorGameBridge.CreateProductData(decor);

                    shelfUI.gameObject.SetActive(true);
                    shelfUI.Repaint(productData);
                    ShelfVariantSelectorPatch.Configure(shelfUI, DecorRegistry.GetVariants(decor.catalogId, decor.modId));
                }

                for (int i = decorations.Count; i < shelfUIs.Count; i++)
                {
                    if (shelfUIs[i] != null)
                    {
                        shelfUIs[i].gameObject.SetActive(false);
                        ShelfVariantSelectorPatch.Clear(shelfUIs[i]);
                    }
                }
            }
            catch (System.Exception e)
            {
                MegastoreDecorAPI.Log.LogError(string.Format("Error in RefreshShelvesPostfix: {0}", e.Message));
            }
        }

        private static int CompareDecorations(DecorData a, DecorData b)
        {
            string aName = a == null || string.IsNullOrEmpty(a.catalogName) ? (a == null || string.IsNullOrEmpty(a.displayName) ? "" : a.displayName) : a.catalogName;
            string bName = b == null || string.IsNullOrEmpty(b.catalogName) ? (b == null || string.IsNullOrEmpty(b.displayName) ? "" : b.displayName) : b.catalogName;
            int nameCompare = string.Compare(aName, bName, System.StringComparison.OrdinalIgnoreCase);
            if (nameCompare != 0)
            {
                return nameCompare;
            }

            string aId = a == null || string.IsNullOrEmpty(a.id) ? "" : a.id;
            string bId = b == null || string.IsNullOrEmpty(b.id) ? "" : b.id;
            return string.Compare(aId, bId, System.StringComparison.OrdinalIgnoreCase);
        }
    }
}
