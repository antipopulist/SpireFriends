using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace SpireFriends.SpireFriendsCode.Powers;

public sealed class FestivalPower : SpireFriendsPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card.Owner.Creature != Owner || card.Pile?.Type != PileType.Hand ||
            card is FranticEscape || card.Type is not (CardType.Curse or CardType.Status)) return;
        await CardCmd.TransformTo<Joy>(card);
    }
}
