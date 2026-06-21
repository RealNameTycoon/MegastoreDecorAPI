using BepInEx;
using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;

namespace MegastoreDecorAPI.Core
{
    internal static class DecorPackLoader
    {
        private const string PacksFolderName = "MegastoreDecorPacks";
        private const string PackManifestFileName = "manifest.json";
        private const string PackIconFileName = "icon.png";
        private const string ModelsFolderName = "models";
        private const string ModelManifestFileName = "manifest.json";
        private const string ModelBundleFileName = "model.bundle";
        private const string ModelIconFileName = "icon.png";
        private const string CommunityPackFolderName = "CommunityPack";
        private const string CommunityPackName = "Community Pack";
        private const int MaxVariantsPerModel = 7;

        internal static void LoadAll()
        {
            DecorPackRegistry.Clear();
            string packsRoot = Path.Combine(Paths.PluginPath, PacksFolderName);

            if (!Directory.Exists(packsRoot))
            {
                Directory.CreateDirectory(packsRoot);
                Directory.CreateDirectory(Path.Combine(packsRoot, CommunityPackFolderName, ModelsFolderName));
                MegastoreDecorAPI.Log.LogInfo("Created decor packs folder: " + packsRoot);
                return;
            }

            Directory.CreateDirectory(Path.Combine(packsRoot, CommunityPackFolderName, ModelsFolderName));

            int loadedCount = 0;
            string[] packFolders = Directory.GetDirectories(packsRoot);
            for (int i = 0; i < packFolders.Length; i++)
            {
                loadedCount += LoadPack(packFolders[i]);
            }

            MegastoreDecorAPI.LogDebug(string.Format("Loaded {0} decoration(s) from content packs.", loadedCount));
        }

        private static int LoadPack(string packFolder)
        {
            if (IsCommunityPackFolder(packFolder))
            {
                return LoadCommunityPack(packFolder);
            }

            string packManifestPath = Path.Combine(packFolder, PackManifestFileName);
            if (!File.Exists(packManifestPath))
            {
                MegastoreDecorAPI.Log.LogWarning("Skipping decor pack without manifest: " + packFolder);
                return 0;
            }

            PackManifest packManifest = ReadJson<PackManifest>(packManifestPath);
            if (packManifest == null || string.IsNullOrEmpty(packManifest.id))
            {
                MegastoreDecorAPI.Log.LogWarning("Skipping decor pack with invalid manifest: " + packManifestPath);
                return 0;
            }

            string packIconPath = Path.Combine(packFolder, PackIconFileName);
            Sprite packIcon = File.Exists(packIconPath) ? LoadIcon(packIconPath, requireExactSize: false) : null;
            DecorPackInfo packInfo = new DecorPackInfo
            {
                id = packManifest.id,
                name = string.IsNullOrEmpty(packManifest.name) ? packManifest.id : packManifest.name,
                author = packManifest.author,
                version = packManifest.version,
                icon = packIcon
            };
            DecorPackRegistry.Register(packInfo);

            string modelsFolder = Path.Combine(packFolder, ModelsFolderName);
            if (!Directory.Exists(modelsFolder))
            {
                MegastoreDecorAPI.Log.LogWarning("Skipping decor pack without models folder: " + packFolder);
                return 0;
            }

            int loadedCount = 0;
            string[] modelFolders = Directory.GetDirectories(modelsFolder);
            for (int i = 0; i < modelFolders.Length; i++)
            {
                loadedCount += LoadModel(packInfo, modelFolders[i]);
            }

            return loadedCount;
        }

        private static int LoadCommunityPack(string packFolder)
        {
            string modelsFolder = Path.Combine(packFolder, ModelsFolderName);
            Directory.CreateDirectory(modelsFolder);

            DecorPackInfo packInfo = new DecorPackInfo
            {
                id = DecorPackRegistry.CommunityPackId,
                name = CommunityPackName,
                author = "Megastore Decor API",
                version = MegastoreDecorAPI.PluginVersion,
                icon = LoadCommunityPackIcon()
            };
            DecorPackRegistry.Register(packInfo);

            string[] modelFolders = Directory.GetDirectories(modelsFolder);
            int loadedCount = 0;
            for (int i = 0; i < modelFolders.Length; i++)
            {
                loadedCount += LoadModel(packInfo, modelFolders[i]);
            }

            return loadedCount;
        }

