using System;
using System.Collections.Generic;
using UnityEngine;

namespace MegastoreDecorAPI.Core
{
    internal class ModdedFreeplaceController : MonoBehaviour
    {
        private const float HeightSpeed = 1.2f;
        private const float DistanceScrollStep = 0.35f;
        private const float ScaleScrollStep = 0.08f;
        private const float MinDistance = 0.4f;
        private const float MaxDistance = 10f;
        private const float MinScale = 0.1f;
        private const float MaxScale = 5f;

        private static ModdedFreeplaceController _current;

        private ModdedFurniture _furniture;
        private DecorData _decor;
        private bool _active;
        private float _distance;
        private float _heightOffset;
        private readonly List<GameObject> _extraHintObjects = new List<GameObject>();

        internal static bool IsActive
        {
            get { return _current != null && _current._active; }
        }

        internal static bool IsUsingScrollControl
        {
            get
            {
                return IsActive && (Input.GetKey(KeyCode.Mouse1) ||
                                    Input.GetKey(KeyCode.LeftControl) ||
                                    Input.GetKey(KeyCode.RightControl));
            }
        }

        internal static void BeginPlacement(ModdedFurniture furniture)
        {
            if (furniture == null || furniture.Decor == null || furniture.Decor.isWallDecoration)
            {
                return;
            }

            if (_current != null && _current._furniture != furniture)
            {
                _current.EndPlacement();
            }

            ModdedFreeplaceController controller = furniture.GetComponent<ModdedFreeplaceController>();
            if (controller == null)
            {
                controller = furniture.gameObject.AddComponent<ModdedFreeplaceController>();
            }

            controller.Initialize(furniture);
            _current = controller;
            controller.RepaintNormalPlacementControls();
        }

        internal static void EndCurrentPlacement(bool placed)
        {
            if (_current != null)
            {
                _current.EndPlacement(placed);
            }
        }

        private void Initialize(ModdedFurniture furniture)
        {
            _furniture = furniture;
            _decor = furniture.Decor;
            _active = false;
            _distance = CalculateDistance();
            _heightOffset = 0f;
        }

        private void Update()
        {
            if (!_active || _furniture == null || _furniture.Moveable == null)
            {
                return;
            }

            Camera camera = GetPlayerCamera();
            if (camera == null)
            {
                return;
            }

            UpdateFreeplaceControls();
            Transform target = _furniture.transform;
            target.position = camera.transform.position + camera.transform.forward * _distance + Vector3.up * _heightOffset;
            _furniture.Moveable.SetStationary(true);
            _furniture.Moveable.SetHitLayer(PlacementManager.FLOOR_LAYER);
        }

        private void ToggleFreeplace()
        {
            if (_active)
            {
                ExitFreeplace();
            }
            else
            {
                EnterFreeplace();
            }
        }

        private void EnterFreeplace()
        {
            _active = true;
            _distance = CalculateDistance();
            _heightOffset = 0f;
            SetPlacementHitboxEnabled(false);
            RepaintFreeplaceControls();
            ShowExtraHints();
            SingletonBehaviour<TooltipUI>.Instance.ShowTooltip("megastore_decor_freeplace_tooltip", transform);
        }

        private void ExitFreeplace()
        {
            _active = false;
            SetPlacementHitboxEnabled(true);
            HideExtraHints();
            RepaintNormalPlacementControls();
            SingletonBehaviour<TooltipUI>.Instance.ShowTooltip("tooltip_place_object", transform);
        }

        private void EndPlacement(bool placed = false)
        {
            bool wasActive = _active;
            bool wasFreeplacePlacement = placed && wasActive;
            if (placed && _furniture != null)
            {
                _furniture.SetFreeplacedInstance(wasFreeplacePlacement);
            }

            _active = false;
            if (wasActive || !placed)
            {
                SetPlacementHitboxEnabled(true);
            }
            HideExtraHints();
            if (_current == this)
            {
                _current = null;
            }
            Destroy(this);
        }

        private void RepaintNormalPlacementControls()
        {
            SingletonBehaviour<ButtonsWindow>.Instance.RepaintWithKeyCodes(new Dictionary<KeyCode, (string, Action)>
            {
                { KeyCode.R, ("cancel", CancelPlacement) },
                { KeyCode.F, ("megastore_decor_freeplace_enter", ToggleFreeplace) },
                { KeyCode.Mouse2, ("rotate", RotateWheel) },
                { KeyCode.D, ("rotate_left", TurnLeft) },
                { KeyCode.Q, ("rotate_right", TurnRight) },
                { KeyCode.Mouse0, ("place", Place) }
            });
        }

        private void RepaintFreeplaceControls()
        {
            SingletonBehaviour<ButtonsWindow>.Instance.RepaintWithKeyCodes(new Dictionary<KeyCode, (string, Action)>
            {
                { KeyCode.R, ("cancel", CancelPlacement) },
                { KeyCode.F, ("megastore_decor_freeplace_exit", ToggleFreeplace) },
                { KeyCode.Mouse2, ("rotate", RotateWheel) },
                { KeyCode.D, ("rotate_left", TurnLeft) },
                { KeyCode.Q, ("rotate_right", TurnRight) },
                { KeyCode.Mouse0, ("place", Place) }
            });
        }

        private void Place()
        {
            ReflectionUtils.Invoke(SingletonBehaviour<PlacementManager>.Instance, "Place");
        }

