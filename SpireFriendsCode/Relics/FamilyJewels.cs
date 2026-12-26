using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Runs;
using SpireFriends.SpireFriendsCode.Cards;

namespace SpireFriends.SpireFriendsCode.Relics;

[Pool(typeof(SharedRelicPool))]
public sealed class FamilyJewels : SpireFriendsRelic
{
    public override RelicRarity Rarity => RelicRarity.Ancient;
    public override bool HasUponPickupEffect => true;
    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count > 1;

    internal static CardModel BallFor(CharacterModel character) => character switch
    {
        Ironclad => ModelDb.Card<CannonBall>(),
        Silent => ModelDb.Card<SpitBall>(),
        Defect => ModelDb.Card<Borb>(),
        Necrobinder => ModelDb.Card<DeathBall>(),
        Regent => ModelDb.Card<StarBall>(),
        Fool => ModelDb.Card<LolBall>(),
        _ => ModelDb.Card<TheBall>()
    };

    internal static bool IsEligibleStrike(CardModel card) => card.Rarity == CardRarity.Basic && card.Tags.Contains(CardTag.Strike) && card.IsTransformable;

    public override async Task AfterObtained()
    {
        var model = BallFor(Owner.Character);
        var transforms = Owner.Deck.Cards
            .Where(IsEligibleStrike)
            .Select(c => new CardTransformation(c, Owner.RunState.CreateCard(model, Owner))).ToList();
        await CardCmd.Transform(transforms, null);
    }
}
