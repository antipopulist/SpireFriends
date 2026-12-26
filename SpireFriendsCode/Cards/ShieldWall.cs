using BaseLib.Utils;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;

namespace SpireFriends.SpireFriendsCode.Cards;

// Register with the Ironclad for the native console and visuals. Excluded from
// normal rewards by CardContentEligibility. Granted by Sleeve Ace.
[Pool(typeof(IroncladCardPool))]
public sealed class ShieldWall : SpireFriendsCard
{
    public ShieldWall() : base(3, CardType.Skill, CardRarity.Ancient, TargetType.Self, false) { }
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.Static(StaticHoverTip.Block)];
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override bool IsAllowedInBlitz => false;
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var team = Owner.Creature.CombatState!.Players.Select(p => p.Creature).Where(c => c.IsAlive).ToArray();
        ShieldWallEffect.Play();
        await PowerCmd.Apply<BarricadePower>(choiceContext, team, 1m, Owner.Creature, this);
    }
}
