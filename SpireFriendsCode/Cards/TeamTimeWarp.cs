using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using SpireFriends.SpireFriendsCode.Patches;

namespace SpireFriends.SpireFriendsCode.Cards;

// Sleeve Ace grants this event card. Keep it out of character draws such as Dusty Tome.
[Pool(typeof(EventCardPool))]
public sealed class TeamTimeWarp : SpireFriendsCard
{
    public TeamTimeWarp() : base(4, CardType.Skill, CardRarity.Ancient, TargetType.Self, false) { }
    public override CardPoolModel Pool => ModelDb.CardPool<DefectCardPool>();
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override bool IsAllowedInBlitz => false;
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = Owner.Creature.CombatState!;
        var team = combat.Players.Select(p => p.Creature).Where(c => c.IsAlive).ToArray();
        await PowerCmd.Apply<ExtraTurnPower>(choiceContext, team, 1m, Owner.Creature, this);
        if (!team.Any(c => c.GetPower<ExtraTurnPower>() is { Amount: > 0 })) return;
        TeamTimeWarpIntents.Start(combat);
        TeamTimeWarpClock.Play();
    }
}
