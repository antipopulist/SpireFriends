using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.PotionPools;
using SpireFriends.SpireFriendsCode.Cards;

namespace SpireFriends.SpireFriendsCode.Potions;

[Pool(typeof(SharedPotionPool))]
public sealed class PowerballCocktail : SpireFriendsPotion
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.AnyPlayer;

    internal List<CardModel> CreateChoices(Player recipient)
    {
        CardModel[] pool = [ModelDb.Card<BallParty>(), ModelDb.Card<SplitMyBalls>(),
            ModelDb.Card<BallancedDiet>(), ModelDb.Card<BallsOfSteel>()];
        return CardFactory.GetDistinctForCombat(recipient, pool, 3,
            recipient.RunState.Rng.CombatCardGeneration).ToList();
    }

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        var recipient = target!.Player!;
        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, CreateChoices(recipient), recipient, canSkip: true);
        if (chosen == null) return;
        chosen.SetToFreeThisTurn();
        await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Hand, Owner);
    }
}
