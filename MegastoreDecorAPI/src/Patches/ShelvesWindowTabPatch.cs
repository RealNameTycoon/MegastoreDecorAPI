using HarmonyLib;
using MegastoreDecorAPI.Core;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace MegastoreDecorAPI.Patches
{
    [HarmonyPatch]
    public static class ShelvesWindowTabPatch
    {
        private static bool _tabAdded = false;

        [HarmonyPatch(typeof(ShopTabbedPanel), "Initialize")]
        [HarmonyPrefix]
        private static void AddPackFilterButtons(ShopTabbedPanel __instance)
        {
            if (_tabAdded) return;

            try
            {
                IReadOnlyList<DecorPackInfo> packs = DecorPackRegistry.Packs;
                if (packs.Count == 0)
                {
                    return;
                }

                FieldInfo filterButtonsField = typeof(ShopTabbedPanel).GetField("filterButtons", BindingFlags.NonPublic | BindingFlags.Instance);
                if (filterButtonsField == null)
                {
                    MegastoreDecorAPI.Log.LogWarning("Could not find filterButtons field");
                    return;
                }

                var filterButtons = filterButtonsField.GetValue(__instance) as System.Collections.IList;
                if (filterButtons == null)
                {
                    MegastoreDecorAPI.Log.LogWarning("filterButtons is null");
                    return;
                }

                if (filterButtons.Count == 0)
                {
                    MegastoreDecorAPI.Log.LogWarning("No filter buttons to use as template");
                    return;
                }

                var firstItem = filterButtons[0];
                var buttonField = firstItem.GetType().GetField("button", BindingFlags.Public | BindingFlags.Instance);
                var backgroundField = firstItem.GetType().GetField("background", BindingFlags.Public | BindingFlags.Instance);

                if (buttonField == null || backgroundField == null)
                {
                    MegastoreDecorAPI.Log.LogWarning("Could not get button/background fields");
                    return;
                }

                Button templateButton = (Button)buttonField.GetValue(firstItem);
                Transform buttonParent = templateButton != null ? templateButton.transform.parent : null;
                int visibleButtonCount = filterButtons.Count;

                var filterButtonDataType = firstItem.GetType();
                for (int i = 0; i < packs.Count; i++)
                {
                    DecorPackInfo pack = packs[i];
                    var newItem = System.Activator.CreateInstance(filterButtonDataType);

                    GameObject newButtonObj = UnityEngine.Object.Instantiate(templateButton.gameObject, buttonParent != null ? buttonParent : templateButton.transform.parent);
                    newButtonObj.name = "DecorPackTabButton_" + Sanitize(pack.id);

                    Button newButton = newButtonObj.GetComponent<Button>();
                    Image newBackground = newButtonObj.GetComponent<Image>();
                    SetButtonText(newButtonObj, pack.name);
                    ReplacePackIcon(newButtonObj, newBackground, pack.icon);
                    CopyTemplateLayout(newButtonObj, templateButton);

                    string packId = pack.id;
                    newButton.onClick.AddListener(delegate
                    {
                        DecorPackRegistry.SelectPack(packId);
                    });

                    buttonField.SetValue(newItem, newButton);
                    backgroundField.SetValue(newItem, newBackground);

                    var productGroupField2 = newItem.GetType().GetField("productGroup", BindingFlags.Public | BindingFlags.Instance);
                    if (productGroupField2 != null)
                    {
                        productGroupField2.SetValue(newItem, ProductGroupExtensions.MODDED);
                    }

                    filterButtons.Add(newItem);
                }

                ConfigureWindowedFilterButtons(buttonParent, filterButtons, buttonField, visibleButtonCount);

                _tabAdded = true;
                MegastoreDecorAPI.LogDebug(string.Format("Added {0} decor pack filter button(s) to ShopTabbedPanel.", packs.Count));
            }
            catch (System.Exception e)
            {
                MegastoreDecorAPI.Log.LogError(string.Format("Failed to add decor pack filter buttons: {0}", e.Message));
                MegastoreDecorAPI.Log.LogError(e.StackTrace);
            }
        }

        private static void ConfigureWindowedFilterButtons(Transform parent, IList filterButtons, FieldInfo buttonField, int visibleButtonCount)
        {
            if (parent == null || filterButtons == null || filterButtons.Count == 0)
            {
                return;
            }

            List<GameObject> buttons = new List<GameObject>();
            for (int i = 0; i < filterButtons.Count; i++)
            {
                object item = filterButtons[i];
                Button button = item != null ? buttonField.GetValue(item) as Button : null;
                if (button != null)
                {
                    buttons.Add(button.gameObject);
                }
            }

            if (buttons.Count == 0)
            {
                return;
            }

            ModdedFilterButtonScroller scroller = parent.GetComponent<ModdedFilterButtonScroller>();
            if (scroller == null)
            {
                scroller = parent.gameObject.AddComponent<ModdedFilterButtonScroller>();
            }
            scroller.Configure(buttons, Mathf.Max(1, visibleButtonCount));
        }

        private static void CopyTemplateLayout(GameObject buttonObject, Button templateButton)
        {
            if (buttonObject == null || templateButton == null)
            {
                return;
            }

            RectTransform templateRect = templateButton != null ? templateButton.GetComponent<RectTransform>() : null;
            RectTransform rect = buttonObject.GetComponent<RectTransform>();
            if (rect != null && templateRect != null)
            {
                rect.anchorMin = templateRect.anchorMin;
                rect.anchorMax = templateRect.anchorMax;
                rect.pivot = templateRect.pivot;
                rect.sizeDelta = templateRect.sizeDelta;
            }

            LayoutElement templateLayout = templateButton.GetComponent<LayoutElement>();
            LayoutElement layout = buttonObject.GetComponent<LayoutElement>();
            if (layout == null)
            {
                layout = buttonObject.AddComponent<LayoutElement>();
            }

            if (templateLayout != null)
            {
                layout.ignoreLayout = templateLayout.ignoreLayout;
                layout.minWidth = templateLayout.minWidth;
                layout.minHeight = templateLayout.minHeight;
                layout.preferredWidth = templateLayout.preferredWidth;
                layout.preferredHeight = templateLayout.preferredHeight;
                layout.flexibleWidth = templateLayout.flexibleWidth;
                layout.flexibleHeight = 0f;
                layout.layoutPriority = templateLayout.layoutPriority;
            }
            else
            {
                float templateHeight = templateRect != null ? templateRect.rect.height : 0f;
                if (templateHeight <= 0f || templateHeight > 120f)
                {
                    templateHeight = templateRect != null ? templateRect.sizeDelta.y : 0f;
                }
                if (templateHeight <= 0f || templateHeight > 120f)
                {
                    templateHeight = 64f;
                }

                float templateWidth = templateRect != null ? templateRect.sizeDelta.x : 0f;
                layout.ignoreLayout = false;
                layout.minHeight = templateHeight;
                layout.preferredHeight = templateHeight;
                layout.flexibleHeight = 0f;
                if (templateWidth > 0f)
                {
                    layout.minWidth = templateWidth;
                    layout.preferredWidth = templateWidth;
                    layout.flexibleWidth = 0f;
                }
            }
        }

        private static void SetButtonText(GameObject buttonObject, string text)
        {
            Text uiText = buttonObject.GetComponentInChildren<Text>();
            if (uiText != null)
            {
                uiText.text = text;
                uiText.horizontalOverflow = HorizontalWrapMode.Overflow;
                uiText.verticalOverflow = VerticalWrapMode.Truncate;
                uiText.resizeTextForBestFit = true;
                uiText.resizeTextMinSize = 12;
                uiText.resizeTextMaxSize = uiText.fontSize;
                uiText.alignment = TextAnchor.MiddleLeft;
                RectTransform textRect = uiText.GetComponent<RectTransform>();
                if (textRect != null)
                {
                    textRect.anchorMin = new Vector2(0f, 0f);
                    textRect.anchorMax = new Vector2(1f, 1f);
                    textRect.offsetMin = new Vector2(82f, 0f);
                    textRect.offsetMax = new Vector2(-8f, 0f);
                }
                return;
            }

            TMPro.TextMeshProUGUI tmpText = buttonObject.GetComponentInChildren<TMPro.TextMeshProUGUI>();
            if (tmpText != null)
            {
                tmpText.text = text;
                tmpText.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                tmpText.overflowMode = TMPro.TextOverflowModes.Ellipsis;
                tmpText.enableAutoSizing = true;
                tmpText.fontSizeMin = 12f;
                tmpText.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
                RectTransform textRect = tmpText.GetComponent<RectTransform>();
                if (textRect != null)
                {
                    textRect.anchorMin = new Vector2(0f, 0f);
                    textRect.anchorMax = new Vector2(1f, 1f);
                    textRect.offsetMin = new Vector2(82f, 0f);
                    textRect.offsetMax = new Vector2(-8f, 0f);
                }
            }
        }

        private static void ReplacePackIcon(GameObject buttonObject, Image background, Sprite icon)
        {
            if (icon == null)
            {
                return;
            }

            Image[] images = buttonObject.GetComponentsInChildren<Image>(true);
            Image iconImage = null;
            for (int i = 0; i < images.Length; i++)
            {
                Image candidate = images[i];
                if (candidate == null || candidate == background)
                {
                    continue;
                }

                if (candidate.gameObject == buttonObject)
                {
                    continue;
                }

                if (iconImage == null)
                {
                    iconImage = candidate;
                    continue;
                }

                candidate.enabled = false;
            }

            if (iconImage == null)
            {
                GameObject iconObject = new GameObject("DecorPackIcon");
                iconObject.transform.SetParent(buttonObject.transform, false);
                iconImage = iconObject.AddComponent<Image>();
            }

            iconImage.enabled = true;
            iconImage.sprite = icon;
            iconImage.preserveAspect = true;

            RectTransform rect = iconImage.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(38f, 0f);
            rect.sizeDelta = new Vector2(56f, 56f);
        }

        private static string Sanitize(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "pack";
            }

            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-')
                {
                    builder.Append(c);
                }
            }
            return builder.Length == 0 ? "pack" : builder.ToString();
        }
    }
}
