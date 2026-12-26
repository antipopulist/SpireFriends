using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Cards;

public partial class Runner
{
    private static readonly List<(string, Creature)> HeartPulses = new();
    private static bool CaptureHeartPulse(string __0, Creature __1)
    {
        HeartPulses.Add((__0, __1));
        return false;
    }

    private void CheckHeartAttack()
    {
        Check(ModelDb.Card<HeartAttack>().Id.Entry == "HEART_ATTACK","Heart Attack console ID");
        if (Environment.GetEnvironmentVariable("SPIREFRIENDS_TEST_PACK") != null)
        {
            foreach (string path in new[]{"","big/"})
                Check(Godot.GD.Load<Godot.Texture2D>("res://SpireFriends/images/card_portraits/"+path+"heart_attack.png") != null,"Heart Attack portrait");
            var soundType=typeof(HeartAttack).Assembly.GetType("SpireFriends.SpireFriendsCode.Cards.HeartAttackSound")!;
            var node=(Godot.Node)Activator.CreateInstance(soundType)!;
            var caster=Player.CreateForNewRun<Silent>(UnlockState.all,1).Creature;
            AccessTools.Field(soundType,"_source").SetValue(node,caster);
            var harmony=new Harmony("SpireFriends.HeartAttackPulseTests");
            var vfx=AccessTools.Method(typeof(MegaCrit.Sts2.Core.Commands.VfxCmd),"PlayFullScreenInCombat");
            harmony.Patch(vfx,prefix:new HarmonyMethod(typeof(Runner),nameof(CaptureHeartPulse)));
            try
            {
                HeartPulses.Clear();
                AddChild(node);
                var beat=AccessTools.Field(soundType,"_beat");
                double now=0;
                double[] starts=[0,.76];
                Check(node.GetChildCount()==2,"Exactly two heartbeat voices");
                float previousPitch=0;
                for (int i=0;i<starts.Length;i++)
                {
                    var voice=node.GetChild<Godot.AudioStreamPlayer>(i);
                    Check(voice.Stream is Godot.AudioStreamOggVorbis clip && !clip.Loop && Math.Abs(clip.GetLength()-1.252)<.01,"User heartbeat clip");
                    Check(voice.PitchScale>previousPitch,"Heartbeat pitch must rise");
                    previousPitch=voice.PitchScale;
                    double start=starts[i]+.0001;
                    node._Process(start-now);
                    Check((int)AccessTools.Field(soundType,"_started").GetValue(node)! == i+1,"Heartbeat start");
                    double delay=.06/voice.PitchScale;
                    node._Process(delay-.002);
                    Check(HeartPulses.Count==i,"Line appeared before heartbeat impact");
                    node._Process(.004);
                    now=start+delay+.002;
                    Check((int)beat.GetValue(node)! == i+1 && HeartPulses.Count==i+1,"Heartbeat impact must match blue line");
                    Check(HeartPulses.Last()==("vfx/vfx_adrenaline",caster),"Wrong heartbeat animation or source");
                }
                node._Process(.6);
                Check(!node.IsQueuedForDeletion() && HeartPulses.Count==2,"Heartbeat tail");
                node._Process(.5);
                Check(node.IsQueuedForDeletion() && HeartPulses.Count==2,"Heartbeat sequence must end after two pulses");
            }
            finally { harmony.UnpatchAll(harmony.Id); HeartPulses.Clear(); }
        }
        var field=AccessTools.Field(typeof(CombatManager),"_turnState");
        var previous=field.GetValue(CombatManager.Instance);
        try
        {
            foreach (int count in new[]{2,3,4})
            foreach (bool upgraded in new[]{false,true})
            {
                var players=Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun<Silent>(UnlockState.all,(ulong)i)).ToList();
                var run=RunState.CreateForTest(players,seed:"HEARTATTACK");
                var combat=new CombatState(runState:run);
                foreach (var p in players) { combat.AddPlayer(p); p.ResetCombatState(); }
                var turn=Activator.CreateInstance(field.FieldType,new object[]{combat});
                field.FieldType.GetProperty("IsInProgress")!.SetValue(turn,true);
                field.SetValue(CombatManager.Instance,turn);
                var enemy=new Creature((MonsterModel)ModelDb.Monster<FuzzyWurmCrawler>().ToMutable(),CombatSide.Enemy,null);
                AccessTools.Method(typeof(CombatState),"AttachCreature").Invoke(combat,[enemy]);
                enemy.SetCurrentHpInternal(100);
                combat.AddCreature(enemy);
                var actor=players.Last();
                var card=combat.CreateCard<HeartAttack>(actor);
                actor.PlayerCombatState!.Hand.AddInternal(card);
                Check(!card.IsAllowedInRun(run) && !card.CanBeGeneratedInCombat && !card.CanBeGeneratedByModifiers && !card.ShouldShowInCardLibrary,"Heart Attack availability");
                if (upgraded) { card.UpgradeInternal(); card.FinalizeUpgradeInternal(); }
                Check(card.Type==CardType.Skill && card.Rarity==CardRarity.Ancient && card.EnergyCost.GetResolved()==0 && card.Keywords.Contains(CardKeyword.Exhaust),"Heart Attack stats");
                var play=new CardPlay{Card=card,Player=actor,Target=actor.Creature,ResultPile=PileType.Exhaust,Resources=default,IsAutoPlay=false,PlayIndex=0,PlayCount=1};
                ((Task)AccessTools.Method(typeof(HeartAttack),"OnPlay").Invoke(card,[new ThrowingPlayerChoiceContext(),play])!).GetAwaiter().GetResult();
                foreach(var player in players)
                {
                    var state=player.PlayerCombatState!;
                    var hand=state.Hand.Cards.OfType<MegaCrit.Sts2.Core.Models.Cards.Adrenaline>().Single();
                    var discard=state.DiscardPile.Cards.OfType<MegaCrit.Sts2.Core.Models.Cards.Adrenaline>().Single();
                    Check(hand!=discard && hand.Owner==player && discard.Owner==player,"Heart Attack copies and owners");
                    Check(hand.IsUpgraded==upgraded && discard.IsUpgraded==upgraded,"Heart Attack upgrade");
                }
            }
        }
        finally { field.SetValue(CombatManager.Instance,previous); }
        Godot.GD.Print("PASS: Heart Attack, 2-4 players, base and upgraded, Adrenaline in both piles");
    }
}
