using System;
using System.Collections.Generic;
using UnityEngine;

namespace MegastoreDecorAPI.Core
{
    /// <summary>
    /// Minimal furniture implementation for simple mod prefabs.
    /// </summary>
    public class ModdedFurniture : Furniture
    {
        internal const string InstanceScaleKeyPrefix = "MegastoreDecorAPI_InstanceScale_";
        internal const string FreeplacedKeyPrefix = "MegastoreDecorAPI_Freeplaced_";

        private Action pendingPlacementEnded;

        internal DecorData Decor { get; set; }
        internal bool IsFreeplacedInstance { get; private set; }

        public override void StartNewPlacement(Action onPlacementEnded = null, Action onCancelPlacement = null)
        {
            DecorGameBridge.SetPlacedCollision(this, placed: false);
            if (Decor != null)
            {
                DecorEditorController.SetCurrent(this, Decor);
            }

            if (Decor != null && Decor.isWallDecoration)
            {
                pendingPlacementEnded = onPlacementEnded;
                WallDecorPlacementController.StartPlacement(this, Decor, onCancelPlacement);
                return;
            }

            Vector3 euler = transform.localEulerAngles;
            transform.localEulerAngles = new Vector3(0f, euler.y, 0f);
            base.StartNewPlacement(onPlacementEnded, onCancelPlacement);
            Moveable.SetStationary(false);
            Moveable.SetHitLayer(-1);
            ModdedFreeplaceController.BeginPlacement(this);
        }

        public override void SetFloorLayers()
        {
            if (Decor != null && Decor.isWallDecoration)
            {
                Moveable.SetPlaceableFloorLayers(1 << RayShooter.WALL_LAYER);
                DecorGameBridge.ConfigureColliderForInstance(Decor, gameObject);
                return;
            }

            LayerMask floorDecorLayers =
                (1 << PlacementManager.FLOOR_LAYER) |
                (1 << PlacementManager.SERVICE_ROOM_FLOOR_LAYER) |
                (1 << PlacementManager.STORAGE_FLOOR_LAYER) |
                (1 << PlacementManager.VEHICLE_FLOOR_LAYER) |
                (1 << PlacementManager.AROUND_STORE_LAYER);
            Moveable.SetPlaceableFloorLayers(floorDecorLayers);
            if (Decor != null)
            {
                DecorGameBridge.ConfigureColliderForInstance(Decor, gameObject);
            }
        }

        public override void OnPlacementEnded()
        {
            Action callback = pendingPlacementEnded;
            pendingPlacementEnded = null;
            if (callback != null)
            {
                callback.Invoke();
                return;
            }

            base.OnPlacementEnded();
        }

        public override void InitializeOldFurniture(int id, bool isPacked = false)
        {
            base.InitializeOldFurniture(id, isPacked);
            ApplySavedInstanceScale();
            ApplySavedFreeplaceState();
            if (!isPacked)
            {
                DecorGameBridge.SetPlacedCollision(this, placed: !IsFreeplacedInstance);
            }
            ApplySavedLightState();
        }

        public override void InitializeNewFurniture(int id)
        {
            base.InitializeNewFurniture(id);
            SaveInstanceScale();
            ApplySavedLightState();
        }

        public override void SwitchLook(bool toSolidObject)
        {
            gameObject.SetActive(true);
            DecorGameBridge.SetGhostLook(this, !toSolidObject);
        }

        public override List<(KeyCode, (string, Action))> GetExtraButtonActions()
        {
            List<(KeyCode, (string, Action))> actions = new List<(KeyCode, (string, Action))>();
            ModdedLightController lightController = GetLightController();
            if (lightController != null && lightController.HasLights)
            {
                actions.Add((KeyCode.Mouse0, (lightController.IsOn ? "megastore_decor_light_off" : "megastore_decor_light_on", ToggleLights)));
            }

            actions.Add((KeyCode.F, ("pack", Pack)));
            return actions;
        }

        public override bool CanPack()
        {
            return true;
        }

        public override float GetPlacementRadius()
        {
            if (Decor == null)
            {
                return base.GetPlacementRadius();
            }

            return DecorGameBridge.GetSuggestedPlacementRadius(Decor, gameObject);
        }

        private void ToggleLights()
        {
            ModdedLightController lightController = GetLightController();
            if (lightController != null)
            {
                lightController.ToggleLights();
            }
        }

        private void ApplySavedLightState()
        {
            ModdedLightController lightController = GetLightController();
            if (lightController != null)
            {
                lightController.ApplySavedState();
            }
        }

        internal void SaveInstanceScale()
        {
            if (FurnitureID < 0)
            {
                return;
            }

            GenericDataSerializer.Save(InstanceScaleKeyPrefix + Type.ToString() + FurnitureID, transform.localScale);
        }

        internal void SetFreeplacedInstance(bool isFreeplaced)
        {
            IsFreeplacedInstance = isFreeplaced;
            SaveFreeplaceState();
        }

        internal void SaveFreeplaceState()
        {
            if (FurnitureID < 0)
            {
                return;
            }

            GenericDataSerializer.SaveBool(FreeplacedKeyPrefix + Type.ToString() + FurnitureID, IsFreeplacedInstance);
        }

        private void ApplySavedInstanceScale()
        {
            if (FurnitureID < 0)
            {
                return;
            }

            string key = InstanceScaleKeyPrefix + Type.ToString() + FurnitureID;
            if (GenericDataSerializer.HasKey(key))
            {
                transform.localScale = GenericDataSerializer.Load(key, Vector3.one);
            }
        }

        private void ApplySavedFreeplaceState()
        {
            if (FurnitureID < 0)
            {
                return;
            }

            IsFreeplacedInstance = GenericDataSerializer.LoadBool(FreeplacedKeyPrefix + Type.ToString() + FurnitureID);
        }

        private ModdedLightController GetLightController()
        {
            ModdedLightController controller = GetComponent<ModdedLightController>();
            if (controller == null && GetComponentsInChildren<Light>(true).Length > 0)
            {
                controller = gameObject.AddComponent<ModdedLightController>();
            }

            return controller;
        }
    }
}
