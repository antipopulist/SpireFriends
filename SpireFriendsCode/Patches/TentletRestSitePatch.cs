using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using SpireFriends.SpireFriendsCode.Relics;

namespace SpireFriends.SpireFriendsCode.Patches;

// Preserve unused free campfire actions when the normal action is spent.
// Patch only the successful-choice cleanup, before completion is signaled, so
// the local UI and every multiplayer peer see the same remaining options.
[HarmonyPatch]
internal static class TentletRestSitePatch
{
    private static readonly MethodInfo OwnerGetter = AccessTools.PropertyGetter(typeof(RestSiteOption), "Owner");

    private static MethodBase TargetMethod()
    {
        var choose = AccessTools.Method(typeof(RestSiteSynchronizer), "ChooseOption");
        var stateMachine = choose.GetCustomAttribute<AsyncStateMachineAttribute>()!.StateMachineType;
        return AccessTools.Method(stateMachine, "MoveNext");
    }

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var clear = AccessTools.Method(typeof(List<RestSiteOption>), nameof(List<RestSiteOption>.Clear));
        var replacement = AccessTools.Method(typeof(TentletRestSitePatch), nameof(ClearOrKeepMend));
        int replacements = 0;
        foreach (var instruction in code)
        {
            if (!instruction.Calls(clear)) continue;
            instruction.opcode = OpCodes.Call;
            instruction.operand = replacement;
            replacements++;
        }
        if (replacements != 1)
            throw new InvalidOperationException($"Tentlet expected one campfire cleanup call, found {replacements}.");
        return code;
    }

    private static void ClearOrKeepMend(List<RestSiteOption> options)
    {
        var keep = new List<RestSiteOption>();
        foreach (var option in options)
        {
            var player = (Player)OwnerGetter.Invoke(option, null)!;
            if (player.RunState.Players.Count < 2) continue;
            var choices = player.RunState.CurrentMapPointHistoryEntry?.GetEntry(player.NetId).RestSiteChoices;
            if (choices is not { Count: > 0 }) continue;
            if (option.OptionId == "MEND" && player.Relics.OfType<Tentlet>().Any() && !choices.Contains("MEND"))
                keep.Add(option);
            if (option is SpireFriends.SpireFriendsCode.RestSite.FaxRestSiteOption &&
                player.Relics.OfType<FaxMachine>().Any(r => !r.FreeFaxUsed) &&
                !choices.Contains(option.OptionId))
                keep.Add(option);
        }
        // Additional charged actions follow the same once-per-campfire rule.
        foreach (var option in options)
        {
            var player = (Player)OwnerGetter.Invoke(option, null)!;
            if (player.RunState.Players.Count < 2) continue;
            var choices = player.RunState.CurrentMapPointHistoryEntry?.GetEntry(player.NetId).RestSiteChoices;
            if (choices is not { Count: > 0 } || choices.Contains(option.OptionId)) continue;
            if (option is SpireFriends.SpireFriendsCode.RestSite.ForgeRestSiteOption &&
                player.Relics.OfType<KlinkHammer>().Any(r => r.HasFreeForge)) keep.Add(option);
            if (option is SpireFriends.SpireFriendsCode.RestSite.SmithMalletRestSiteOption &&
                player.Relics.OfType<SmithsMallet>().Any(r => r.HasFreeSmith)) keep.Add(option);
            if (option is SpireFriends.SpireFriendsCode.RestSite.ReplicateRestSiteOption &&
                player.Relics.OfType<RedSpade>().Any(r => r.HasFreeReplicate)) keep.Add(option);
        }
        options.Clear();
        options.AddRange(keep);
    }
}