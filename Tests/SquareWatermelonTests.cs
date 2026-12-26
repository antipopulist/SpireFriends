using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Relics;
using SpireFriends.SpireFriendsCode.Enchantments;

public partial class Runner
{
    private void CheckSquareWatermelon()
    {
        var selection = typeof(SquareWatermelon).Assembly.GetType("SpireFriends.SpireFriendsCode.Selection.SoulSharedSelection")!;
        bool Enchant(Player p, CardModel c) => (bool)AccessTools.Method(selection,"Enchant").Invoke(null,[p,c])!;
        CardModel? Share(SoulShared e, CardModel c) => (CardModel?)AccessTools.Method(typeof(SoulShared),"CreateSharedCopy").Invoke(e,[c]);
        var relic = ModelDb.Relic<SquareWatermelon>();
        Check(relic.Rarity == RelicRarity.Shop && relic.HasUponPickupEffect, "Watermelon must be a shop pickup relic");
        var solo = RunState.CreateForTest([Player.CreateForNewRun<Ironclad>(UnlockState.all,10)]);
        Check(!relic.IsAllowed(solo), "Watermelon offered solo");
        foreach (int count in new[] {2,3,4})
        {
            var players = Enumerable.Range(0,count).Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)(50+i))).ToList();
            var run = RunState.CreateForTest(players,seed:"WATERMELON");
            var buyer = players[0]; var ally = players[count-1];
            Check(relic.IsAllowed(run), "Watermelon excluded from MP");
            var own = run.CreateCard<StrikeIronclad>(buyer); buyer.Deck.AddInternal(own);
            var deck = run.CreateCard<StrikeIronclad>(ally); ally.Deck.AddInternal(deck);
            Check(!Enchant(buyer,own), "Watermelon enchanted own card");
            var encoded = (PlayerChoiceResult)AccessTools.Method(selection,"Encode").Invoke(null,[buyer,deck])!;
            Check(ReferenceEquals(AccessTools.Method(selection,"Decode").Invoke(null,[buyer,encoded]),deck), "Ally selection decoded against wrong deck");
            Check(AccessTools.Method(selection,"Decode").Invoke(null,[buyer,PlayerChoiceResult.FromIndexes([])]) == null, "Cancellation selected a card");
            Check(Enchant(buyer,deck), "Eligible ally card not enchanted");
            Check(!Enchant(buyer,deck), "Existing enchantment overwritten");
            var e = (SoulShared)deck.Enchantment!;
            Check(e.EnchanterSlot == 0 && e.CardOwnerSlot == count-1, "Wrong saved binding");
            Check(deck.EnergyCost.GetWithModifiers(CostModifiers.All) == 0, "Deck discount missing");
            var saved = CardModel.FromSerializable(deck.ToSerializable()); saved.GiveToAnotherPlayer(ally);
            var restored = (SoulShared)saved.Enchantment!;
            Check(restored.EnchanterSlot == 0 && restored.CardOwnerSlot == count-1, "Save lost sharing binding");
            var combat = new CombatState(runState:run);
            foreach(var player in players) {combat.AddPlayer(player);player.ResetCombatState();}
            var card = combat.CreateCard<StrikeIronclad>(ally);
            card.UpgradeInternal(); card.FinalizeUpgradeInternal();
            var live = (SoulShared)EnchantmentModel.FromSerializable(e.ToSerializable());
            CardCmd.Enchant(live,card,1);
            Check(live.TryModifyEnergyCostInCombat(card,1,out var reduced) && reduced == 0, "Combat discount missing");
            Check(!live.TryModifyEnergyCostInCombat(card,0,out reduced) && reduced == 0, "Cost below zero");
            var unrelated = combat.CreateCard<DefendIronclad>(ally);
            Check(Share(live,unrelated) == null, "Unrelated draw triggered sharing");
            var copy = Share(live,card)!;
            Check(copy != null && copy.Owner == buyer && copy.IsUpgraded, "Copy lost upgrade or went to wrong player");
            Check(copy!.Enchantment == null && copy.Keywords.Contains(CardKeyword.Ethereal), "Copy recursive or not ethereal");
            Check(copy.EnergyCost.GetWithModifiers(CostModifiers.All) == 1, "Copy received discount");
            Check(Share(live,card) == null, "Repeated draw created another copy");
            live.BeforeCombatStart().GetAwaiter().GetResult();
            Check(Share(live,card) != null, "Sharing did not reset next combat");
            live.BeforeCombatStart().GetAwaiter().GetResult();
            card.GiveToAnotherPlayer(buyer);
            Check(!live.TryModifyEnergyCostInCombat(card,1,out reduced) && reduced==1, "Transferred card discounted for wrong owner");
            Check(Share(live,card) == null, "Non-owner draw triggered sharing");
            card.GiveToAnotherPlayer(ally);
            Check(Share(live,card) != null, "Wrong-owner draw consumed owner's trigger");
            ally.PlayerCombatState!.Hand.AddInternal(card);
            var starting = AccessTools.Field(typeof(CombatManager),"_turnState");
            var wasStarting = starting.GetValue(CombatManager.Instance);
            var turn = Activator.CreateInstance(starting.FieldType, new object[] { combat });
            starting.FieldType.GetProperty("IsInProgress")!.SetValue(turn,true);
            starting.SetValue(CombatManager.Instance,turn);
            var enemy = new MegaCrit.Sts2.Core.Entities.Creatures.Creature((MonsterModel)ModelDb.Monster<MegaCrit.Sts2.Core.Models.Monsters.FuzzyWurmCrawler>().ToMutable(), CombatSide.Enemy, null);
            AccessTools.Method(typeof(CombatState), "AttachCreature").Invoke(combat,[enemy]);
            enemy.SetCurrentHpInternal(100); combat.AddCreature(enemy);
            try {
            Check(card.EnergyCost.GetWithModifiers(CostModifiers.All) == 0, "Native combat cost hook did not find enchantment");
            live.BeforeCombatStart().GetAwaiter().GetResult();
            int before = buyer.PlayerCombatState!.Hand.Cards.Count;
            MegaCrit.Sts2.Core.Hooks.Hook.AfterCardDrawn(combat,new ThrowingPlayerChoiceContext(),card,true).GetAwaiter().GetResult();
            Check(buyer.PlayerCombatState.Hand.Cards.Count == before+1, "Draw hook failed to place copy in enchanter hand");
            MegaCrit.Sts2.Core.Hooks.Hook.AfterCardDrawn(combat,new ThrowingPlayerChoiceContext(),card,false).GetAwaiter().GetResult();
            Check(buyer.PlayerCombatState.Hand.Cards.Count == before+1, "Non-hand draw bypassed first-draw limit");
            } finally { starting.SetValue(CombatManager.Instance,wasStarting); }

        }
    }
}

