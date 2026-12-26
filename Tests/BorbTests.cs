using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Cards;
using SpireFriends.SpireFriendsCode.Orbs;
using SpireFriends.SpireFriendsCode.Powers;

public partial class Runner
{
    private static OrbModel? BorbChanneled;
    private static CardModel? BorbPlayed;
    private static Creature? BorbTarget;
    private static bool CaptureBorbChannel(OrbModel orb, Player player, ref Task __result)
    { orb.Owner = player; BorbChanneled = orb; __result = Task.CompletedTask; return false; }
    private static bool CaptureBorbPlay(CardModel card, Creature? target, ref Task __result)
    { BorbPlayed = card; BorbTarget = target; __result = Task.CompletedTask; return false; }

    private static bool BorbCombatActive(ref bool __result) { __result = false; return false; }
    private void CheckBorb()
    {
        var sprite = (Godot.Sprite2D)Activator.CreateInstance(typeof(Borb).Assembly.GetType("SpireFriends.SpireFriendsCode.Orbs.FloatingBall")!)!;
        try
        {
            sprite._Ready();
            sprite._Process(.3);
            var start = sprite.Position;
            for (int i = 0; i < 60; i++)
            {
                sprite._Process(.1);
                Check(sprite.Position.Length() < 3 && Math.Abs(sprite.RotationDegrees) < 4.01, "Ball wobble too large");
            }
            Check(sprite.Position != start, "Ball did not wobble");
        }
        finally { sprite.Free(); }
        var harmony = new Harmony("SpireFriends.BorbTests");
        harmony.Patch(AccessTools.PropertyGetter(typeof(CombatManager), "IsOverOrEnding"), prefix: new HarmonyMethod(typeof(Runner), nameof(BorbCombatActive)));
        var channel = AccessTools.GetDeclaredMethods(typeof(OrbCmd)).Single(m => m.Name == "Channel" && !m.IsGenericMethodDefinition);
        harmony.Patch(channel, prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureBorbChannel)));
        harmony.Patch(AccessTools.Method(typeof(CardCmd), "AutoPlay"), prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureBorbPlay)));
        harmony.Patch(AccessTools.Method(typeof(CardPileCmd), "AddGeneratedCardToCombat"), prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureBallRelicGrant)));
        try
        {
            foreach(int count in new[]{2,3,4})
            foreach(int focusAmount in new[]{-5,-2,-1,0,1,3})
            foreach(bool upgrade in new[]{false,true})
            {
                var players=Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun<Defect>(UnlockState.all,(ulong)i)).ToList();
                var combat=new CombatState(runState:RunState.CreateForTest(players,seed:"BORB"));
                foreach(var p in players){combat.AddPlayer(p);p.ResetCombatState();}
                var owner=players[0]; var ctx=new ThrowingPlayerChoiceContext();
                var card=combat.CreateCard<Borb>(owner);
                if(upgrade){card.UpgradeInternal();card.FinalizeUpgradeInternal();}
                Check(card.Type==CardType.Skill && card.Rarity==CardRarity.Uncommon && card.EnergyCost.GetResolved()==1 && card.MultiplayerConstraint==CardMultiplayerConstraint.MultiplayerOnly,"Borb stats");
                Check(card.Keywords.Contains(CardKeyword.Exhaust)==!upgrade,"Borb upgrade removes Exhaust");
                var play=new CardPlay{Card=card,Player=owner,Target=owner.Creature,ResultPile=PileType.Discard,Resources=default,IsAutoPlay=false,PlayIndex=0,PlayCount=1};
                BorbChanneled=null;
                ((Task)AccessTools.Method(typeof(Borb),"OnPlay").Invoke(card,[ctx,play])!).GetAwaiter().GetResult();
                Check(BorbChanneled is BallOrb && BorbChanneled.Owner==owner,"Borb channels Ball Orb for owner");
                var orb=(BallOrb)BorbChanneled!;
                var focus=(FocusPower)ModelDb.Power<FocusPower>().ToMutable();focus.ApplyInternal(owner.Creature,1,silent:true);focus.SetAmount(focusAmount,silent:true);
                Check(orb.Charge==0 && orb.Growth==Math.Max(0,2+focusAmount),"Ball Orb starts empty with Focus-dependent growth");
                var create=AccessTools.Method(typeof(BallOrb),"CreateBall");
                var empty=(TheBall)create.Invoke(orb,null)!;
                Check(empty.DynamicVars.Damage.BaseValue==10 && empty.DynamicVars["Increase"].BaseValue==10,"Uncharged orb evokes ordinary Ball");
                for(int turn=1;turn<=3;turn++){
                    orb.Passive(ctx,null).GetAwaiter().GetResult();
                    Check(orb.Charge==turn*Math.Max(0,2+focusAmount),"Ball Orb accumulates each turn");
                }
                decimal charge=orb.Charge;
                focus.SetAmount(4,silent:true);
                Check(orb.Growth==6 && orb.Charge==charge,"Changing Focus must not alter stored charge");
                orb.BeforeTurnEndOrbTrigger(ctx).GetAwaiter().GetResult();
                charge+=6;
                Check(orb.Charge==charge,"End-turn passive respects changed Focus");
                var twin=(BallOrb)orb.MutableClone();
                Check(twin.Charge==charge,"Orb clone preserves charge");
                twin.Passive(ctx,null).GetAwaiter().GetResult();
                Check(orb.Charge==charge && twin.Charge==charge+6,"Orb clones grow independently");
                var ball=(TheBall)create.Invoke(orb,null)!;
                owner.PlayerCombatState!.Hand.AddInternal(ball);
                Check(ball.DynamicVars.Damage.BaseValue==10+2*charge && ball.DynamicVars["Increase"].BaseValue==10+charge,"Charge gives 2x damage and 1x scaling");
                var copy=(TheBall)ball.CreateCloneForPlayer(players[1]);
                copy.UpgradeInternal();copy.FinalizeUpgradeInternal();copy.DowngradeInternal();
                Check(copy.DynamicVars.Damage.BaseValue==10+2*charge && copy.DynamicVars["Increase"].BaseValue==10+charge,"Ball clone upgrade/downgrade preserves both orb bonuses");
                var location=(CardLocation)AccessTools.Method(typeof(TheBall),"GetResultLocationForCardPlay").Invoke(ball,null)!;
                Check(location.player!=owner && location.pileType==PileType.Draw,"Borb Ball passes normally");
                BorbPlayed=null;
                Check(!orb.Evoke(ctx).GetAwaiter().GetResult().Any() && BorbPlayed==null,"No enemy evokes no Ball");
                var enemy=new Creature((MonsterModel)ModelDb.Monster<FuzzyWurmCrawler>().ToMutable(),CombatSide.Enemy,null);
                AccessTools.Method(typeof(CombatState),"AttachCreature").Invoke(combat,[enemy]);
                enemy.SetCurrentHpInternal(10);combat.AddCreature(enemy);
                BallRelicGrants.Clear();BorbPlayed=null;BorbTarget=null;
                var targets=orb.Evoke(ctx).GetAwaiter().GetResult().ToList();
                Check(targets.Count==1 && targets[0]==enemy && BorbTarget==enemy && BorbPlayed is TheBall,"Evoke auto-plays real Ball at enemy");
                Check(BallRelicGrants.Count==1 && BallRelicGrants[0].Pile==PileType.Play && BallRelicGrants[0].Creator==owner,"Evoke registers generated Ball");
                Check(BorbPlayed!.DynamicVars.Damage.BaseValue==10+2*charge && BorbPlayed.DynamicVars["Increase"].BaseValue==10+charge,"Evoke includes accumulated bonuses");
                Check(orb.Charge==charge,"Repeated evoke must preserve charge for Multi-Cast");
            }
        }
        finally{harmony.UnpatchAll(harmony.Id);}
        Godot.GD.Print("PASS: Borb channel/upgrade, Ball Orb Focus and accumulation, cloning, evoke, passing and bonus preservation across 2–4 players.");
    }
}
