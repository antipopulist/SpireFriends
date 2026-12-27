using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Runs;
using SpireFriends.SpireFriendsCode.Potions;

public partial class Runner
{
    private void CheckOmnimimic(CombatState combat, RunState run, List<Player> players)
    {
        var history = CombatManager.Instance.History;
        var selectors = typeof(RunManager).GetProperty("CardSelectorStack")!;
        var old = selectors.GetValue(RunManager.Instance);
        selectors.SetValue(RunManager.Instance, new CardSelectorStack(run));
        history.Clear();
        try
        {
            var owner = players[0];
            var potion = ModelDb.Potion<OmnimimicPotion>().ToMutable();
            potion.Owner = owner;
            Check(potion.Rarity == PotionRarity.Uncommon && potion.Usage == PotionUsage.CombatOnly &&
                potion.Id.Entry == "OMNIMIMIC_POTION", "Omnimimic stats");
            history.CardDrawn(combat, combat.CreateCard<DefendIronclad>(players[1]), true);
            combat.RoundNumber++;
            history.CardDrawn(combat, combat.CreateCard<DefendIronclad>(owner), true);
            Check(!potion.PassesCustomUsabilityCheck, "Previous turns and personal draws must be excluded");
            var pool = Enumerable.Range(0, 8).Select(i =>
                combat.CreateCard<DefendIronclad>(players[1+i%(players.Count-1)])).ToArray();
            var chosen = pool[^1];
            chosen.UpgradeInternal();
            chosen.FinalizeUpgradeInternal();
            players[1].PlayerCombatState!.DiscardPile.AddInternal(pool[0]);
            foreach (var card in pool) history.CardDrawn(combat, card, card != chosen);
            history.CardDrawn(combat, pool[0], false);
            Check(potion.PassesCustomUsabilityCheck, "Ally draws must enable Omnimimic");
            var selector = new CocktailSelector(pool.Length - 1);
            using var selection = CardSelectorStack.SetTestSelector(selector);
            ((Task)AccessTools.Method(typeof(OmnimimicPotion), "OnUse").Invoke(potion,
                [new ThrowingPlayerChoiceContext(), owner.Creature])!).GetAwaiter().GetResult();
            Check(selector.Offered.SequenceEqual(pool), "Omnimimic draw order, discard, redraw or extra draw");
            var copy = owner.PlayerCombatState!.Hand.Cards.Single();
            Check(copy.CloneOf == chosen && copy.IsUpgraded && copy.Owner == owner &&
                copy.Keywords.Contains(CardKeyword.Ethereal) && copy.EnergyCost.GetResolved() == 0, "Free ethereal clone");
            Check(chosen.EnergyCost.GetResolved() == 1 && !chosen.Keywords.Contains(CardKeyword.Ethereal), "Original modified");
            copy.EnergyCost.EndOfTurnCleanup();
            Check(copy.EnergyCost.GetResolved() == 1, "Omnimimic discount lasted beyond this turn");
        }
        finally
        {
            history.Clear();
            selectors.SetValue(RunManager.Instance, old);
        }
    }
}
