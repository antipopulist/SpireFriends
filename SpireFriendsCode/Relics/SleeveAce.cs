using BaseLib.Utils;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Runs;
using SpireFriends.SpireFriendsCode.Cards;

namespace SpireFriends.SpireFriendsCode.Relics;

[Pool(typeof(SharedRelicPool))]
public sealed class SleeveAce : SpireFriendsRelic
{
    public override RelicRarity Rarity => RelicRarity.Ancient;
    public override bool HasUponPickupEffect => true;
    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count > 1;

    internal static CardModel? CardFor(CharacterModel? character)
    {
        var type = character?.GetType();
        if (type == typeof(Ironclad)) return ModelDb.Card<ShieldWall>();
        if (type == typeof(Silent)) return ModelDb.Card<HeartAttack>();
        if (type == typeof(Defect)) return ModelDb.Card<TeamTimeWarp>();
        if (type == typeof(Regent)) return ModelDb.Card<ChoicesChoices>();
        if (type == typeof(Necrobinder)) return ModelDb.Card<DemesneExpansion>();
        if (type == typeof(Fool)) return ModelDb.Card<GrandFestival>();
        return null;
    }

    // Orobas builds the offer before assigning the relic an owner.
    protected override IEnumerable<DynamicVar> CanonicalVars => [new StringVar("AncientCard", "")];
    private CardModel? _preview;
    internal CardModel? Preview
    {
        get => _preview;
        set
        {
            AssertMutable();
            _preview = value;
            ((StringVar)DynamicVars["AncientCard"]).StringValue = value?.Title ?? "";
        }
    }

    // Save the ID, so the title uses the current language on reload.
    [SavedProperty]
    public string SleeveCardId
    {
        get => Preview?.Id.Entry ?? "";
        set => Preview = string.IsNullOrEmpty(value) ? null : ModelDb.GetById<CardModel>(new ModelId("CARD", value));
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            var card = Preview ?? (IsCanonical ? null : CardFor(Owner?.Character));
            if (card != null) yield return HoverTipFactory.FromCard(card);
        }
    }

    public override async Task AfterObtained()
    {
        if (CardFor(Owner.Character) is not { } model) return;
        Preview = model;
        var card = Owner.RunState.CreateCard(model, Owner);
        var added = await CardPileCmd.Add(card, PileType.Deck);
        CardCmd.PreviewCardPileAdd(added);
    }
}
