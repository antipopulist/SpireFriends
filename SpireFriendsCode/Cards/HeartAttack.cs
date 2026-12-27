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
public sealed class HeartAttack : SpireFriendsCard
{
    public HeartAttack() : base(0, CardType.Skill, CardRarity.Ancient, TargetType.Self, false) { }
    public override CardPoolModel Pool => ModelDb.CardPool<SilentCardPool>();
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<Adrenaline>(IsUpgraded)];
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override bool IsAllowedInBlitz => false;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = CombatState!;
        var team = combat.Players.Where(p => p.Creature.IsAlive).ToArray();
        HeartAttackSound.Play(Owner.Creature);
        foreach (var player in team)
        {
            var hand = combat.CreateCard<Adrenaline>(player);
            var discard = combat.CreateCard<Adrenaline>(player);
            if (IsUpgraded)
            {
                CardCmd.Upgrade(hand);
                CardCmd.Upgrade(discard);
            }
            await CardPileCmd.AddGeneratedCardToCombat(hand, PileType.Hand, Owner);
            await CardPileCmd.AddGeneratedCardToCombat(discard, PileType.Discard, Owner);
        }
    }
}
