using HarmonyLib;
using MegaCrit.Sts2.Core.Models;

namespace SpireFriends.SpireFriendsCode.Patches;

// Old decks, run histories, and saved powers keep working after the rename.
[HarmonyPatch(typeof(ModelId), MethodType.Constructor, [typeof(string), typeof(string)])]
internal static class LegacyModelIds
{
    private static void Prefix(string category, ref string entry)
    {
        if (category == "CARD" && entry == "SPIREFRIENDS-BALLANCED_DIET")
            entry = "SPIREFRIENDS-BALL_STIMULATION";
        else if (category == "CARD" && entry == "SPIREFRIENDS-TIME_WARP")
            entry = "SPIREFRIENDS-TEAM_TIME_WARP";
        else if (category == "POWER" && entry == "SPIREFRIENDS-BALLANCED_DIET_POWER")
            entry = "SPIREFRIENDS-BALL_STIMULATION_POWER";
    }
}

[HarmonyPatch(typeof(BaseLib.Config.ModConfig), "LoadInternal")]
internal static class BallStimulationLegacyConfig
{
    private static void Prefix(BaseLib.Config.ModConfig __instance, string ____path)
    {
        if (__instance is not Configuration.SpireFriendsConfig || !File.Exists(____path)) return;
        var values = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(____path));
        if (values != null && !values.ContainsKey("BallStimulation") &&
            values.TryGetValue("BallancedDiet", out var old) && bool.TryParse(old, out bool enabled))
            Configuration.SpireFriendsConfig.BallStimulation = enabled;
    }
}
