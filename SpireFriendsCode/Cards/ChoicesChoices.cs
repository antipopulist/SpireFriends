using BaseLib.Utils;
using SpireFriends.SpireFriendsCode.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;


namespace SpireFriends.SpireFriendsCode.Cards;

// Sleeve Ace grants this event card. Keep it out of character draws such as Dusty Tome.
[Pool(typeof(EventCardPool))]
public sealed class ChoicesChoices : SpireFriendsCard
{
    public ChoicesChoices() : base(0, CardType.Skill, CardRarity.Ancient, TargetType.Self, false) { }
    public override CardPoolModel Pool => ModelDb.CardPool<RegentCardPool>();
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override int CanonicalStarCost => 3;
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override bool IsAllowedInBlitz => false;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var team = CombatState!.Players.Select(p => p.Creature).Where(c => c.IsAlive).ToArray();
        int plays = IsUpgraded ? 3 : 2;
        ChoicesConstellation.Play(team, plays);
        await PowerCmd.Apply<ChoicesChoicesPower>(choiceContext, team, plays - 1, Owner.Creature, this);
    }
}
