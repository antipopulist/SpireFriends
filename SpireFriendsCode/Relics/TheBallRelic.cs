using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Runs;
using SpireFriends.SpireFriendsCode.Cards;

namespace SpireFriends.SpireFriendsCode.Relics;

[Pool(typeof(SharedRelicPool))]
public sealed class TheBallRelic : SpireFriendsRelic
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;
    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count > 1;

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (player != Owner || Owner.PlayerCombatState?.TurnNumber != 1 || !Owner.Creature.IsAlive) return;
        var card = CreateOpeningPower(combatState);
        if (card == null) return;
        Flash();
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
    }

    internal CardModel? CreateOpeningPower(ICombatState combatState)
    {
        var pool = Configuration.ContentSettings.Powers(Owner.RunState);
        if (pool.Length == 0) return null;
        // One equally weighted draw using the game's synchronized combat RNG.
        var card = combatState.CreateCard(Owner.RunState.Rng.CombatCardGeneration.NextItem(pool)!, Owner);
        card.EnergyCost.SetThisTurn(0);
        return card;
    }
}