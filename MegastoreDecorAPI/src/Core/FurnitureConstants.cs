using System;

namespace MegastoreDecorAPI.Core
{
    public static class FurnitureConstants
    {
        // Game's furniture range
        public const int FURNITURE_START = 2000;
        public const int FURNITURE_END = 2999;

        // Custom furniture range (within the furniture range)
        // Starting at 2500 to leave room for future game furniture
        public const int CUSTOM_FURNITURE_START = 2500;
        public const int CUSTOM_FURNITURE_END = 2999;
    }
}