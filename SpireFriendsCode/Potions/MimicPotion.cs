using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.PotionPools;
using SpireFriends.SpireFriendsCode.Powers;
using SpireFriends.SpireFriendsCode.Relics;

namespace SpireFriends.SpireFriendsCode.Potions;

[Pool(typeof(SharedPotionPool))]
public sealed class MimicPotion : SpireFriendsPotion
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.AnyPlayer;
    public override IEnumerable<IHoverTip> ExtraHoverTips => MimicDraws.Tips;

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        await PowerCmd.Apply<MimicPower>(choiceContext, target!, BrokenBranch.MimicAmount, Owner.Creature, null);
    }
}
