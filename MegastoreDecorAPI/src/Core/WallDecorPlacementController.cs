using System;
using System.Collections.Generic;
using UnityEngine;

namespace MegastoreDecorAPI.Core
{
    internal class WallDecorPlacementController : MonoBehaviour
    {
        private const float PlacementDistance = 9f;
        private const float RollStep = 15f;

        private static WallDecorPlacementController instance;

        private ModdedFurniture furniture;
        private Moveable moveable;
        private DecorData decor;
        private Action onCancelPlacement;
        private Vector3 initialPosition;
        private Quaternion initialRotation;
        private bool isPlacing;
        private bool isValid;
        private float rollDegrees;

        internal static void StartPlacement(ModdedFurniture furniture, DecorData decor, Action onCancelPlacement)
        {
            if (instance == null)
            {
                GameObject host = new GameObject("MegastoreDecorAPI_WallPlacementController");
                DontDestroyOnLoad(host);
                instance = host.AddComponent<WallDecorPlacementController>();
            }

            instance.Begin(furniture, decor, onCancelPlacement);
        }

        private void Begin(ModdedFurniture targetFurniture, DecorData targetDecor, Action cancelCallback)
        {
            if (isPlacing)
            {
                CancelPlacement();
            }

            furniture = targetFurniture;
            moveable = targetFurniture.Moveable;
            decor = targetDecor;
            onCancelPlacement = cancelCallback;
            initialPosition = furniture.transform.position;
            initialRotation = furniture.transform.localRotation;
            rollDegrees = 0f;
            isValid = false;
            isPlacing = true;

            SingletonBehaviour<PlacementManager>.Instance.SetWillPlaceObject(true);
            moveable.EnableGhost();
            moveable.SetStationary(false);
            moveable.SetHitLayer(-1);

            SingletonBehaviour<ButtonsWindow>.Instance.RepaintWithKeyCodes(new Dictionary<KeyCode, (string, Action)>
            {
                { KeyCode.R, ("cancel", CancelPlacement) },
                { KeyCode.D, ("rotate_left", delegate { Roll(RollStep); }) },
                { KeyCode.Q, ("rotate_right", delegate { Roll(-RollStep); }) },
                { KeyCode.Mouse0, ("place", Place) }
            });

            SingletonBehaviour<TooltipUI>.Instance.ShowTooltip("tooltip_place_object", transform);
            EventManager.NotifyEvent(PlaceableEvents.OBJECT_PLACEMENT_STARTED);
        }

        private void Update()
        {
            if (!isPlacing || furniture == null || moveable == null)
            {
                return;
            }

            Transform cameraTransform = SingletonBehaviour<PlayerLook>.Instance.MainCamera.transform;
            Ray ray = new Ray(cameraTransform.position, cameraTransform.forward);
            int wallMask = 1 << RayShooter.WALL_LAYER;
            RaycastHit hit;

            if (!Physics.Raycast(ray, out hit, PlacementDistance, wallMask) || Mathf.Abs(hit.normal.y) > 0.35f)
            {
                isValid = false;
                moveable.SetStationary(false);
                moveable.SetHitLayer(-1);
                furniture.transform.position = cameraTransform.position + cameraTransform.forward * Mathf.Min(PlacementDistance, furniture.GetPlacementRadius());
                return;
            }

            Quaternion rotation = Quaternion.LookRotation(hit.normal, Vector3.up) * Quaternion.AngleAxis(rollDegrees, Vector3.forward);
            furniture.transform.rotation = rotation;
            furniture.transform.position = hit.point + hit.normal * GetWallDepthOffset();

            isValid = true;
            moveable.SetStationary(true);
            moveable.SetHitLayer(hit.collider.gameObject.layer);
        }

        private float GetWallDepthOffset()
        {
            BoxCollider collider = moveable.BoxCollider;
            if (collider == null)
            {
                return decor.wallDepthOffset;
            }

            float scaleZ = Mathf.Abs(collider.transform.lossyScale.z);
            float halfDepth = collider.size.z * scaleZ * 0.5f;
            float centerDepth = collider.center.z * scaleZ;
            return Mathf.Max(0f, halfDepth - centerDepth + decor.wallDepthOffset);
        }

        private void Roll(float amount)
        {
            rollDegrees = (rollDegrees + amount) % 360f;
        }

        private void Place()
        {
            if (!isPlacing || !isValid || moveable == null)
            {
                return;
            }

            FinishPlacement();
            moveable.OnPlacementEnded(isCanceled: false);
        }

        private void CancelPlacement()
        {
            if (!isPlacing)
            {
                return;
            }

            bool wasPlacedBefore = furniture != null && furniture.PlacedBefore();
            if (furniture != null && wasPlacedBefore)
            {
                furniture.transform.position = initialPosition;
                furniture.transform.localRotation = initialRotation;
            }

            FinishPlacement();

            if (moveable != null)
            {
                moveable.ResetCollidedEntities();
                moveable.MovedObject.SwitchLook(toSolidObject: true);
                if (wasPlacedBefore)
                {
                    moveable.OnPlacementEnded(isCanceled: true);
                }
            }

            if (!wasPlacedBefore)
            {
                onCancelPlacement?.Invoke();
            }
        }

        private void FinishPlacement()
        {
            isPlacing = false;
            isValid = false;
            SingletonBehaviour<PlacementManager>.Instance.SetWillPlaceObject(false);
            SingletonBehaviour<TooltipUI>.Instance.Close();
            SingletonBehaviour<ButtonsWindow>.Instance.Close();
            EventManager.NotifyEvent(PlaceableEvents.PLACEMENT_FINISHED);
        }
    }
}