        private void CancelPlacement()
        {
            EndPlacement();
            ReflectionUtils.Invoke(SingletonBehaviour<PlacementManager>.Instance, "CancelPlacement");
        }

        private void RotateWheel()
        {
            SingletonBehaviour<PlacementManager>.Instance.RotateWheel();
        }

        private void TurnLeft()
        {
            ReflectionUtils.Invoke(SingletonBehaviour<PlacementManager>.Instance, "TurnLeft", 45f);
        }

        private void TurnRight()
        {
            ReflectionUtils.Invoke(SingletonBehaviour<PlacementManager>.Instance, "TurnRight", 45f);
        }

        private void UpdateFreeplaceControls()
        {
            if (Input.GetKey(KeyCode.Z))
            {
                _heightOffset += HeightSpeed * Time.deltaTime;
            }
            if (Input.GetKey(KeyCode.X))
            {
                _heightOffset -= HeightSpeed * Time.deltaTime;
            }

            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) <= 0.001f)
            {
                return;
            }

            if (Input.GetKey(KeyCode.Mouse1))
            {
                _distance = Mathf.Clamp(_distance + scroll * DistanceScrollStep, MinDistance, MaxDistance);
            }
            else if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
            {
                float current = Mathf.Max(0.001f, _furniture.transform.localScale.x);
                float next = Mathf.Clamp(current * (1f + scroll * ScaleScrollStep), MinScale, MaxScale);
                _furniture.transform.localScale = Vector3.one * next;
            }
        }

        private void SetPlacementHitboxEnabled(bool enabled)
        {
            if (_furniture == null)
            {
                return;
            }

            BoxCollider collider = DecorGameBridge.GetHitboxCollider(_furniture.gameObject);
            if (collider != null)
            {
                collider.enabled = enabled;
                collider.isTrigger = true;
            }
        }

        private void ShowExtraHints()
        {
            BuildExtraHintsIfNeeded();
            for (int i = 0; i < _extraHintObjects.Count; i++)
            {
                if (_extraHintObjects[i] != null)
                {
                    _extraHintObjects[i].SetActive(true);
                }
            }
        }

        private void HideExtraHints()
        {
            for (int i = 0; i < _extraHintObjects.Count; i++)
            {
                if (_extraHintObjects[i] != null)
                {
                    _extraHintObjects[i].SetActive(false);
                }
            }
        }

        private void BuildExtraHintsIfNeeded()
        {
            if (_extraHintObjects.Count > 0)
            {
                return;
            }

            ButtonsWindow buttonsWindow = SingletonBehaviour<ButtonsWindow>.Instance;
            List<UIButton> nativeButtons = ReflectionUtils.GetField(buttonsWindow, "pcUIs") as List<UIButton>;
            if (nativeButtons == null || nativeButtons.Count == 0 || nativeButtons[0] == null)
            {
                return;
            }

            Transform parent = nativeButtons[0].transform.parent;
            AddExtraHint(parent, nativeButtons[0], 0, KeyCode.Z, "megastore_decor_freeplace_height_up");
            AddExtraHint(parent, nativeButtons[0], 1, KeyCode.X, "megastore_decor_freeplace_height_down");
            AddExtraHint(parent, nativeButtons[0], 2, KeyCode.LeftControl, "megastore_decor_freeplace_scale");
            AddExtraHint(parent, nativeButtons[0], 3, KeyCode.Mouse1, "megastore_decor_freeplace_distance");
        }

        private void AddExtraHint(Transform parent, UIButton template, int index, KeyCode keyCode, string textKey)
        {
            if (parent == null || template == null)
            {
                return;
            }

            GameObject clone = Instantiate(template.gameObject, parent);
            clone.name = "MegastoreDecorAPI_FreeplaceHint_" + index;
            clone.SetActive(false);

            RectTransform templateRect = template.GetComponent<RectTransform>();
            RectTransform cloneRect = clone.GetComponent<RectTransform>();
            if (templateRect != null && cloneRect != null)
            {
                cloneRect.anchorMin = templateRect.anchorMin;
                cloneRect.anchorMax = templateRect.anchorMax;
                cloneRect.pivot = templateRect.pivot;
                cloneRect.sizeDelta = templateRect.sizeDelta;
                cloneRect.anchoredPosition = templateRect.anchoredPosition + new Vector2(index * 185f, 58f);
                cloneRect.localScale = templateRect.localScale;
            }

            UIButton button = clone.GetComponent<UIButton>();
            if (button != null)
            {
                button.Repaint(keyCode, textKey, null);
            }

            _extraHintObjects.Add(clone);
        }

        private float CalculateDistance()
        {
            float largest = 1f;
            if (_decor != null)
            {
                largest = Mathf.Max(largest, _decor.hitboxSize.x, _decor.hitboxSize.y, _decor.hitboxSize.z, _decor.normalizedMaxDimension);
            }

            return Mathf.Clamp(1.2f + largest * 1.1f, 1.4f, 6f);
        }

        private static Camera GetPlayerCamera()
        {
            try
            {
                if (SingletonBehaviour<PlayerLook>.Instance != null && SingletonBehaviour<PlayerLook>.Instance.MainCamera != null)
                {
                    return SingletonBehaviour<PlayerLook>.Instance.MainCamera;
                }
            }
            catch (Exception)
            {
            }

            try
            {
                return SingletonBehaviour<RayShooter>.Instance != null ? SingletonBehaviour<RayShooter>.Instance.MainCamera : Camera.main;
            }
            catch (Exception)
            {
                return Camera.main;
            }
        }
    }
}
