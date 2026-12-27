using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;

namespace SpireFriends.SpireFriendsCode.Cards;

[Pool(typeof(ColorlessCardPool))]
public sealed class LeadByExample : SpireFriendsCard
{
    public LeadByExample() : base(1, CardType.Skill, CardRarity.Rare, TargetType.AnyAlly) { }
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<ImitationLearningPower>(2m)];

    protected override void OnUpgrade() => DynamicVars[nameof(ImitationLearningPower)].UpgradeValueBy(1m);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var ally = cardPlay.Target;
        if (ally?.Player == null || ally.Player == Owner || !ally.IsAlive) return;
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        // The recipient owns Imitation Learning. PlayerTarget is the player being copied.
        var amount = DynamicVars[nameof(ImitationLearningPower)].BaseValue;
        var existing = ally.Powers.OfType<ImitationLearningPower>().FirstOrDefault(p => p.PlayerTarget == Owner);
        if (existing != null)
        {
            await PowerCmd.ModifyAmount(choiceContext, existing, amount, Owner.Creature, this);
            return;
        }

        var link = await PowerCmd.Apply<ImitationLearningPower>(choiceContext, ally, amount, Owner.Creature, this);
        if (link != null) link.PlayerTarget = Owner;
    }
}
