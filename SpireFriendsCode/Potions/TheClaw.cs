using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.PotionPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using SpireFriends.SpireFriendsCode.Cards;

namespace SpireFriends.SpireFriendsCode.Potions;

[Pool(typeof(SharedPotionPool))]
public sealed class TheClaw : SpireFriendsPotion
{
    public override PotionRarity Rarity => PotionRarity.Rare;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.AnyEnemy;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(10m, ValueProp.Unpowered), new DynamicVar("Steal", 3m)];
    public override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<ThornsPower>()];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        if (target is not { IsAlive: true } || !Owner.Creature.IsAlive) return;
        await new BuffTheft(Owner, (int)DynamicVars["Steal"].BaseValue).Steal(choiceContext, target);
        if (target.IsAlive && Owner.Creature.IsAlive)
            await CreatureCmd.Damage(choiceContext, target, DynamicVars.Damage.BaseValue,
                DynamicVars.Damage.Props, Owner.Creature, null, null);
    }
}
