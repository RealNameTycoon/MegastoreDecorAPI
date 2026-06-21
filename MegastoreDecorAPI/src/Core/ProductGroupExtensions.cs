using System;

namespace MegastoreDecorAPI.Core
{
    /// <summary>
    /// Extends the game's ProductGroup enum with custom values for modded content.
    /// All custom furniture will appear under this single group.
    /// </summary>
    public static class ProductGroupExtensions
    {
        // Follows the game's pattern (EQUIPMENTS = 1000)
        // Using 1001 for all modded furniture/decorations
        public const int MODDED_VALUE = 1001;
        public static readonly ProductGroup MODDED = (ProductGroup)MODDED_VALUE;

        // Display name for the UI tab
        public const string MODDED_DISPLAY_NAME = "Modded";

        // Check if a ProductGroup is our modded group
        public static bool IsModdedGroup(ProductGroup group)
        {
            return (int)group == MODDED_VALUE;
        }
    }
}