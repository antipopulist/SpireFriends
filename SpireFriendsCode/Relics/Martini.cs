using BaseLib.Utils;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Runs;

namespace SpireFriends.SpireFriendsCode.Relics;

[Pool(typeof(SharedRelicPool))]
public sealed class Martini : SpireFriendsRelic
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    public override bool HasUponPickupEffect => true;
    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count > 1;
    public override Task AfterObtained() => PlayerCmd.GainMaxPotionCount(1, Owner);

    // Invoke the virtual effect only. OnUseWrapper would consume another bottle,
    // record another use and trigger every other Martini again.
    private static readonly Func<PotionModel, PlayerChoiceContext, Creature?, Task> ApplyEffect =
        AccessTools.Method(typeof(PotionModel), "OnUse")
            .CreateDelegate<Func<PotionModel, PlayerChoiceContext, Creature?, Task>>();

    public override async Task AfterPotionUsed(PotionModel potion, Creature? target)
    {
        if (potion.Owner != Owner || potion.Usage is not (PotionUsage.CombatOnly or PotionUsage.AnyTime))
            return;
        if (potion.TargetType == TargetType.Self)
        {
            if (target != null && target != Owner.Creature) return;
        }
        else if (potion.TargetType != TargetType.AnyPlayer || target != Owner.Creature) return;

        var combat = Owner.Creature.CombatState;
        if (combat == null && potion.Usage == PotionUsage.CombatOnly) return;
        bool flashed = false;
        foreach (var ally in Owner.RunState.Players)
        {
            if (ally == Owner || !ally.Creature.IsAlive || ally.Creature.CombatState != combat) continue;
            var copy = ModelDb.GetById<PotionModel>(potion.Id).ToMutable();
            copy.Owner = ally;
            if (!copy.PassesCustomUsabilityCheck) continue;
            if (!flashed)
            {
                Flash();
                flashed = true;
            }
            // The recipient owns both the effect and any prompt it opens.
            var context = new HookPlayerChoiceContext(copy, ally, LocalContext.NetId ?? ally.NetId,
                combat == null ? GameActionType.NonCombat : GameActionType.Combat);
            await context.AssignTaskAndWaitForPauseOrCompletion(Serve(copy, context, ally.Creature));
        }
    }

    private static async Task Serve(PotionModel copy, PlayerChoiceContext context, Creature recipient)
    {
        context.PushModel(copy);
        try { await ApplyEffect(copy, context, recipient); }
        finally { context.PopModel(copy); }
    }
}
