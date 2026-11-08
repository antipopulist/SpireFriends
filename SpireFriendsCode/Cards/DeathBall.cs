using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;

namespace SpireFriends.SpireFriendsCode.Cards;

[Pool(typeof(NecrobinderCardPool))]
public sealed class DeathBall : SpireFriendsCard
{
    private decimal _extraDoom;
    public DeathBall() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<DoomPower>(15m), new DynamicVar("Increase", 15m)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<DoomPower>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<DoomPower>(choiceContext, cardPlay.Target, DynamicVars.Doom.BaseValue, Owner.Creature, this);
        AddDoomScaling(DynamicVars["Increase"].BaseValue);
    }

    internal void AddDoomScaling(decimal amount)
    {
        AssertMutable();
        DynamicVars.Doom.BaseValue += amount;
        _extraDoom += amount;
    }

    protected override CardLocation GetResultLocationForCardPlay()
    {
        var result = base.GetResultLocationForCardPlay();
        if (CombatState == null) return result;
        var recipients = CombatState.GetTeammatesOf(Owner.Creature)
            .Where(c => c.IsAlive && c.IsPlayer && c.Player != Owner).ToList();
        if (recipients.Count == 0) return result;
        result.player = Owner.RunState.Rng.CombatTargets.NextItem(recipients)!.Player!;
        if (result.pileType == PileType.Discard)
        {
            result.pileType = PileType.Draw;
            result.position = CardPilePosition.Random;
        }
        return result;
    }

    protected override void OnUpgrade() => DynamicVars["Increase"].UpgradeValueBy(5m);
    protected override void AfterDowngraded()
    {
        base.AfterDowngraded();
        DynamicVars.Doom.BaseValue += _extraDoom;
    }
}