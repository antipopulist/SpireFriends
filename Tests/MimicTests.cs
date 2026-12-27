using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Monsters;
using SpireFriends.SpireFriendsCode.Potions;
using SpireFriends.SpireFriendsCode.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Relics;

public partial class Runner
{
    private void CheckMimic()
    {
        var mimic = ModelDb.Power<MimicPower>();
        Check(mimic.CustomPackedIconPath == "res://SpireFriends/images/relics/broken_branch.png" &&
              mimic.CustomBigIconPath == "res://SpireFriends/images/relics/big/broken_branch.png",
              "Mimic Potion uses Broken Branch for both combat icon sizes");
        var patch = typeof(TwistedTwig).Assembly.GetType("SpireFriends.SpireFriendsCode.Patches.MimicHighlight", true)!;
        var resolve = AccessTools.Method(patch, "Resolve").CreateDelegate<Func<CardModel, Godot.Color, Godot.Color>>();
        var blue = MegaCrit.Sts2.Core.Nodes.Cards.NCardHighlight.playableColor;
        var all = AccessTools.FieldRefAccess<CombatState,List<CardModel>>("_allCards");
        var field = AccessTools.Field(typeof(CombatManager), "_turnState");
        var previous = field.GetValue(CombatManager.Instance);
        try
        {
            foreach (int count in new[]{2,3,4})
            foreach (var (mask, baseAmount) in new[]{(0,0),(1,1),(2,2),(4,5),(7,8)})
            foreach (int doses in new[]{0,1,2})
            {
                var players = Enumerable.Range(1,count).Select(i=>Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i)).ToList();
                var run = RunState.CreateForTest(players, seed:"MIMIC");
                var combat = new CombatState(runState:run);
                foreach(var p in players) { combat.AddPlayer(p); p.ResetCombatState(); }
                var owner = players[0];
                var cuke = (CorruptedCucumber)ModelDb.Relic<CorruptedCucumber>().ToMutable();
                if ((mask&1)!=0) owner.AddRelicInternal(ModelDb.Relic<TwistedTwig>().ToMutable());
                if ((mask&2)!=0) owner.AddRelicInternal(ModelDb.Relic<BrokenBranch>().ToMutable());
                if ((mask&4)!=0) owner.AddRelicInternal(cuke);
                var turn = Activator.CreateInstance(field.FieldType, new object[]{combat});
                field.FieldType.GetProperty("IsInProgress")!.SetValue(turn, true);
                field.SetValue(CombatManager.Instance, turn);
                var enemy = new Creature((MonsterModel)ModelDb.Monster<FuzzyWurmCrawler>().ToMutable(), CombatSide.Enemy, null);
                AccessTools.Method(typeof(CombatState), "AttachCreature").Invoke(combat, [enemy]);
                enemy.SetCurrentHpInternal(100);
                combat.AddCreature(enemy);
                if (mask == 0 && doses == 0)
                    CheckOmnimimic(combat, run, players);
                var amount = baseAmount + 2*doses;
                var relics = owner.Relics.OfType<MimicRelic>().Cast<AbstractModel>().ToList();
                for (int i = 0; i < doses; i++)
                {
                    var potion = ModelDb.Potion<MimicPotion>().ToMutable();
                    potion.Owner = i == 0 ? owner : players[1];
                    Check(potion.Rarity == PotionRarity.Uncommon && potion.Usage == PotionUsage.CombatOnly
                        && potion.TargetType == TargetType.AnyPlayer && potion.PassesCustomUsabilityCheck, "Mimic Potion stats");
                    ((Task)AccessTools.Method(typeof(MimicPotion), "OnUse").Invoke(potion,
                        [new ThrowingPlayerChoiceContext(), owner.Creature])!).GetAwaiter().GetResult();
                    if (i == 0)
                    {
                        var martini = (Martini)ModelDb.Relic<Martini>().ToMutable();
                        owner.AddRelicInternal(martini);
                        martini.AfterPotionUsed(potion, owner.Creature).GetAwaiter().GetResult();
                        Check(players.Skip(1).All(p => p.Creature.GetPower<MimicPower>()?.Amount == 2), "Martini Mimic share");
                    }
                }
                Check((owner.Creature.GetPower<MimicPower>()?.Amount ?? 0) == 2*doses, "Mimic Potion stack");
                if (doses > 0) relics.Add(owner.Creature.GetPower<MimicPower>()!);
                var group = players.Select(p=>p.Creature).ToArray();
                var ctx = new ThrowingPlayerChoiceContext();
                var sources = Enumerable.Range(0,count == 2 ? 5 : 9).Select(i=>combat.CreateCard<DefendIronclad>(players[1+i%(count-1)])).ToList();
                sources[0].UpgradeInternal(); sources[0].FinalizeUpgradeInternal();
                var own = combat.CreateCard<DefendIronclad>(owner);
                var extra = combat.CreateCard<DefendIronclad>(players[1]);
                foreach (bool draw in new[]{true,false,true})
                {
                    int start = all(combat).Count;
                    foreach(var r in relics) r.BeforeSideTurnStart(ctx,CombatSide.Player,group,combat).GetAwaiter().GetResult();
                    foreach(var r in relics)
                    {
                        r.AfterCardDrawnEarly(ctx,own,true).GetAwaiter().GetResult();
                        r.AfterCardDrawnEarly(ctx,extra,false).GetAwaiter().GetResult();
                        if(draw) foreach(var card in sources.Append(sources[0]))
                            r.AfterCardDrawnEarly(ctx,card,true).GetAwaiter().GetResult();
                    }
                    foreach(var r in relics) r.AfterSideTurnStart(CombatSide.Player,group,combat).GetAwaiter().GetResult();
                    var copies = all(combat).Skip(start).ToArray();
                    Check(resolve(own,blue)==blue && sources.All(s=>resolve(s,blue)==blue),"Mimic altered originals");
                    Check(copies.All(c=>resolve(c,blue)==Godot.Colors.White && resolve(c,Godot.Colors.Red)==Godot.Colors.Red &&
                        resolve(c,Godot.Colors.Gold)==Godot.Colors.Gold),"Mimic playable or priority color");
                    Check(copies.Length==(draw?Math.Min(amount,sources.Count):0),"Mimic count or reset");
                    Check(copies.Select(c=>c.CloneOf).Distinct().Count()==copies.Length,"Repeated Mimic source");
                    Check(copies.All(c=>c.Owner==owner && c.Keywords.Contains(CardKeyword.Ethereal) &&
                        sources.Any(s=>s==c.CloneOf && s.IsUpgraded==c.IsUpgraded)),"Mimic source or copy");
                }
                if ((mask&4)==0) continue;
                Check(cuke.ModifyHandDraw(owner,5)==2 && cuke.ModifyMaxEnergy(owner,3)==4,"Cucumber active");
                foreach(var p in players.Skip(1)) p.Creature.SetCurrentHpInternal(0);
                Check(cuke.ModifyHandDraw(owner,5)==5 && cuke.ModifyMaxEnergy(owner,3)==3,"Cucumber solo");
            }
        }
        finally { field.SetValue(CombatManager.Instance, previous); }
    }
}
