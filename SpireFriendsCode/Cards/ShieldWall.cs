using BaseLib.Utils;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;

namespace SpireFriends.SpireFriendsCode.Cards;

// Sleeve Ace grants this event card. Keep it out of character draws such as Dusty Tome.
[Pool(typeof(EventCardPool))]
public sealed class ShieldWall : SpireFriendsCard
{
    public ShieldWall() : base(3, CardType.Skill, CardRarity.Ancient, TargetType.Self, false) { }
    public override CardPoolModel Pool => ModelDb.CardPool<IroncladCardPool>();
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