        private static bool IsCommunityPackFolder(string packFolder)
        {
            return string.Equals(Path.GetFileName(packFolder), CommunityPackFolderName, StringComparison.OrdinalIgnoreCase);
        }

        private static int LoadModel(DecorPackInfo packInfo, string modelFolder)
        {
            string modelName = Path.GetFileName(modelFolder);
            string manifestPath = Path.Combine(modelFolder, ModelManifestFileName);
            string bundlePath = Path.Combine(modelFolder, ModelBundleFileName);
            string iconPath = Path.Combine(modelFolder, ModelIconFileName);

            if (!File.Exists(manifestPath))
            {
                MegastoreDecorAPI.Log.LogWarning("Skipping model without manifest: " + modelFolder);
                return 0;
            }

            if (!File.Exists(bundlePath))
            {
                MegastoreDecorAPI.Log.LogWarning("Skipping model without model.bundle: " + modelFolder);
                return 0;
            }

            if (!File.Exists(iconPath))
            {
                MegastoreDecorAPI.Log.LogWarning("Skipping model without icon.png: " + modelFolder);
                return 0;
            }

            string manifestJson = File.ReadAllText(manifestPath);
            ModelManifest manifest = ReadJson<ModelManifest>(manifestPath);
            if (manifest == null || string.IsNullOrEmpty(manifest.id) || string.IsNullOrEmpty(manifest.name))
            {
                MegastoreDecorAPI.Log.LogWarning("Skipping model with invalid manifest: " + manifestPath);
                return 0;
            }
            PopulateNestedModelManifest(manifest, manifestJson);

            AssetBundle bundle = AssetBundle.LoadFromFile(bundlePath);
            if (bundle == null)
            {
                MegastoreDecorAPI.Log.LogWarning("Could not load model bundle: " + bundlePath);
                return 0;
            }

            Sprite icon = LoadIcon(iconPath, requireExactSize: true);
            if (icon == null)
            {
                MegastoreDecorAPI.Log.LogWarning("Could not load model icon: " + iconPath);
                bundle.Unload(false);
                return 0;
            }

            int loadedCount = 0;
            if (manifest.variants != null && manifest.variants.Length > 0)
            {
                if (manifest.variants.Length > MaxVariantsPerModel)
                {
                    MegastoreDecorAPI.Log.LogWarning(string.Format("Model '{0}' has {1} variants; only the first {2} are loaded.", manifest.name, manifest.variants.Length, MaxVariantsPerModel));
                }

                int variantCount = Mathf.Min(manifest.variants.Length, MaxVariantsPerModel);
                for (int i = 0; i < variantCount; i++)
                {
                    VariantManifest variant = manifest.variants[i];
                    if (variant == null || string.IsNullOrEmpty(variant.id) || string.IsNullOrEmpty(variant.name) || string.IsNullOrEmpty(variant.prefab))
                    {
                        MegastoreDecorAPI.Log.LogWarning("Skipping invalid variant in model manifest: " + manifestPath);
                        continue;
                    }

                    GameObject variantPrefab = LoadPrefab(bundle, variant.prefab, bundlePath);
                    if (variantPrefab == null)
                    {
                        continue;
                    }

                    Sprite variantIcon = LoadVariantIcon(modelFolder, variant.icon, icon);
                    DecorData data = CreateDecorData(packInfo, manifest, manifestPath, variantIcon, variantPrefab);
                    data.id = manifest.id + "." + variant.id;
                    data.displayName = variant.name;
                    data.catalogId = manifest.id;
                    data.catalogName = manifest.name;
                    data.variantColor = ParseColor(variant.color, Color.white);
                    data.variantOrder = i;
                    if (DecorRegistry.Register(data))
                    {
                        loadedCount++;
                    }
                }
            }
            else
            {
                GameObject prefab = LoadPrefab(bundle, modelName, bundlePath);
                if (prefab != null)
                {
                    DecorData data = CreateDecorData(packInfo, manifest, manifestPath, icon, prefab);
                    data.catalogId = manifest.id;
                    data.catalogName = manifest.name;
                    data.variantOrder = 0;
                    if (DecorRegistry.Register(data))
                    {
                        loadedCount++;
                    }
                }
            }

            bundle.Unload(false);
            MegastoreDecorAPI.LogDebug(string.Format("Loaded decor model '{0}' from pack '{1}' with {2} variant(s).", manifest.name, packInfo.name, loadedCount));
            return loadedCount;
        }

