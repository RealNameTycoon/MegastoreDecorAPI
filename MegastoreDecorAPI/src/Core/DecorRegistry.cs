using System;
using System.Collections.Generic;
using UnityEngine;

namespace MegastoreDecorAPI.Core
{
    /// <summary>
    /// Central registry for all modded furniture.
    /// All registered items appear under the "Modded" ProductGroup.
    /// </summary>
    public static class DecorRegistry
    {
        private static readonly Dictionary<string, DecorData> _decorations = new Dictionary<string, DecorData>();
        private static readonly List<DecorData> _allDecorations = new List<DecorData>();
        private static bool _isInitialized = false;

        /// <summary>
        /// Initialize the registry. Called when the mod loads.
        /// </summary>
        public static void Initialize()
        {
            if (_isInitialized)
            {
                MegastoreDecorAPI.Log.LogWarning("DecorRegistry already initialized!");
                return;
            }

            MegastoreDecorAPI.LogDebug("Initializing DecorRegistry...");
            _isInitialized = true;
        }

        /// <summary>
        /// Register a new furniture/decor item.
        /// </summary>
        /// <param name="data">The furniture data.</param>
        /// <returns>True if registration succeeded.</returns>
        public static bool Register(DecorData data)
        {
            if (!_isInitialized)
            {
                MegastoreDecorAPI.Log.LogError("Cannot register: DecorRegistry not initialized!");
                return false;
            }

            if (data == null)
            {
                MegastoreDecorAPI.Log.LogError("Cannot register null decoration!");
                return false;
            }

            if (string.IsNullOrEmpty(data.id))
            {
                MegastoreDecorAPI.Log.LogError("Cannot register with empty ID!");
                return false;
            }

            if (_decorations.ContainsKey(data.id))
            {
                MegastoreDecorAPI.Log.LogWarning(string.Format("Decoration '{0}' already registered! Overwriting.", data.id));
            }

            if (data.prefab == null)
            {
                MegastoreDecorAPI.Log.LogError(string.Format("Decoration '{0}' has null prefab!", data.id));
                return false;
            }

            if (data.prefab.GetComponent<Furniture>() == null)
            {
                MegastoreDecorAPI.LogDebug(string.Format("Decoration '{0}' prefab is missing Furniture component. The API will add it.", data.id));
            }

            if (data.prefab.GetComponent<Moveable>() == null)
            {
                MegastoreDecorAPI.LogDebug(string.Format("Decoration '{0}' prefab is missing Moveable component. The API will add it.", data.id));
            }

            data.productGroup = ProductGroupExtensions.MODDED;

            bool replacing = _decorations.ContainsKey(data.id);
            _decorations[data.id] = data;
            if (!replacing)
            {
                _allDecorations.Add(data);
            }
            else
            {
                for (int i = 0; i < _allDecorations.Count; i++)
                {
                    if (_allDecorations[i].id == data.id)
                    {
                        _allDecorations[i] = data;
                        break;
                    }
                }
            }

            DecorGameBridge.AssignRuntimeTypes();
            DecorGameBridge.PreparePrefab(data);

            MegastoreDecorAPI.LogDebug(string.Format("Registered decoration: {0}", data.ToString()));
            return true;
        }

        /// <summary>
        /// Get a decoration by its ID.
        /// </summary>
        public static DecorData Get(string id)
        {
            DecorData data = null;
            _decorations.TryGetValue(id, out data);
            return data;
        }

        /// <summary>
        /// Get all registered decorations.
        /// </summary>
        public static List<DecorData> GetAll()
        {
            return new List<DecorData>(_allDecorations);
        }

        /// <summary>
        /// Get decorations registered by a specific mod.
        /// </summary>
        public static List<DecorData> GetByMod(string modId)
        {
            List<DecorData> result = new List<DecorData>();
            foreach (var decoration in _allDecorations)
            {
                if (decoration.modId == modId)
                {
                    result.Add(decoration);
                }
            }
            return result;
        }

        internal static List<DecorData> GetCatalogEntriesByMod(string modId)
        {
            List<DecorData> result = new List<DecorData>();
            HashSet<string> seenCatalogIds = new HashSet<string>();
            for (int i = 0; i < _allDecorations.Count; i++)
            {
                DecorData decor = _allDecorations[i];
                if (!string.IsNullOrEmpty(modId) && decor.modId != modId)
                {
                    continue;
                }

                string catalogId = string.IsNullOrEmpty(decor.catalogId) ? decor.id : decor.catalogId;
                if (seenCatalogIds.Contains(catalogId))
                {
                    continue;
                }

                seenCatalogIds.Add(catalogId);
                DecorData firstVariant = GetFirstVariant(catalogId, decor.modId);
                if (firstVariant != null)
                {
                    result.Add(firstVariant);
                }
            }

            return result;
        }

        internal static List<DecorData> GetVariants(string catalogId, string modId)
        {
            List<DecorData> result = new List<DecorData>();
            for (int i = 0; i < _allDecorations.Count; i++)
            {
                DecorData decor = _allDecorations[i];
                string currentCatalogId = string.IsNullOrEmpty(decor.catalogId) ? decor.id : decor.catalogId;
                if (currentCatalogId == catalogId && (string.IsNullOrEmpty(modId) || decor.modId == modId))
                {
                    result.Add(decor);
                }
            }

            result.Sort(CompareVariants);
            return result;
        }

        private static DecorData GetFirstVariant(string catalogId, string modId)
        {
            List<DecorData> variants = GetVariants(catalogId, modId);
            return variants.Count == 0 ? null : variants[0];
        }

        private static int CompareVariants(DecorData a, DecorData b)
        {
            int orderCompare = a.variantOrder.CompareTo(b.variantOrder);
            if (orderCompare != 0)
            {
                return orderCompare;
            }

            string aName = string.IsNullOrEmpty(a.displayName) ? "" : a.displayName;
            string bName = string.IsNullOrEmpty(b.displayName) ? "" : b.displayName;
            int nameCompare = string.Compare(aName, bName, StringComparison.OrdinalIgnoreCase);
            if (nameCompare != 0)
            {
                return nameCompare;
            }

            return string.Compare(a.id, b.id, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Check if a decoration exists.
        /// </summary>
        public static bool Exists(string id)
        {
            return _decorations.ContainsKey(id);
        }

        /// <summary>
        /// Get the count of registered decorations.
        /// </summary>
        public static int Count
        {
            get { return _allDecorations.Count; }
        }

        /// <summary>
        /// Clear all registered decorations (for testing).
        /// </summary>
        internal static void Clear()
        {
            _decorations.Clear();
            _allDecorations.Clear();
        }
    }
}
