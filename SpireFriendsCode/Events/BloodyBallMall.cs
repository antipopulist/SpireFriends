using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.ValueProps;
using SpireFriends.SpireFriendsCode.Relics;
namespace SpireFriends.SpireFriendsCode.Events;
public sealed class BloodyBallMall : CustomEventModel
{
    private const int UpgradeCost = 14;
    private const string LocPrefix = "SPIREFRIENDS-BLOODY_BALL_MALL";
    private static string MallOptionKey(string option) => $"{LocPrefix}.pages.INITIAL.options.{option}";
    private LocString MallPage(string page) => L10NLookup($"{LocPrefix}.pages.{page}.description");
    public override LocString InitialDescription => MallPage("INITIAL");

    private CardModel? _ballPrice, _upgradePrice;
    private int _rerolls;
    private int RerollCost => 3 + _rerolls;
    public override string CustomInitialPortraitPath => "res://SpireFriends/images/events/bloody_ball_mall-v1.png";
    public override bool IsAllowed(IRunState runState) => Configuration.ContentSettings.Enabled(this, runState)
        && runState.CurrentActIndex is 1 or 2 && runState.Players.Count > 1;
    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        RollOffers();
        return Offers();
    }
    private void RollOffers()
    {
        // Event RNG gives deterministic choices on all peers and during replay.
        var prices = Owner!.Deck.Cards.Where(c => c.IsRemovable).ToArray();
        _ballPrice = PickDifferent(prices, _ballPrice);
        _upgradePrice = PickDifferent(prices, _upgradePrice);
    }
    private CardModel? PickDifferent(CardModel[] cards, CardModel? previous)
    {
        if (cards.Length == 0) return null;
        var alternatives = cards.Where(c => c != previous).ToArray();
        return Rng.NextItem(alternatives.Length > 0 ? alternatives : cards);
    }
    private IReadOnlyList<EventOption> Offers()
    {
        var regular = OfferedBall();
        var upgradeBase = ModelDb.Card<TheBall>();
        var preview = upgradeBase.ToMutable();
        preview.UpgradeInternal();
        preview.FinalizeUpgradeInternal();
        var ballOption = TradeOption("BALL", _ballPrice, regular, () => Buy(_ballPrice, regular, false));
        var upgradedOption = TradeOption("UPGRADED", _upgradePrice, preview, () => Buy(_upgradePrice, upgradeBase, true))
            .ThatDoesDamage(UpgradeCost);
        upgradedOption.Description.Add("Cost", UpgradeCost);
        var reroll = new EventOption(this, _ballPrice == null ? null : Reroll,
            MallOptionKey("REROLL")).ThatDoesDamage(RerollCost);
        reroll.Description.Add("Cost", RerollCost);
        return [ballOption, upgradedOption, reroll, new EventOption(this, Reject, MallOptionKey("REJECT"))];
    }
    private EventOption TradeOption(string key, CardModel? price, CardModel reward, Func<Task> buy)
    {
        if (price == null) return new EventOption(this, null, MallOptionKey("EMPTY"));
        var option = new EventOption(this, buy, MallOptionKey(key),
            HoverTipFactory.FromCard(price), HoverTipFactory.FromCard(reward));
        option.Description.Add("Price", price.Title);
        option.Description.Add("Reward", reward.Title);
        return option;
    }
    private CardModel OfferedBall()
    {
        var card = FamilyJewels.BallFor(Owner!.Character);
        return Configuration.ContentSettings.Enabled(card, Owner.RunState) ? card : ModelDb.Card<TheBall>();
    }
    private async Task Buy(CardModel? price, CardModel reward, bool upgraded)
    {
        if (price == null || !Owner!.Deck.Cards.Contains(price) || !price.IsRemovable) return;
        await CardPileCmd.RemoveFromDeck(price);
        var card = Owner.RunState.CreateCard(reward, Owner);
        if (upgraded) CardCmd.Upgrade(card);
        var added = await CardPileCmd.Add(card, PileType.Deck);
        CardCmd.PreviewCardPileAdd(added);
        if (upgraded) await PayHp(UpgradeCost);
        SetEventFinished(MallPage("TRADE"));
    }
    private async Task Reroll()
    {
        await PayHp(RerollCost);
        _rerolls++;
        if (!Owner!.Creature.IsAlive)
        {
            SetEventFinished(L10NLookup("GENERIC.youAreDead.description"));
            return;
        }
        RollOffers();
        SetEventState(MallPage("REROLL"), Offers());
    }
    private Task PayHp(int amount) => CreatureCmd.Damage(new ThrowingPlayerChoiceContext(),
        Owner!.Creature, amount, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
    private Task Reject()
    {
        SetEventFinished(MallPage("REJECT"));
        return Task.CompletedTask;
    }
}
