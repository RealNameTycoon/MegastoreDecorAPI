using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace MegastoreDecorAPI.Core
{
    internal static class DecorGameBridge
    {
        private static readonly Dictionary<ProductType, DecorData> _byProductType = new Dictionary<ProductType, DecorData>();
        private static readonly Dictionary<FurnitureType, DecorData> _byFurnitureType = new Dictionary<FurnitureType, DecorData>();
        private const string CleanRuntimeRootName = "MegastoreDecorAPI_CleanRuntimeRoot";
        private const string ScaleAppliedMarkerName = "MegastoreDecorAPI_ScaleApplied";
        private const string HitboxRootName = "MegastoreDecorAPI_Hitbox";
        private const string AssignedTypesKey = "MegastoreDecorAPI_AssignedCustomTypes";
        private const string DecorTypeKeyPrefix = "MegastoreDecorAPI_CustomType_";
        private const string TypeDecorKeyPrefix = "MegastoreDecorAPI_DecorIdForType_";
        private const string FurnitureCountKeyPrefix = "FURNITURE_COUNT";
        private const string LightStateKeyPrefix = "MegastoreDecorAPI_LightState_";
        private static Material _validPlacementMaterial;
        private static Material _invalidPlacementMaterial;
        private static Material _ghostPlacementMaterial;
        private static Material _vanillaValidPlacementMaterial;
        private static Material _vanillaInvalidPlacementMaterial;
        private static readonly Dictionary<int, ProductData> _missingDecorProductData = new Dictionary<int, ProductData>();

        internal static bool IsCustomTypeValue(int value)
        {
            return value >= FurnitureConstants.CUSTOM_FURNITURE_START && value <= FurnitureConstants.CUSTOM_FURNITURE_END;
        }

        internal static bool IsCustomProduct(ProductType type)
        {
            return _byProductType.ContainsKey(type) || IsCustomTypeValue((int)type);
        }

        internal static bool IsCustomFurniture(FurnitureType type)
        {
            return _byFurnitureType.ContainsKey(type) || IsCustomTypeValue((int)type);
        }

        internal static DecorData Get(ProductType type)
        {
            DecorData data;
            _byProductType.TryGetValue(type, out data);
            return data;
        }

        internal static DecorData Get(FurnitureType type)
        {
            DecorData data;
            _byFurnitureType.TryGetValue(type, out data);
            return data;
        }

        internal static void AssignRuntimeTypes()
        {
            _byProductType.Clear();
            _byFurnitureType.Clear();

            List<DecorData> decorations = DecorRegistry.GetAll();
            HashSet<int> usedTypes = new HashSet<int>();
            for (int i = 0; i < decorations.Count; i++)
            {
                DecorData decor = decorations[i];
                int value = GetOrAssignPersistentCustomType(decor, usedTypes);
                decor.ProductType = (ProductType)value;
                decor.FurnitureType = (FurnitureType)value;
                decor.productGroup = ProductGroupExtensions.MODDED;

                _byProductType[decor.ProductType] = decor;
                _byFurnitureType[decor.FurnitureType] = decor;
            }
        }

        internal static bool IsKnownLoadedCustomType(int value)
        {
            return _byFurnitureType.ContainsKey((FurnitureType)value) || _byProductType.ContainsKey((ProductType)value);
        }

        internal static void CleanupMissingCustomBoxData(BoxManager manager)
        {
            if (manager == null)
            {
                return;
            }

            IList spawnedBoxIds = ReflectionUtils.GetField(manager, "spawnedBoxIDs") as IList;
            IList spawnedBoxTypes = ReflectionUtils.GetField(manager, "spawnedBoxTypes") as IList;
            if (spawnedBoxIds == null || spawnedBoxTypes == null)
            {
                return;
            }

            int removed = 0;
            for (int i = spawnedBoxIds.Count - 1; i >= 0; i--)
            {
                int boxId = (int)spawnedBoxIds[i];
                FurnitureType furnitureType = GenericDataSerializer.Load("boxFurnitureType" + boxId, FurnitureType.NONE);
                if (!IsMissingCustomFurniture(furnitureType))
                {
                    continue;
                }

                DeleteSavedBoxData(boxId);
                spawnedBoxIds.RemoveAt(i);
                if (i < spawnedBoxTypes.Count)
                {
                    spawnedBoxTypes.RemoveAt(i);
                }
                removed++;
            }

            if (removed > 0)
            {
                ReflectionUtils.Invoke(manager, "SaveBoxData");
                MegastoreDecorAPI.Log.LogWarning("Removed " + removed + " saved custom decor box(es) because their content pack/model is not loaded.");
            }
        }

        internal static void CleanupMissingCustomFurnitureData()
        {
            HashSet<int> loadedTypes = new HashSet<int>();
            List<DecorData> decorations = DecorRegistry.GetAll();
            for (int i = 0; i < decorations.Count; i++)
            {
                loadedTypes.Add((int)decorations[i].FurnitureType);
            }

            List<int> assignedTypes = GetAssignedCustomTypes();
            bool hasPersistentMap = assignedTypes.Count > 0;
            if (!hasPersistentMap)
            {
                for (int typeValue = FurnitureConstants.CUSTOM_FURNITURE_START; typeValue <= FurnitureConstants.CUSTOM_FURNITURE_END; typeValue++)
                {
                    assignedTypes.Add(typeValue);
                }
            }

            int removedTypes = 0;
            for (int i = assignedTypes.Count - 1; i >= 0; i--)
            {
                int typeValue = assignedTypes[i];
                if (!IsCustomTypeValue(typeValue) || loadedTypes.Contains(typeValue))
                {
                    continue;
                }

                int removedInstances = DeleteSavedFurnitureData((FurnitureType)typeValue);
                if (removedInstances > 0 || HasPersistentDecorTypeMapping(typeValue))
                {
                    removedTypes++;
                }

                if (hasPersistentMap)
                {
                    DeletePersistentDecorTypeMapping(typeValue);
                    assignedTypes.RemoveAt(i);
                }
            }

            if (hasPersistentMap)
            {
                SaveAssignedCustomTypes(assignedTypes);
            }

            if (removedTypes > 0)
            {
                MegastoreDecorAPI.Log.LogWarning("Removed saved custom decor furniture data for " + removedTypes + " missing content pack/model type(s).");
            }
        }

        internal static ProductData CreateProductData(DecorData decor)
        {
            ProductData productData = ScriptableObject.CreateInstance<ProductData>();
            productData.name = decor.id;
            productData.type = decor.ProductType;
            productData.productGroup = ProductGroupExtensions.MODDED;
            productData.boxType = decor.boxType;
            productData.cost = Mathf.Max(0f, decor.price);
            productData.unitMarketPrice = Mathf.Max(0f, decor.price);
            productData.productSprite = decor.icon;
            productData.productNameKey = decor.displayName;
            productData.brand = string.IsNullOrEmpty(decor.category) ? decor.modId : decor.category;
            productData.variantCount = 1;
            productData.maxAmountAllowed = decor.maxAmountAllowed;
            productData.boxRowCount = 1;
            productData.boxColumnCount = 1;
            productData.shelfRowCount = 1;
            productData.shelfColumnCount = 1;
            productData.storageRequirement = StorageRequirement.None;
            return productData;
        }

        internal static ProductData CreateMissingDecorProductData(int typeValue)
        {
            ProductData productData;
            if (_missingDecorProductData.TryGetValue(typeValue, out productData))
            {
                return productData;
            }

            productData = ScriptableObject.CreateInstance<ProductData>();
            productData.name = "MegastoreDecorAPI_MissingDecorPackItem_" + typeValue;
            productData.type = (ProductType)typeValue;
            productData.productGroup = ProductGroupExtensions.MODDED;
            productData.boxType = BoxType.XL_BOX;
            productData.cost = 0f;
            productData.unitMarketPrice = 0f;
            productData.productNameKey = "megastore_decor_missing_pack_item";
            productData.brand = "Missing Decor Pack";
            productData.variantCount = 1;
            productData.maxAmountAllowed = -1;
            productData.boxRowCount = 1;
            productData.boxColumnCount = 1;
            productData.shelfRowCount = 1;
            productData.shelfColumnCount = 1;
            productData.storageRequirement = StorageRequirement.None;
            _missingDecorProductData[typeValue] = productData;
            UnityEngine.Object.DontDestroyOnLoad(productData);
            return productData;
        }

        private static int GetOrAssignPersistentCustomType(DecorData decor, HashSet<int> usedTypes)
        {
            int savedType = SafeLoadInt(DecorTypeKeyPrefix + decor.id, -1);
            if (IsCustomTypeValue(savedType) && !usedTypes.Contains(savedType))
            {
                string mappedDecorId = SafeLoadString(TypeDecorKeyPrefix + savedType, "");
                if (string.IsNullOrEmpty(mappedDecorId) || mappedDecorId == decor.id)
                {
                    SavePersistentDecorTypeMapping(decor.id, savedType);
                    usedTypes.Add(savedType);
                    return savedType;
                }
            }

            List<int> assignedTypes = GetAssignedCustomTypes();
            for (int typeValue = FurnitureConstants.CUSTOM_FURNITURE_START; typeValue <= FurnitureConstants.CUSTOM_FURNITURE_END; typeValue++)
            {
                if (usedTypes.Contains(typeValue) || assignedTypes.Contains(typeValue))
                {
                    continue;
                }

                SavePersistentDecorTypeMapping(decor.id, typeValue);
                usedTypes.Add(typeValue);
                return typeValue;
            }

            for (int typeValue = FurnitureConstants.CUSTOM_FURNITURE_START; typeValue <= FurnitureConstants.CUSTOM_FURNITURE_END; typeValue++)
            {
                if (usedTypes.Contains(typeValue))
                {
                    continue;
                }

                SavePersistentDecorTypeMapping(decor.id, typeValue);
                usedTypes.Add(typeValue);
                return typeValue;
            }

            MegastoreDecorAPI.Log.LogError("No custom furniture type IDs are available. Increase the custom furniture range.");
            return FurnitureConstants.CUSTOM_FURNITURE_END;
        }

        private static List<int> GetAssignedCustomTypes()
        {
            try
            {
                return GenericDataSerializer.Load(AssignedTypesKey, new List<int>()) ?? new List<int>();
            }
            catch (NullReferenceException)
            {
                return new List<int>();
            }
            catch (Exception e)
            {
                MegastoreDecorAPI.LogDebug("Could not load assigned custom decor types yet: " + e.Message);
                return new List<int>();
            }
        }

        private static void SaveAssignedCustomTypes(List<int> assignedTypes)
        {
            SafeSave(delegate
            {
                GenericDataSerializer.Save(AssignedTypesKey, assignedTypes);
            });
        }

        private static void SavePersistentDecorTypeMapping(string decorId, int typeValue)
        {
            if (string.IsNullOrEmpty(decorId) || !IsCustomTypeValue(typeValue))
            {
                return;
            }

            List<int> assignedTypes = GetAssignedCustomTypes();
            if (!assignedTypes.Contains(typeValue))
            {
                assignedTypes.Add(typeValue);
                assignedTypes.Sort();
                SaveAssignedCustomTypes(assignedTypes);
            }

            SafeSave(delegate
            {
                GenericDataSerializer.SaveInt(DecorTypeKeyPrefix + decorId, typeValue);
                GenericDataSerializer.SaveString(TypeDecorKeyPrefix + typeValue, decorId);
            });
        }

        private static bool HasPersistentDecorTypeMapping(int typeValue)
        {
            try
            {
                return GenericDataSerializer.HasKey(TypeDecorKeyPrefix + typeValue);
            }
            catch (NullReferenceException)
            {
                return false;
            }
            catch (Exception e)
            {
                MegastoreDecorAPI.LogDebug("Could not check custom decor type mapping yet: " + e.Message);
                return false;
            }
        }

        private static void DeletePersistentDecorTypeMapping(int typeValue)
        {
            string decorId = SafeLoadString(TypeDecorKeyPrefix + typeValue, "");
            if (!string.IsNullOrEmpty(decorId))
            {
                SafeSave(delegate
                {
                    GenericDataSerializer.DeleteKey(DecorTypeKeyPrefix + decorId);
                });
            }

            SafeSave(delegate
            {
                GenericDataSerializer.DeleteKey(TypeDecorKeyPrefix + typeValue);
            });
        }

        private static int SafeLoadInt(string key, int fallback)
        {
            try
            {
                return GenericDataSerializer.LoadInt(key, fallback);
            }
            catch (NullReferenceException)
            {
                return fallback;
            }
            catch (Exception e)
            {
                MegastoreDecorAPI.LogDebug("Could not load custom decor int '" + key + "' yet: " + e.Message);
                return fallback;
            }
        }

        private static string SafeLoadString(string key, string fallback)
        {
            try
            {
                return GenericDataSerializer.LoadString(key, fallback);
            }
            catch (NullReferenceException)
            {
                return fallback;
            }
            catch (Exception e)
            {
                MegastoreDecorAPI.LogDebug("Could not load custom decor string '" + key + "' yet: " + e.Message);
                return fallback;
            }
        }

        private static void SafeSave(Action saveAction)
        {
            try
            {
                saveAction();
            }
            catch (NullReferenceException)
            {
            }
            catch (Exception e)
            {
                MegastoreDecorAPI.LogDebug("Could not save custom decor type mapping yet: " + e.Message);
            }
        }

        private static bool IsMissingCustomFurniture(FurnitureType type)
        {
            return type != FurnitureType.NONE && IsCustomTypeValue((int)type) && Get(type) == null;
        }

        private static void DeleteSavedBoxData(int boxId)
        {
            GenericDataSerializer.DeleteKey("boxPosition" + boxId);
            GenericDataSerializer.DeleteKey("boxRotation" + boxId);
            GenericDataSerializer.DeleteKey("boxIsOpen" + boxId);
            GenericDataSerializer.DeleteKey("boxProductCount" + boxId);
            GenericDataSerializer.DeleteKey("boxProductType" + boxId);
            GenericDataSerializer.DeleteKey("boxPlaceableType" + boxId);
            GenericDataSerializer.DeleteKey("boxFurnitureType" + boxId);
            GenericDataSerializer.DeleteKey("boxIsInReturnArea" + boxId);
            GenericDataSerializer.DeleteKey("boxIsStored" + boxId);
            GenericDataSerializer.DeleteKey("reservedEmployeeID" + boxId);
            GenericDataSerializer.DeleteKey("PACKABLE_ID_KEY" + boxId);
            GenericDataSerializer.DeleteKey("BOX_FRESHNESS_KEY" + boxId);
            GenericDataSerializer.DeleteKey("BOX_FROZEN_DAMAGE_KEY" + boxId);
            GenericDataSerializer.DeleteKey("IS_BOX_PERISHABLE_KEY" + boxId);
            GenericDataSerializer.DeleteKey("IS_BOX_SPOILABLE" + boxId);
        }

        private static int DeleteSavedFurnitureData(FurnitureType type)
        {
            int count = GenericDataSerializer.LoadInt(FurnitureCountKeyPrefix + type);
            if (count <= 0)
            {
                GenericDataSerializer.DeleteKey(FurnitureCountKeyPrefix + type);
                return 0;
            }

            for (int id = 0; id < count; id++)
            {
                GenericDataSerializer.DeleteKey("FurniturePosition" + type + id);
                GenericDataSerializer.DeleteKey("FurnitureRotation" + type + id);
                GenericDataSerializer.DeleteKey("FURNITURE_PACKED_KEY" + type + id);
                GenericDataSerializer.DeleteKey("FURNITURE_DELETED_KEY" + type + id);
                GenericDataSerializer.DeleteKey("displayed_id_" + type + id);
                GenericDataSerializer.DeleteKey(LightStateKeyPrefix + type + "_" + id);
                GenericDataSerializer.DeleteKey(ModdedFurniture.InstanceScaleKeyPrefix + type + id);
                GenericDataSerializer.DeleteKey(ModdedFurniture.FreeplacedKeyPrefix + type + id);
            }

            GenericDataSerializer.DeleteKey(FurnitureCountKeyPrefix + type);
            return count;
        }

        internal static Furniture PreparePrefab(DecorData decor)
        {
            if (decor == null || decor.prefab == null)
            {
                return null;
            }

            ReplaceBundlePrefabWithCleanRoot(decor);

            Furniture furniture = decor.prefab.GetComponent<Furniture>();
            if (furniture == null)
            {
                furniture = decor.prefab.AddComponent<ModdedFurniture>();
            }
            ModdedFurniture moddedFurniture = furniture as ModdedFurniture;
            if (moddedFurniture != null)
            {
                moddedFurniture.Decor = decor;
            }

            Moveable moveable = decor.prefab.GetComponent<Moveable>();
            if (moveable == null)
            {
                moveable = decor.prefab.AddComponent<Moveable>();
            }

            Rigidbody rigidbody = decor.prefab.GetComponent<Rigidbody>();
            if (rigidbody == null)
            {
                rigidbody = decor.prefab.AddComponent<Rigidbody>();
            }
            rigidbody.isKinematic = true;
            rigidbody.useGravity = false;

            ReflectionUtils.SetField(furniture, "type", decor.FurnitureType);
            ReflectionUtils.SetField(furniture, "moveable", moveable);
            ReflectionUtils.SetField(furniture, "solidObject", decor.prefab);
            ReflectionUtils.SetField(moveable, "movedObject", furniture);
            ApplyOffsets(decor, decor.prefab);
            BakeDisplayScale(decor, decor.prefab);
            ConfigureCollider(decor, decor.prefab, isPlacementTrigger: true);
            ConfigureMoveableCollider(moveable, decor.prefab);
            ConfigureInteractionStarter(furniture, decor.prefab);
            ConfigureNavObstacle(decor, decor.prefab, placed: false);
            NormalizeDecorPrefab(decor);
            ConfigureMoveableRenderers(decor, moveable, decor.prefab);

            decor.prefab.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(decor.prefab);
            return furniture;
        }

        internal static Transform EnsureVisualRoot(GameObject root)
        {
            if (root == null)
            {
                return null;
            }

            Transform visualRoot = root.transform.Find("MegastoreDecorVisualRoot");
            if (visualRoot != null)
            {
                return visualRoot;
            }

            GameObject visualRootObject = new GameObject("MegastoreDecorVisualRoot");
            visualRoot = visualRootObject.transform;
            visualRoot.SetParent(root.transform, false);

            List<Transform> children = new List<Transform>();
            for (int i = 0; i < root.transform.childCount; i++)
            {
                Transform child = root.transform.GetChild(i);
                if (child != visualRoot && child.name != ScaleAppliedMarkerName)
                {
                    children.Add(child);
                }
            }

            for (int i = 0; i < children.Count; i++)
            {
                children[i].SetParent(visualRoot, false);
            }

            return visualRoot;
        }

        internal static void ApplyOffsets(DecorData decor, GameObject root)
        {
            if (decor == null || root == null)
            {
                return;
            }

            Transform visualRoot = EnsureVisualRoot(root);
            if (visualRoot != null)
            {
                float offsetScale = root.transform.Find(ScaleAppliedMarkerName) != null ? Mathf.Max(0.001f, decor.manifestScaleMultiplier) : 1f;
                visualRoot.localPosition = decor.visualOffset * offsetScale;
                visualRoot.localEulerAngles = decor.rotationOffset;
                visualRoot.localScale = Vector3.one;
            }
        }

        internal static void InjectProductPool(ProductPool pool)
        {
            if (pool == null)
            {
                return;
            }

            AssignRuntimeTypes();

            IDictionary furnitureData = ReflectionUtils.GetField(pool, "furnitureData") as IDictionary;
            if (furnitureData == null)
            {
                MegastoreDecorAPI.Log.LogWarning("Could not access ProductPool furnitureData.");
                return;
            }

            foreach (DecorData decor in DecorRegistry.GetAll())
            {
                ProductPool.ProductTypeToFurnitureType[decor.ProductType] = decor.FurnitureType;
                furnitureData[decor.FurnitureType] = CreateProductData(decor);
            }
        }

        internal static void InjectFurniturePool(FurniturePool pool)
        {
            if (pool == null)
            {
                return;
            }

            IDictionary furniturePool = ReflectionUtils.GetField(pool, "furniturePool") as IDictionary;
            if (furniturePool == null)
            {
                MegastoreDecorAPI.Log.LogWarning("Could not access FurniturePool furniturePool.");
                return;
            }

            foreach (DecorData decor in DecorRegistry.GetAll())
            {
                Furniture furniture = PreparePrefab(decor);
                if (furniture == null)
                {
                    continue;
                }

                FurnitureListContainer container = null;
                if (furniturePool.Contains(decor.FurnitureType))
                {
                    container = furniturePool[decor.FurnitureType] as FurnitureListContainer;
                }

                if (container == null)
                {
                    container = new FurnitureListContainer { furnitures = new List<Furniture>() };
                    furniturePool[decor.FurnitureType] = container;
                }

                if (!container.furnitures.Contains(furniture))
                {
                    container.furnitures.Add(furniture);
                }
            }
        }

        internal static Furniture CreateCustomFurnitureInstance(FurniturePool pool, FurnitureType type)
        {
            DecorData decor = Get(type);
            if (pool == null || decor == null)
            {
                return null;
            }

            InjectFurniturePool(pool);
            Furniture template = PreparePrefab(decor);
            if (template == null)
            {
                return null;
            }

            Furniture instance = UnityEngine.Object.Instantiate(template);
            instance.name = template.name + "_Instance";
            instance.transform.SetParent(pool.transform);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            ModdedFurniture moddedFurniture = instance as ModdedFurniture;
            if (moddedFurniture != null)
            {
                moddedFurniture.Decor = decor;
            }

            ReflectionUtils.SetField(instance, "type", decor.FurnitureType);
            ReflectionUtils.SetField(instance, "solidObject", instance.gameObject);

            Moveable moveable = instance.GetComponent<Moveable>();
            if (moveable == null)
            {
                moveable = instance.gameObject.AddComponent<Moveable>();
            }
            ReflectionUtils.SetField(instance, "moveable", moveable);
            ReflectionUtils.SetField(moveable, "movedObject", instance);

            Rigidbody rigidbody = instance.GetComponent<Rigidbody>();
            if (rigidbody == null)
            {
                rigidbody = instance.gameObject.AddComponent<Rigidbody>();
            }
            rigidbody.isKinematic = true;
            rigidbody.useGravity = false;

            BakeDisplayScale(decor, instance.gameObject);
            ApplyOffsets(decor, instance.gameObject);
            NormalizeDecorInstance(decor, instance.gameObject);
            EnsureRenderersEnabled(instance.gameObject);
            ConfigureCollider(decor, instance.gameObject, isPlacementTrigger: true);
            ConfigureMoveableCollider(moveable, instance.gameObject);
            ConfigureInteractionStarter(instance, instance.gameObject);
            ConfigureNavObstacle(decor, instance.gameObject, placed: false);
            ConfigureMoveableRenderers(decor, moveable, instance.gameObject);

            IDictionary furniturePool = ReflectionUtils.GetField(pool, "furniturePool") as IDictionary;
            FurnitureListContainer container = furniturePool != null && furniturePool.Contains(type) ? furniturePool[type] as FurnitureListContainer : null;
            if (container != null && !container.furnitures.Contains(instance))
            {
                container.furnitures.Add(instance);
            }

            instance.gameObject.SetActive(true);
            return instance;
        }

        internal static void RefreshInactivePooledFurniture(DecorData decor, float visualScaleDelta)
        {
            if (decor == null || !IsCustomFurniture(decor.FurnitureType))
            {
                return;
            }

            FurniturePool pool;
            try
            {
                pool = SingletonBehaviour<FurniturePool>.Instance;
            }
            catch (Exception)
            {
                return;
            }

            if (pool == null)
            {
                return;
            }

            IDictionary furniturePool = ReflectionUtils.GetField(pool, "furniturePool") as IDictionary;
            if (furniturePool == null || !furniturePool.Contains(decor.FurnitureType))
            {
                return;
            }

            FurnitureListContainer container = furniturePool[decor.FurnitureType] as FurnitureListContainer;
            if (container == null || container.furnitures == null)
            {
                return;
            }

            for (int i = 0; i < container.furnitures.Count; i++)
            {
                Furniture furniture = container.furnitures[i];
                if (furniture == null || furniture.gameObject.activeSelf)
                {
                    continue;
                }

                ApplyVisualScaleDelta(furniture.gameObject, visualScaleDelta);
                ApplyOffsets(decor, furniture.gameObject);
                ConfigureCollider(decor, furniture.gameObject, isPlacementTrigger: true);
                ConfigureMoveableCollider(furniture.Moveable, furniture.gameObject);
                ConfigureInteractionStarter(furniture, furniture.gameObject);
                ConfigureMoveableRenderers(decor, furniture.Moveable, furniture.gameObject);
                ConfigureNavObstacle(decor, furniture.gameObject, placed: false);
            }
        }

        private static void ApplyVisualScaleDelta(GameObject root, float scaleDelta)
        {
            if (root == null || Mathf.Approximately(scaleDelta, 1f))
            {
                return;
            }

            Transform visualRoot = EnsureVisualRoot(root);
            if (visualRoot == null)
            {
                return;
            }

            for (int i = 0; i < visualRoot.childCount; i++)
            {
                Transform child = visualRoot.GetChild(i);
                if (child == null || child.name == ScaleAppliedMarkerName || child.name == HitboxRootName)
                {
                    continue;
                }

                child.localPosition *= scaleDelta;
                child.localScale *= scaleDelta;
                ScaleLights(child, scaleDelta);
            }
        }

        private static void ScaleLights(Transform root, float scaleDelta)
        {
            Light[] lights = root.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null)
                {
                    continue;
                }

                lights[i].range *= scaleDelta;
                lights[i].cookieSize *= scaleDelta;
            }
        }

        private static void ReplaceBundlePrefabWithCleanRoot(DecorData decor)
        {
            if (decor == null || decor.prefab == null)
            {
                return;
            }

            if (decor.prefab.name == CleanRuntimeRootName)
            {
                return;
            }

            MeshFilter[] sourceFilters = decor.prefab.GetComponentsInChildren<MeshFilter>(true);
            if (sourceFilters.Length == 0)
            {
                MegastoreDecorAPI.Log.LogWarning("Could not build clean runtime root for '" + decor.displayName + "' because no MeshFilter was found.");
                return;
            }

            GameObject sourceRoot = decor.prefab;
            GameObject cleanRoot = new GameObject(CleanRuntimeRootName);
            cleanRoot.layer = RayShooter.FURNITURE_LAYER;
            cleanRoot.tag = "Untagged";
            float displayScale = Mathf.Max(0.001f, decor.displayScale);

            int copied = 0;
            for (int i = 0; i < sourceFilters.Length; i++)
            {
                MeshFilter sourceFilter = sourceFilters[i];
                if (sourceFilter == null || sourceFilter.sharedMesh == null)
                {
                    continue;
                }

                GameObject visual = new GameObject(sourceFilter.name + "_CleanVisual");
                visual.layer = RayShooter.FURNITURE_LAYER;
                visual.tag = "Untagged";
                visual.transform.SetParent(cleanRoot.transform, false);

                Matrix4x4 localMatrix = sourceRoot.transform.worldToLocalMatrix * sourceFilter.transform.localToWorldMatrix;
                visual.transform.localPosition = ((Vector3)localMatrix.GetColumn(3)) * displayScale;
                visual.transform.localRotation = localMatrix.rotation;
                visual.transform.localScale = localMatrix.lossyScale * displayScale;

                MeshFilter meshFilter = visual.AddComponent<MeshFilter>();
                meshFilter.sharedMesh = sourceFilter.sharedMesh;

                MeshRenderer meshRenderer = visual.AddComponent<MeshRenderer>();
                Renderer sourceRenderer = sourceFilter.GetComponent<Renderer>();
                meshRenderer.sharedMaterials = NormalizeMaterialArray(sourceRenderer != null ? sourceRenderer.sharedMaterials : null);
                meshRenderer.enabled = true;
                meshRenderer.forceRenderingOff = false;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                meshRenderer.receiveShadows = true;
                copied++;
            }

            int copiedLights = CopyLights(sourceRoot, cleanRoot, displayScale);

            if (!Mathf.Approximately(displayScale, 1f))
            {
                decor.hitboxCenter *= displayScale;
                decor.hitboxSize *= displayScale;
                decor.displayScale = 1f;

                GameObject marker = new GameObject(ScaleAppliedMarkerName);
                marker.hideFlags = HideFlags.HideAndDontSave;
                marker.transform.SetParent(cleanRoot.transform, false);
            }

            NormalizeCleanRootOrigin(cleanRoot, decor);

            decor.prefab = cleanRoot;
            MegastoreDecorAPI.LogDebug(string.Format(
                "Built clean runtime root for '{0}' from {1} mesh visual(s) and {2} light(s). Applied scale={3:0.###}, renderer bounds={4}, hitbox center={5}, hitbox size={6}.",
                decor.displayName,
                copied,
                copiedLights,
                displayScale,
                GetRendererBoundsText(cleanRoot),
                decor.hitboxCenter,
                decor.hitboxSize));
        }

        private static void NormalizeCleanRootOrigin(GameObject cleanRoot, DecorData decor)
        {
            Bounds localBounds;
            if (!TryGetLocalRendererBounds(cleanRoot, out localBounds))
            {
                return;
            }

            Vector3 offset = new Vector3(-localBounds.center.x, -localBounds.min.y, -localBounds.center.z);
            if (offset.sqrMagnitude <= 0.000001f)
            {
                return;
            }

            List<Transform> children = new List<Transform>();
            for (int i = 0; i < cleanRoot.transform.childCount; i++)
            {
                Transform child = cleanRoot.transform.GetChild(i);
                if (child.name != ScaleAppliedMarkerName)
                {
                    children.Add(child);
                }
            }

            for (int i = 0; i < children.Count; i++)
            {
                children[i].localPosition += offset;
            }

            if (decor != null && decor.hitboxSize != Vector3.zero)
            {
                decor.hitboxCenter += offset;
                decor.runtimeOriginOffset += offset;
            }

            MegastoreDecorAPI.LogDebug(string.Format("Normalized clean root origin for '{0}' by {1}.", decor != null ? decor.displayName : cleanRoot.name, offset));
        }

        private static bool TryGetLocalRendererBounds(GameObject root, out Bounds bounds)
        {
            bounds = new Bounds(Vector3.zero, Vector3.zero);
            if (root == null)
            {
                return false;
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Matrix4x4 worldToLocal = root.transform.worldToLocalMatrix;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                Bounds rendererBounds = renderer.bounds;
                Vector3 center = rendererBounds.center;
                Vector3 extents = rendererBounds.extents;
                for (int x = -1; x <= 1; x += 2)
                {
                    for (int y = -1; y <= 1; y += 2)
                    {
                        for (int z = -1; z <= 1; z += 2)
                        {
                            Vector3 corner = center + Vector3.Scale(extents, new Vector3(x, y, z));
                            Vector3 local = worldToLocal.MultiplyPoint3x4(corner);
                            if (!hasBounds)
                            {
                                bounds = new Bounds(local, Vector3.zero);
                                hasBounds = true;
                            }
                            else
                            {
                                bounds.Encapsulate(local);
                            }
                        }
                    }
                }
            }

            return hasBounds;
        }

        private static int CopyLights(GameObject sourceRoot, GameObject cleanRoot, float displayScale)
        {
            Light[] sourceLights = sourceRoot.GetComponentsInChildren<Light>(true);
            int copied = 0;
            for (int i = 0; i < sourceLights.Length; i++)
            {
                Light sourceLight = sourceLights[i];
                if (sourceLight == null)
                {
                    continue;
                }

                GameObject lightObject = new GameObject(sourceLight.name + "_CleanLight");
                lightObject.layer = RayShooter.FURNITURE_LAYER;
                lightObject.tag = "Untagged";
                lightObject.transform.SetParent(cleanRoot.transform, false);

                Matrix4x4 localMatrix = sourceRoot.transform.worldToLocalMatrix * sourceLight.transform.localToWorldMatrix;
                lightObject.transform.localPosition = ((Vector3)localMatrix.GetColumn(3)) * displayScale;
                lightObject.transform.localRotation = localMatrix.rotation;
                lightObject.transform.localScale = Vector3.one;

                Light copiedLight = lightObject.AddComponent<Light>();
                CopyLightSettings(sourceLight, copiedLight, displayScale);
                copied++;
            }

            return copied;
        }

        private static void CopyLightSettings(Light source, Light target, float displayScale)
        {
            target.type = source.type;
            target.color = source.color;
            target.intensity = source.intensity;
            target.bounceIntensity = source.bounceIntensity;
            target.range = source.range * Mathf.Max(0.001f, displayScale);
            target.spotAngle = source.spotAngle;
            target.innerSpotAngle = source.innerSpotAngle;
            target.cookie = source.cookie;
            target.cookieSize = source.cookieSize * Mathf.Max(0.001f, displayScale);
            target.renderMode = source.renderMode;
            target.cullingMask = source.cullingMask;
            target.shadows = source.shadows;
            target.shadowStrength = source.shadowStrength;
            target.shadowBias = source.shadowBias;
            target.shadowNormalBias = source.shadowNormalBias;
            target.enabled = source.enabled;
        }

        private static void BakeDisplayScale(DecorData decor, GameObject root)
        {
            if (decor == null || root == null)
            {
                return;
            }

            float scale = Mathf.Max(0.001f, decor.displayScale);
            if (Mathf.Approximately(scale, 1f) || root.transform.Find(ScaleAppliedMarkerName) != null)
            {
                root.transform.localScale = Vector3.one;
                return;
            }

            List<Transform> children = new List<Transform>();
            for (int i = 0; i < root.transform.childCount; i++)
            {
                Transform child = root.transform.GetChild(i);
                if (child.name != ScaleAppliedMarkerName)
                {
                    children.Add(child);
                }
            }

            for (int i = 0; i < children.Count; i++)
            {
                Transform child = children[i];
                child.localPosition *= scale;
                BakeMeshFilterScale(child, scale);
            }

            decor.hitboxCenter *= scale;
            decor.hitboxSize *= scale;
            root.transform.localScale = Vector3.one;

            GameObject marker = new GameObject(ScaleAppliedMarkerName);
            marker.hideFlags = HideFlags.HideAndDontSave;
            marker.transform.SetParent(root.transform, false);

            MegastoreDecorAPI.LogDebug(string.Format(
                "Applied display scale {0:0.###} to '{1}'. Scaled hitbox center={2}, size={3}, renderer bounds={4}.",
                scale,
                decor.displayName,
                decor.hitboxCenter,
                decor.hitboxSize,
                GetRendererBoundsText(root)));
        }

        private static void BakeMeshFilterScale(Transform root, float scale)
        {
            MeshFilter[] meshFilters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter meshFilter = meshFilters[i];
                if (meshFilter == null || meshFilter.sharedMesh == null)
                {
                    continue;
                }

                Mesh mesh = UnityEngine.Object.Instantiate(meshFilter.sharedMesh);
                mesh.name = meshFilter.sharedMesh.name + "_MegastoreScaled";
                Vector3[] vertices = mesh.vertices;
                for (int j = 0; j < vertices.Length; j++)
                {
                    vertices[j] *= scale;
                }

                mesh.vertices = vertices;
                mesh.RecalculateBounds();
                meshFilter.sharedMesh = mesh;
                UnityEngine.Object.DontDestroyOnLoad(mesh);
            }
        }

        private static string GetRendererBoundsText(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds bounds = new Bounds(root.transform.position, Vector3.zero);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null)
                {
                    continue;
                }

                if (!hasBounds)
                {
                    bounds = renderers[i].bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }
            }

            return hasBounds ? bounds.size.ToString() : "none";
        }

        internal static void InitializeSavedFurniture(SpawnManager spawnManager)
        {
            if (spawnManager == null)
            {
                return;
            }

            IList furnitures = ReflectionUtils.GetField(spawnManager, "furnitures") as IList;
            object furnitureDictionaryObject = ReflectionUtils.GetField(spawnManager, "furnituresDictionary");
            if (furnitures == null || furnitureDictionaryObject == null)
            {
                return;
            }

            foreach (DecorData decor in DecorRegistry.GetAll())
            {
                int count = spawnManager.GetFurnitureCount(decor.FurnitureType);
                for (int i = 0; i < count; i++)
                {
                    bool packed = GenericDataSerializer.LoadBool("FURNITURE_PACKED_KEY" + decor.FurnitureType + i);
                    bool deleted = GenericDataSerializer.LoadBool("FURNITURE_DELETED_KEY" + decor.FurnitureType + i);
                    if (packed || deleted || ContainsFurniture(furnitures, decor.FurnitureType, i))
                    {
                        continue;
                    }

                    Furniture furniture = SingletonBehaviour<FurniturePool>.Instance.GetFurniture(decor.FurnitureType);
                    if (furniture == null)
                    {
                        continue;
                    }

                    furniture.InitializeOldFurniture(i);
                    furnitures.Add(furniture);
                    AddFurnitureToSpawnDictionary(furnitureDictionaryObject, furniture);
                }
            }
        }

        internal static Box SpawnCustomFurnitureBox(BoxManager manager, FurnitureType type, Vector3 position, Vector3 eulerRotation)
        {
            DecorData decor = Get(type);
            if (decor == null)
            {
                return null;
            }

            int spawnedBoxCount = (int)ReflectionUtils.GetField(manager, "spawnedBoxCount");
            Box box = SingletonBehaviour<BoxPool>.Instance.GetBox(decor.boxType);
            box.Initialize(spawnedBoxCount);
            box.FillWithFurniture(type);
            box.transform.position = position;
            box.transform.eulerAngles = eulerRotation;
            box.SaveLocation();

            ((IList)ReflectionUtils.GetField(manager, "spawnedBoxIDs")).Add(spawnedBoxCount);
            ((IList)ReflectionUtils.GetField(manager, "spawnedBoxTypes")).Add(decor.boxType);
            ((IDictionary)ReflectionUtils.GetField(manager, "spawnedBoxes")).Add(spawnedBoxCount, box);
            ReflectionUtils.SetField(manager, "spawnedBoxCount", spawnedBoxCount + 1);
            ReflectionUtils.Invoke(manager, "SaveBoxData");
            return box;
        }

        internal static bool TryUnboxCustomFurniture(Box sourceBox)
        {
            if (sourceBox == null)
            {
                return false;
            }

            FurnitureType containedType = sourceBox.ContainedFurnitureType;
            DecorData decor = Get(containedType);
            if (decor == null)
            {
                if (!IsCustomFurniture(containedType))
                {
                    return false;
                }

                try
                {
                    SingletonBehaviour<PlacementManager>.Instance.SetWillPlaceObject(false);
                }
                catch (Exception)
                {
                }

                sourceBox.Close(false);
                MegastoreDecorAPI.Log.LogWarning("Could not unbox custom decor furniture type " + (int)containedType + " because its content pack is not loaded.");
                return true;
            }

            SingletonBehaviour<BoxManager>.Instance.ThrowBox();

            Vector3 cancelBoxPosition = sourceBox.transform.position;
            Vector3 cancelBoxEulerAngles = sourceBox.transform.eulerAngles;
            int furnitureID = GenericDataSerializer.LoadInt("PACKABLE_ID_KEY" + sourceBox.BoxID, -1);
            Furniture newFurniture = SingletonBehaviour<FurniturePool>.Instance.GetFurniture(containedType);
            if (newFurniture == null)
            {
                MegastoreDecorAPI.Log.LogError("Could not get custom furniture from pool for " + containedType + " (" + decor.displayName + ").");
                return true;
            }

            ModdedFurniture moddedFurniture = newFurniture as ModdedFurniture;
            if (moddedFurniture != null && moddedFurniture.Decor == null)
            {
                moddedFurniture.Decor = decor;
            }

            newFurniture.gameObject.SetActive(true);
            newFurniture.transform.position = sourceBox.transform.position;
            newFurniture.transform.rotation = decor.isWallDecoration ? sourceBox.transform.rotation : Quaternion.identity;
            BakeDisplayScale(decor, newFurniture.gameObject);
            ApplyOffsets(decor, newFurniture.gameObject);
            NormalizeDecorInstance(decor, newFurniture.gameObject);
            EnsureRenderersEnabled(newFurniture.gameObject);
            newFurniture.SetFloorLayers();
            ConfigureCollider(decor, newFurniture.gameObject, isPlacementTrigger: true);
            ConfigureMoveableCollider(newFurniture.Moveable, newFurniture.gameObject);
            ConfigureInteractionStarter(newFurniture, newFurniture.gameObject);
            ConfigureNavObstacle(decor, newFurniture.gameObject, placed: false);
            ConfigureMoveableRenderers(decor, newFurniture.Moveable, newFurniture.gameObject);
            DecorEditorController.SetCurrent(newFurniture, decor);

            newFurniture.StartNewPlacement(delegate
            {
                int furnitureCount = SingletonBehaviour<SpawnManager>.Instance.GetFurnitureCount(newFurniture.Type);
                if (furnitureID == -1)
                {
                    newFurniture.InitializeNewFurniture(furnitureCount);
                    SingletonBehaviour<SpawnManager>.Instance.AddNewFurniture(newFurniture);
                    EventManager.NotifyEvent(PlaceableEvents.NEW_FURNITURE_PLACED, newFurniture.Type);
                }
                else
                {
                    newFurniture.InitializeOldFurniture(furnitureID, isPacked: true);
                    SingletonBehaviour<SpawnManager>.Instance.UnpackFurniture(newFurniture);
                    SingletonBehaviour<SpawnManager>.Instance.AddOldFurniture(newFurniture);
                    EventManager.NotifyEvent(PlaceableEvents.NEW_FURNITURE_PLACED, newFurniture.Type);
                }
            }, delegate
            {
                FurnitureType furnitureType = newFurniture.Type;
                Box box = SingletonBehaviour<BoxManager>.Instance.SpawnBox(furnitureType, cancelBoxPosition, cancelBoxEulerAngles);
                if (furnitureID != -1)
                {
                    box.SetPackableID(furnitureID);
                }

                newFurniture.gameObject.SetActive(false);
                SingletonBehaviour<BoxManager>.Instance.PickUpBox(box);
            });

            SingletonBehaviour<BoxManager>.Instance.DeleteBox(sourceBox.BoxID);
            return true;
        }

        internal static void ConfigureColliderForInstance(DecorData decor, GameObject root)
        {
            if (decor == null || root == null)
            {
                return;
            }

            ConfigureCollider(decor, root, isPlacementTrigger: true);
            ConfigureMoveableCollider(root.GetComponent<Moveable>(), root);
            ConfigureInteractionStarter(root.GetComponent<Furniture>(), root);
            ConfigureNavObstacle(decor, root, placed: false);
        }

        internal static void SetPlacedCollision(Furniture furniture, bool placed)
        {
            if (furniture == null)
            {
                return;
            }

            DecorData decor = Get(furniture.Type);
            if (decor == null)
            {
                return;
            }

            ConfigureCollider(decor, furniture.gameObject, isPlacementTrigger: !placed);
            ConfigureMoveableCollider(furniture.Moveable, furniture.gameObject);
            ConfigureInteractionStarter(furniture, furniture.gameObject);
            ConfigureNavObstacle(decor, furniture.gameObject, placed);
        }

        internal static void SetGhostLook(ModdedFurniture furniture, bool ghost)
        {
            if (furniture == null)
            {
                return;
            }

            ModdedGhostMaterialState state = furniture.GetComponent<ModdedGhostMaterialState>();
            if (state == null)
            {
                state = furniture.gameObject.AddComponent<ModdedGhostMaterialState>();
            }

            if (ghost)
            {
                ApplyGhostLook(furniture, state);
            }
            else
            {
                RestoreGhostLook(furniture, state);
            }
        }

        private static void ApplyGhostLook(ModdedFurniture furniture, ModdedGhostMaterialState state)
        {
            if (state.isGhost)
            {
                return;
            }

            Material ghostMaterial = GetVanillaPlacementMaterial(valid: true);
            Material invalidGhostMaterial = GetVanillaPlacementMaterial(valid: false);
            if (ghostMaterial == null)
            {
                ghostMaterial = GetGhostPlacementMaterial();
            }
            if (invalidGhostMaterial == null)
            {
                invalidGhostMaterial = ghostMaterial;
            }

            Renderer[] renderers = furniture.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || renderer.name.Contains("Preview"))
                {
                    continue;
                }

                if (!state.originalMaterials.ContainsKey(renderer))
                {
                    state.originalMaterials[renderer] = renderer.sharedMaterials;
                }

                Material[] ghostMaterials = new Material[renderer.sharedMaterials.Length];
                for (int j = 0; j < ghostMaterials.Length; j++)
                {
                    ghostMaterials[j] = ghostMaterial;
                }
                renderer.sharedMaterials = ghostMaterials;
            }

            Moveable moveable = furniture.Moveable;
            if (moveable != null)
            {
                state.originalValidMaterial = ReflectionUtils.GetField(moveable, "validMaterial") as Material;
                state.originalInvalidMaterial = ReflectionUtils.GetField(moveable, "invalidMaterial") as Material;
                ReflectionUtils.SetField(moveable, "validMaterial", ghostMaterial);
                ReflectionUtils.SetField(moveable, "invalidMaterial", invalidGhostMaterial);
            }

            state.isGhost = true;
        }

        private static void RestoreGhostLook(ModdedFurniture furniture, ModdedGhostMaterialState state)
        {
            if (!state.isGhost)
            {
                RestoreMoveableSolidMaterials(furniture);
                return;
            }

            foreach (KeyValuePair<Renderer, Material[]> pair in state.originalMaterials)
            {
                if (pair.Key != null)
                {
                    pair.Key.sharedMaterials = pair.Value;
                    pair.Key.materials = pair.Value;
                }
            }
            state.originalMaterials.Clear();

            Moveable moveable = furniture.Moveable;
            if (moveable != null)
            {
                if (state.originalValidMaterial != null)
                {
                    ReflectionUtils.SetField(moveable, "validMaterial", state.originalValidMaterial);
                }
                if (state.originalInvalidMaterial != null)
                {
                    ReflectionUtils.SetField(moveable, "invalidMaterial", state.originalInvalidMaterial);
                }
            }

            state.originalValidMaterial = null;
            state.originalInvalidMaterial = null;
            state.isGhost = false;
            RestoreMoveableSolidMaterials(furniture);
        }

        internal static void RestoreMoveableSolidMaterials(ModdedFurniture furniture)
        {
            if (furniture == null)
            {
                return;
            }

            Moveable moveable = furniture.Moveable;
            if (moveable == null)
            {
                return;
            }

            Material material = GetFirstMaterial(
                furniture.GetComponentsInChildren<MeshRenderer>(true),
                furniture.GetComponentsInChildren<SkinnedMeshRenderer>(true));

            if (material == null)
            {
                return;
            }

            ReflectionUtils.SetField(moveable, "validMaterial", material);
            ReflectionUtils.SetField(moveable, "invalidMaterial", material);
        }

        internal static float GetSuggestedPlacementRadius(DecorData decor, GameObject root)
        {
            float largestDimension = 0f;

            if (root != null)
            {
                Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
                bool hasBounds = false;
                Bounds bounds = new Bounds(root.transform.position, Vector3.zero);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer renderer = renderers[i];
                    if (renderer == null || !renderer.enabled)
                    {
                        continue;
                    }

                    if (!hasBounds)
                    {
                        bounds = renderer.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(renderer.bounds);
                    }
                }

                if (hasBounds)
                {
                    largestDimension = Mathf.Max(largestDimension, bounds.size.x, bounds.size.y, bounds.size.z);
                }
            }

            if (decor != null)
            {
                largestDimension = Mathf.Max(largestDimension, decor.hitboxSize.x, decor.hitboxSize.y, decor.hitboxSize.z, decor.normalizedMaxDimension);
            }

            if (largestDimension <= 0f)
            {
                largestDimension = 1f;
            }

            return Mathf.Clamp((1.5f + largestDimension * 2.25f) * 0.6f, 1.5f, 3.9f);
        }

        private static void ConfigureMoveableRenderers(DecorData decor, Moveable moveable, GameObject root)
        {
            GameObject rendererRoot = root != null ? root : decor.prefab;
            MeshRenderer[] meshRenderers = rendererRoot.GetComponentsInChildren<MeshRenderer>(true);
            SkinnedMeshRenderer[] skinnedMeshRenderers = rendererRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Material material = GetFirstMaterial(meshRenderers, skinnedMeshRenderers);

            if (material == null)
            {
                material = GetPlacementMaterial(new Color(0.85f, 0.85f, 0.85f, 1f), true);
            }

            ReflectionUtils.SetField(moveable, "renderers", meshRenderers);
            ReflectionUtils.SetField(moveable, "skinnedMeshRenderers", skinnedMeshRenderers);
            ReflectionUtils.SetField(moveable, "validMaterial", material);
            ReflectionUtils.SetField(moveable, "invalidMaterial", material);
            EnsureRenderersEnabled(rendererRoot);
        }

        private static void NormalizeDecorPrefab(DecorData decor)
        {
            NormalizeDecorInstance(decor, decor.prefab);
        }

        private static void NormalizeDecorInstance(DecorData decor, GameObject root)
        {
            if (root == null)
            {
                return;
            }

            SetLayerAndTagRecursively(root.transform, RayShooter.FURNITURE_LAYER);
            NormalizeMaterials(decor, root);
        }

        private static void SetLayerAndTagRecursively(Transform transform, int layer)
        {
            transform.gameObject.layer = layer;
            if (transform.gameObject.CompareTag("Untagged") == false)
            {
                transform.gameObject.tag = "Untagged";
            }

            for (int i = 0; i < transform.childCount; i++)
            {
                SetLayerAndTagRecursively(transform.GetChild(i), layer);
            }
        }

        private static void NormalizeMaterials(DecorData decor, GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] materials = renderers[i].sharedMaterials;
                bool changed = false;
                for (int j = 0; j < materials.Length; j++)
                {
                    Material normalized = GetNormalizedMaterial(materials[j]);
                    if (normalized != null && normalized != materials[j])
                    {
                        materials[j] = normalized;
                        changed = true;
                    }
                }

                if (changed)
                {
                    renderers[i].sharedMaterials = materials;
                }
                renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderers[i].receiveShadows = true;
                renderers[i].forceRenderingOff = false;
            }
        }

        private static Material[] NormalizeMaterialArray(Material[] sourceMaterials)
        {
            if (sourceMaterials == null || sourceMaterials.Length == 0)
            {
                return new[] { GetNormalizedMaterial(null) };
            }

            Material[] result = new Material[sourceMaterials.Length];
            for (int i = 0; i < sourceMaterials.Length; i++)
            {
                result[i] = GetNormalizedMaterial(sourceMaterials[i]);
            }

            return result;
        }

        private static Material GetNormalizedMaterial(Material source)
        {
            if (source != null && source.shader != null && source.shader.isSupported && !ShouldReplaceMaterialShader(source))
            {
                return source;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            if (shader == null)
            {
                return source;
            }

            Texture texture = GetMaterialTexture(source);
            string colorSource;
            Color color = GetMaterialColor(source, out colorSource);
            if (texture != null && !IsMeaningfulMaterialColor(color))
            {
                color = Color.white;
                colorSource = colorSource + "_TextureWhiteTint";
            }

            Material material = new Material(shader);
            material.name = (source != null ? source.name : "MegastoreDecor") + "_" + colorSource + "_MegastoreNormalized";

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
            if (texture != null)
            {
                if (material.HasProperty("_BaseMap"))
                {
                    material.SetTexture("_BaseMap", texture);
                }
                if (material.HasProperty("_MainTex"))
                {
                    material.SetTexture("_MainTex", texture);
                }
            }

            ApplyMaterialFloat(source, material, "_Metallic", 0f, "_Metallic", "_MetallicFactor", "metallicFactor");
            ApplyMaterialFloat(source, material, "_Glossiness", 0.5f, "_Smoothness", "_Glossiness", "smoothnessFactor");
            ApplyMaterialFloat(source, material, "_Smoothness", 0.5f, "_Smoothness", "_Glossiness", "smoothnessFactor");

            Texture normalTexture = GetMaterialTextureByKeywords(source, "normal", "bump");
            if (normalTexture != null)
            {
                if (material.HasProperty("_BumpMap"))
                {
                    material.SetTexture("_BumpMap", normalTexture);
                    material.EnableKeyword("_NORMALMAP");
                }
                if (material.HasProperty("_NormalMap"))
                {
                    material.SetTexture("_NormalMap", normalTexture);
                }
            }

            MegastoreDecorAPI.LogDebug(string.Format(
                "Normalized material '{0}' from shader '{1}' to '{2}'.",
                source != null ? source.name : "null",
                source != null && source.shader != null ? source.shader.name : "null",
                shader.name));
            return material;
        }

        private static bool ShouldReplaceMaterialShader(Material material)
        {
            if (material == null || material.shader == null)
            {
                return true;
            }

            string shaderName = material.shader.name ?? "";
            string lower = shaderName.ToLowerInvariant();
            return lower.Contains("shader graph") ||
                   lower.Contains("shadergraphs") ||
                   lower.Contains("gltf-pbrmetallicroughness") ||
                   lower.Contains("pbrmetallicroughness");
        }

        private static Texture GetMaterialTexture(Material material)
        {
            if (material == null)
            {
                return null;
            }

            Shader shader = material.shader;
            if (shader == null)
            {
                return null;
            }

            Texture bestTexture = null;
            int bestScore = int.MinValue;
            TryScoreTexture(material, "_BaseMap", ref bestTexture, ref bestScore);
            TryScoreTexture(material, "_MainTex", ref bestTexture, ref bestScore);

            try
            {
                int propertyCount = shader.GetPropertyCount();
                for (int i = 0; i < propertyCount; i++)
                {
                    if (shader.GetPropertyType(i) != ShaderPropertyType.Texture)
                    {
                        continue;
                    }

                    string propertyName = shader.GetPropertyName(i);
                    if (material.HasProperty(propertyName))
                    {
                        Texture texture = material.GetTexture(propertyName);
                        if (texture != null)
                        {
                            int score = ScoreMaterialProperty(material.name, propertyName, false);
                            if (score > bestScore)
                            {
                                bestScore = score;
                                bestTexture = texture;
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
            }

            return bestTexture;
        }

        private static Texture GetMaterialTextureByKeywords(Material material, params string[] keywords)
        {
            if (material == null || material.shader == null || keywords == null || keywords.Length == 0)
            {
                return null;
            }

            try
            {
                int propertyCount = material.shader.GetPropertyCount();
                for (int i = 0; i < propertyCount; i++)
                {
                    if (material.shader.GetPropertyType(i) != ShaderPropertyType.Texture)
                    {
                        continue;
                    }

                    string propertyName = material.shader.GetPropertyName(i);
                    if (!ContainsAnyKeyword(propertyName, keywords) || !material.HasProperty(propertyName))
                    {
                        continue;
                    }

                    Texture texture = material.GetTexture(propertyName);
                    if (texture != null)
                    {
                        return texture;
                    }
                }
            }
            catch (Exception)
            {
            }

            return null;
        }

        private static bool ContainsAnyKeyword(string value, params string[] keywords)
        {
            if (string.IsNullOrEmpty(value) || keywords == null)
            {
                return false;
            }

            string lower = value.ToLowerInvariant();
            for (int i = 0; i < keywords.Length; i++)
            {
                if (!string.IsNullOrEmpty(keywords[i]) && lower.Contains(keywords[i].ToLowerInvariant()))
                {
                    return true;
                }
            }

            return false;
        }

        private static void ApplyMaterialFloat(Material source, Material target, string targetProperty, float defaultValue, params string[] sourceProperties)
        {
            if (target == null || !target.HasProperty(targetProperty))
            {
                return;
            }

            float value = defaultValue;
            if (source != null && sourceProperties != null)
            {
                for (int i = 0; i < sourceProperties.Length; i++)
                {
                    if (!string.IsNullOrEmpty(sourceProperties[i]) && source.HasProperty(sourceProperties[i]))
                    {
                        value = source.GetFloat(sourceProperties[i]);
                        break;
                    }
                }
            }

            target.SetFloat(targetProperty, Mathf.Clamp01(value));
        }

        private static void TryScoreTexture(Material material, string propertyName, ref Texture bestTexture, ref int bestScore)
        {
            if (!material.HasProperty(propertyName))
            {
                return;
            }

            Texture texture = material.GetTexture(propertyName);
            if (texture == null)
            {
                return;
            }

            int score = ScoreMaterialProperty(material.name, propertyName, false) + 10;
            if (score > bestScore)
            {
                bestScore = score;
                bestTexture = texture;
            }
        }

        private static Color GetMaterialColor(Material material, out string colorSource)
        {
            colorSource = "DefaultColor";
            if (material == null)
            {
                return Color.white;
            }

            Color fallback = Color.white;
            if (material.HasProperty("_BaseColor"))
            {
                Color color = material.GetColor("_BaseColor");
                color.a = 1f;
                TryPromoteColor(material, "_BaseColor", color, ref fallback, ref colorSource, ref _scratchBestColorScore);
            }
            if (material.HasProperty("_Color"))
            {
                Color color = material.GetColor("_Color");
                color.a = 1f;
                TryPromoteColor(material, "_Color", color, ref fallback, ref colorSource, ref _scratchBestColorScore);
            }

            Shader shader = material.shader;
            int bestScore = _scratchBestColorScore;
            _scratchBestColorScore = int.MinValue;
            if (shader != null)
            {
                try
                {
                    int propertyCount = shader.GetPropertyCount();
                    for (int i = 0; i < propertyCount; i++)
                    {
                        if (shader.GetPropertyType(i) != ShaderPropertyType.Color)
                        {
                            continue;
                        }

                        string propertyName = shader.GetPropertyName(i);
                        if (!material.HasProperty(propertyName))
                        {
                            continue;
                        }

                        Color color = material.GetColor(propertyName);
                        color.a = 1f;
                        TryPromoteColor(material, propertyName, color, ref fallback, ref colorSource, ref bestScore);
                    }
                }
                catch (Exception)
                {
                }
            }

            return fallback;
        }

        private static int _scratchBestColorScore = int.MinValue;

        private static void TryPromoteColor(Material material, string propertyName, Color color, ref Color bestColor, ref string colorSource, ref int bestScore)
        {
            int score = ScoreMaterialProperty(material.name, propertyName, true);
            if (!IsWhite(color))
            {
                score += 15;
            }
            if (color.a > 0.01f)
            {
                score += 5;
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestColor = color;
                colorSource = SanitizeMaterialName(propertyName);
            }
        }

        private static int ScoreMaterialProperty(string materialName, string propertyName, bool colorProperty)
        {
            string materialKey = NormalizeMaterialKey(materialName);
            string propertyKey = NormalizeMaterialKey(propertyName);
            int score = 0;

            if (!string.IsNullOrEmpty(materialKey) && !string.IsNullOrEmpty(propertyKey))
            {
                if (materialKey == propertyKey || materialKey.Contains(propertyKey) || propertyKey.Contains(materialKey))
                {
                    score += 120;
                }
                else
                {
                    string materialDigits = DigitsOnly(materialKey);
                    string propertyDigits = DigitsOnly(propertyKey);
                    if (!string.IsNullOrEmpty(materialDigits) && materialDigits == propertyDigits)
                    {
                        score += 90;
                    }
                }
            }

            if (propertyKey.Contains("base") || propertyKey.Contains("albedo") || propertyKey.Contains("diffuse"))
            {
                score += 60;
            }
            if (propertyKey.Contains("color") || propertyKey.Contains("colour"))
            {
                score += colorProperty ? 40 : 10;
            }
            if (propertyKey.Contains("main") || propertyKey.Contains("map") || propertyKey.Contains("texture") || propertyKey.Contains("tex"))
            {
                score += colorProperty ? 0 : 40;
            }
            if (propertyKey.Contains("emission") || propertyKey.Contains("specular") || propertyKey.Contains("metal") || propertyKey.Contains("smooth") || propertyKey.Contains("normal") || propertyKey.Contains("occlusion") || propertyKey.Contains("alpha"))
            {
                score -= 80;
            }

            return score;
        }

        private static string NormalizeMaterialKey(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "";
            }

            value = value.Replace("_MegastoreNormalized", "").Replace("(Instance)", "");
            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            for (int i = 0; i < value.Length; i++)
            {
                char c = char.ToLowerInvariant(value[i]);
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                {
                    builder.Append(c);
                }
            }

            return builder.ToString();
        }

        private static string DigitsOnly(string value)
        {
            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] >= '0' && value[i] <= '9')
                {
                    builder.Append(value[i]);
                }
            }

            return builder.ToString();
        }

        private static string SanitizeMaterialName(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "Color";
            }

            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_')
                {
                    builder.Append(c);
                }
            }

            return builder.Length == 0 ? "Color" : builder.ToString();
        }

        private static bool IsWhite(Color color)
        {
            const float epsilon = 0.01f;
            return Mathf.Abs(color.r - 1f) < epsilon && Mathf.Abs(color.g - 1f) < epsilon && Mathf.Abs(color.b - 1f) < epsilon;
        }

        private static bool IsMeaningfulMaterialColor(Color color)
        {
            const float epsilon = 0.01f;
            bool isWhite = Mathf.Abs(color.r - 1f) < epsilon && Mathf.Abs(color.g - 1f) < epsilon && Mathf.Abs(color.b - 1f) < epsilon;
            bool isBlack = Mathf.Abs(color.r) < epsilon && Mathf.Abs(color.g) < epsilon && Mathf.Abs(color.b) < epsilon;
            return !isWhite && !isBlack;
        }

        private static Material GetFirstMaterial(MeshRenderer[] meshRenderers, SkinnedMeshRenderer[] skinnedMeshRenderers)
        {
            for (int i = 0; i < meshRenderers.Length; i++)
            {
                if (meshRenderers[i] != null && meshRenderers[i].sharedMaterial != null)
                {
                    return meshRenderers[i].sharedMaterial;
                }
            }

            for (int i = 0; i < skinnedMeshRenderers.Length; i++)
            {
                if (skinnedMeshRenderers[i] != null && skinnedMeshRenderers[i].sharedMaterial != null)
                {
                    return skinnedMeshRenderers[i].sharedMaterial;
                }
            }

            return null;
        }

        private static void EnsureRenderersEnabled(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].enabled = true;
                Transform current = renderers[i].transform;
                while (current != null && current != root.transform)
                {
                    current.gameObject.SetActive(true);
                    current = current.parent;
                }
            }
        }

        private static bool ContainsFurniture(IList furnitures, FurnitureType type, int id)
        {
            for (int i = 0; i < furnitures.Count; i++)
            {
                Furniture furniture = furnitures[i] as Furniture;
                if (furniture != null && furniture.Type == type && furniture.FurnitureID == id)
                {
                    return true;
                }
            }
            return false;
        }

        private static void AddFurnitureToSpawnDictionary(object dictionaryObject, Furniture furniture)
        {
            Type dictionaryType = dictionaryObject.GetType();
            object list;
            MethodInfo containsKey = dictionaryType.GetMethod("ContainsKey");
            MethodInfo getItem = dictionaryType.GetMethod("get_Item");
            MethodInfo setItem = dictionaryType.GetMethod("set_Item");

            if (containsKey != null && !(bool)containsKey.Invoke(dictionaryObject, new object[] { furniture.Type }))
            {
                setItem.Invoke(dictionaryObject, new object[] { furniture.Type, new List<Furniture>() });
            }

            list = getItem.Invoke(dictionaryObject, new object[] { furniture.Type });
            List<Furniture> typedList = list as List<Furniture>;
            if (typedList != null && !typedList.Contains(furniture))
            {
                typedList.Add(furniture);
                typedList.Sort((a, b) => a.GetDisplayedID().CompareTo(b.GetDisplayedID()));
            }
        }

        internal static Transform EnsureHitboxRoot(GameObject root)
        {
            if (root == null)
            {
                return null;
            }

            Transform hitboxRoot = root.transform.Find(HitboxRootName);
            if (hitboxRoot != null)
            {
                return hitboxRoot;
            }

            GameObject hitboxObject = new GameObject(HitboxRootName);
            hitboxRoot = hitboxObject.transform;
            hitboxRoot.SetParent(root.transform, false);
            return hitboxRoot;
        }

        internal static BoxCollider GetHitboxCollider(GameObject root)
        {
            Transform hitboxRoot = EnsureHitboxRoot(root);
            if (hitboxRoot == null)
            {
                return null;
            }

            BoxCollider collider = hitboxRoot.GetComponent<BoxCollider>();
            if (collider == null)
            {
                collider = hitboxRoot.gameObject.AddComponent<BoxCollider>();
            }

            return collider;
        }

        private static void ConfigureMoveableCollider(Moveable moveable, GameObject root)
        {
            if (moveable == null || root == null)
            {
                return;
            }

            BoxCollider collider = GetHitboxCollider(root);
            if (collider == null)
            {
                return;
            }

            ReflectionUtils.SetField(moveable, "boxCollider", collider);
            ReflectionUtils.SetField(moveable, "boxColliders", new List<BoxCollider> { collider });
            moveable.ResetCollidedEntities();
        }

        private static void ConfigureInteractionStarter(Furniture furniture, GameObject root)
        {
            if (furniture == null || root == null)
            {
                return;
            }

            Transform hitboxRoot = EnsureHitboxRoot(root);
            if (hitboxRoot == null)
            {
                return;
            }

            PlacementStarter starter = hitboxRoot.GetComponent<PlacementStarter>();
            if (starter == null)
            {
                starter = hitboxRoot.gameObject.AddComponent<PlacementStarter>();
            }

            ReflectionUtils.SetField(starter, "parentFurniture", furniture);
            ReflectionUtils.SetField(starter, "parentPlaceable", null);
        }

        private static void ConfigureCollider(DecorData decor, GameObject root, bool isPlacementTrigger)
        {
            BoxCollider rootCollider = root.GetComponent<BoxCollider>();
            if (rootCollider != null)
            {
                rootCollider.enabled = false;
            }

            Transform hitboxRoot = EnsureHitboxRoot(root);
            BoxCollider collider = GetHitboxCollider(root);
            if (hitboxRoot == null || collider == null)
            {
                return;
            }

            hitboxRoot.gameObject.layer = RayShooter.FURNITURE_LAYER;
            hitboxRoot.gameObject.tag = "Untagged";

            if (decor.hitboxSize != Vector3.zero)
            {
                hitboxRoot.localPosition = decor.hitboxCenter;
                hitboxRoot.localEulerAngles = decor.hitboxRotation;
                collider.center = Vector3.zero;
                collider.size = decor.hitboxSize;
                collider.isTrigger = isPlacementTrigger;
                return;
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                hitboxRoot.localPosition = Vector3.up * 0.5f;
                hitboxRoot.localEulerAngles = Vector3.zero;
                collider.center = Vector3.zero;
                collider.size = Vector3.one;
                collider.isTrigger = isPlacementTrigger;
                return;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            hitboxRoot.localPosition = root.transform.InverseTransformPoint(bounds.center);
            hitboxRoot.localEulerAngles = Vector3.zero;
            collider.center = Vector3.zero;
            collider.size = bounds.size;
            collider.isTrigger = isPlacementTrigger;
        }

        private static void ConfigureNavObstacle(DecorData decor, GameObject root, bool placed)
        {
            if (decor == null || root == null)
            {
                return;
            }

            Transform hitboxRoot = EnsureHitboxRoot(root);
            if (hitboxRoot == null)
            {
                return;
            }

            NavMeshObstacle obstacle = hitboxRoot.GetComponent<NavMeshObstacle>();
            if (decor.isWallDecoration || !decor.npcAvoidance)
            {
                if (obstacle != null)
                {
                    obstacle.enabled = false;
                }
                return;
            }

            BoxCollider collider = GetHitboxCollider(root);
            if (collider == null)
            {
                if (obstacle != null)
                {
                    obstacle.enabled = false;
                }
                return;
            }

            if (obstacle == null)
            {
                obstacle = hitboxRoot.gameObject.AddComponent<NavMeshObstacle>();
            }

            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = collider.center;
            obstacle.size = collider.size;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
            obstacle.enabled = placed;
        }

        private static Material GetPlacementMaterial(Color color, bool valid)
        {
            if (valid && _validPlacementMaterial != null)
            {
                return _validPlacementMaterial;
            }
            if (!valid && _invalidPlacementMaterial != null)
            {
                return _invalidPlacementMaterial;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            Material material = new Material(shader);
            material.color = color;
            material.name = valid ? "MegastoreDecorAPI_ValidPlacement" : "MegastoreDecorAPI_InvalidPlacement";
            UnityEngine.Object.DontDestroyOnLoad(material);

            if (valid)
            {
                _validPlacementMaterial = material;
            }
            else
            {
                _invalidPlacementMaterial = material;
            }

            return material;
        }

        private static Material GetGhostPlacementMaterial()
        {
            if (_ghostPlacementMaterial != null)
            {
                return _ghostPlacementMaterial;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            _ghostPlacementMaterial = new Material(shader);
            _ghostPlacementMaterial.name = "MegastoreDecorAPI_BlueGhost";
            Color color = new Color(0.2f, 0.65f, 1f, 0.42f);
            if (_ghostPlacementMaterial.HasProperty("_BaseColor"))
            {
                _ghostPlacementMaterial.SetColor("_BaseColor", color);
            }
            if (_ghostPlacementMaterial.HasProperty("_Color"))
            {
                _ghostPlacementMaterial.SetColor("_Color", color);
            }
            if (_ghostPlacementMaterial.HasProperty("_Surface"))
            {
                _ghostPlacementMaterial.SetFloat("_Surface", 1f);
            }
            if (_ghostPlacementMaterial.HasProperty("_Blend"))
            {
                _ghostPlacementMaterial.SetFloat("_Blend", 0f);
            }
            _ghostPlacementMaterial.renderQueue = 3000;
            UnityEngine.Object.DontDestroyOnLoad(_ghostPlacementMaterial);
            return _ghostPlacementMaterial;
        }

        private static Material GetVanillaPlacementMaterial(bool valid)
        {
            if (valid && _vanillaValidPlacementMaterial != null)
            {
                return _vanillaValidPlacementMaterial;
            }
            if (!valid && _vanillaInvalidPlacementMaterial != null)
            {
                return _vanillaInvalidPlacementMaterial;
            }

            Moveable[] moveables = Resources.FindObjectsOfTypeAll<Moveable>();
            for (int i = 0; i < moveables.Length; i++)
            {
                Moveable moveable = moveables[i];
                if (moveable == null || moveable.GetComponent<ModdedFurniture>() != null)
                {
                    continue;
                }

                Material validMaterial = ReflectionUtils.GetField(moveable, "validMaterial") as Material;
                Material invalidMaterial = ReflectionUtils.GetField(moveable, "invalidMaterial") as Material;
                if (_vanillaValidPlacementMaterial == null && validMaterial != null)
                {
                    _vanillaValidPlacementMaterial = validMaterial;
                }
                if (_vanillaInvalidPlacementMaterial == null && invalidMaterial != null)
                {
                    _vanillaInvalidPlacementMaterial = invalidMaterial;
                }

                if (_vanillaValidPlacementMaterial != null && _vanillaInvalidPlacementMaterial != null)
                {
                    break;
                }
            }

            return valid ? _vanillaValidPlacementMaterial : _vanillaInvalidPlacementMaterial;
        }
    }
}
