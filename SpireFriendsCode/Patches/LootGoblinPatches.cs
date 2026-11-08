using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.TreasureRelicPicking;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using SpireFriends.SpireFriendsCode.Relics;

namespace SpireFriends.SpireFriendsCode.Patches;

public static class LootGoblinRules
{
    // A tagged result still goes through normal acquisition, but must not make
    // a second hand grab/reparent the same physical relic display.
    public sealed class CopyResult : RelicPickingResult { }

    public static bool HasGoblin(Player player) =>
        player.RunState.Players.Count > 1 && player.Relics.OfType<LootGoblin>().Any();

    public static List<RelicPickingResult> Resolve(IReadOnlyList<Player> players,
        IReadOnlyList<RelicModel> relics, IReadOnlyList<TreasureRoomRelicSynchronizer.PlayerVote> votes, Rng rng)
    {
        var results = new List<RelicPickingResult>();
        var unclaimed = new List<RelicModel>();
        var moves = Enum.GetValues<RelicPickingFightMove>();
        for (int index = 0; index < relics.Count; index++)
        {
            var voters = players.Where((p, slot) => votes[slot].index == index).ToList();
            if (voters.Count == 0) { unclaimed.Add(relics[index]); continue; }
            var goblins = voters.Where(HasGoblin).ToList();
            var contestants = voters.Where(p => !HasGoblin(p)).ToList();
            // With no ordinary contestant, one goblin takes the original.
            if (contestants.Count == 0) { contestants.Add(goblins[0]); goblins.RemoveAt(0); }
            results.Add(contestants.Count == 1
                ? new RelicPickingResult { type = RelicPickingResultType.OnlyOnePlayerVoted, relic = relics[index], player = contestants[0] }
                : RelicPickingResult.GenerateRelicFight(contestants, relics[index], () => rng.NextItem(moves)));
            foreach (var goblin in goblins)
                results.Add(new CopyResult { type = RelicPickingResultType.OnlyOnePlayerVoted, relic = relics[index], player = goblin });
        }
        // Winners of a copy are already satisfied and never receive consolation.
        var losers = players.Where((p, slot) => !results.Any(r => r.player == p) &&
            !(votes[slot].voteReceived && !votes[slot].index.HasValue)).ToList();
        unclaimed.StableShuffle(rng);
        for (int i = 0; i < unclaimed.Count; i++)
            results.Add(new RelicPickingResult { relic = unclaimed[i], player = i < losers.Count ? losers[i] : null,
                type = i < losers.Count ? RelicPickingResultType.ConsolationPrize : RelicPickingResultType.Skipped });
        return results;
    }

    public static List<RelicPickingResult>.Enumerator VisualEnumerator(List<RelicPickingResult> results) =>
        results.Where(r => r is not CopyResult).ToList().GetEnumerator();
}

[HarmonyPatch(typeof(TreasureRoomRelicSynchronizer), "AwardRelics")]
internal static class LootGoblinAwardsPatch
{
    private static bool Prefix(TreasureRoomRelicSynchronizer __instance, IPlayerCollection ____playerCollection,
        List<RelicModel> ____currentRelics, List<TreasureRoomRelicSynchronizer.PlayerVote> ____votes, Rng ____rng)
    {
        if (!____playerCollection.Players.Any(LootGoblinRules.HasGoblin)) return true;
        var results = LootGoblinRules.Resolve(____playerCollection.Players, ____currentRelics, ____votes, ____rng);
        var handler = (Action<List<RelicPickingResult>>?)AccessTools.Field(typeof(TreasureRoomRelicSynchronizer), "RelicsAwarded").GetValue(__instance);
        handler?.Invoke(results);
        return false;
    }
}

[HarmonyPatch(typeof(OneOffSynchronizer), "DoTreasureRoomRewards")]
internal static class LootGoblinGoldPatch
{
    private static bool Prefix(OneOffSynchronizer __instance, Player player, ref Task<int> __result)
    {
        if (!LootGoblinRules.HasGoblin(player)) return true;
        __result = GiveChestGold(__instance, player);
        return false;
    }

