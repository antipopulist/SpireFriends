using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;

namespace SpireFriends.SpireFriendsCode.Cards;

[Pool(typeof(SilentCardPool))]
public sealed class EvasionTank : SpireFriendsCard
{
    public EvasionTank() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<DexterityPower>(2m)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<DexterityPower>()];

    protected override void OnUpgrade() => DynamicVars[nameof(DexterityPower)].UpgradeValueBy(1m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var self = Owner.Creature;
        await CreatureCmd.TriggerAnim(self, "PowerUp", Owner.Character.PowerUpAnimDelay);
        // TankPower manages Guarded on allies and removes it when Tank ends.
        await PowerCmd.Apply<TankPower>(choiceContext, self, 1m, self, this);
        await PowerCmd.Apply<DexterityPower>(choiceContext, self, DynamicVars[nameof(DexterityPower)].BaseValue, self, this);
    }
}
