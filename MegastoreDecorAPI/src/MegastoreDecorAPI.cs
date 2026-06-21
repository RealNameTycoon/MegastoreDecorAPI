using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using MegastoreDecorAPI.Core;

namespace MegastoreDecorAPI
{
    [BepInPlugin("com.megastoredecor.api", "Megastore Decor API", "1.0.0")]
    public class MegastoreDecorAPI : BaseUnityPlugin
    {
        internal const string PluginVersion = "1.0.0";
        internal static ManualLogSource Log;
        internal static readonly bool DebugLogging = false;

        internal static void LogDebug(string message)
        {
            if (DebugLogging)
            {
                Log.LogInfo(message);
            }
        }

        private void Awake()
        {
            Log = Logger;
            Log.LogInfo("Loading Megastore Decor API...");

            try
            {
                DecorRegistry.Initialize();
                DecorPackLoader.LoadAll();
                gameObject.AddComponent<DecorEditorController>();

                var harmony = new Harmony("com.megastoredecor.api");
                harmony.PatchAll();

                Log.LogInfo(string.Format("Megastore Decor API loaded. Registered {0} decoration(s).", DecorRegistry.Count));
            }
            catch (System.Exception e)
            {
                Log.LogError(string.Format("Failed to load Megastore Decor API: {0}", e.Message));
                Log.LogError(e.StackTrace);
            }
        }
    }
}