        private static DecorData CreateDecorData(DecorPackInfo packInfo, ModelManifest manifest, string manifestPath, Sprite icon, GameObject prefab)
        {
            return new DecorData
            {
                id = manifest.id,
                displayName = manifest.name,
                prefab = prefab,
                price = manifest.price,
                icon = icon,
                modId = packInfo.id,
                packName = packInfo.name,
                packIcon = packInfo.icon,
                category = packInfo.name,
                boxType = ParseBoxType(manifest.boxType),
                isWallDecoration = string.Equals(manifest.placement, "wall", StringComparison.OrdinalIgnoreCase),
                npcAvoidance = manifest.npcAvoidance,
                hitboxCenter = ToVector3(manifest.hitbox == null ? null : manifest.hitbox.center, Vector3.zero),
                hitboxSize = ToVector3(manifest.hitbox == null ? null : manifest.hitbox.size, Vector3.zero),
                hitboxRotation = ToVector3(manifest.hitbox == null ? null : manifest.hitbox.rotation, Vector3.zero),
                visualOffset = ToVector3(manifest.visualOffset, Vector3.zero),
                rotationOffset = ToVector3(manifest.rotationOffset, Vector3.zero),
                displayScale = manifest.scale == null ? 1f : Mathf.Max(0.001f, manifest.scale.multiplier),
                manifestScaleMultiplier = manifest.scale == null ? 1f : Mathf.Max(0.001f, manifest.scale.multiplier),
                normalizedMaxDimension = manifest.scale == null ? 1f : Mathf.Max(0.001f, manifest.scale.targetMaxDimension),
                wallDepthOffset = manifest.wall == null ? 0.02f : manifest.wall.depthOffset,
                manifestPath = manifestPath
            };
        }

        private static T ReadJson<T>(string path) where T : class
        {
            try
            {
                return JsonUtility.FromJson<T>(File.ReadAllText(path));
            }
            catch (Exception e)
            {
                MegastoreDecorAPI.Log.LogWarning(string.Format("Could not parse JSON '{0}': {1}", path, e.Message));
                return null;
            }
        }

        private static void PopulateNestedModelManifest(ModelManifest manifest, string json)
        {
            if (manifest == null || string.IsNullOrEmpty(json))
            {
                return;
            }

            string hitboxJson = ExtractObject(json, "hitbox");
            if (!string.IsNullOrEmpty(hitboxJson))
            {
                manifest.hitbox = new HitboxManifest
                {
                    center = ExtractFloatArray(hitboxJson, "center"),
                    size = ExtractFloatArray(hitboxJson, "size"),
                    rotation = ExtractFloatArray(hitboxJson, "rotation")
                };
            }

            string scaleJson = ExtractObject(json, "scale");
            if (!string.IsNullOrEmpty(scaleJson))
            {
                manifest.scale = new ScaleManifest
                {
                    targetMaxDimension = ExtractFloat(scaleJson, "targetMaxDimension", 1f),
                    multiplier = ExtractFloat(scaleJson, "multiplier", 1f)
                };
            }

            string wallJson = ExtractObject(json, "wall");
            if (!string.IsNullOrEmpty(wallJson))
            {
                manifest.wall = new WallManifest
                {
                    depthOffset = ExtractFloat(wallJson, "depthOffset", 0.02f)
                };
            }

            manifest.visualOffset = ExtractFloatArray(json, "visualOffset");
            manifest.rotationOffset = ExtractFloatArray(json, "rotationOffset");
            manifest.npcAvoidance = ExtractBool(json, "npcAvoidance", true);
            manifest.variants = ExtractVariants(json);
        }

