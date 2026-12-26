using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Runs;

namespace SpireFriends.SpireFriendsCode.Configuration;

// Keep the saved/networked settings snapshot intact. Only Neow's view excludes
// this metadata; genuine custom modifiers retain their native reward behavior.
[HarmonyPatch]
internal static class NeowContentSettingsPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(Neow), "GenerateInitialOptions");
        yield return AccessTools.PropertyGetter(typeof(Neow), nameof(Neow.InitialDescription));
    }

    private static IReadOnlyList<ModifierModel> GameplayModifiers(IRunState run) =>
        run.Modifiers.Where(m => m is not SpireFriendsContentSettings).ToArray();

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var getter = AccessTools.PropertyGetter(typeof(IRunState), nameof(IRunState.Modifiers));
        var replacement = AccessTools.Method(typeof(NeowContentSettingsPatch), nameof(GameplayModifiers));
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(getter))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
            }
            yield return instruction;
        }
    }
}
