using BaseLib.Abstracts;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using SpireFriends.SpireFriendsCode.Relics;

namespace SpireFriends.SpireFriendsCode.Configuration;

// Native modifier serialization carries this host snapshot in the start-run message,
// saves, reconnects and replays. It is not offered as a custom/daily modifier.
public sealed class SpireFriendsContentSettings : CustomModifierModel
{
    public override ModifierAlignment Alignment => ModifierAlignment.None;
    [SavedProperty] public string DisabledContent { get; set; } = "||";
    protected override string IconPath => "res://SpireFriends/images/relics/friendly_frog.png";
}

internal static class ContentSettings
{
    internal static bool Enabled(AbstractModel model, IRunState? run) => Enabled(model.GetType(), run);
    internal static bool Enabled(Type type, IRunState? run)
    {
        if (type == typeof(StrawberryGoblin)) type = typeof(LootGoblin);
        if (type == typeof(PearOni)) type = typeof(LootOni);
        if (type.Assembly != typeof(SpireFriendsContentSettings).Assembly) return true;
        var snapshot = run?.Modifiers.OfType<SpireFriendsContentSettings>().FirstOrDefault();
        // Pre-existing saves have no snapshot: preserve their original all-on behavior.
        return snapshot == null || (!snapshot.DisabledContent.Contains("|" + type.Name + "|", StringComparison.Ordinal) &&
            !(type == typeof(Cards.BallStimulation) && snapshot.DisabledContent.Contains("|BallancedDiet|", StringComparison.Ordinal)));
    }
    internal static CardModel[] Powers(IRunState? run) => PackageEnhancement.PowerOptions.Where(c => Enabled(c, run)).ToArray();
    internal static bool HasPowers(IRunState? run) => Powers(run).Length != 0;
    internal static List<ModifierModel> WithHostSettings(IEnumerable<ModifierModel> modifiers)
    {
        var result = modifiers.Where(m => m is not SpireFriendsContentSettings).ToList();
        var settings = (SpireFriendsContentSettings)ModelDb.GetById<ModifierModel>(ModelDb.GetId<SpireFriendsContentSettings>()).ToMutable();
        settings.DisabledContent = SpireFriendsConfig.Snapshot();
        result.Add(settings);
        return result;
    }
}

[HarmonyPatch(typeof(StartRunLobby), "BeginRunForAllPlayers")]
internal static class CaptureHostContentSettings
{
    private static void Prefix(ref List<ModifierModel> modifiers) => modifiers = ContentSettings.WithHostSettings(modifiers);
}

// Singleplayer and debug paths can bypass the normal lobby. Multiplayer must never
// substitute a client's local preferences for a missing host snapshot.
[HarmonyPatch(typeof(RunManager), nameof(RunManager.SetUpNewSingleplayer))]
internal static class CaptureSoloContentSettings
{
    private static void Prefix(RunState state)
    {
        if (!state.Modifiers.OfType<SpireFriendsContentSettings>().Any())
            AccessTools.Property(typeof(RunState), nameof(RunState.Modifiers)).SetValue(state, ContentSettings.WithHostSettings(state.Modifiers));
    }
}