        private static VariantManifest[] ExtractVariants(string json)
        {
            string arrayJson = ExtractArray(json, "variants");
            if (string.IsNullOrEmpty(arrayJson))
            {
                return null;
            }

            MatchCollection matches = Regex.Matches(arrayJson, "\\{(?<body>.*?)\\}", RegexOptions.Singleline);
            if (matches.Count == 0)
            {
                return null;
            }

            VariantManifest[] variants = new VariantManifest[matches.Count];
            int count = 0;
            for (int i = 0; i < matches.Count; i++)
            {
                string body = matches[i].Groups["body"].Value;
                VariantManifest variant = new VariantManifest
                {
                    id = ExtractString(body, "id", null),
                    name = ExtractString(body, "name", null),
                    prefab = ExtractString(body, "prefab", null),
                    color = ExtractString(body, "color", null),
                    icon = ExtractString(body, "icon", null)
                };

                variants[count++] = variant;
            }

            if (count != variants.Length)
            {
                Array.Resize(ref variants, count);
            }

            return variants.Length == 0 ? null : variants;
        }

        private static string ExtractObject(string json, string key)
        {
            Match match = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\\{(?<body>.*?)\\}", RegexOptions.Singleline);
            return match.Success ? match.Groups["body"].Value : null;
        }

        private static string ExtractArray(string json, string key)
        {
            Match match = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\\[(?<body>.*?)\\]\\s*,", RegexOptions.Singleline);
            if (match.Success)
            {
                return match.Groups["body"].Value;
            }

            match = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\\[(?<body>.*?)\\]\\s*\\}", RegexOptions.Singleline);
            return match.Success ? match.Groups["body"].Value : null;
        }

