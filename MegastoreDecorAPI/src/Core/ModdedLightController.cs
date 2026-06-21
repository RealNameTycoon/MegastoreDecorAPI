using UnityEngine;

namespace MegastoreDecorAPI.Core
{
    internal class ModdedLightController : MonoBehaviour
    {
        private const string LightStateKeyPrefix = "MegastoreDecorAPI_LightState_";

        private Light[] lights;
        private ModdedFurniture furniture;

        internal bool HasLights
        {
            get
            {
                RefreshLights();
                return lights.Length > 0;
            }
        }

        internal bool IsOn
        {
            get
            {
                RefreshLights();
                return AnyLightEnabled();
            }
        }

        private void Awake()
        {
            furniture = GetComponent<ModdedFurniture>();
            RefreshLights();
        }

        internal void ToggleLights()
        {
            RefreshLights();
            if (lights.Length == 0)
            {
                return;
            }

            SetLightsEnabled(!AnyLightEnabled());
            SaveStateIfPlaced();
            if (SingletonBehaviour<RayShooter>.Instance != null)
            {
                SingletonBehaviour<RayShooter>.Instance.ImitateHover();
            }
        }

        internal void ApplySavedState()
        {
            RefreshLights();
            if (lights.Length == 0 || furniture == null || furniture.FurnitureID < 0)
            {
                return;
            }

            string key = GetStateKey();
            if (!GenericDataSerializer.HasKey(key))
            {
                return;
            }

            SetLightsEnabled(GenericDataSerializer.LoadBool(key, value: true));
        }

        private void RefreshLights()
        {
            if (furniture == null)
            {
                furniture = GetComponent<ModdedFurniture>();
            }

            lights = GetComponentsInChildren<Light>(true);
        }

        private bool AnyLightEnabled()
        {
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].enabled)
                {
                    return true;
                }
            }

            return false;
        }

        private void SetLightsEnabled(bool enabled)
        {
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null)
                {
                    lights[i].enabled = enabled;
                }
            }
        }

        private void SaveStateIfPlaced()
        {
            if (furniture == null || furniture.FurnitureID < 0)
            {
                return;
            }

            GenericDataSerializer.SaveBool(GetStateKey(), AnyLightEnabled());
        }

        private string GetStateKey()
        {
            return LightStateKeyPrefix + furniture.Type + "_" + furniture.FurnitureID;
        }
    }
}
