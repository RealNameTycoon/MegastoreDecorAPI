using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MegastoreDecorExporter.Editor
{
    public class MegastoreDecorExporterWindow : EditorWindow
    {
        private enum PlacementType
        {
            floor,
            wall
        }

        private enum BoxTypeName
        {
            SMALL_BOX,
            MEDIUM_BOX,
            LARGE_BOX,
            XL_BOX,
            WIDE,
            SQUARE,
            HIGH_SQUARE,
            WARDROBE_BOX
        }

        private enum PackMode
        {
            ExistingPack,
            NewPack,
            CommunityPack
        }

        private class VariantExportRow
        {
            public GameObject prefab;
            public string id;
            public string displayName;
            public string color = "#FFFFFF";
            public Texture2D icon;
        }

        private GameObject prefab;
        private VariantExportRow[] variantRows = new VariantExportRow[0];
        private Texture2D modelIcon;
        private Texture2D packIcon;

        private Vector2 scrollPosition;
        private string outputRoot = "";
        private PackMode packMode = PackMode.ExistingPack;
        private string[] existingPackNames = new string[0];
        private string[] existingPackPaths = new string[0];
        private int selectedExistingPackIndex = -1;
        private int previousExistingPackIndex = -2;
        private string packFolderName = "MyDecorPack";
        private string packId = "mydecorpack";
        private string packDisplayName = "My Decor Pack";
        private string packAuthor = "";
        private string packVersion = "1.0.0";
        private string communityCreatorId = "creator";

        private string modelFolderName = "";
        private string modelId = "";
        private string modelDisplayName = "";
        private float price = 100f;
        private PlacementType placement = PlacementType.floor;
        private bool npcAvoidance = true;
        private BoxTypeName boxType = BoxTypeName.XL_BOX;
        private Vector3 hitboxCenter = new Vector3(0f, 0.5f, 0f);
        private Vector3 hitboxSize = Vector3.one;
        private Vector3 hitboxRotation = Vector3.zero;
        private Vector3 visualOffset = Vector3.zero;
        private Vector3 rotationOffset = Vector3.zero;
        private float targetMaxDimension = 1.25f;
        private float modelScaleMultiplier = 1f;
        private string measurementReport = "";
        private float wallDepthOffset = 0.02f;
        private BuildTarget buildTarget = BuildTarget.StandaloneWindows64;
        private bool overwriteExisting = true;
        private bool revealAfterExport;
        private const int PackIconSize = 150;
        private const int ModelIconSize = 512;
        private const string DefaultDecorPacksPath = @"C:\Program Files (x86)\Steam\steamapps\common\Megastore Simulator\BepInEx\plugins\MegastoreDecorPacks";
        private const string CommunityPackFolderName = "CommunityPack";
        private const string CommunityPackId = "megastoredecor.community";
        private const string CommunityModelIdPrefix = "community";
        private const int MaxVariantsPerModel = 7;
        private const string OutputRootPrefsKey = "MegastoreDecorExporter.OutputRoot";
        private const string RevealAfterExportPrefsKey = "MegastoreDecorExporter.RevealAfterExport";
        private const float VariantBoundsTolerance = 0.08f;

        private bool IsVariantExport
        {
            get { return variantRows != null && variantRows.Length > 1; }
        }

        [MenuItem("Megastore Decor/Export Decoration")]
        public static void Open()
        {
            MegastoreDecorExporterWindow window = GetWindow<MegastoreDecorExporterWindow>("Megastore Decor Exporter");
            window.minSize = new Vector2(460f, 620f);
            window.TryUseSelectedPrefab();
            window.Show();
        }

        private void OnEnable()
        {
            if (string.IsNullOrEmpty(outputRoot))
            {
                outputRoot = EditorPrefs.GetString(OutputRootPrefsKey, DefaultDecorPacksPath);
            }

            revealAfterExport = EditorPrefs.GetBool(RevealAfterExportPrefsKey, false);
            TryUseSelectedPrefab();
            RefreshExistingPacks();
        }

        private void OnSelectionChange()
        {
            Repaint();
        }

        private void OnGUI()
        {
            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
            EditorGUILayout.LabelField("Megastore Decor Pack Exporter", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Exports one selected prefab, or multiple selected prefabs as variants, into PACK_NAME/models/MODEL_NAME with manifest.json, model.bundle, and icon.png.", MessageType.Info);

            DrawOutputSection();
            DrawPackSection();
            DrawModelSection();
            DrawMeasurementSection();
            DrawPlacementSection();
            DrawExportSection();
            EditorGUILayout.EndScrollView();
        }

        private void DrawOutputSection()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                outputRoot = TextField("Output Root", outputRoot);
                if (GUILayout.Button("Browse", GUILayout.Width(72f)))
                {
                    string chosen = EditorUtility.OpenFolderPanel("Choose MegastoreDecorPacks output folder", outputRoot, "");
                    if (!string.IsNullOrEmpty(chosen))
                    {
                        outputRoot = chosen;
                        EditorPrefs.SetString(OutputRootPrefsKey, outputRoot);
                        RefreshExistingPacks();
                    }
                }
            }

            buildTarget = (BuildTarget)EditorGUILayout.EnumPopup("Build Target", buildTarget);
            overwriteExisting = EditorGUILayout.Toggle("Overwrite Existing", overwriteExisting);
            EditorGUI.BeginChangeCheck();
            revealAfterExport = EditorGUILayout.Toggle("Reveal After Export", revealAfterExport);
            if (EditorGUI.EndChangeCheck())
            {
                EditorPrefs.SetBool(RevealAfterExportPrefsKey, revealAfterExport);
            }

            if (GUILayout.Button("Refresh Pack List"))
            {
                EditorPrefs.SetString(OutputRootPrefsKey, outputRoot);
                RefreshExistingPacks();
            }
        }

        private void DrawPackSection()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Pack", EditorStyles.boldLabel);

            PackMode previousMode = packMode;
            packMode = (PackMode)EditorGUILayout.EnumPopup("Pack Mode", packMode);
            if (previousMode != packMode)
            {
                RefreshExistingPacks();
                if (packMode == PackMode.NewPack)
                {
                    GeneratePackIdFromFolder();
                    GenerateModelId();
                }
                else if (packMode == PackMode.CommunityPack)
                {
                    ApplyCommunityPackDefaults();
                }
            }

            if (packMode == PackMode.ExistingPack)
            {
                DrawExistingPackPicker();
                using (new EditorGUI.DisabledScope(true))
                {
                    packFolderName = TextField("Pack Folder", packFolderName);
                    packId = TextField("Pack ID", packId);
                    packDisplayName = TextField("Pack Name", packDisplayName);
                    packAuthor = TextField("Author", packAuthor);
                    packVersion = TextField("Version", packVersion);
                }
            }
            else if (packMode == PackMode.NewPack)
            {
                EditorGUI.BeginChangeCheck();
                packFolderName = TextField("Pack Folder", packFolderName);
                if (EditorGUI.EndChangeCheck())
                {
                    GeneratePackIdFromFolder();
                    GenerateModelId();
                }

                using (new EditorGUI.DisabledScope(true))
                {
                    packId = TextField("Pack ID", packId);
                }

                packDisplayName = TextField("Pack Name", packDisplayName);
                packAuthor = TextField("Author", packAuthor);
                packVersion = TextField("Version", packVersion);
                packIcon = (Texture2D)EditorGUILayout.ObjectField("Pack Icon", packIcon, typeof(Texture2D), false);
            }
            else if (packMode == PackMode.CommunityPack)
            {
                ApplyCommunityPackDefaults();
                EditorGUILayout.HelpBox("Exports into the API-owned Community Pack. No pack manifest or pack icon is written; the game uses built-in Community Pack metadata.", MessageType.Info);

                using (new EditorGUI.DisabledScope(true))
                {
                    packFolderName = TextField("Pack Folder", packFolderName);
                    packId = TextField("Pack ID", packId);
                    packDisplayName = TextField("Pack Name", packDisplayName);
                }

                EditorGUI.BeginChangeCheck();
                communityCreatorId = TextField("Creator ID", communityCreatorId);
                if (EditorGUI.EndChangeCheck())
                {
                    GenerateModelId();
                }
            }
        }

        private void DrawModelSection()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Model", EditorStyles.boldLabel);

            if (IsVariantExport)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Variant Prefabs", variantRows.Length.ToString());
                    if (GUILayout.Button("Use Selected", GUILayout.Width(96f)))
                    {
                        TryUseSelectedPrefab(force: true);
                    }

                    if (GUILayout.Button("Single Mode", GUILayout.Width(92f)))
                    {
                        variantRows = new VariantExportRow[0];
                    }
                }
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    prefab = (GameObject)EditorGUILayout.ObjectField("Prefab", prefab, typeof(GameObject), false);
                    if (EditorGUI.EndChangeCheck())
                    {
                        variantRows = new VariantExportRow[0];
                        if (prefab != null)
                        {
                            ApplyPrefabDefaults(prefab.name);
                        }
                    }

                    if (GUILayout.Button("Use Selected", GUILayout.Width(96f)))
                    {
                        TryUseSelectedPrefab(force: true);
                    }
                }
            }

            if (IsVariantExport)
            {
                EditorGUILayout.HelpBox("Variant export is active. The first prefab supplies shared bounds/defaults; all selected prefabs become one shop card with color swatches.", MessageType.Info);
                if (variantRows.Length > MaxVariantsPerModel)
                {
                    EditorGUILayout.HelpBox("Variant models support up to " + MaxVariantsPerModel + " colors. Remove variants or split this into another model.", MessageType.Error);
                }
                string boundsWarning = GetVariantBoundsWarning();
                if (!string.IsNullOrEmpty(boundsWarning))
                {
                    EditorGUILayout.HelpBox(boundsWarning, MessageType.Error);
                }
            }

            EditorGUI.BeginChangeCheck();
            modelFolderName = TextField(IsVariantExport ? "Shared Model Folder" : "Model Folder", modelFolderName);
            if (EditorGUI.EndChangeCheck())
            {
                GenerateModelId();
            }

            using (new EditorGUI.DisabledScope(true))
            {
                modelId = TextField("Model ID", modelId);
            }

            modelDisplayName = TextField("Display Name", modelDisplayName);
            if (!IsVariantExport)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    modelIcon = (Texture2D)EditorGUILayout.ObjectField("Model Icon", modelIcon, typeof(Texture2D), false);
                    using (new EditorGUI.DisabledScope(prefab == null))
                    {
                        if (GUILayout.Button("Generate", GUILayout.Width(82f)))
                        {
                            ReplaceGeneratedTexture(ref modelIcon, GenerateIconForPrefab(prefab));
                        }
                    }
                }
            }
            price = EditorGUILayout.FloatField("Price", price);
            boxType = (BoxTypeName)EditorGUILayout.EnumPopup("Box Type", boxType);
            EditorGUI.BeginChangeCheck();
            targetMaxDimension = Mathf.Max(0.1f, EditorGUILayout.FloatField("Standard In-Game Size", targetMaxDimension));
            if (EditorGUI.EndChangeCheck())
            {
                GuessHitboxFromPrefab();
            }
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.FloatField("Auto Scale Multiplier", modelScaleMultiplier);
            }

            if (IsVariantExport)
            {
                DrawVariantTable();
            }
        }

        private void DrawMeasurementSection()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Measurement", EditorStyles.boldLabel);

            EditorGUILayout.HelpBox("Use this on a model that already looks correct in game. It prints the raw Unity bounds and the scale multiplier we can use as a hard-coded baseline later.", MessageType.Info);

            using (new EditorGUI.DisabledScope(prefab == null))
            {
                if (GUILayout.Button("Measure Selected Prefab"))
                {
                    measurementReport = BuildMeasurementReport();
                    Debug.Log(measurementReport);
                }
            }

            if (!string.IsNullOrEmpty(measurementReport))
            {
                EditorGUILayout.TextArea(measurementReport, GUILayout.MinHeight(92f));
                if (GUILayout.Button("Copy Measurement"))
                {
                    EditorGUIUtility.systemCopyBuffer = measurementReport;
                }
            }
        }

        private void DrawPlacementSection()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Placement", EditorStyles.boldLabel);

            placement = (PlacementType)EditorGUILayout.EnumPopup("Placement", placement);
            npcAvoidance = EditorGUILayout.Toggle("NPCs Avoid This Item", npcAvoidance);
            EditorGUILayout.HelpBox("Hitbox and offsets are guessed from the prefab. Fine tuning should happen later in the in-game creator tools, where you can see the object in the actual store.", MessageType.Info);

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.Vector3Field("Guessed Hitbox Center", hitboxCenter);
                EditorGUILayout.Vector3Field("Guessed Hitbox Size", hitboxSize);
                EditorGUILayout.Vector3Field("Guessed Hitbox Rotation", hitboxRotation);
            }

            if (placement == PlacementType.wall)
            {
                wallDepthOffset = EditorGUILayout.FloatField("Initial Wall Depth Offset", wallDepthOffset);
                EditorGUILayout.HelpBox("Wall height is intentionally not exported. Players/authors should choose height while placing or tuning the item in game.", MessageType.Info);
            }
        }

        private void DrawExportSection()
        {
            EditorGUILayout.Space(12f);

            using (new EditorGUI.DisabledScope(!CanExport()))
            {
                if (GUILayout.Button("Export Decoration Pack", GUILayout.Height(34f)))
                {
                    Export();
                }
            }

            if (!CanExport())
            {
                EditorGUILayout.HelpBox("Assign a prefab, model icon, valid pack, output root, model folder, model ID, and model display name.", MessageType.Warning);
            }
        }

        private static string TextField(string label, string value)
        {
            EditorGUIUtility.editingTextField = true;
            return EditorGUILayout.TextField(label, value);
        }

        private bool CanExport()
        {
            return prefab != null
                && (!IsVariantExport || GetFallbackModelIcon() != null)
                && (IsVariantExport || modelIcon != null)
                && !string.IsNullOrWhiteSpace(outputRoot)
                && (packMode == PackMode.NewPack || packMode == PackMode.CommunityPack || selectedExistingPackIndex >= 0)
                && !string.IsNullOrWhiteSpace(packFolderName)
                && !string.IsNullOrWhiteSpace(packId)
                && !string.IsNullOrWhiteSpace(packDisplayName)
                && (packMode != PackMode.CommunityPack || !string.IsNullOrWhiteSpace(communityCreatorId))
                && !string.IsNullOrWhiteSpace(modelFolderName)
                && !string.IsNullOrWhiteSpace(modelId)
                && !string.IsNullOrWhiteSpace(modelDisplayName)
                && (!IsVariantExport || variantRows.Length <= MaxVariantsPerModel)
                && VariantsShareCompatibleBounds()
                && VariantsAreValid()
                && hitboxSize.x > 0f
                && hitboxSize.y > 0f
                && hitboxSize.z > 0f;
        }

        private void TryUseSelectedPrefab(bool force = false)
        {
            GameObject[] selectedPrefabs = GetSelectedPrefabAssets();
            if (selectedPrefabs.Length == 0)
            {
                return;
            }

            if (prefab == null || force)
            {
                prefab = selectedPrefabs[0];
                ApplyPrefabDefaults(selectedPrefabs.Length > 1 ? GuessVariantBaseName(selectedPrefabs) : prefab.name);
                variantRows = selectedPrefabs.Length > 1 ? BuildVariantRows(selectedPrefabs) : new VariantExportRow[0];
            }
        }

        private void ApplyPrefabDefaults(string prefabName)
        {
            string sanitizedModel = SanitizeFolderName(prefabName);
            modelFolderName = sanitizedModel;
            modelDisplayName = SplitWords(prefabName);
            ApplyPrefabTransformRotation();
            GenerateModelId();
            GuessHitboxFromPrefab();
        }

        private static string GuessVariantBaseName(GameObject[] prefabs)
        {
            if (prefabs == null || prefabs.Length == 0 || prefabs[0] == null)
            {
                return "Variant Model";
            }

            string bestName = "";
            int bestCount = 0;
            for (int i = 0; i < prefabs.Length; i++)
            {
                if (prefabs[i] == null)
                {
                    continue;
                }

                string candidate = StripVariantWords(prefabs[i].name);
                if (string.IsNullOrWhiteSpace(candidate))
                {
                    candidate = prefabs[i].name;
                }

                int count = 0;
                for (int j = 0; j < prefabs.Length; j++)
                {
                    if (prefabs[j] != null && string.Equals(candidate, StripVariantWords(prefabs[j].name), StringComparison.OrdinalIgnoreCase))
                    {
                        count++;
                    }
                }

                if (count > bestCount || (count == bestCount && candidate.Length > bestName.Length))
                {
                    bestName = candidate;
                    bestCount = count;
                }
            }

            return string.IsNullOrWhiteSpace(bestName) ? prefabs[0].name : bestName;
        }

        private static string StripVariantWords(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "";
            }

            string[] parts = value.Replace('-', ' ').Replace('_', ' ').Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < parts.Length; i++)
            {
                if (IsVariantDescriptor(parts[i]))
                {
                    continue;
                }

                if (builder.Length > 0)
                {
                    builder.Append(' ');
                }

                builder.Append(parts[i]);
            }

            return builder.ToString().Trim();
        }

        private static bool IsVariantDescriptor(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return false;
            }

            switch (token.Trim().ToLowerInvariant())
            {
                case "red":
                case "blue":
                case "green":
                case "yellow":
                case "orange":
                case "purple":
                case "violet":
                case "pink":
                case "brown":
                case "black":
                case "white":
                case "gray":
                case "grey":
                case "silver":
                case "gold":
                case "cyan":
                case "teal":
                case "wood":
                case "wooden":
                case "oak":
                case "metal":
                case "metallic":
                case "dark":
                case "light":
                    return true;
                default:
                    return false;
            }
        }

        private void ApplyPrefabTransformRotation()
        {
            rotationOffset = prefab != null ? NormalizeEuler(prefab.transform.localEulerAngles) : Vector3.zero;
        }

        private void GeneratePackIdFromFolder()
        {
            packId = SanitizeId(packFolderName);
        }

        private void ApplyCommunityPackDefaults()
        {
            packFolderName = CommunityPackFolderName;
            packId = CommunityPackId;
            packDisplayName = "Community Pack";
            GenerateModelId();
        }

        private void GenerateModelId()
        {
            string packPrefix = packMode == PackMode.CommunityPack
                ? CommunityModelIdPrefix + "." + SanitizeId(communityCreatorId)
                : SanitizeId(packId);
            if (string.IsNullOrEmpty(packPrefix))
            {
                packPrefix = SanitizeId(packFolderName);
            }

            string modelSuffix = SanitizeId(modelFolderName);
            if (string.IsNullOrEmpty(modelSuffix) && prefab != null)
            {
                modelSuffix = SanitizeId(prefab.name);
            }

            modelId = string.IsNullOrEmpty(modelSuffix) ? packPrefix : packPrefix + "." + modelSuffix;
        }

        private void GuessHitboxFromPrefab()
        {
            Renderer[] renderers = prefab == null ? new Renderer[0] : prefab.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                hitboxCenter = new Vector3(0f, 0.5f, 0f);
                hitboxSize = Vector3.one;
                hitboxRotation = Vector3.zero;
                modelScaleMultiplier = 1f;
                return;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            hitboxCenter = prefab.transform.InverseTransformPoint(bounds.center);
            hitboxSize = bounds.size;
            hitboxRotation = Vector3.zero;
            float longestSide = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            modelScaleMultiplier = longestSide <= 0.001f ? 1f : targetMaxDimension / longestSide;
        }

        private string BuildMeasurementReport()
        {
            Renderer[] renderers = prefab == null ? new Renderer[0] : prefab.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return "No renderers found on selected prefab.";
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            Vector3 localCenter = prefab.transform.InverseTransformPoint(bounds.center);
            float longestSide = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            float multiplier = longestSide <= 0.001f ? 1f : targetMaxDimension / longestSide;

            StringBuilder report = new StringBuilder();
            report.AppendLine("Megastore Decor Measurement");
            report.AppendLine("Prefab: " + prefab.name);
            report.AppendLine("Renderer Count: " + renderers.Length);
            report.AppendLine("Raw Bounds Size: " + Vector(bounds.size));
            report.AppendLine("Raw Bounds Center Local: " + Vector(localCenter));
            report.AppendLine("Raw Longest Side: " + Float(longestSide));
            report.AppendLine("Reference In-Game Longest Side: " + Float(targetMaxDimension));
            report.AppendLine("Recommended Global Scale Multiplier: " + Float(multiplier));
            report.AppendLine("Scaled Bounds Size: " + Vector(bounds.size * multiplier));
            return report.ToString();
        }

        private void Export()
        {
            EditorPrefs.SetString(OutputRootPrefsKey, outputRoot);
            EditorPrefs.SetBool(RevealAfterExportPrefsKey, revealAfterExport);

            string packFolder = Path.Combine(outputRoot, SanitizeFolderName(packFolderName));
            if (packMode == PackMode.ExistingPack && selectedExistingPackIndex >= 0)
            {
                packFolder = existingPackPaths[selectedExistingPackIndex];
            }
            else if (packMode == PackMode.CommunityPack)
            {
                ApplyCommunityPackDefaults();
                packFolder = Path.Combine(outputRoot, CommunityPackFolderName);
            }

            string modelsFolder = Path.Combine(packFolder, "models");
            string modelFolder = Path.Combine(modelsFolder, SanitizeFolderName(modelFolderName));

            if (Directory.Exists(modelFolder) && !overwriteExisting)
            {
                EditorUtility.DisplayDialog("Export blocked", "Model folder already exists and Overwrite Existing is disabled.", "OK");
                return;
            }

            Directory.CreateDirectory(packFolder);
            Directory.CreateDirectory(modelsFolder);
            Directory.CreateDirectory(modelFolder);

            if (packMode != PackMode.CommunityPack && (packMode == PackMode.NewPack || !File.Exists(Path.Combine(packFolder, "manifest.json"))))
            {
                WritePackManifest(packFolder);
            }

            if (packMode != PackMode.CommunityPack && (packMode == PackMode.NewPack || !File.Exists(Path.Combine(packFolder, "icon.png"))))
            {
                WriteIcon(packIcon != null ? packIcon : GetFallbackModelIcon(), Path.Combine(packFolder, "icon.png"), PackIconSize);
            }

            WriteModelManifest(modelFolder);
            WriteIcon(GetFallbackModelIcon(), Path.Combine(modelFolder, "icon.png"), ModelIconSize);
            WriteVariantIcons(modelFolder);
            BuildModelBundle(modelFolder);

            AssetDatabase.Refresh();
            if (revealAfterExport)
            {
                EditorUtility.RevealInFinder(modelFolder);
            }
            Close();
        }

        private void WritePackManifest(string packFolder)
        {
            string path = Path.Combine(packFolder, "manifest.json");
            StringBuilder json = new StringBuilder();
            json.AppendLine("{");
            json.AppendLine("  \"id\": " + JsonString(packId) + ",");
            json.AppendLine("  \"name\": " + JsonString(packDisplayName) + ",");
            json.AppendLine("  \"author\": " + JsonString(packAuthor) + ",");
            json.AppendLine("  \"version\": " + JsonString(packVersion));
            json.AppendLine("}");
            File.WriteAllText(path, json.ToString(), Encoding.UTF8);
        }

        private void WriteModelManifest(string modelFolder)
        {
            ApplyPrefabTransformRotation();
            string path = Path.Combine(modelFolder, "manifest.json");
            StringBuilder json = new StringBuilder();
            json.AppendLine("{");
            json.AppendLine("  \"id\": " + JsonString(modelId) + ",");
            json.AppendLine("  \"name\": " + JsonString(modelDisplayName) + ",");
            json.AppendLine("  \"price\": " + Float(price) + ",");
            json.AppendLine("  \"placement\": " + JsonString(placement.ToString()) + ",");
            json.AppendLine("  \"npcAvoidance\": " + (npcAvoidance ? "true" : "false") + ",");
            json.AppendLine("  \"boxType\": " + JsonString(boxType.ToString()) + ",");
            if (IsVariantExport)
            {
                json.AppendLine("  \"variants\": [");
                for (int i = 0; i < variantRows.Length; i++)
                {
                    VariantExportRow row = variantRows[i];
                    json.Append("    { ");
                    json.Append("\"id\": " + JsonString(row.id) + ", ");
                    json.Append("\"name\": " + JsonString(row.displayName) + ", ");
                    json.Append("\"prefab\": " + JsonString(row.prefab.name) + ", ");
                    json.Append("\"color\": " + JsonString(NormalizeHexColor(row.color)) + ", ");
                    json.Append("\"icon\": " + JsonString(GetVariantIconRelativePath(row)) + " }");
                    json.AppendLine(i == variantRows.Length - 1 ? "" : ",");
                }
                json.AppendLine("  ],");
            }
            json.AppendLine("  \"hitbox\": {");
            json.AppendLine("    \"center\": " + Vector(hitboxCenter) + ",");
            json.AppendLine("    \"size\": " + Vector(hitboxSize) + ",");
            json.AppendLine("    \"rotation\": " + Vector(hitboxRotation));
            json.AppendLine("  },");
            json.AppendLine("  \"scale\": {");
            json.AppendLine("    \"targetMaxDimension\": " + Float(targetMaxDimension) + ",");
            json.AppendLine("    \"multiplier\": " + Float(modelScaleMultiplier));
            json.AppendLine("  },");
            json.AppendLine("  \"visualOffset\": " + Vector(visualOffset) + ",");
            json.AppendLine("  \"rotationOffset\": " + Vector(rotationOffset) + ",");
            json.AppendLine("  \"wall\": {");
            json.AppendLine("    \"depthOffset\": " + Float(wallDepthOffset));
            json.AppendLine("  }");
            json.AppendLine("}");
            File.WriteAllText(path, json.ToString(), Encoding.UTF8);
        }

        private void DrawExistingPackPicker()
        {
            if (existingPackNames.Length == 0)
            {
                EditorGUILayout.HelpBox("No existing packs found in the output root. Switch Pack Mode to New Pack or choose another output root.", MessageType.Warning);
                selectedExistingPackIndex = -1;
                return;
            }

            if (selectedExistingPackIndex < 0 || selectedExistingPackIndex >= existingPackNames.Length)
            {
                selectedExistingPackIndex = 0;
            }

            selectedExistingPackIndex = EditorGUILayout.Popup("Existing Pack", selectedExistingPackIndex, existingPackNames);
            if (selectedExistingPackIndex != previousExistingPackIndex)
            {
                previousExistingPackIndex = selectedExistingPackIndex;
                LoadPackManifest(existingPackPaths[selectedExistingPackIndex]);
            }
        }

        private void RefreshExistingPacks()
        {
            previousExistingPackIndex = -2;

            if (string.IsNullOrWhiteSpace(outputRoot) || !Directory.Exists(outputRoot))
            {
                existingPackNames = new string[0];
                existingPackPaths = new string[0];
                selectedExistingPackIndex = -1;
                return;
            }

            string[] directories = Directory.GetDirectories(outputRoot);
            int count = 0;
            for (int i = 0; i < directories.Length; i++)
            {
                if (File.Exists(Path.Combine(directories[i], "manifest.json")))
                {
                    count++;
                }
            }

            existingPackNames = new string[count];
            existingPackPaths = new string[count];

            int index = 0;
            for (int i = 0; i < directories.Length; i++)
            {
                string manifest = Path.Combine(directories[i], "manifest.json");
                if (!File.Exists(manifest))
                {
                    continue;
                }

                existingPackPaths[index] = directories[i];
                existingPackNames[index] = Path.GetFileName(directories[i]);
                index++;
            }

            selectedExistingPackIndex = existingPackNames.Length > 0 ? 0 : -1;
            if (selectedExistingPackIndex < 0 && packMode == PackMode.ExistingPack)
            {
                packMode = PackMode.NewPack;
            }

            if (selectedExistingPackIndex >= 0)
            {
                LoadPackManifest(existingPackPaths[selectedExistingPackIndex]);
            }
        }

        private void LoadPackManifest(string packFolder)
        {
            string manifestPath = Path.Combine(packFolder, "manifest.json");
            string json = File.Exists(manifestPath) ? File.ReadAllText(manifestPath) : "";

            packFolderName = Path.GetFileName(packFolder);
            packId = ExtractJsonString(json, "id", SanitizeId(packFolderName));
            packDisplayName = ExtractJsonString(json, "name", packFolderName);
            packAuthor = ExtractJsonString(json, "author", "");
            packVersion = ExtractJsonString(json, "version", "1.0.0");
            GenerateModelId();
        }

        private static string ExtractJsonString(string json, string key, string fallback)
        {
            string pattern = "\"" + key + "\"";
            int keyIndex = json.IndexOf(pattern, StringComparison.Ordinal);
            if (keyIndex < 0)
            {
                return fallback;
            }

            int colonIndex = json.IndexOf(':', keyIndex + pattern.Length);
            if (colonIndex < 0)
            {
                return fallback;
            }

            int startQuote = json.IndexOf('"', colonIndex + 1);
            if (startQuote < 0)
            {
                return fallback;
            }

            int endQuote = json.IndexOf('"', startQuote + 1);
            if (endQuote < 0)
            {
                return fallback;
            }

            return json.Substring(startQuote + 1, endQuote - startQuote - 1);
        }

        private void WriteIcon(Texture2D source, string outputPath, int size)
        {
            Texture2D resized = ResizeTexture(source, size, size);
            File.WriteAllBytes(outputPath, resized.EncodeToPNG());
            DestroyImmediate(resized);
        }

        private Texture2D ResizeTexture(Texture2D source, int width, int height)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture renderTexture = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(source, renderTexture);

            RenderTexture.active = renderTexture;
            Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false);
            result.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            result.Apply();

            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(renderTexture);
            return result;
        }

        private Texture2D GenerateIconForPrefab(GameObject sourcePrefab)
        {
            if (sourcePrefab == null)
            {
                return null;
            }

            GameObject previewRoot = null;
            GameObject cameraObject = null;
            GameObject keyLightObject = null;
            GameObject fillLightObject = null;
            GameObject backLightObject = null;
            RenderTexture renderTexture = null;
            RenderTexture previous = RenderTexture.active;
            Color previousAmbientLight = RenderSettings.ambientLight;
            AmbientMode previousAmbientMode = RenderSettings.ambientMode;
            float previousAmbientIntensity = RenderSettings.ambientIntensity;

            try
            {
                previewRoot = (GameObject)PrefabUtility.InstantiatePrefab(sourcePrefab);
                if (previewRoot == null)
                {
                    previewRoot = Instantiate(sourcePrefab);
                }

                previewRoot.name = sourcePrefab.name + "_IconPreview";
                previewRoot.transform.position = Vector3.zero;
                previewRoot.transform.rotation = sourcePrefab.transform.rotation;
                previewRoot.transform.localScale = Vector3.one;
                SetPreviewLayerRecursively(previewRoot.transform, 31);

                Bounds bounds;
                if (!TryGetPreviewBounds(previewRoot, out bounds))
                {
                    EditorUtility.DisplayDialog("Icon generation failed", "No renderers were found on " + sourcePrefab.name + ".", "OK");
                    return null;
                }

                Vector3 center = bounds.center;
                float largest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                if (largest <= 0.001f)
                {
                    largest = 1f;
                }

                cameraObject = new GameObject("MegastoreDecorIconCamera");
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                camera.orthographic = true;
                camera.orthographicSize = 1f;
                camera.nearClipPlane = 0.01f;
                camera.farClipPlane = largest * 10f + 10f;
                camera.cullingMask = 1 << 31;
                camera.allowHDR = false;
                camera.allowMSAA = true;

                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.32f, 0.32f, 0.32f, 1f);
                RenderSettings.ambientIntensity = 0.75f;

                Vector3 viewDirection = new Vector3(1f, -1f, -1f).normalized;
                cameraObject.transform.position = center - viewDirection * (largest * 3.5f + 2f);
                cameraObject.transform.rotation = Quaternion.LookRotation(viewDirection, Vector3.up);
                ApplyTightIconCameraFrame(cameraObject.transform, camera, bounds);

                keyLightObject = new GameObject("MegastoreDecorIconKeyLight");
                Light keyLight = keyLightObject.AddComponent<Light>();
                keyLight.type = LightType.Directional;
                keyLight.intensity = 0.82f;
                keyLight.shadows = LightShadows.None;
                keyLightObject.transform.rotation = Quaternion.Euler(42f, -35f, 0f);

                fillLightObject = new GameObject("MegastoreDecorIconFillLight");
                Light fillLight = fillLightObject.AddComponent<Light>();
                fillLight.type = LightType.Directional;
                fillLight.intensity = 0.28f;
                fillLight.shadows = LightShadows.None;
                fillLightObject.transform.rotation = Quaternion.Euler(20f, 145f, 0f);

                backLightObject = new GameObject("MegastoreDecorIconBackFillLight");
                Light backLight = backLightObject.AddComponent<Light>();
                backLight.type = LightType.Directional;
                backLight.intensity = 0.18f;
                backLight.shadows = LightShadows.None;
                backLightObject.transform.rotation = Quaternion.Euler(18f, -150f, 0f);

                renderTexture = RenderTexture.GetTemporary(ModelIconSize, ModelIconSize, 24, RenderTextureFormat.ARGB32);
                renderTexture.antiAliasing = 4;
                camera.targetTexture = renderTexture;
                camera.Render();

                RenderTexture.active = renderTexture;
                Texture2D result = new Texture2D(ModelIconSize, ModelIconSize, TextureFormat.RGBA32, false);
                result.name = sourcePrefab.name + "_GeneratedIcon";
                result.ReadPixels(new Rect(0, 0, ModelIconSize, ModelIconSize), 0, 0);
                result.Apply();
                return result;
            }
            catch (Exception e)
            {
                EditorUtility.DisplayDialog("Icon generation failed", e.Message, "OK");
                return null;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderSettings.ambientMode = previousAmbientMode;
                RenderSettings.ambientLight = previousAmbientLight;
                RenderSettings.ambientIntensity = previousAmbientIntensity;
                if (renderTexture != null)
                {
                    RenderTexture.ReleaseTemporary(renderTexture);
                }
                if (previewRoot != null)
                {
                    DestroyImmediate(previewRoot);
                }
                if (cameraObject != null)
                {
                    DestroyImmediate(cameraObject);
                }
                if (keyLightObject != null)
                {
                    DestroyImmediate(keyLightObject);
                }
                if (fillLightObject != null)
                {
                    DestroyImmediate(fillLightObject);
                }
                if (backLightObject != null)
                {
                    DestroyImmediate(backLightObject);
                }
            }
        }

        private static void ReplaceGeneratedTexture(ref Texture2D target, Texture2D generated)
        {
            if (generated == null)
            {
                return;
            }

            if (target != null && !AssetDatabase.Contains(target))
            {
                DestroyImmediate(target);
            }

            target = generated;
        }

        private static bool TryGetPreviewBounds(GameObject root, out Bounds bounds)
        {
            bounds = new Bounds(Vector3.zero, Vector3.zero);
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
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

            return hasBounds;
        }

        private static void ApplyTightIconCameraFrame(Transform cameraTransform, Camera camera, Bounds bounds)
        {
            Vector2 center;
            Vector2 size;
            CalculateProjectedBounds(bounds, cameraTransform.worldToLocalMatrix, out center, out size);

            cameraTransform.position += cameraTransform.right * center.x + cameraTransform.up * center.y;
            float largestProjectedSide = Mathf.Max(size.x, size.y);
            camera.orthographicSize = Mathf.Max(0.05f, largestProjectedSide * 0.5f * 1.06f);
        }

        private static void CalculateProjectedBounds(Bounds bounds, Matrix4x4 worldToCamera, out Vector2 center, out Vector2 size)
        {
            bool hasPoint = false;
            Vector2 min = Vector2.zero;
            Vector2 max = Vector2.zero;
            Vector3 boundsCenter = bounds.center;
            Vector3 extents = bounds.extents;

            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 corner = boundsCenter + Vector3.Scale(extents, new Vector3(x, y, z));
                        Vector3 cameraSpace = worldToCamera.MultiplyPoint3x4(corner);
                        Vector2 point = new Vector2(cameraSpace.x, cameraSpace.y);
                        if (!hasPoint)
                        {
                            min = point;
                            max = point;
                            hasPoint = true;
                        }
                        else
                        {
                            min = Vector2.Min(min, point);
                            max = Vector2.Max(max, point);
                        }
                    }
                }
            }

            if (!hasPoint)
            {
                center = Vector2.zero;
                size = Vector2.one;
                return;
            }

            center = (min + max) * 0.5f;
            size = max - min;
        }

        private static void SetPreviewLayerRecursively(Transform transform, int layer)
        {
            transform.gameObject.layer = layer;
            for (int i = 0; i < transform.childCount; i++)
            {
                SetPreviewLayerRecursively(transform.GetChild(i), layer);
            }
        }

        private void BuildModelBundle(string modelFolder)
        {
            string temporaryBundleName = "megastore_" + SanitizeId(packId).Replace('.', '_') + "_" + SanitizeId(modelFolderName).Replace('.', '_');
            if (string.IsNullOrEmpty(temporaryBundleName) || temporaryBundleName == "megastore__")
            {
                temporaryBundleName = "megastore_" + Guid.NewGuid().ToString("N");
            }
            string temporaryBuildFolder = Path.Combine("Temp", "MegastoreDecorBundleBuild");
            const string temporaryPrefabFolder = "Assets/MegastoreDecorExporter_TempBundlePrefabs";

            if (Directory.Exists(temporaryBuildFolder))
            {
                Directory.Delete(temporaryBuildFolder, true);
            }

            if (AssetDatabase.IsValidFolder(temporaryPrefabFolder))
            {
                AssetDatabase.DeleteAsset(temporaryPrefabFolder);
            }

            Directory.CreateDirectory(temporaryBuildFolder);

            try
            {
                string[] normalizedPrefabPaths = CreateNormalizedBundlePrefabAssets(temporaryPrefabFolder);
                AssetBundleBuild bundleBuild = new AssetBundleBuild
                {
                    assetBundleName = temporaryBundleName,
                    assetNames = normalizedPrefabPaths
                };

                AssetBundleManifest manifest = BuildPipeline.BuildAssetBundles(
                    temporaryBuildFolder,
                    new[] { bundleBuild },
                    BuildAssetBundleOptions.ChunkBasedCompression,
                    buildTarget);

                if (manifest == null)
                {
                    throw new InvalidOperationException("Unity failed to build the AssetBundle.");
                }

                string builtBundle = Path.Combine(temporaryBuildFolder, temporaryBundleName);
                if (!File.Exists(builtBundle))
                {
                    throw new FileNotFoundException("Built bundle was not found.", builtBundle);
                }

                File.Copy(builtBundle, Path.Combine(modelFolder, "model.bundle"), true);
            }
            finally
            {
                if (AssetDatabase.IsValidFolder(temporaryPrefabFolder))
                {
                    AssetDatabase.DeleteAsset(temporaryPrefabFolder);
                }

                AssetDatabase.Refresh();
            }
        }

        private void DrawVariantTable()
        {
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Variants", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Auto Detect Variant Colors"))
                {
                    for (int i = 0; i < variantRows.Length; i++)
                    {
                        if (variantRows[i] != null && variantRows[i].prefab != null)
                        {
                            variantRows[i].color = GuessVariantColorHex(variantRows[i].prefab, i);
                        }
                    }
                }

                if (GUILayout.Button("Generate Variant Icons"))
                {
                    for (int i = 0; i < variantRows.Length; i++)
                    {
                        if (variantRows[i] != null && variantRows[i].prefab != null)
                        {
                            Texture2D generated = GenerateIconForPrefab(variantRows[i].prefab);
                            ReplaceGeneratedTexture(ref variantRows[i].icon, generated);
                        }
                    }
                }
            }

            for (int i = 0; i < variantRows.Length; i++)
            {
                VariantExportRow row = variantRows[i];
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.ObjectField("Prefab", row.prefab, typeof(GameObject), false);
                    row.id = TextField("Variant ID", row.id);
                }

                row.displayName = TextField("Variant Name", row.displayName);
                using (new EditorGUILayout.HorizontalScope())
                {
                    row.icon = (Texture2D)EditorGUILayout.ObjectField("Variant Icon", row.icon != null ? row.icon : modelIcon, typeof(Texture2D), false);
                    if (GUILayout.Button("Generate", GUILayout.Width(82f)))
                    {
                        Texture2D generated = GenerateIconForPrefab(row.prefab);
                        ReplaceGeneratedTexture(ref row.icon, generated);
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    row.color = TextField("Color Hex", row.color);
                    if (GUILayout.Button("Auto", GUILayout.Width(48f)))
                    {
                        row.color = GuessVariantColorHex(row.prefab, i);
                    }

                    Rect previewRect = GUILayoutUtility.GetRect(28f, 18f, GUILayout.Width(28f));
                    EditorGUI.DrawRect(previewRect, ParseEditorColor(row.color, Color.white));
                }

                EditorGUILayout.EndVertical();
            }
        }

        private GameObject[] GetSelectedPrefabAssets()
        {
            UnityEngine.Object[] selectedObjects = Selection.objects;
            GameObject[] prefabs = new GameObject[selectedObjects == null ? 0 : selectedObjects.Length];
            int count = 0;

            for (int i = 0; i < prefabs.Length; i++)
            {
                GameObject selected = selectedObjects[i] as GameObject;
                if (selected == null)
                {
                    continue;
                }

                string path = AssetDatabase.GetAssetPath(selected);
                if (string.IsNullOrEmpty(path) || Path.GetExtension(path).ToLowerInvariant() != ".prefab")
                {
                    continue;
                }

                prefabs[count++] = selected;
            }

            Array.Resize(ref prefabs, count);
            return prefabs;
        }

        private VariantExportRow[] BuildVariantRows(GameObject[] prefabs)
        {
            VariantExportRow[] rows = new VariantExportRow[prefabs.Length];
            for (int i = 0; i < prefabs.Length; i++)
            {
                string id = MakeUniqueVariantId(prefabs[i].name, rows, i);
                rows[i] = new VariantExportRow
                {
                    prefab = prefabs[i],
                    id = id,
                    displayName = SplitWords(prefabs[i].name),
                    color = GuessVariantColorHex(prefabs[i], i),
                    icon = modelIcon
                };
            }

            return rows;
        }

        private static string MakeUniqueVariantId(string prefabName, VariantExportRow[] existingRows, int existingCount)
        {
            string baseId = SanitizeId(prefabName).Replace('.', '_');
            if (string.IsNullOrEmpty(baseId))
            {
                baseId = "variant";
            }

            string candidate = baseId;
            int suffix = 2;
            bool duplicate;
            do
            {
                duplicate = false;
                for (int i = 0; i < existingCount; i++)
                {
                    if (existingRows[i] != null && string.Equals(existingRows[i].id, candidate, StringComparison.OrdinalIgnoreCase))
                    {
                        duplicate = true;
                        candidate = baseId + "_" + suffix;
                        suffix++;
                        break;
                    }
                }
            }
            while (duplicate);

            return candidate;
        }

        private bool VariantsAreValid()
        {
            if (!IsVariantExport)
            {
                return true;
            }

            for (int i = 0; i < variantRows.Length; i++)
            {
                VariantExportRow row = variantRows[i];
                if (row == null
                    || row.prefab == null
                    || string.IsNullOrWhiteSpace(row.id)
                    || string.IsNullOrWhiteSpace(row.displayName)
                    || (row.icon == null && modelIcon == null)
                    || !IsValidHexColor(row.color))
                {
                    return false;
                }
            }

            return true;
        }

        private bool VariantsShareCompatibleBounds()
        {
            return string.IsNullOrEmpty(GetVariantBoundsWarning());
        }

        private string GetVariantBoundsWarning()
        {
            if (!IsVariantExport || variantRows == null || variantRows.Length <= 1)
            {
                return "";
            }

            Bounds referenceBounds;
            if (variantRows[0] == null || variantRows[0].prefab == null || !TryGetPreviewBounds(variantRows[0].prefab, out referenceBounds))
            {
                return "Could not validate variant hitbox compatibility because the first variant has no renderer bounds.";
            }

            Vector3 referenceSize = NormalizeBoundsSize(referenceBounds.size);
            for (int i = 1; i < variantRows.Length; i++)
            {
                VariantExportRow row = variantRows[i];
                if (row == null || row.prefab == null)
                {
                    continue;
                }

                Bounds bounds;
                if (!TryGetPreviewBounds(row.prefab, out bounds))
                {
                    return "Variant '" + row.displayName + "' has no renderer bounds, so it cannot share the model hitbox.";
                }

                Vector3 size = NormalizeBoundsSize(bounds.size);
                if (!BoundsSizesAreClose(referenceSize, size, VariantBoundsTolerance))
                {
                    return "Variant '" + row.displayName + "' has different bounds from the first variant. Variant models share one hitbox, so variants should only differ by color/material/texture.";
                }
            }

            return "";
        }

        private static Vector3 NormalizeBoundsSize(Vector3 size)
        {
            float[] values = { Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z) };
            Array.Sort(values);
            return new Vector3(values[0], values[1], values[2]);
        }

        private static bool BoundsSizesAreClose(Vector3 a, Vector3 b, float tolerance)
        {
            return DimensionIsClose(a.x, b.x, tolerance)
                && DimensionIsClose(a.y, b.y, tolerance)
                && DimensionIsClose(a.z, b.z, tolerance);
        }

        private static bool DimensionIsClose(float a, float b, float tolerance)
        {
            float largest = Mathf.Max(Mathf.Abs(a), Mathf.Abs(b), 0.001f);
            return Mathf.Abs(a - b) / largest <= tolerance;
        }

        private string[] CreateNormalizedBundlePrefabAssets(string temporaryPrefabFolder)
        {
            Directory.CreateDirectory(temporaryPrefabFolder);
            AssetDatabase.Refresh();

            GameObject[] sourcePrefabs = GetBundlePrefabs();
            string[] paths = new string[sourcePrefabs.Length];
            int count = 0;
            for (int i = 0; i < sourcePrefabs.Length; i++)
            {
                GameObject source = sourcePrefabs[i];
                if (source == null)
                {
                    continue;
                }

                GameObject instance = PrefabUtility.InstantiatePrefab(source) as GameObject;
                if (instance == null)
                {
                    instance = Instantiate(source);
                }

                try
                {
                    instance.name = source.name;
                    instance.transform.position = Vector3.zero;
                    instance.transform.localPosition = Vector3.zero;

                    string assetPath = GetUniqueTemporaryPrefabPath(temporaryPrefabFolder, source.name, paths, count);
                    PrefabUtility.SaveAsPrefabAsset(instance, assetPath);
                    paths[count++] = assetPath;
                }
                finally
                {
                    DestroyImmediate(instance);
                }
            }

            Array.Resize(ref paths, count);
            if (paths.Length == 0)
            {
                throw new InvalidOperationException("No prefabs were available to build into model.bundle.");
            }

            AssetDatabase.Refresh();
            return paths;
        }

        private GameObject[] GetBundlePrefabs()
        {
            if (!IsVariantExport)
            {
                return new[] { prefab };
            }

            GameObject[] prefabs = new GameObject[variantRows.Length];
            int count = 0;
            for (int i = 0; i < variantRows.Length; i++)
            {
                GameObject source = variantRows[i] == null ? null : variantRows[i].prefab;
                if (source == null)
                {
                    continue;
                }

                bool duplicate = false;
                for (int existing = 0; existing < count; existing++)
                {
                    if (prefabs[existing] == source)
                    {
                        duplicate = true;
                        break;
                    }
                }

                if (!duplicate)
                {
                    prefabs[count++] = source;
                }
            }

            Array.Resize(ref prefabs, count);
            return prefabs;
        }

        private static string GetUniqueTemporaryPrefabPath(string folder, string prefabName, string[] existingPaths, int existingCount)
        {
            string baseName = SanitizeFolderName(prefabName);
            if (string.IsNullOrEmpty(baseName))
            {
                baseName = "Prefab";
            }

            string candidate = folder + "/" + baseName + ".prefab";
            int suffix = 2;
            bool duplicate;
            do
            {
                duplicate = false;
                for (int i = 0; i < existingCount; i++)
                {
                    if (string.Equals(existingPaths[i], candidate, StringComparison.OrdinalIgnoreCase))
                    {
                        duplicate = true;
                        candidate = folder + "/" + baseName + "_" + suffix + ".prefab";
                        suffix++;
                        break;
                    }
                }
            }
            while (duplicate);

            return candidate;
        }

        private string[] GetBundleAssetPaths()
        {
            if (!IsVariantExport)
            {
                return new[] { AssetDatabase.GetAssetPath(prefab) };
            }

            string[] paths = new string[variantRows.Length];
            int count = 0;
            for (int i = 0; i < variantRows.Length; i++)
            {
                string path = AssetDatabase.GetAssetPath(variantRows[i].prefab);
                if (string.IsNullOrEmpty(path))
                {
                    continue;
                }

                bool duplicate = false;
                for (int existing = 0; existing < count; existing++)
                {
                    if (string.Equals(paths[existing], path, StringComparison.OrdinalIgnoreCase))
                    {
                        duplicate = true;
                        break;
                    }
                }

                if (!duplicate)
                {
                    paths[count++] = path;
                }
            }

            Array.Resize(ref paths, count);
            return paths;
        }

        private void WriteVariantIcons(string modelFolder)
        {
            if (!IsVariantExport)
            {
                return;
            }

            string iconsFolder = Path.Combine(modelFolder, "icons");
            Directory.CreateDirectory(iconsFolder);
            for (int i = 0; i < variantRows.Length; i++)
            {
                VariantExportRow row = variantRows[i];
                Texture2D icon = row.icon != null ? row.icon : modelIcon;
                if (icon == null)
                {
                    continue;
                }

                string outputPath = Path.Combine(modelFolder, GetVariantIconRelativePath(row).Replace('/', Path.DirectorySeparatorChar));
                WriteIcon(icon, outputPath, ModelIconSize);
            }
        }

        private Texture2D GetFallbackModelIcon()
        {
            if (!IsVariantExport)
            {
                return modelIcon;
            }

            if (variantRows == null)
            {
                return modelIcon;
            }

            for (int i = 0; i < variantRows.Length; i++)
            {
                if (variantRows[i] != null && variantRows[i].icon != null)
                {
                    return variantRows[i].icon;
                }
            }

            return modelIcon;
        }

        private static string GetVariantIconRelativePath(VariantExportRow row)
        {
            return "icons/" + SanitizeFolderName(row.id) + ".png";
        }

        private static string JsonString(string value)
        {
            if (value == null)
            {
                value = "";
            }

            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }

        private static string Vector(Vector3 value)
        {
            return "[" + Float(value.x) + ", " + Float(value.y) + ", " + Float(value.z) + "]";
        }

        private static Vector3 NormalizeEuler(Vector3 value)
        {
            return new Vector3(NormalizeAngle(value.x), NormalizeAngle(value.y), NormalizeAngle(value.z));
        }

        private static float NormalizeAngle(float value)
        {
            value %= 360f;
            if (value < 0f)
            {
                value += 360f;
            }

            return value;
        }

        private static string Float(float value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string DefaultVariantColor(int index)
        {
            string[] colors =
            {
                "#D64545",
                "#3F7EE8",
                "#58A65C",
                "#E0B84A",
                "#8A63D2",
                "#E07A3F",
                "#4BA6A8",
                "#F0F0F0"
            };

            return colors[index % colors.Length];
        }

        private static string GuessVariantColorHex(GameObject sourcePrefab, int fallbackIndex)
        {
            Color namedColor;
            if (TryGuessColorFromName(sourcePrefab == null ? "" : sourcePrefab.name, out namedColor))
            {
                return ColorToHex(namedColor);
            }

            Color materialColor;
            if (TryGuessColorFromMaterials(sourcePrefab, out materialColor))
            {
                return ColorToHex(materialColor);
            }

            return DefaultVariantColor(fallbackIndex);
        }

        private static bool TryGuessColorFromName(string name, out Color color)
        {
            color = Color.white;
            if (string.IsNullOrWhiteSpace(name))
            {
                return false;
            }

            string normalized = name.ToLowerInvariant().Replace('-', '_').Replace(' ', '_');
            string[] tokens = normalized.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < tokens.Length; i++)
            {
                if (TryGetNamedColor(tokens[i], out color))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryGetNamedColor(string token, out Color color)
        {
            switch (token)
            {
                case "red":
                    color = new Color(0.84f, 0.18f, 0.18f);
                    return true;
                case "blue":
                    color = new Color(0.20f, 0.45f, 0.90f);
                    return true;
                case "green":
                    color = new Color(0.25f, 0.65f, 0.30f);
                    return true;
                case "yellow":
                    color = new Color(0.92f, 0.72f, 0.16f);
                    return true;
                case "orange":
                    color = new Color(0.90f, 0.42f, 0.16f);
                    return true;
                case "purple":
                case "violet":
                    color = new Color(0.50f, 0.32f, 0.82f);
                    return true;
                case "pink":
                    color = new Color(0.92f, 0.34f, 0.62f);
                    return true;
                case "brown":
                case "wood":
                case "oak":
                    color = new Color(0.52f, 0.34f, 0.18f);
                    return true;
                case "black":
                    color = new Color(0.04f, 0.04f, 0.04f);
                    return true;
                case "white":
                    color = new Color(0.92f, 0.92f, 0.86f);
                    return true;
                case "gray":
                case "grey":
                case "silver":
                case "metal":
                    color = new Color(0.58f, 0.62f, 0.64f);
                    return true;
                case "cyan":
                case "teal":
                    color = new Color(0.12f, 0.65f, 0.70f);
                    return true;
                default:
                    color = Color.white;
                    return false;
            }
        }

        private static bool TryGuessColorFromMaterials(GameObject sourcePrefab, out Color color)
        {
            color = Color.white;
            if (sourcePrefab == null)
            {
                return false;
            }

            Renderer[] renderers = sourcePrefab.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0)
            {
                return false;
            }

            Color weighted = Color.black;
            float totalWeight = 0f;
            for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
            {
                Renderer renderer = renderers[rendererIndex];
                if (renderer == null)
                {
                    continue;
                }

                Material[] materials = renderer.sharedMaterials;
                if (materials == null || materials.Length == 0)
                {
                    continue;
                }

                float rendererWeight = Mathf.Max(0.001f, renderer.bounds.size.x * renderer.bounds.size.y * renderer.bounds.size.z);
                for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                {
                    Color materialColor;
                    if (!TryGetMaterialColor(materials[materialIndex], out materialColor))
                    {
                        continue;
                    }

                    float weight = rendererWeight / materials.Length;
                    weighted += materialColor * weight;
                    totalWeight += weight;
                }
            }

            if (totalWeight <= 0f)
            {
                return false;
            }

            color = new Color(weighted.r / totalWeight, weighted.g / totalWeight, weighted.b / totalWeight, 1f);
            color.a = 1f;
            return true;
        }

        private static bool TryGetMaterialColor(Material material, out Color color)
        {
            color = Color.white;
            if (material == null)
            {
                return false;
            }

            string[] colorProperties =
            {
                "_BaseColor",
                "_Color",
                "baseColor",
                "_TintColor",
                "_EmissionColor"
            };

            for (int i = 0; i < colorProperties.Length; i++)
            {
                if (!material.HasProperty(colorProperties[i]))
                {
                    continue;
                }

                color = material.GetColor(colorProperties[i]);
                color.a = 1f;
                return true;
            }

            return false;
        }

        private static string ColorToHex(Color color)
        {
            color.r = Mathf.Clamp01(color.r);
            color.g = Mathf.Clamp01(color.g);
            color.b = Mathf.Clamp01(color.b);
            return "#" + ColorUtility.ToHtmlStringRGB(color);
        }

        private static Color ParseEditorColor(string value, Color fallback)
        {
            Color color;
            return ColorUtility.TryParseHtmlString(NormalizeHexColor(value), out color) ? color : fallback;
        }

        private static bool IsValidHexColor(string value)
        {
            Color color;
            return ColorUtility.TryParseHtmlString(NormalizeHexColor(value), out color);
        }

        private static string NormalizeHexColor(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "#FFFFFF";
            }

            value = value.Trim();
            return value.StartsWith("#", StringComparison.Ordinal) ? value : "#" + value;
        }

        private static string SanitizeFolderName(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "Unnamed";
            }

            foreach (char invalid in Path.GetInvalidFileNameChars())
            {
                value = value.Replace(invalid, '_');
            }

            return value.Trim().Replace(' ', '_');
        }

        private static string SanitizeId(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "";
            }

            StringBuilder builder = new StringBuilder();
            foreach (char c in value.Trim().ToLowerInvariant())
            {
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '.' || c == '_')
                {
                    builder.Append(c);
                }
                else if (c == '-' || c == ' ')
                {
                    builder.Append('_');
                }
            }

            return builder.ToString().Trim('.');
        }

        private static string SplitWords(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "";
            }

            return value.Replace('_', ' ').Replace('-', ' ');
        }
    }
}
