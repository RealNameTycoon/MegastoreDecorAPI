using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MegastoreDecorAPI.Patches
{
    internal class ModdedFilterButtonScroller : MonoBehaviour
    {
        private readonly List<GameObject> buttons = new List<GameObject>();
        private readonly List<GameObject> placeholders = new List<GameObject>();
        private int visibleCount;
        private int pageIndex;
        private GameObject pageButtonObject;

        internal void Configure(List<GameObject> newButtons, int maxVisible)
        {
            buttons.Clear();
            if (newButtons != null)
            {
                buttons.AddRange(newButtons);
            }

            visibleCount = Mathf.Clamp(maxVisible, 1, Mathf.Max(1, buttons.Count));
            pageIndex = Mathf.Clamp(pageIndex, 0, GetMaxPageIndex());
            EnsurePageButton();
            Apply();
        }

        private void Update()
        {
            if (buttons.Count == 0)
            {
                return;
            }

            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Approximately(wheel, 0f))
            {
                return;
            }

            if (wheel < 0f)
            {
                ScrollPage(1);
            }
            else if (wheel > 0f)
            {
                ScrollPage(-1);
            }
        }

        private int GetRealSlotsPerPage()
        {
            if (GetPageCount() <= 1)
            {
                return visibleCount;
            }

            return Mathf.Max(1, visibleCount - 1);
        }

        private int GetPageCount()
        {
            if (buttons.Count <= visibleCount)
            {
                return 1;
            }

            int slots = Mathf.Max(1, visibleCount - 1);
            return Mathf.Max(1, Mathf.CeilToInt(buttons.Count / (float)slots));
        }

        private int GetMaxPageIndex()
        {
            return Mathf.Max(0, GetPageCount() - 1);
        }

        private void ScrollPage(int direction)
        {
            pageIndex = Mathf.Clamp(pageIndex + direction, 0, GetMaxPageIndex());
            Apply();
        }

        private void Apply()
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                GameObject button = buttons[i];
                if (button != null)
                {
                    button.SetActive(false);
                }
            }
            for (int i = 0; i < placeholders.Count; i++)
            {
                if (placeholders[i] != null)
                {
                    placeholders[i].SetActive(false);
                }
            }

            int pageCount = GetPageCount();
            pageIndex = Mathf.Clamp(pageIndex, 0, Mathf.Max(0, pageCount - 1));
            int realSlots = GetRealSlotsPerPage();
            int startIndex = pageIndex * realSlots;
            int endIndex = Mathf.Min(buttons.Count, startIndex + realSlots);
            int shownRealRows = 0;

            for (int i = startIndex; i < endIndex; i++)
            {
                if (buttons[i] != null)
                {
                    buttons[i].SetActive(true);
                    shownRealRows++;
                }
            }

            if (pageButtonObject != null)
            {
                pageButtonObject.SetActive(pageCount > 1);
                if (pageCount > 1)
                {
                    SetPagerText(pageButtonObject, string.Format("{0}/{1} pages", pageIndex + 1, pageCount));
                    pageButtonObject.transform.SetAsLastSibling();
                }
            }

            if (pageCount > 1)
            {
                int placeholderRows = Mathf.Max(0, visibleCount - shownRealRows - 1);
                EnsurePlaceholders(placeholderRows);
                for (int i = 0; i < placeholderRows; i++)
                {
                    placeholders[i].SetActive(true);
                    placeholders[i].transform.SetAsLastSibling();
                }
                if (pageButtonObject != null)
                {
                    pageButtonObject.transform.SetAsLastSibling();
                }
            }
        }

        private void EnsurePageButton()
        {
            if (buttons.Count == 0)
            {
                return;
            }

            if (pageButtonObject == null)
            {
                pageButtonObject = CreatePagerButton("MegastoreDecorAPI_FilterPage", "1/1 pages", delegate
                {
                    int nextPage = pageIndex + 1;
                    pageIndex = nextPage > GetMaxPageIndex() ? 0 : nextPage;
                    Apply();
                });
            }
        }

        private void EnsurePlaceholders(int count)
        {
            while (placeholders.Count < count)
            {
                GameObject template = buttons.Count > 0 ? buttons[0] : pageButtonObject;
                GameObject placeholder = template != null ? Instantiate(template, transform) : new GameObject("MegastoreDecorAPI_FilterPlaceholder");
                placeholder.name = "MegastoreDecorAPI_FilterPlaceholder";
                SetInvisiblePlaceholder(placeholder);
                placeholders.Add(placeholder);
            }
        }

        private static void SetInvisiblePlaceholder(GameObject obj)
        {
            Button button = obj.GetComponent<Button>();
            if (button != null)
            {
                button.interactable = false;
                button.onClick.RemoveAllListeners();
            }

            CanvasGroup canvasGroup = obj.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = obj.AddComponent<CanvasGroup>();
            }
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        private GameObject CreatePagerButton(string name, string label, UnityEngine.Events.UnityAction onClick)
        {
            GameObject template = buttons.Count > 0 ? buttons[0] : null;
            GameObject obj = template != null ? Instantiate(template, transform) : new GameObject(name);
            obj.name = name;
            obj.SetActive(false);

            Button button = obj.GetComponent<Button>();
            if (button == null)
            {
                button = obj.AddComponent<Button>();
            }
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(onClick);

            SetPagerText(obj, label);
            SimplifyPagerIcon(obj);
            return obj;
        }

        private static void SetPagerText(GameObject obj, string label)
        {
            Text text = obj.GetComponentInChildren<Text>(true);
            if (text != null)
            {
                text.text = label;
                text.alignment = TextAnchor.MiddleCenter;
                RectTransform rect = text.GetComponent<RectTransform>();
                if (rect != null)
                {
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = Vector2.zero;
                    rect.offsetMax = Vector2.zero;
                }
            }

            TextMeshProUGUI tmp = obj.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null)
            {
                tmp.text = label;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Ellipsis;
                tmp.margin = Vector4.zero;
                RectTransform rect = tmp.GetComponent<RectTransform>();
                if (rect != null)
                {
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = Vector2.zero;
                    rect.offsetMax = Vector2.zero;
                }
            }
        }

        private static void SimplifyPagerIcon(GameObject obj)
        {
            Image rootImage = obj.GetComponent<Image>();
            Image[] images = obj.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                Image image = images[i];
                if (image != null && image != rootImage)
                {
                    image.enabled = false;
                }
            }
        }
    }
}