    private static async Task<int> GiveChestGold(OneOffSynchronizer synchronizer, Player player)
    {
        if (!Hook.ShouldGenerateTreasure(player.RunState, player)) return 0;
        double roll = player.PlayerRng.Rewards.NextInt(42, 53);
        if (AscensionHelper.HasAscension(AscensionLevel.Poverty))
            roll *= AscensionHelper.PovertyAscensionGoldMultiplier;
        int gold = (int)roll * 2;
        await PlayerCmd.GainGold(gold, player);
        // Quest gold is not chest gold; preserve its separate native behavior.
        int questGold = await (Task<int>)AccessTools.Method(typeof(OneOffSynchronizer), "TryHandleSpoilsMap").Invoke(synchronizer, [player])!;
        return gold + questGold;
    }
}

[HarmonyPatch]
internal static class LootGoblinAwardAnimationPatch
{
    private static MethodBase TargetMethod() => AccessTools.Method(
        AccessTools.Method(typeof(NTreasureRoomRelicCollection), "AnimateRelicAwards")
            .GetCustomAttribute<AsyncStateMachineAttribute>()!.StateMachineType, "MoveNext");

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var enumerate = AccessTools.Method(typeof(List<RelicPickingResult>), "GetEnumerator");
        var matches = code.Where(i => i.Calls(enumerate)).ToList();
        if (matches.Count != 2) throw new InvalidOperationException("Loot Goblin: relic animation layout changed.");
        // First enumeration animates, second awards EVERY result through RelicCmd.
        matches[0].opcode = OpCodes.Call;
        matches[0].operand = AccessTools.Method(typeof(LootGoblinRules), nameof(LootGoblinRules.VisualEnumerator));
        return code;
    }
}

[HarmonyPatch(typeof(NTreasureRoomRelicCollection), "RefreshVotes")]
internal static class LootGoblinVoteLabelPatch
{
    private static void Postfix(IRunState ____runState, List<NTreasureRoomRelicHolder> ____holdersInUse, MegaLabel ____fightLabel)
    {
        if (____runState == null) return;
        var sync = RunManager.Instance.TreasureRoomRelicSynchronizer;
        foreach (var holder in ____holdersInUse)
        {
            var goblins = ____runState.Players.Where(p => LootGoblinRules.HasGoblin(p) &&
                sync.GetPlayerVote(p).index == holder.Index).ToList();
            var label = holder.GetNodeOrNull<MegaLabel>("LootGoblinCopyLabel");
            if (goblins.Count == 0) { if (label != null) label.Visible = false; continue; }
            if (label == null)
            {
                label = new MegaLabel { AutoSizeEnabled = true, MinFontSize = 16, MaxFontSize = 22, AutowrapMode = TextServer.AutowrapMode.WordSmart, Name = "LootGoblinCopyLabel", MouseFilter = Control.MouseFilterEnum.Ignore,
                    Position = new Vector2(-180, 140), Size = new Vector2(480, 80),
                    HorizontalAlignment = HorizontalAlignment.Center };
                label.AddThemeFontOverride("font", ____fightLabel.GetThemeFont("font"));
                label.AddThemeFontSizeOverride("font_size", 22);
                label.AddThemeColorOverride("font_color", new Color(0.65f, 1f, 0.65f));
                label.AddThemeColorOverride("font_outline_color", Colors.Black);
                label.AddThemeConstantOverride("outline_size", 5);
                holder.AddChild(label);
            }
            var names = goblins.Select(p => "P" + (____runState.GetPlayerSlotIndex(p) + 1));
            var notice = new LocString("relics", "SPIREFRIENDS-LOOT_GOBLIN.copy_notice");
            notice.Add("Players", string.Join(", ", names));
            label.SetTextAutoSize(notice.GetFormattedText());
            label.Visible = true;
        }
    }
}
