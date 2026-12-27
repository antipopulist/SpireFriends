using SpireFriends.SpireFriendsCode.Powers;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;

namespace SpireFriends.SpireFriendsCode.Cards;

// Sleeve Ace grants this event card. Keep it out of character draws such as Dusty Tome.
[Pool(typeof(EventCardPool))]
public sealed class GrandFestival : SpireFriendsCard
{
    public GrandFestival() : base(1, CardType.Skill, CardRarity.Ancient, TargetType.Self, false) { }
    public override CardPoolModel Pool => ModelDb.CardPool<FoolCardPool>();
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<Joy>(), HoverTipFactory.FromPower<FestivalPower>()];
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override bool IsAllowedInBlitz => false;

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = CombatState!;
        var team = combat.Players.Where(p => p.Creature.IsAlive).ToArray();
        FestivalTrumpets.Play();
        await PowerCmd.Apply<FestivalPower>(choiceContext, team.Select(p => p.Creature), 1m, Owner.Creature, this);
        foreach (var player in team)
        {
            await CardPileCmd.AddGeneratedCardToCombat(combat.CreateCard<Joy>(player), PileType.Hand, Owner);
            await CardPileCmd.AddGeneratedCardToCombat(combat.CreateCard<Joy>(player), PileType.Discard, Owner);
        }
    }
}
