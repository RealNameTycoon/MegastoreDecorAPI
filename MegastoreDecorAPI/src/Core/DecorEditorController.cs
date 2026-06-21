using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace MegastoreDecorAPI.Core
{
    internal class DecorEditorController : MonoBehaviour
    {
        private static DecorEditorController _instance;

        private readonly string[] _visualOffsetText = new string[3];
        private readonly string[] _rotationText = new string[3];
        private readonly string[] _hitboxCenterText = new string[3];
        private readonly string[] _hitboxSizeText = new string[3];
        private readonly string[] _hitboxRotationText = new string[3];
        private string _visualScaleText = "1";

        private Furniture _furniture;
        private DecorData _decor;
        private Transform _visualRoot;
        private Transform _hitboxRoot;
        private BoxCollider _collider;
        private GameObject _hitboxPreview;
        private GameObject _basePreview;
        private Material _hitboxMaterial;
        private Material _baseMaterial;
        private Rect _windowRect = new Rect(20f, 90f, 430f, 560f);
        private bool _isEditing;
        private bool _showHitbox = true;
        private bool _showBaseGuide = true;
        private bool _showPlacementDebug;
        private bool _confirmOverwrite;
        private bool _restoreGhostOnClose;
        private bool _editHitbox;
        private bool _freecamEnabled;
        private GameObject _freecamObject;
        private Camera _freecamCamera;
        private Camera _mainCamera;
        private bool _mainCameraWasEnabled;
        private string _status = "";
        private Vector3 _runtimeVisualOffset;
        private Vector3 _runtimeRotation;
        private float _runtimeVisualScale = 1f;
        private float _baseManifestScale = 1f;
        private Vector3 _runtimeHitboxCenter;
        private Vector3 _runtimeHitboxSize;
        private Vector3 _runtimeHitboxRotation;

        internal static void SetCurrent(Furniture furniture, DecorData decor)
        {
            if (_instance == null || furniture == null || decor == null)
            {
                return;
            }

            _instance.SetTarget(furniture, decor);
        }

        internal static bool IsEditing
        {
            get { return _instance != null && _instance._isEditing; }
        }

        private void Awake()
        {
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F8))
            {
                ToggleEditor();
            }

            if (_isEditing && (_furniture == null || !_furniture.gameObject.activeInHierarchy))
            {
                CloseEditor();
            }

            if (_isEditing)
            {
                TryLockPlayer(true);
                ApplyLiveValues();
                ModdedFurniture moddedFurniture = _furniture as ModdedFurniture;
                if (moddedFurniture != null)
                {
                    DecorGameBridge.SetGhostLook(moddedFurniture, ghost: false);
                }
                UpdateHitboxPreview();
                UpdateBasePreview();
            }
        }

        private void OnGUI()
        {
            if (!_isEditing)
            {
                return;
            }

            GUI.color = new Color(1f, 1f, 1f, 0.92f);
            _windowRect = GUILayout.Window(810723, _windowRect, DrawWindow, "Megastore Decor Editor");
            GUI.color = Color.white;
        }

        private void SetTarget(Furniture furniture, DecorData decor)
        {
            _furniture = furniture;
            _decor = decor;
            if (_isEditing)
            {
                LoadRuntimeValues();
            }
        }

        private void ToggleEditor()
        {
            if (_isEditing)
            {
                CloseEditor();
                return;
            }

            if (_furniture == null || _decor == null || !_furniture.gameObject.activeInHierarchy)
            {
                _status = "No active modded furniture is being placed.";
                return;
            }

            OpenEditor();
        }

        private void OpenEditor()
        {
            _isEditing = true;
            _status = "";
            _restoreGhostOnClose = IsTargetBeingPlaced();
            ModdedFurniture moddedFurniture = _furniture as ModdedFurniture;
            if (moddedFurniture != null)
            {
                DecorGameBridge.SetGhostLook(moddedFurniture, ghost: false);
            }
            LoadRuntimeValues();
            TryLockPlayer(true);
        }

        private void CloseEditor()
        {
            _isEditing = false;
            SetFreecam(false);
            TryLockPlayer(false);
            ModdedFurniture moddedFurniture = _furniture as ModdedFurniture;
            if (moddedFurniture != null)
            {
                DecorGameBridge.SetGhostLook(moddedFurniture, ghost: _restoreGhostOnClose && IsTargetBeingPlaced());
            }
            _restoreGhostOnClose = false;
            DestroyHitboxPreview();
            DestroyBasePreview();
        }

        private bool IsTargetBeingPlaced()
        {
            if (_furniture == null || _furniture.Moveable == null)
            {
                return false;
            }

            try
            {
                PlacementManager placementManager = SingletonBehaviour<PlacementManager>.Instance;
                return ReferenceEquals(ReflectionUtils.GetField(placementManager, "objectToMove"), _furniture.Moveable);
            }
            catch
            {
                return false;
            }
        }

        private void LoadRuntimeValues()
        {
            if (_furniture == null || _decor == null)
            {
                return;
            }

            _visualRoot = DecorGameBridge.EnsureVisualRoot(_furniture.gameObject);
            _hitboxRoot = DecorGameBridge.EnsureHitboxRoot(_furniture.gameObject);
            _collider = DecorGameBridge.GetHitboxCollider(_furniture.gameObject);

            _runtimeVisualOffset = _visualRoot != null ? _visualRoot.localPosition : Vector3.zero;
            _runtimeRotation = _visualRoot != null ? _visualRoot.localEulerAngles : _decor.rotationOffset;
            _runtimeVisualScale = _visualRoot != null ? Mathf.Max(0.001f, _visualRoot.localScale.x) : 1f;
            _baseManifestScale = Mathf.Max(0.001f, _decor.manifestScaleMultiplier);
            _runtimeHitboxCenter = _hitboxRoot != null ? _hitboxRoot.localPosition : _decor.hitboxCenter;
            _runtimeHitboxSize = _collider != null ? _collider.size : _decor.hitboxSize;
            _runtimeHitboxRotation = _hitboxRoot != null ? _hitboxRoot.localEulerAngles : _decor.hitboxRotation;

            SyncText(_visualOffsetText, _runtimeVisualOffset);
            SyncText(_rotationText, _runtimeRotation);
            _visualScaleText = Format(_runtimeVisualScale);
            SyncText(_hitboxCenterText, _runtimeHitboxCenter);
            SyncText(_hitboxSizeText, _runtimeHitboxSize);
            SyncText(_hitboxRotationText, _runtimeHitboxRotation);
            UpdateHitboxPreview();
            UpdateBasePreview();
        }

        private void DrawWindow(int windowId)
        {
            GUILayout.Label("Editing: " + (_decor != null ? _decor.displayName : "none"));
            GUILayout.Label("F8 closes the editor. Values update live.");
            if (_decor != null && !string.IsNullOrEmpty(_decor.manifestPath))
            {
                GUILayout.Label("Manifest: " + Path.GetFileName(Path.GetDirectoryName(_decor.manifestPath)) + "/manifest.json");
            }
            _showPlacementDebug = GUILayout.Toggle(_showPlacementDebug, "Show Placement Debug");
            if (_showPlacementDebug)
            {
                GUILayout.Label(GetPlacementDebugText());
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(!_editHitbox, "Visual", "Button"))
            {
                _editHitbox = false;
            }
            if (GUILayout.Toggle(_editHitbox, "Hitbox", "Button"))
            {
                _editHitbox = true;
            }
            GUILayout.EndHorizontal();

            _showHitbox = GUILayout.Toggle(_showHitbox, "Show Hitbox");
            _showBaseGuide = GUILayout.Toggle(_showBaseGuide, "Show Floor Base Guide");
            bool freecam = GUILayout.Toggle(_freecamEnabled, "Freecam");
            if (freecam != _freecamEnabled)
            {
                SetFreecam(freecam);
            }

            GUILayout.Space(8f);
            if (_editHitbox)
            {
                if (GUILayout.Button("Reset Hitbox To Model Bounds"))
                {
                    ResetHitboxToModelBounds();
                }
                GUILayout.Label("Hitbox Center");
                DrawVectorEditor(ref _runtimeHitboxCenter, _hitboxCenterText, 0.01f);
                GUILayout.Label("Hitbox Size");
                DrawVectorEditor(ref _runtimeHitboxSize, _hitboxSizeText, 0.01f, minimum: 0.001f);
                GUILayout.Label("Hitbox Rotation");
                DrawVectorEditor(ref _runtimeHitboxRotation, _hitboxRotationText, 1f, wrapDegrees: true);
            }
            else
            {
                GUILayout.Label("Visual Offset");
                DrawVectorEditor(ref _runtimeVisualOffset, _visualOffsetText, 0.01f);
                if (GUILayout.Button("Set Visual Bottom To Floor"))
                {
                    SetVisualBottomToFloor();
                }
                GUILayout.Label("Visual Rotation");
                DrawVectorEditor(ref _runtimeRotation, _rotationText, 1f, wrapDegrees: true);
                GUILayout.Label("Actual rotation: " + Vector(_runtimeRotation));
                GUILayout.Label("Visual Scale");
                DrawFloatEditor(ref _runtimeVisualScale, ref _visualScaleText, 0.01f, 0.001f);
            }

            GUILayout.Space(10f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Reset View"))
            {
                LoadRuntimeValues();
                _status = "Reloaded current runtime values.";
            }
            if (GUILayout.Button(_confirmOverwrite ? "Confirm Overwrite" : "Overwrite Manifest"))
            {
                if (_confirmOverwrite)
                {
                    SaveManifest();
                    _confirmOverwrite = false;
                }
                else
                {
                    _confirmOverwrite = true;
                    _status = "Click Confirm Overwrite to save changes to the model manifest.";
                }
            }
            if (GUILayout.Button("Exit"))
            {
                CloseEditor();
            }
            GUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_status))
            {
                GUILayout.Space(6f);
                GUILayout.Label(_status);
            }

            GUI.DragWindow(new Rect(0f, 0f, 10000f, 24f));
        }

        private void DrawVectorEditor(ref Vector3 value, string[] text, float step, bool wrapDegrees = false, float minimum = float.NegativeInfinity)
        {
            DrawAxis("X", 0, ref value, text, step, wrapDegrees, minimum);
            DrawAxis("Y", 1, ref value, text, step, wrapDegrees, minimum);
            DrawAxis("Z", 2, ref value, text, step, wrapDegrees, minimum);
        }

        private void DrawFloatEditor(ref float value, ref string text, float step, float minimum)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("S", GUILayout.Width(18f));
            if (GUILayout.Button("-", GUILayout.Width(28f)))
            {
                value = Mathf.Max(minimum, value - step);
                text = Format(value);
            }

            string newText = GUILayout.TextField(text, GUILayout.Width(110f));
            if (newText != text)
            {
                text = newText;
                float parsed;
                if (float.TryParse(newText, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                {
                    value = Mathf.Max(minimum, parsed);
                }
            }

            if (GUILayout.Button("+", GUILayout.Width(28f)))
            {
                value = Mathf.Max(minimum, value + step);
                text = Format(value);
            }
            GUILayout.EndHorizontal();
        }

        private void DrawAxis(string label, int axis, ref Vector3 value, string[] text, float step, bool wrapDegrees, float minimum)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(18f));
            if (GUILayout.Button("-", GUILayout.Width(28f)))
            {
                SetAxis(ref value, axis, GetAxis(value, axis) - step, wrapDegrees, minimum);
                text[axis] = Format(GetAxis(value, axis));
            }

            string newText = GUILayout.TextField(text[axis], GUILayout.Width(110f));
            if (newText != text[axis])
            {
                text[axis] = newText;
                float parsed;
                if (float.TryParse(newText, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                {
                    SetAxis(ref value, axis, parsed, wrapDegrees, minimum);
                }
            }

            if (GUILayout.Button("+", GUILayout.Width(28f)))
            {
                SetAxis(ref value, axis, GetAxis(value, axis) + step, wrapDegrees, minimum);
                text[axis] = Format(GetAxis(value, axis));
            }
            GUILayout.EndHorizontal();
        }

        private void ApplyLiveValues()
        {
            if (_furniture == null || _decor == null)
            {
                return;
            }

            if (_visualRoot == null)
            {
                _visualRoot = DecorGameBridge.EnsureVisualRoot(_furniture.gameObject);
            }
            if (_visualRoot != null)
            {
                _visualRoot.localPosition = _runtimeVisualOffset;
                _visualRoot.localEulerAngles = _runtimeRotation;
                _runtimeVisualScale = Mathf.Max(0.001f, _runtimeVisualScale);
                _visualRoot.localScale = Vector3.one * _runtimeVisualScale;
            }

            if (_collider == null)
            {
                _collider = DecorGameBridge.GetHitboxCollider(_furniture.gameObject);
            }
            if (_hitboxRoot == null)
            {
                _hitboxRoot = DecorGameBridge.EnsureHitboxRoot(_furniture.gameObject);
            }
            if (_collider != null && _hitboxRoot != null)
            {
                _runtimeHitboxSize = Vector3.Max(_runtimeHitboxSize, Vector3.one * 0.001f);
                _hitboxRoot.localPosition = _runtimeHitboxCenter;
                _hitboxRoot.localEulerAngles = _runtimeHitboxRotation;
                _collider.center = Vector3.zero;
                _collider.size = _runtimeHitboxSize;
                _collider.isTrigger = true;
            }

            _decor.hitboxCenter = _runtimeHitboxCenter;
            _decor.hitboxSize = _runtimeHitboxSize;
            _decor.hitboxRotation = _runtimeHitboxRotation;
        }

        private string GetPlacementDebugText()
        {
            if (_furniture == null || _furniture.Moveable == null)
            {
                return "Placement: no active moveable";
            }

            Moveable moveable = _furniture.Moveable;
            object inValidLayer = ReflectionUtils.GetField(moveable, "isInValidLayer");
            IList collisions = ReflectionUtils.GetField(moveable, "collidingEntities") as IList;
            int collisionCount = collisions == null ? -1 : collisions.Count;
            float radius = DecorGameBridge.GetSuggestedPlacementRadius(_decor, _furniture.gameObject);
            return string.Format(
                CultureInfo.InvariantCulture,
                "Placement: valid={0}, stationary={1}, floorLayer={2}, collisions={3}, radius={4:0.##}",
                moveable.IsValid,
                moveable.IsStationary,
                inValidLayer,
                collisionCount,
                radius);
        }

        private void ResetHitboxToModelBounds()
        {
            if (_furniture == null)
            {
                return;
            }

            if (_visualRoot == null)
            {
                _visualRoot = DecorGameBridge.EnsureVisualRoot(_furniture.gameObject);
            }

            if (_visualRoot == null)
            {
                _status = "Could not reset hitbox: visual root was not found.";
                return;
            }

            MeshFilter[] meshFilters = _visualRoot.GetComponentsInChildren<MeshFilter>(true);
            bool hasBounds = false;
            Bounds hitboxLocalBounds = new Bounds(Vector3.zero, Vector3.zero);
            Quaternion hitboxRotation = Quaternion.Euler(_visualRoot.localEulerAngles);
            Quaternion inverseHitboxRotation = Quaternion.Inverse(hitboxRotation);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter meshFilter = meshFilters[i];
                if (meshFilter == null || meshFilter.sharedMesh == null)
                {
                    continue;
                }

                Matrix4x4 matrix = _furniture.transform.worldToLocalMatrix * meshFilter.transform.localToWorldMatrix;
                Bounds meshBounds = meshFilter.sharedMesh.bounds;
                EncapsulateRotatedBounds(ref hitboxLocalBounds, ref hasBounds, matrix, meshBounds, inverseHitboxRotation);
            }

            if (!hasBounds)
            {
                Renderer[] renderers = _visualRoot.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Bounds rendererBounds = renderers[i].bounds;
                    Matrix4x4 matrix = _furniture.transform.worldToLocalMatrix;
                    EncapsulateRotatedBounds(ref hitboxLocalBounds, ref hasBounds, matrix, rendererBounds, inverseHitboxRotation);
                }
            }

            if (!hasBounds)
            {
                _status = "Could not reset hitbox: no mesh or renderer bounds found.";
                return;
            }

            _runtimeHitboxCenter = hitboxRotation * hitboxLocalBounds.center;
            _runtimeHitboxSize = Vector3.Max(hitboxLocalBounds.size, Vector3.one * 0.001f);
            _runtimeHitboxRotation = _visualRoot.localEulerAngles;

            SyncText(_hitboxCenterText, _runtimeHitboxCenter);
            SyncText(_hitboxSizeText, _runtimeHitboxSize);
            SyncText(_hitboxRotationText, _runtimeHitboxRotation);
            _status = "Hitbox reset to model bounds.";
        }

        private void SetVisualBottomToFloor()
        {
            if (_furniture == null || _visualRoot == null)
            {
                _status = "Could not align visual bottom: no active visual root.";
                return;
            }

            Vector3 min;
            Vector3 max;
            GetVisualWorldFootprint(out min, out max);
            if (float.IsInfinity(min.y))
            {
                _status = "Could not align visual bottom: no visual bounds found.";
                return;
            }

            float localBottom = _furniture.transform.InverseTransformPoint(new Vector3(_furniture.transform.position.x, min.y, _furniture.transform.position.z)).y;
            _runtimeVisualOffset.y -= localBottom;
            SyncText(_visualOffsetText, _runtimeVisualOffset);
            _status = "Visual bottom aligned to the floor plane.";
        }

        private static void EncapsulateRotatedBounds(ref Bounds bounds, ref bool hasBounds, Matrix4x4 matrix, Bounds sourceBounds, Quaternion inverseRotation)
        {
            Vector3 center = sourceBounds.center;
            Vector3 extents = sourceBounds.extents;
            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 corner = center + Vector3.Scale(extents, new Vector3(x, y, z));
                        Vector3 transformed = inverseRotation * matrix.MultiplyPoint3x4(corner);
                        if (!hasBounds)
                        {
                            bounds = new Bounds(transformed, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            bounds.Encapsulate(transformed);
                        }
                    }
                }
            }
        }

        private void SaveManifest()
        {
            if (_decor == null || string.IsNullOrEmpty(_decor.manifestPath))
            {
                _status = "Cannot save: this decoration has no manifest path.";
                return;
            }

            try
            {
                float runtimeVisualScale = Mathf.Max(0.001f, _runtimeVisualScale);
                float scale = Mathf.Max(0.001f, _baseManifestScale * runtimeVisualScale);
                Vector3 authoredVisualOffset = _runtimeVisualOffset / scale;
                Vector3 authoredHitboxCenter = (_runtimeHitboxCenter - _decor.runtimeOriginOffset) / scale;
                Vector3 authoredHitboxSize = _runtimeHitboxSize / scale;

                string json = BuildManifestJson(authoredVisualOffset, authoredHitboxCenter, authoredHitboxSize, _runtimeHitboxRotation, scale);
                File.WriteAllText(_decor.manifestPath, json, Encoding.UTF8);

                _decor.visualOffset = authoredVisualOffset;
                _decor.rotationOffset = _runtimeRotation;
                _decor.hitboxCenter = _runtimeHitboxCenter;
                _decor.hitboxSize = _runtimeHitboxSize;
                _decor.hitboxRotation = _runtimeHitboxRotation;
                _decor.manifestScaleMultiplier = scale;
                _decor.displayScale = 1f;
                ApplySharedManifestValuesToVariants(authoredVisualOffset, _runtimeHitboxCenter, _runtimeHitboxSize, _runtimeHitboxRotation, scale);
                _baseManifestScale = scale;
                _runtimeVisualScale = 1f;
                _visualScaleText = Format(_runtimeVisualScale);
                ScaleRuntimeVisuals(runtimeVisualScale);
                _status = "Manifest overwritten: " + _decor.manifestPath;
                MegastoreDecorAPI.Log.LogInfo("Decor editor overwrote manifest: " + _decor.manifestPath);
            }
            catch (Exception e)
            {
                _status = "Save failed: " + e.Message;
                MegastoreDecorAPI.Log.LogWarning("Decor editor save failed: " + e);
            }
        }

        private string BuildManifestJson(Vector3 authoredVisualOffset, Vector3 authoredHitboxCenter, Vector3 authoredHitboxSize, Vector3 authoredHitboxRotation, float manifestScale)
        {
            StringBuilder json = new StringBuilder();
            string existingJson = File.Exists(_decor.manifestPath) ? File.ReadAllText(_decor.manifestPath) : "";
            string variantsJson = ExtractRawJsonArray(existingJson, "variants");
            string baseId = !string.IsNullOrEmpty(_decor.catalogId) ? _decor.catalogId : _decor.id;
            string baseName = !string.IsNullOrEmpty(_decor.catalogName) ? _decor.catalogName : _decor.displayName;

            json.AppendLine("{");
            json.AppendLine("  \"id\": " + JsonString(baseId) + ",");
            json.AppendLine("  \"name\": " + JsonString(baseName) + ",");
            json.AppendLine("  \"price\": " + Format(_decor.price) + ",");
            json.AppendLine("  \"placement\": " + JsonString(_decor.isWallDecoration ? "wall" : "floor") + ",");
            json.AppendLine("  \"npcAvoidance\": " + (_decor.npcAvoidance ? "true" : "false") + ",");
            json.AppendLine("  \"boxType\": " + JsonString(_decor.boxType.ToString()) + ",");
            if (!string.IsNullOrEmpty(variantsJson))
            {
                AppendIndentedRawArray(json, "variants", variantsJson, trailingComma: true);
            }
            json.AppendLine("  \"hitbox\": {");
            json.AppendLine("    \"center\": " + Vector(authoredHitboxCenter) + ",");
            json.AppendLine("    \"size\": " + Vector(authoredHitboxSize) + ",");
            json.AppendLine("    \"rotation\": " + Vector(authoredHitboxRotation));
            json.AppendLine("  },");
            json.AppendLine("  \"scale\": {");
            json.AppendLine("    \"targetMaxDimension\": " + Format(_decor.normalizedMaxDimension) + ",");
            json.AppendLine("    \"multiplier\": " + Format(manifestScale));
            json.AppendLine("  },");
            json.AppendLine("  \"visualOffset\": " + Vector(authoredVisualOffset) + ",");
            json.AppendLine("  \"rotationOffset\": " + Vector(_runtimeRotation) + ",");
            json.AppendLine("  \"wall\": {");
            json.AppendLine("    \"depthOffset\": " + Format(_decor.wallDepthOffset));
            json.AppendLine("  }");
            json.AppendLine("}");
            return json.ToString();
        }

        private void ApplySharedManifestValuesToVariants(Vector3 authoredVisualOffset, Vector3 runtimeHitboxCenter, Vector3 runtimeHitboxSize, Vector3 authoredHitboxRotation, float manifestScale)
        {
            string catalogId = !string.IsNullOrEmpty(_decor.catalogId) ? _decor.catalogId : _decor.id;
            foreach (DecorData variant in DecorRegistry.GetVariants(catalogId, _decor.modId))
            {
                if (variant == null)
                {
                    continue;
                }

                variant.visualOffset = authoredVisualOffset;
                variant.rotationOffset = _runtimeRotation;
                float previousScale = variant == _decor ? Mathf.Max(0.001f, _baseManifestScale) : Mathf.Max(0.001f, variant.manifestScaleMultiplier);
                float scaleDelta = Mathf.Max(0.001f, manifestScale / previousScale);
                variant.hitboxCenter = runtimeHitboxCenter;
                variant.hitboxSize = runtimeHitboxSize;
                variant.hitboxRotation = authoredHitboxRotation;
                variant.manifestScaleMultiplier = manifestScale;
                variant.displayScale = 1f;
                DecorGameBridge.RefreshInactivePooledFurniture(variant, scaleDelta);
            }
        }

        private static string ExtractRawJsonArray(string json, string key)
        {
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }

            Match keyMatch = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\\[", RegexOptions.Singleline);
            if (!keyMatch.Success)
            {
                return null;
            }

            int start = keyMatch.Index + keyMatch.Length - 1;
            int depth = 0;
            bool inString = false;
            bool escaped = false;
            for (int i = start; i < json.Length; i++)
            {
                char c = json[i];
                if (inString)
                {
                    if (escaped)
                    {
                        escaped = false;
                    }
                    else if (c == '\\')
                    {
                        escaped = true;
                    }
                    else if (c == '"')
                    {
                        inString = false;
                    }
                    continue;
                }

                if (c == '"')
                {
                    inString = true;
                    continue;
                }

                if (c == '[')
                {
                    depth++;
                }
                else if (c == ']')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return json.Substring(start, i - start + 1);
                    }
                }
            }

            return null;
        }

        private static void AppendIndentedRawArray(StringBuilder json, string key, string rawArray, bool trailingComma)
        {
            json.AppendLine("  \"" + key + "\": " + rawArray.Trim().Replace("\r\n", "\n").Replace("\n", "\n  ") + (trailingComma ? "," : ""));
        }

        private void ScaleRuntimeVisuals(float scale)
        {
            if (_visualRoot == null || Mathf.Approximately(scale, 1f))
            {
                return;
            }

            for (int i = 0; i < _visualRoot.childCount; i++)
            {
                Transform child = _visualRoot.GetChild(i);
                child.localPosition *= scale;
                child.localScale *= scale;
            }

            _visualRoot.localScale = Vector3.one;
        }

        private void UpdateHitboxPreview()
        {
            if (!_showHitbox || !_isEditing || _furniture == null)
            {
                DestroyHitboxPreview();
                return;
            }

            if (_hitboxPreview == null)
            {
                _hitboxPreview = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _hitboxPreview.name = "MegastoreDecorAPI_HitboxPreview";
                Collider previewCollider = _hitboxPreview.GetComponent<Collider>();
                if (previewCollider != null)
                {
                    Destroy(previewCollider);
                }

                Renderer renderer = _hitboxPreview.GetComponent<Renderer>();
                renderer.sharedMaterial = GetHitboxMaterial();
            }

            _hitboxPreview.transform.SetParent(_furniture.transform, false);
            _hitboxPreview.transform.localPosition = _runtimeHitboxCenter;
            _hitboxPreview.transform.localEulerAngles = _runtimeHitboxRotation;
            _hitboxPreview.transform.localScale = _runtimeHitboxSize;
            _hitboxPreview.SetActive(true);
        }

        private void UpdateBasePreview()
        {
            if (!_showBaseGuide || !_isEditing || _furniture == null)
            {
                DestroyBasePreview();
                return;
            }

            if (_basePreview == null)
            {
                _basePreview = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _basePreview.name = "MegastoreDecorAPI_BasePreview";
                Collider previewCollider = _basePreview.GetComponent<Collider>();
                if (previewCollider != null)
                {
                    Destroy(previewCollider);
                }

                Renderer renderer = _basePreview.GetComponent<Renderer>();
                renderer.sharedMaterial = GetBaseMaterial();
            }

            Vector3 min;
            Vector3 max;
            GetVisualWorldFootprint(out min, out max);
            _basePreview.transform.SetParent(null, true);
            _basePreview.transform.position = new Vector3((min.x + max.x) * 0.5f, min.y + 0.002f, (min.z + max.z) * 0.5f);
            _basePreview.transform.rotation = Quaternion.identity;
            _basePreview.transform.localScale = new Vector3(Mathf.Max(0.001f, max.x - min.x), 0.004f, Mathf.Max(0.001f, max.z - min.z));
            _basePreview.SetActive(true);
        }

        private void GetVisualWorldFootprint(out Vector3 min, out Vector3 max)
        {
            min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);

            if (_visualRoot != null)
            {
                Renderer[] renderers = _visualRoot.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer renderer = renderers[i];
                    if (renderer == null || !renderer.enabled)
                    {
                        continue;
                    }

                    Bounds bounds = renderer.bounds;
                    min = Vector3.Min(min, bounds.min);
                    max = Vector3.Max(max, bounds.max);
                }
            }

            if (float.IsInfinity(min.x) || float.IsInfinity(max.x))
            {
                GetHitboxWorldFootprint(out min, out max);
            }
        }

        private void GetHitboxWorldFootprint(out Vector3 min, out Vector3 max)
        {
            min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            Quaternion rotation = Quaternion.Euler(_runtimeHitboxRotation);
            Vector3 extents = _runtimeHitboxSize * 0.5f;
            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 local = _runtimeHitboxCenter + rotation * Vector3.Scale(extents, new Vector3(x, y, z));
                        Vector3 world = _furniture.transform.TransformPoint(local);
                        min = Vector3.Min(min, world);
                        max = Vector3.Max(max, world);
                    }
                }
            }

            if (float.IsInfinity(min.x) || float.IsInfinity(max.x))
            {
                Vector3 position = _furniture.transform.position;
                min = position - Vector3.one * 0.5f;
                max = position + Vector3.one * 0.5f;
            }
        }

        private Material GetHitboxMaterial()
        {
            if (_hitboxMaterial != null)
            {
                return _hitboxMaterial;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            _hitboxMaterial = new Material(shader);
            _hitboxMaterial.name = "MegastoreDecorAPI_HitboxPreview";
            Color color = new Color(0.1f, 0.9f, 1f, 0.22f);
            if (_hitboxMaterial.HasProperty("_BaseColor"))
            {
                _hitboxMaterial.SetColor("_BaseColor", color);
            }
            if (_hitboxMaterial.HasProperty("_Color"))
            {
                _hitboxMaterial.SetColor("_Color", color);
            }
            _hitboxMaterial.renderQueue = 3000;
            DontDestroyOnLoad(_hitboxMaterial);
            return _hitboxMaterial;
        }

        private Material GetBaseMaterial()
        {
            if (_baseMaterial != null)
            {
                return _baseMaterial;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            _baseMaterial = new Material(shader);
            _baseMaterial.name = "MegastoreDecorAPI_BasePreview";
            Color color = new Color(1f, 0.85f, 0.1f, 0.35f);
            if (_baseMaterial.HasProperty("_BaseColor"))
            {
                _baseMaterial.SetColor("_BaseColor", color);
            }
            if (_baseMaterial.HasProperty("_Color"))
            {
                _baseMaterial.SetColor("_Color", color);
            }
            _baseMaterial.renderQueue = 3000;
            DontDestroyOnLoad(_baseMaterial);
            return _baseMaterial;
        }

        private void DestroyHitboxPreview()
        {
            if (_hitboxPreview != null)
            {
                Destroy(_hitboxPreview);
                _hitboxPreview = null;
            }
        }

        private void DestroyBasePreview()
        {
            if (_basePreview != null)
            {
                Destroy(_basePreview);
                _basePreview = null;
            }
        }

        private void TryLockPlayer(bool locked)
        {
            try
            {
                SingletonBehaviour<PlayerMove>.Instance.MovementLocked = locked;
                SingletonBehaviour<PlayerLook>.Instance.LockCursor(!locked);
            }
            catch
            {
            }
        }

        private void SetFreecam(bool enabled)
        {
            if (enabled == _freecamEnabled)
            {
                return;
            }

            _freecamEnabled = enabled;

            if (enabled)
            {
                EnableFreecam();
            }
            else
            {
                DisableFreecam();
            }
        }

        private void EnableFreecam()
        {
            try
            {
                _mainCamera = SingletonBehaviour<PlayerLook>.Instance.MainCamera;
                if (_mainCamera == null)
                {
                    _status = "Freecam failed: main camera not found.";
                    _freecamEnabled = false;
                    return;
                }

                _mainCameraWasEnabled = _mainCamera.enabled;
                _freecamObject = new GameObject("MegastoreDecorAPI_Freecam");
                _freecamObject.transform.position = _mainCamera.transform.position;
                _freecamObject.transform.rotation = _mainCamera.transform.rotation;

                _freecamCamera = _freecamObject.AddComponent<Camera>();
                _freecamCamera.CopyFrom(_mainCamera);
                _freecamCamera.depth = _mainCamera.depth + 10f;

                FreeCamera freeCamera = _freecamObject.AddComponent<FreeCamera>();
                freeCamera.movementSpeed = 4f;
                freeCamera.fastMovementSpeed = 18f;
                freeCamera.freeLookSensitivity = 2f;

                _mainCamera.enabled = false;
                _freecamCamera.enabled = true;
                _status = "Freecam enabled. WASD/QE moves, right mouse looks.";
            }
            catch (Exception e)
            {
                _status = "Freecam failed: " + e.Message;
                _freecamEnabled = false;
                DisableFreecam();
            }
        }

        private void DisableFreecam()
        {
            if (_mainCamera != null)
            {
                _mainCamera.enabled = _mainCameraWasEnabled;
            }

            if (_freecamObject != null)
            {
                Destroy(_freecamObject);
                _freecamObject = null;
                _freecamCamera = null;
            }

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            if (_isEditing)
            {
                TryLockPlayer(true);
            }
        }

        private static float GetAxis(Vector3 value, int axis)
        {
            if (axis == 0) return value.x;
            if (axis == 1) return value.y;
            return value.z;
        }

        private static void SetAxis(ref Vector3 value, int axis, float axisValue, bool wrapDegrees, float minimum)
        {
            if (wrapDegrees)
            {
                axisValue %= 360f;
                if (axisValue < 0f)
                {
                    axisValue += 360f;
                }
            }

            axisValue = Mathf.Max(minimum, axisValue);

            if (axis == 0) value.x = axisValue;
            else if (axis == 1) value.y = axisValue;
            else value.z = axisValue;
        }

        private static void SyncText(string[] text, Vector3 value)
        {
            text[0] = Format(value.x);
            text[1] = Format(value.y);
            text[2] = Format(value.z);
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
            return "[" + Format(value.x) + ", " + Format(value.y) + ", " + Format(value.z) + "]";
        }

        private static string Format(float value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}
