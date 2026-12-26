using System.Runtime.CompilerServices;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace SpireFriends.SpireFriendsCode.Relics;

[Pool(typeof(SharedRelicPool))]
public sealed class FriendlyFrog : SpireFriendsRelic
{
    private int _combatRewardsSeen;

    // A reward reuses its creation options for Driftwood rerolls. Remember its
    // eligibility before BeforeCombatRewardOffered advances the saved counter.
    // Weak keys do not retain rewards after leaving the reward screen.
    private static readonly ConditionalWeakTable<CardCreationOptions, Dictionary<FriendlyFrog, bool>> Eligibility = new();

    public override RelicRarity Rarity => RelicRarity.Uncommon;
    public override bool ShowCounter => true;
    public override int DisplayAmount => CombatRewardsSeen % 2;

    [SavedProperty]
    public int CombatRewardsSeen
    {
        get => _combatRewardsSeen;
        set
        {
            AssertMutable();
            _combatRewardsSeen = value;
            InvokeDisplayAmountChanged();
        }
    }

    protected override bool IsAllowedInternal(IRunState runState) =>
        runState.Players.Count > 1 && ModelDb.Relic<LastingCandy>().IsAllowed(runState);

    // Run after ordinary reward modifiers, including Lasting Candy, so the
    // bonus cannot duplicate a card that one of those modifiers just added.
    public override bool TryModifyCardRewardOptionsLate(
        Player player, List<CardCreationResult> rewardOptions, CardCreationOptions creationOptions)
    {
        if (player != Owner || player.RunState.Players.Count < 2 ||
            creationOptions.Source != CardCreationSource.Encounter ||
            !creationOptions.Flags.HasFlag(CardCreationFlags.IsCardReward) ||
            !creationOptions.Flags.HasFlag(CardCreationFlags.IsFromCombat) ||
            creationOptions.Flags.HasFlag(CardCreationFlags.NoModifyHooks) ||
            creationOptions.CardPools.Count == 0)
            return false;

        var eligibility = Eligibility.GetOrCreateValue(creationOptions);
        if (!eligibility.TryGetValue(this, out bool eligible))
        {
            eligible = CombatRewardsSeen % 2 == 1;
            eligibility.Add(this, eligible);
        }
        if (!eligible || rewardOptions.Any(r => r.ModifyingRelics.Contains(this)))
            return false;

        var existing = rewardOptions.SelectMany(r => new[] { r.originalCard.Id, r.Card.Id }).ToHashSet();
        // These pools belong ONLY to the bonus roll. Never mutate the incoming
        // creationOptions, the character pool, or the normal reward slots.
        CardPoolModel[] pools = [player.Character.CardPool, ModelDb.CardPool<ColorlessCardPool>()];
        bool BonusFilter(CardModel card) =>
            card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly &&
            card.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare &&
            !existing.Contains(card.Id) &&
            (creationOptions.CardPoolFilter?.Invoke(card) ?? true);

        var bonusOptions = new CardCreationOptions(
            pools, CardCreationSource.Other, creationOptions.RarityOdds, BonusFilter)
            .WithFlags(CardCreationFlags.NoModifyHooks | CardCreationFlags.NoCardPoolModifications |
                       (creationOptions.Flags & CardCreationFlags.NoUpgrades));
        if (creationOptions.RngOverride is { } rng)
            bonusOptions.WithRngOverride(rng);

        // An exhausted/filtered custom pool should never softlock the reward.
        var candidates = bonusOptions.GetPossibleCards(player).ToList();
        if (candidates.Count == 0)
            return false;

        // Roll Rare versus non-Rare using the original reward's base odds.
        // Common and Uncommon share one bucket: a mod adding the only Common
        // must not give that single card the entire Common rarity probability.
        // Uniform rewards already give every eligible card equal weight.
        if (creationOptions.RarityOdds != CardRarityOddsType.Uniform)
        {
            bool chooseRare = player.PlayerOdds.CardRarity.RollWithBaseOdds(creationOptions.RarityOdds) == CardRarity.Rare;
            var selected = candidates.Where(c => (c.Rarity == CardRarity.Rare) == chooseRare).ToList();
            if (selected.Count == 0)
                selected = candidates; // Preserve a usable reward if one bucket is empty.
            var selectedIds = selected.Select(c => c.Id).ToHashSet();
            bonusOptions.WithFilter(c => BonusFilter(c) && selectedIds.Contains(c.Id));
        }
        // The rarity roll was already consumed above. Pick uniformly within
        // the selected bucket while retaining CardFactory's upgrade handling.
        bonusOptions.WithRarityOdds(CardRarityOddsType.Uniform);

        CardCreationResult bonus = CardFactory.CreateForReward(player, 1, bonusOptions).Single();
        bonus.ModifyCard(bonus.Card, this);
        rewardOptions.Add(bonus);
        return true;
    }

    public override Task BeforeCombatRewardOffered(RewardsSet rewards, CombatRoom room)
    {
        if (rewards.Player != Owner || Owner.RunState.Players.Count < 2 ||
            !rewards.Rewards.OfType<CardReward>().Any())
            return Task.CompletedTask;

        if (CombatRewardsSeen % 2 == 1)
            Flash();
        CombatRewardsSeen++;
        return Task.CompletedTask;
    }
}
