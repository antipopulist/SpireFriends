using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.PotionPools;

namespace SpireFriends.SpireFriendsCode.Potions;

[Pool(typeof(SharedPotionPool))]
public sealed class BallInAJar : SpireFriendsPotion
{
    public override PotionRarity Rarity => PotionRarity.Common;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.AnyEnemy;
    public override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<TheBall>()];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        var combat = Owner.Creature.CombatState;
        if (combat == null || !Owner.Creature.IsAlive || target == null || !target.IsAlive) return;
        var ball = combat.CreateCard<TheBall>(Owner);
        await CardPileCmd.AddGeneratedCardToCombat(ball, PileType.Play, Owner);
        await CardCmd.AutoPlay(choiceContext, ball, target);
    }
}
