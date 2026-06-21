using DFTGames.Localization;
using HarmonyLib;

namespace MegastoreDecorAPI.Patches
{
    [HarmonyPatch]
    internal static class LocalizationPatch
    {
        [HarmonyPatch(typeof(Locale), "GetWord", new[] { typeof(string) })]
        [HarmonyPostfix]
        private static void CustomDecorWords(string key, ref string __result)
        {
            if (key == "megastore_decor_light_on")
            {
                __result = "Turn On";
            }
            else if (key == "megastore_decor_light_off")
            {
                __result = "Turn Off";
            }
            else if (key == "megastore_decor_missing_pack_item")
            {
                __result = "Missing Decor Pack Item";
            }
            else if (key == "megastore_decor_freeplace_enter")
            {
                __result = "Freeplace Mode";
            }
            else if (key == "megastore_decor_freeplace_exit")
            {
                __result = "Exit Freeplace";
            }
            else if (key == "megastore_decor_freeplace_tooltip")
            {
                __result = "Freeplace mode";
            }
            else if (key == "megastore_decor_freeplace_height_up")
            {
                __result = "Height Up";
            }
            else if (key == "megastore_decor_freeplace_height_down")
            {
                __result = "Height Down";
            }
            else if (key == "megastore_decor_freeplace_scale")
            {
                __result = "Scale";
            }
            else if (key == "megastore_decor_freeplace_distance")
            {
                __result = "Distance";
            }
        }
    }
}
