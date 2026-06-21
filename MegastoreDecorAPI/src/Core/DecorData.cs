using System;
using UnityEngine;

namespace MegastoreDecorAPI.Core
{
    /// <summary>
    /// Data required to register a new furniture/decor item.
    /// All items registered here will appear under the "Modded" ProductGroup.
    /// </summary>
    [Serializable]
    public class DecorData
    {
        /// <summary>
        /// Unique identifier for this furniture (e.g., "mymod.plant_1").
        /// </summary>
        public string id;

        /// <summary>
        /// Display name shown in UI.
        /// </summary>
        public string displayName;

        /// <summary>
        /// The prefab containing the 3D model with Furniture component.
        /// </summary>
        public GameObject prefab;

        /// <summary>
        /// Purchase price in soft currency.
        /// </summary>
        public float price;

        /// <summary>
        /// Icon to display in the UI.
        /// </summary>
        public Sprite icon;

        /// <summary>
        /// Which mod registered this (automatically set).
        /// </summary>
        public string modId;

        /// <summary>
        /// Display name for the content pack this decor came from.
        /// </summary>
        internal string packName;

        /// <summary>
        /// Icon for the content pack this decor came from.
        /// </summary>
        internal Sprite packIcon;

        /// <summary>
        /// Category for organization within the Modded group.
        /// </summary>
        public string category;

        /// <summary>
        /// Stable shop-card group id. Variants share the same catalog id.
        /// </summary>
        internal string catalogId;

        /// <summary>
        /// Display name for the grouped shop card.
        /// </summary>
        internal string catalogName;

        /// <summary>
        /// UI swatch color for this variant.
        /// </summary>
        internal Color variantColor = Color.clear;

        /// <summary>
        /// Sort/order position inside the grouped shop card.
        /// </summary>
        internal int variantOrder;

        /// <summary>
        /// Optional: Whether this can be placed on walls.
        /// </summary>
        public bool isWallDecoration;

        /// <summary>
        /// Whether placed floor decor should carve NPC navigation so NPCs walk around it.
        /// </summary>
        public bool npcAvoidance = true;

        /// <summary>
        /// Optional model visual offset applied after loading from a content pack.
        /// </summary>
        public Vector3 visualOffset = Vector3.zero;

        /// <summary>
        /// Optional model rotation offset applied after loading from a content pack.
        /// </summary>
        public Vector3 rotationOffset = Vector3.zero;

        /// <summary>
        /// Uniform scale multiplier applied to the loaded model so wildly different source model sizes are usable in game.
        /// </summary>
        public float displayScale = 1f;

        /// <summary>
        /// The authored manifest scale multiplier. Runtime may bake displayScale into the clean model and reset displayScale.
        /// </summary>
        internal float manifestScaleMultiplier = 1f;

        /// <summary>
        /// Approximate largest visual dimension after displayScale is applied.
        /// </summary>
        public float normalizedMaxDimension = 1f;

        /// <summary>
        /// Path to the content-pack model manifest, when loaded from MegastoreDecorPacks.
        /// </summary>
        internal string manifestPath;

        /// <summary>
        /// Runtime-only offset applied when the API recenters the clean generated model root.
        /// </summary>
        internal Vector3 runtimeOriginOffset = Vector3.zero;

        /// <summary>
        /// Optional initial wall depth offset for wall placement.
        /// </summary>
        public float wallDepthOffset = 0.02f;

        /// <summary>
        /// Optional: Whether this is animated.
        /// </summary>
        public bool isAnimated;

        /// <summary>
        /// Optional: Additional metadata.
        /// </summary>
        public string metadata;

        /// <summary>
        /// What size box this decoration comes in.
        /// </summary>
        public BoxType boxType = BoxType.XL_BOX;

        /// <summary>
        /// Optional placement hitbox size. If zero, the API derives it from renderers.
        /// </summary>
        public Vector3 hitboxSize = Vector3.zero;

        /// <summary>
        /// Optional placement hitbox center. Used with hitboxSize.
        /// </summary>
        public Vector3 hitboxCenter = Vector3.zero;

        /// <summary>
        /// Optional placement hitbox rotation in local Euler angles.
        /// </summary>
        public Vector3 hitboxRotation = Vector3.zero;

        /// <summary>
        /// Optional maximum amount that can be ordered or placed. -1 means unlimited.
        /// </summary>
        public int maxAmountAllowed = -1;

        /// <summary>
        /// Assigned by the API. Use this when talking to game systems that expect ProductType.
        /// </summary>
        public ProductType ProductType { get; internal set; } = ProductType.NONE;

        /// <summary>
        /// Assigned by the API. Use this when talking to game systems that expect FurnitureType.
        /// </summary>
        public FurnitureType FurnitureType { get; internal set; } = FurnitureType.NONE;

        public DecorData()
        {
            // All items go under the Modded group
            productGroup = ProductGroupExtensions.MODDED;
        }

        // Internal use only - set automatically
        public ProductGroup productGroup { get; internal set; }

        public override string ToString()
        {
            return string.Format("DecorData[{0}] ({1})", id, displayName);
        }
    }
}
