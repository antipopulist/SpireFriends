using MegaCrit.Sts2.Core.ValueProps;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;

namespace SpireFriends.SpireFriendsCode.Cards;

[Pool(typeof(RegentCardPool))]
public sealed class GreaterReflect : SpireFriendsCard
{
    public GreaterReflect() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    public override int CanonicalStarCost => 4;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(15m, ValueProp.Move)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<ReflectPower>()];

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(5m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);
        var team = CombatState!.Players.Select(p => p.Creature).Where(c => c.IsAlive).ToArray();
        foreach (var recipient in team)
            await CreatureCmd.GainBlock(recipient, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<ReflectPower>(choiceContext, team, 1m, Owner.Creature, this);
    }
}
