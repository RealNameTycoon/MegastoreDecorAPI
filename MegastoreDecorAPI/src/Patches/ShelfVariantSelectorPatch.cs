using MegastoreDecorAPI.Core;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UIOutline = UnityEngine.UI.Outline;

namespace MegastoreDecorAPI.Patches
{
    internal static class ShelfVariantSelectorPatch
    {
        private const string SwatchRootName = "MegastoreDecorVariantSwatches";
        private const int MaxVariants = 7;
        private static Sprite _circleSprite;

        internal static void Configure(ShelfUI shelfUI, List<DecorData> variants)
        {
            if (shelfUI == null)
            {
                return;
            }

            Clear(shelfUI);
            if (variants == null || variants.Count <= 1)
            {
                return;
            }

            int visibleCount = Mathf.Min(variants.Count, MaxVariants);
            GameObject root = new GameObject(SwatchRootName);
            root.transform.SetParent(shelfUI.transform, false);

            RectTransform rootRect = root.AddComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(0.5f, 0.5f);
            rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.anchoredPosition = new Vector2(67f, 5f);
            rootRect.sizeDelta = new Vector2(270f, 34f);

            HorizontalLayoutGroup layout = root.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.spacing = 8f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            for (int i = 0; i < visibleCount; i++)
            {
                CreateSwatch(root.transform, shelfUI, variants, i);
            }

            SelectVariant(shelfUI, variants, 0);
        }

        internal static void Clear(ShelfUI shelfUI)
        {
            if (shelfUI == null)
            {
                return;
            }

            Transform existing = shelfUI.transform.Find(SwatchRootName);
            if (existing == null)
            {
                Image shelfImage = ReflectionUtils.GetField(shelfUI, "shelfImage") as Image;
                if (shelfImage != null)
                {
                    existing = shelfImage.transform.Find(SwatchRootName);
                }
            }

            if (existing != null)
            {
                existing.gameObject.SetActive(false);
                Object.Destroy(existing.gameObject);
            }
        }

        private static void CreateSwatch(Transform parent, ShelfUI shelfUI, List<DecorData> variants, int index)
        {
            DecorData variant = variants[index];
            GameObject buttonObject = new GameObject("VariantSwatch_" + variant.id);
            buttonObject.transform.SetParent(parent, false);

            RectTransform rect = buttonObject.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(30f, 30f);

            Image image = buttonObject.AddComponent<Image>();
            image.sprite = GetCircleSprite();
            image.color = variant.variantColor == Color.clear ? Color.white : variant.variantColor;
            image.preserveAspect = true;

            UIOutline outline = buttonObject.AddComponent<UIOutline>();
            outline.effectColor = Color.white;
            outline.effectDistance = new Vector2(2f, 2f);
            outline.enabled = index == 0;

            Button button = buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            int capturedIndex = index;
            button.onClick.AddListener(delegate
            {
                SelectVariant(shelfUI, variants, capturedIndex);
            });
        }

        private static void SelectVariant(ShelfUI shelfUI, List<DecorData> variants, int index)
        {
            if (shelfUI == null || variants == null || index < 0 || index >= variants.Count)
            {
                return;
            }

            DecorData selected = variants[index];
            ReflectionUtils.SetField(shelfUI, "currentData", DecorGameBridge.CreateProductData(selected));

            TextMeshProUGUI productName = ReflectionUtils.GetField(shelfUI, "productName") as TextMeshProUGUI;
            if (productName != null)
            {
                productName.text = selected.displayName;
            }

            Image shelfImage = ReflectionUtils.GetField(shelfUI, "shelfImage") as Image;
            if (shelfImage != null)
            {
                shelfImage.sprite = selected.icon;
            }

            Transform root = shelfUI.transform.Find(SwatchRootName);
            if (root == null)
            {
                Image swatchShelfImage = ReflectionUtils.GetField(shelfUI, "shelfImage") as Image;
                if (swatchShelfImage != null)
                {
                    root = swatchShelfImage.transform.Find(SwatchRootName);
                }
            }

            if (root == null)
            {
                return;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                UIOutline outline = root.GetChild(i).GetComponent<UIOutline>();
                if (outline != null)
                {
                    outline.enabled = i == index;
                }
            }
        }

        private static Sprite GetCircleSprite()
        {
            if (_circleSprite != null)
            {
                return _circleSprite;
            }

            const int size = 32;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            float radius = (size - 2) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), center);
                    texture.SetPixel(x, y, distance <= radius ? Color.white : Color.clear);
                }
            }

            texture.Apply();
            Object.DontDestroyOnLoad(texture);
            _circleSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            Object.DontDestroyOnLoad(_circleSprite);
            return _circleSprite;
        }

    }
}