        private static string ExtractString(string json, string key, string fallback)
        {
            Match match = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"(?<value>(?:\\\\.|[^\"])*)\"", RegexOptions.Singleline);
            return match.Success ? Regex.Unescape(match.Groups["value"].Value) : fallback;
        }

        private static float[] ExtractFloatArray(string json, string key)
        {
            Match match = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\\[(?<body>.*?)\\]", RegexOptions.Singleline);
            if (!match.Success)
            {
                return null;
            }

            string[] parts = match.Groups["body"].Value.Split(',');
            if (parts.Length < 3)
            {
                return null;
            }

            float[] values = new float[3];
            for (int i = 0; i < 3; i++)
            {
                if (!float.TryParse(parts[i].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out values[i]))
                {
                    return null;
                }
            }

            return values;
        }

        private static float ExtractFloat(string json, string key, float fallback)
        {
            Match match = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(?<value>-?\\d+(?:\\.\\d+)?(?:[eE][+-]?\\d+)?)", RegexOptions.Singleline);
            if (!match.Success)
            {
                return fallback;
            }

            float value;
            return float.TryParse(match.Groups["value"].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value)
                ? value
                : fallback;
        }

        private static bool ExtractBool(string json, string key, bool fallback)
        {
            Match match = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(?<value>true|false)", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (!match.Success)
            {
                return fallback;
            }

            bool value;
            return bool.TryParse(match.Groups["value"].Value, out value) ? value : fallback;
        }

        private static Sprite LoadIcon(string path, bool requireExactSize)
        {
            byte[] bytes = File.ReadAllBytes(path);
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!LoadImage(texture, bytes))
            {
                UnityEngine.Object.Destroy(texture);
                return null;
            }

            if (requireExactSize && (texture.width != 512 || texture.height != 512))
            {
                MegastoreDecorAPI.Log.LogWarning(string.Format("Model icon '{0}' is {1}x{2}; expected 512x512.", path, texture.width, texture.height));
            }
            else if (!requireExactSize && (texture.width != 150 || texture.height != 150))
            {
                MegastoreDecorAPI.Log.LogWarning(string.Format("Pack icon '{0}' is {1}x{2}; expected 150x150.", path, texture.width, texture.height));
            }

            UnityEngine.Object.DontDestroyOnLoad(texture);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            UnityEngine.Object.DontDestroyOnLoad(sprite);
            return sprite;
        }

        private static Sprite LoadVariantIcon(string modelFolder, string relativePath, Sprite fallback)
        {
            if (string.IsNullOrEmpty(relativePath))
            {
                return fallback;
            }

            try
            {
                string fullModelFolder = Path.GetFullPath(modelFolder);
                string fullIconPath = Path.GetFullPath(Path.Combine(modelFolder, relativePath.Replace('/', Path.DirectorySeparatorChar)));
                if (!fullIconPath.StartsWith(fullModelFolder, StringComparison.OrdinalIgnoreCase))
                {
                    MegastoreDecorAPI.Log.LogWarning("Skipping variant icon outside model folder: " + relativePath);
                    return fallback;
                }

                if (!File.Exists(fullIconPath))
                {
                    MegastoreDecorAPI.Log.LogWarning("Variant icon was not found: " + fullIconPath);
                    return fallback;
                }

                Sprite sprite = LoadIcon(fullIconPath, requireExactSize: true);
                return sprite != null ? sprite : fallback;
            }
            catch (Exception e)
            {
                MegastoreDecorAPI.Log.LogWarning("Could not load variant icon '" + relativePath + "': " + e.Message);
                return fallback;
            }
        }

        private static GameObject LoadPrefab(AssetBundle bundle, string expectedName, string bundlePath)
        {
            GameObject prefab = bundle.LoadAsset<GameObject>(expectedName);
            if (prefab != null)
            {
                return prefab;
            }

            string[] assetNames = bundle.GetAllAssetNames();
            for (int i = 0; i < assetNames.Length; i++)
            {
                if (!PrefabNamesMatch(Path.GetFileNameWithoutExtension(assetNames[i]), expectedName))
                {
                    continue;
                }

                GameObject namedCandidate = bundle.LoadAsset<GameObject>(assetNames[i]);
                if (namedCandidate != null)
                {
                    return namedCandidate;
                }
            }

            GameObject onlyPrefab = null;
            int prefabCount = 0;

            for (int i = 0; i < assetNames.Length; i++)
            {
                GameObject candidate = bundle.LoadAsset<GameObject>(assetNames[i]);
                if (candidate != null)
                {
                    onlyPrefab = candidate;
                    prefabCount++;
                }
            }

            if (prefabCount == 1)
            {
                MegastoreDecorAPI.Log.LogWarning(string.Format("Bundle '{0}' does not contain prefab '{1}' by name. Loaded its only prefab '{2}' instead.", bundlePath, expectedName, onlyPrefab.name));
                return onlyPrefab;
            }

            MegastoreDecorAPI.Log.LogWarning(string.Format("Bundle '{0}' does not contain prefab '{1}'. Bundle assets: {2}", bundlePath, expectedName, string.Join(", ", assetNames)));
            return null;
        }

        private static bool PrefabNamesMatch(string actualName, string expectedName)
        {
            if (string.Equals(actualName, expectedName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return string.Equals(NormalizePrefabName(actualName), NormalizePrefabName(expectedName), StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizePrefabName(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "";
            }

            return Regex.Replace(value.Trim().ToLowerInvariant(), "[^a-z0-9]+", "_").Trim('_');
        }

        private static bool LoadImage(Texture2D texture, byte[] bytes)
        {
            Type imageConversionType = Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule");
            if (imageConversionType == null)
            {
                MegastoreDecorAPI.Log.LogWarning("UnityEngine.ImageConversionModule is not available.");
                return false;
            }

            System.Reflection.MethodInfo method = imageConversionType.GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]) });
            if (method == null)
            {
                MegastoreDecorAPI.Log.LogWarning("UnityEngine.ImageConversion.LoadImage(Texture2D, byte[]) was not found.");
                return false;
            }

            return (bool)method.Invoke(null, new object[] { texture, bytes });
        }

        private static Sprite LoadCommunityPackIcon()
        {
            byte[] bytes = LoadEmbeddedCommunityPackIconBytes();
            if (bytes != null)
            {
                Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (LoadImage(texture, bytes))
                {
                    UnityEngine.Object.DontDestroyOnLoad(texture);
                    Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
                    UnityEngine.Object.DontDestroyOnLoad(sprite);
                    return sprite;
                }

                UnityEngine.Object.Destroy(texture);
            }

            return CreateGeneratedCommunityPackIcon();
        }

        private static byte[] LoadEmbeddedCommunityPackIconBytes()
        {
            Assembly assembly = typeof(DecorPackLoader).Assembly;
            string[] resourceNames = assembly.GetManifestResourceNames();
            for (int i = 0; i < resourceNames.Length; i++)
            {
                if (!resourceNames[i].EndsWith("CommunityPackIcon.png", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                using (Stream stream = assembly.GetManifestResourceStream(resourceNames[i]))
                {
                    if (stream == null)
                    {
                        return null;
                    }

                    byte[] bytes = new byte[stream.Length];
                    stream.Read(bytes, 0, bytes.Length);
                    return bytes;
                }
            }

            return null;
        }

        private static Sprite CreateGeneratedCommunityPackIcon()
        {
            const int size = 150;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color background = new Color(0.10f, 0.18f, 0.24f, 1f);
            Color accent = new Color(0.24f, 0.72f, 0.86f, 1f);
            Color leaf = new Color(0.42f, 0.78f, 0.38f, 1f);
            Color box = new Color(0.92f, 0.76f, 0.42f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    texture.SetPixel(x, y, background);
                }
            }

            DrawRect(texture, 38, 34, 74, 70, box);
            DrawRect(texture, 48, 24, 54, 16, accent);
            DrawRect(texture, 56, 82, 18, 34, leaf);
            DrawRect(texture, 78, 74, 18, 42, leaf);
            DrawRect(texture, 66, 96, 22, 16, accent);
            texture.Apply();
            UnityEngine.Object.DontDestroyOnLoad(texture);

            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            UnityEngine.Object.DontDestroyOnLoad(sprite);
            return sprite;
        }

        private static void DrawRect(Texture2D texture, int x, int y, int width, int height, Color color)
        {
            for (int yy = y; yy < y + height; yy++)
            {
                for (int xx = x; xx < x + width; xx++)
                {
                    if (xx >= 0 && yy >= 0 && xx < texture.width && yy < texture.height)
                    {
                        texture.SetPixel(xx, yy, color);
                    }
                }
            }
        }

        private static BoxType ParseBoxType(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return BoxType.XL_BOX;
            }

            try
            {
                return (BoxType)Enum.Parse(typeof(BoxType), value, true);
            }
            catch
            {
                MegastoreDecorAPI.Log.LogWarning("Unknown boxType '" + value + "'. Falling back to XL_BOX.");
                return BoxType.XL_BOX;
            }
        }

        private static Vector3 ToVector3(float[] values, Vector3 fallback)
        {
            if (values == null || values.Length < 3)
            {
                return fallback;
            }

            return new Vector3(values[0], values[1], values[2]);
        }

        private static Color ParseColor(string value, Color fallback)
        {
            if (string.IsNullOrEmpty(value))
            {
                return fallback;
            }

            Color color;
            if (ColorUtility.TryParseHtmlString(value, out color))
            {
                return color;
            }

            return fallback;
        }

#pragma warning disable 0649
        [Serializable]
        private class PackManifest
        {
            public string id;
            public string name;
            public string author;
            public string version;
        }

        [Serializable]
        private class ModelManifest
        {
            public string id;
            public string name;
            public float price = 100f;
            public string placement = "floor";
            public string boxType = "XL_BOX";
            public bool npcAvoidance = true;
            public HitboxManifest hitbox;
            public ScaleManifest scale;
            public float[] visualOffset;
            public float[] rotationOffset;
            public WallManifest wall;
            public VariantManifest[] variants;
        }

        [Serializable]
        private class VariantManifest
        {
            public string id;
            public string name;
            public string prefab;
            public string color;
            public string icon;
        }

        [Serializable]
        private class HitboxManifest
        {
            public float[] center;
            public float[] size;
            public float[] rotation;
        }

        [Serializable]
        private class ScaleManifest
        {
            public float targetMaxDimension = 1f;
            public float multiplier = 1f;
        }

        [Serializable]
        private class WallManifest
        {
            public float depthOffset = 0.02f;
        }
#pragma warning restore 0649
    }
}
