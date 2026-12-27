using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.ValueProps;

namespace SpireFriends.SpireFriendsCode.Cards;

[Pool(typeof(FoolCardPool))]
public sealed class LolBall : SpireFriendsCard
{
    private decimal _extraDamage;
    private Player? _passRecipient;

    public LolBall() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(5m, ValueProp.Move), new DynamicVar("Increase", 3m)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<Joy>()];

    public override string BetaPortraitPath => PortraitPath;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        // Split copies retain earned damage, but not the original play's target player.
        _passRecipient = null;
    }

    internal void AddDamageScaling(decimal amount)
    {
        AssertMutable();
        DynamicVars.Damage.BaseValue += amount;
        _extraDamage += amount;
    }

    protected override CardLocation GetResultLocationForCardPlay()
    {
        var result = base.GetResultLocationForCardPlay();
        _passRecipient = null;
        if (CombatState == null) return result;
        var recipients = CombatState.GetTeammatesOf(Owner.Creature)
            .Where(c => c.IsAlive && c.IsPlayer && c.Player != Owner).ToList();
        if (recipients.Count == 0) return result;
        // The game asks for this location before OnPlay, including for autoplay.
        // Choose once so the Ball and the Joy go to the same teammate, and replayed
        // effects do not consume another random target roll.
        _passRecipient = Owner.RunState.Rng.CombatTargets.NextItem(recipients)!.Player!;
        result.player = _passRecipient;
        if (result.pileType == PileType.Discard)
        {
            result.pileType = PileType.Draw;
            result.position = CardPilePosition.Random;
        }
        return result;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay)
            .Targeting(cardPlay.Target).WithHitFx("vfx/vfx_attack_blunt").Execute(choiceContext);
        AddDamageScaling(DynamicVars["Increase"].BaseValue);
        if (_passRecipient is { Creature.IsAlive: true } recipient && CombatState != null)
            await CardPileCmd.AddGeneratedCardToCombat(CombatState.CreateCard<Joy>(recipient), PileType.Hand, Owner);
    }

    protected override void OnUpgrade() => DynamicVars["Increase"].UpgradeValueBy(2m);
    protected override void AfterDowngraded()
    {
        base.AfterDowngraded();
        DynamicVars.Damage.BaseValue += _extraDamage;
    }
}
