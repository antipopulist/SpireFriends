using MegaCrit.Sts2.Core.Commands;
using SpireFriends.SpireFriendsCode.Potions;
using MegaCrit.Sts2.Core.Entities.Potions;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using System.Globalization;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Cards;

public partial class Runner
{
    private void CheckSleightOfHand()
    {
        Check(ModelDb.Card<SleightOfHand>().Id.Entry == "SLEIGHT_OF_HAND", "Sleight of Hand ID");
        if (Environment.GetEnvironmentVariable("SPIREFRIENDS_TEST_PACK") != null)
            foreach (string path in new[] { "", "big/" })
                Check(Godot.GD.Load<Godot.Texture2D>("res://SpireFriends/images/card_portraits/" + path + "sleight_of_hand.png") != null,
                    "Sleight of Hand portrait");
        var field=AccessTools.Field(typeof(CombatManager),"_turnState");
        var previous=field.GetValue(CombatManager.Instance);
        var instance = AccessTools.Property(typeof(LocManager), nameof(LocManager.Instance));
        var previousLoc = instance.GetValue(null);
        var formatter = AccessTools.Field(typeof(LocManager), "_smartFormatter");
        var previousFormatter = formatter.GetValue(null);
        var loc = (LocManager)RuntimeHelpers.GetUninitializedObject(typeof(LocManager));
        instance.SetValue(null, loc);
        AccessTools.Property(typeof(LocManager), nameof(LocManager.CultureInfo)).SetValue(loc, CultureInfo.GetCultureInfo("en"));
        AccessTools.Method(typeof(LocManager), "LoadLocFormatters").Invoke(loc, null);
        AccessTools.Field(typeof(LocManager), "_tables").SetValue(loc, new Dictionary<string, LocTable>
        {
            ["afflictions"] = new("afflictions", new Dictionary<string, string> { ["GALVANIZED.title"] = "Galvanized" })
        });
        try
        {
            foreach (int count in new[]{2,3,4})
            foreach (bool upgraded in new[]{false,true})
            {
                var players=Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i)).ToList();
                players[^1]=Player.CreateForNewRun<Regent>(UnlockState.all,(ulong)count);
                var run=RunState.CreateForTest(players,seed:"SLEIGHTOFHAND");
                var combat=new CombatState(runState:run);
                foreach (var p in players) { combat.AddPlayer(p); p.ResetCombatState(); }
                var turn=Activator.CreateInstance(field.FieldType,new object[]{combat});
                field.FieldType.GetProperty("IsInProgress")!.SetValue(turn,true);
                field.SetValue(CombatManager.Instance,turn);
                var enemy=new Creature((MonsterModel)ModelDb.Monster<Tunneler>().ToMutable(),CombatSide.Enemy,null);
                AccessTools.Method(typeof(CombatState),"AttachCreature").Invoke(combat,[enemy]);
                enemy.SetMaxHpInternal(100);
                enemy.SetCurrentHpInternal(100);
                combat.AddCreature(enemy);
                var actor=players.Last();
                var card=combat.CreateCard<SleightOfHand>(actor);
                actor.PlayerCombatState!.Hand.AddInternal(card);
                if (upgraded) { card.UpgradeInternal(); card.FinalizeUpgradeInternal(); }
                Check(card.Type == CardType.Attack && card.Rarity == CardRarity.Rare &&
                    card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Sleight of Hand stats");
                Check(card.EnergyCost.GetResolved() == 2 && card.Keywords.Contains(CardKeyword.Exhaust)
                      && card.TargetType == TargetType.AnyEnemy && card.DynamicVars.Damage.BaseValue == 10,
                      "Sleight of Hand cost, damage, exhaust");
                int limit = upgraded ? 3 : 2;
                Check(card.DynamicVars["Steal"].BaseValue == limit, "Steal amount");
                var ally = players[0].Creature;
                var ctx = new ThrowingPlayerChoiceContext();
                var play = new CardPlay { Card = card, Player = actor, Target = enemy, ResultPile = PileType.Exhaust,
                    Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                void Attack() => ((Task)AccessTools.Method(typeof(SleightOfHand), "OnPlay").Invoke(card,
                    [ctx, play])!).GetAwaiter().GetResult();
                var theft = AccessTools.Property(typeof(SleightOfHand), "Theft").GetValue(card)!;
                void Take(PowerModel p) => ((Task)AccessTools.Method(theft.GetType(), "Transfer").Invoke(theft, [ctx, enemy, p, ally])!).GetAwaiter().GetResult();
                T Give<T>(int n) where T:PowerModel => PowerCmd.Apply<T>(ctx,enemy,n,enemy,null).GetAwaiter().GetResult()!;
                Attack();
                Check(enemy.CurrentHp == 90, $"Unbuffed enemy takes 10, left {enemy.CurrentHp}");
                var claw = (TheClaw)ModelDb.Potion<TheClaw>().ToMutable();
                claw.Owner = actor;
                Check(claw.Rarity == PotionRarity.Rare && claw.Usage == PotionUsage.CombatOnly &&
                    claw.TargetType == TargetType.AnyEnemy && claw.Id.Entry == "THE_CLAW", "The Claw stats");
                void UseClaw() => ((Task)AccessTools.Method(typeof(TheClaw), "OnUse")
                    .Invoke(claw, [ctx, enemy])!).GetAwaiter().GetResult();
                UseClaw();
                Check(enemy.CurrentHp == 80, "The Claw without buffs");
                var stolen = Give<StrengthPower>(5);
                UseClaw();
                Check(stolen.Amount == 2 && actor.Creature.GetPower<StrengthPower>()?.Amount == 3 &&
                    !ally.HasPower<StrengthPower>() && enemy.CurrentHp == 70, "The Claw steals 3 for user and deals flat damage");
                UseClaw();
                Check(!enemy.HasPower<StrengthPower>() && actor.Creature.GetPower<StrengthPower>()?.Amount == 5 &&
                    enemy.CurrentHp == 60, "The Claw steals remaining stacks");
                PowerCmd.Remove(actor.Creature.GetPower<StrengthPower>()!).GetAwaiter().GetResult();
                Give<EnragePower>(1);
                UseClaw();
                Check(!enemy.HasPower<EnragePower>() && actor.Creature.GetPower<ThornsPower>()?.Amount == 3,
                    "The Claw gives the user fallback Thorns");
                PowerCmd.Remove(actor.Creature.GetPower<ThornsPower>()!).GetAwaiter().GetResult();
                enemy.SetCurrentHpInternal(90);
                var tunneler = (Tunneler)enemy.Monster!;
                tunneler.RunRng = run.Rng;
                tunneler.SetUpForCombat();
                tunneler.RollMove([ally]);
                tunneler.SetMoveImmediate((MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine.MoveState)
                    tunneler.MoveStateMachine!.States["FROM_BELOW_MOVE"], true);
                var burrowed = Give<BurrowedPower>(1);
                enemy.GainBlockInternal(48);
                if (count == 2) Attack(); else Take(burrowed);
                Check(enemy.Block == 0 && !enemy.HasPower<BurrowedPower>(), "Burrowed breaks all Block and removes itself");
                Check(enemy.IsStunned && tunneler.NextMove.FollowUpStateId == "BITE_MOVE", "Tunneler stunned with Bite queued");
                Check(ally.GetPower<ThornsPower>()?.Amount == limit, "Burrowed grants fallback Thorns");
                if (count == 2) Check(enemy.CurrentHp == 80, "Sleight hits after breaking Block");
                tunneler.NextMove.PerformMove([ally]).GetAwaiter().GetResult();
                tunneler.MoveStateMachine.OnMovePerformed(tunneler.NextMove);
                tunneler.RollMove([ally]);
                Check(tunneler.NextMove.Id == "BITE_MOVE", $"Tunneler leaves From Below loop, got {tunneler.NextMove.Id}");
                PowerCmd.Remove(ally.GetPower<ThornsPower>()!).GetAwaiter().GetResult();
                var infested = Give<InfestedPower>(1);
                Check(!(bool)AccessTools.Method(theft.GetType(), "Eligible").Invoke(theft, [infested])!,
                    "Infested excluded from buff selection");
                Take(infested);
                Check(enemy.GetPower<InfestedPower>() == infested && !ally.HasPower<ThornsPower>(),
                    "Infested stays on the enemy without granting Thorns");
                var stock = Give<StockPower>(1);
                Check(!(bool)AccessTools.Method(theft.GetType(), "Eligible").Invoke(theft, [stock])!,
                    "Stock excluded from buff selection");
                Take(stock);
                Check(enemy.GetPower<StockPower>() == stock && !ally.HasPower<ThornsPower>(),
                    "Stock stays on the enemy without granting Thorns");
                var preview = AccessTools.Method(theft.GetType(), "PreviewTransfer");
                void CheckPreview(PowerModel source, int left, int gift)
                {
                    var (taken, granted) = ((int,int))preview.Invoke(theft, [source])!;
                    Check(source.Amount - taken == left && granted == gift, $"Sleight preview {source.Id}, current {source.Amount}, taken {taken}, granted {granted}");
                }
                var artifactPreview = enemy.GetPower<ArtifactPower>() ?? Give<ArtifactPower>(1);
                artifactPreview.SetAmount(1);
                CheckPreview(artifactPreview, 0, 1);
                PowerCmd.Remove(artifactPreview).GetAwaiter().GetResult();
                var strengthPreview = enemy.GetPower<StrengthPower>() ?? Give<StrengthPower>(2);
                strengthPreview.SetAmount(2);
                CheckPreview(strengthPreview, 0, 2);
                PowerCmd.Remove(strengthPreview).GetAwaiter().GetResult();
                var strength = Give<StrengthPower>(5);
                CheckPreview(strength, 5-limit, limit);
                if (count == 2) Attack(); else Take(strength);
                Check(strength.Amount == 5-limit && ally.GetPower<StrengthPower>()?.Amount == limit, "Transfer strength");
                Check(players.Skip(1).All(p=>p.Creature.GetPower<StrengthPower>() == null), "Only selected ally");
                var vigor = Give<VigorPower>(1);
                Take(vigor);
                Check(enemy.GetPower<VigorPower>() == null && ally.GetPower<VigorPower>()?.Amount == 1,"Only take available stacks");
                var enrage = Give<EnragePower>(limit + 1);
                Take(enrage);
                Check(enrage.Amount == 1 && ally.GetPower<ThornsPower>()?.Amount == limit, "Enrage converts to Thorns");
                Take(enrage);
                Check(!enemy.HasPower<EnragePower>() && !ally.HasPower<EnragePower>() &&
                    ally.GetPower<ThornsPower>()?.Amount == 2 * limit, "Last Enrage stack grants full fallback");
                PowerCmd.Remove(ally.GetPower<ThornsPower>()!).GetAwaiter().GetResult();
                var monsterOnly = Give<PainfulStabsPower>(1);
                Take(monsterOnly);
                Check(enemy.GetPower<PainfulStabsPower>() == null && ally.GetPower<ThornsPower>()?.Amount == limit,"Fallback Thorns");
                Take(monsterOnly);
                Check(ally.GetPower<ThornsPower>()?.Amount == limit, "Stale choice cannot duplicate");
                var cap = Give<HardToKillPower>(9);
                Take(cap);
                Check(enemy.GetPower<HardToKillPower>() == null && ally.GetPower<HardToKillPower>()?.Amount == 9, "Whole per-hit cap");
                var shell = Give<HardenedShellPower>(20);
                int ceiling = shell.Amount;
                Take(shell);
                Check(enemy.GetPower<HardenedShellPower>() == null && ally.GetPower<HardenedShellPower>()?.Amount == ceiling, "Whole per-turn cap");
                foreach (var original in new PowerModel[] { ModelDb.Power<CrabRagePower>(), ModelDb.Power<DexterityPower>(),
                    ModelDb.Power<HighVoltagePower>(), ModelDb.Power<SlipperyPower>(),
                    ModelDb.Power<SoarPower>(), ModelDb.Power<SuckPower>(), ModelDb.Power<TerritorialPower>(),
                    ModelDb.Power<RitualPower>(), ModelDb.Power<NemesisPower>(), ModelDb.Power<IntangiblePower>(),
                    ModelDb.Power<PlatingPower>(), ModelDb.Power<ArtifactPower>(), ModelDb.Power<ThornsPower>() })
                {
                    var buff = original.ToMutable();
                    buff.ApplyInternal(enemy, 1, silent: true);
                    int before = ally.Powers.FirstOrDefault(p => p.Id == buff.Id)?.Amount ?? 0;
                    Take(buff);
                    Check(!enemy.Powers.Contains(buff) && ally.Powers.Any(p => p.Id == buff.Id && p.Amount == before + 1),
                        "Transfer " + buff.Id.Entry);
                }
                var buffCard = combat.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Inflame>(players[0]);
                players[0].PlayerCombatState!.Hand.AddInternal(buffCard);
                var source = Give<GalvanicPower>(limit + 1);
                CardCmd.Afflict<MegaCrit.Sts2.Core.Models.Afflictions.Galvanized>(buffCard, limit + 1).GetAwaiter().GetResult();
                Take(source);
                Check(buffCard.Affliction?.Amount == 1, "Galvanized shows the remaining damage");
                Take(source);
                Check(buffCard.Affliction == null, "Galvanized removed when source is gone");
                var weak = Give<WeakPower>(1);
                Check(!(bool)AccessTools.Method(theft.GetType(), "Eligible").Invoke(theft,[weak])!, "Cannot steal debuffs");
                string Rule(PowerModel power) => AccessTools.Method(theft.GetType(), "Rule").Invoke(null,[power])!.ToString()!;
                foreach (var locked in new PowerModel[] {
                    ModelDb.Power<AdaptablePower>(), ModelDb.Power<AsleepPower>(), ModelDb.Power<SteamEruptionPower>(),
                    ModelDb.Power<BackAttackLeftPower>(), ModelDb.Power<BackAttackRightPower>(), ModelDb.Power<WitheringPresencePower>(),
                    ModelDb.Power<BattlewornDummyTimeLimitPower>(), ModelDb.Power<SlumberPower>(), ModelDb.Power<FlutterPower>(),
                    ModelDb.Power<HatchPower>(), ModelDb.Power<EscapeArtistPower>() })
                    Check(Rule(locked) == "Protected", "Protect encounter mechanics: " + locked.Id.Entry);
                Check(Rule(ModelDb.Power<SandpitPower>()) == "Protected", "Sandpit removal kills players");
                Check(Rule(ModelDb.Power<ReattachPower>()) == "Protected", "Reattach required for revival");
            }
        }
        finally
        {
            field.SetValue(CombatManager.Instance, previous);
            formatter.SetValue(null, previousFormatter);
            instance.SetValue(null, previousLoc);
        }
    }
}
