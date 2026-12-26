using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;

namespace SpireFriends.SpireFriendsCode.Patches;

// Mask only the combat UI. Altering NextMove would consume the monster's
// original action or stun it again when it actually gets a turn.
[HarmonyPatch(typeof(NCreature), nameof(NCreature.UpdateIntent))]
internal static class TeamTimeWarpIntents
{
    private static readonly ConditionalWeakTable<ICombatState, object> Active = new();

    internal static void Start(ICombatState combat)
    {
        Active.GetOrCreateValue(combat);
        Refresh(combat);
    }

    internal static void OnTurnStart(ICombatState combat, CombatSide side)
    {
        if (!Active.TryGetValue(combat, out _)) return;
        // The game decrements each counter before starting the extra turn.
        if (side == CombatSide.Player && combat.Players.Any(p => p.Creature.IsAlive &&
            p.Creature.GetPower<ExtraTurnPower>() is { Amount: > 0 })) return;
        Active.Remove(combat);
        Refresh(combat);
    }

    private static void Refresh(ICombatState combat)
    {
        if (TestMode.IsOn || NCombatRoom.Instance is not { } room) return;
        foreach (var enemy in combat.Enemies.Where(c => c.IsAlive && c.Monster?.NextMove != null))
            if (room.GetCreatureNode(enemy) is { } node) _ = node.RefreshIntents();
    }

    internal static IReadOnlyList<AbstractIntent> Display(IReadOnlyList<AbstractIntent> real, ICombatState? combat)
        => combat != null && Active.TryGetValue(combat, out _) ? [new StunIntent()] : real;

    private static IReadOnlyList<AbstractIntent> ForNode(IReadOnlyList<AbstractIntent> real, NCreature node)
        => Display(real, node.Entity.CombatState);

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var getter = AccessTools.PropertyGetter(typeof(MoveState), nameof(MoveState.Intents));
        foreach (var op in instructions)
        {
            yield return op;
            if (!op.Calls(getter)) continue;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return CodeInstruction.Call(typeof(TeamTimeWarpIntents), nameof(ForNode));
        }
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeSideTurnStart))]
internal static class TeamTimeWarpTurnStart
{
    private static void Prefix(ICombatState __0, CombatSide __1) => TeamTimeWarpIntents.OnTurnStart(__0, __1);
}
