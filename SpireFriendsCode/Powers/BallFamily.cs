using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using SpireFriends.SpireFriendsCode.Cards;

namespace SpireFriends.SpireFriendsCode.Powers;

internal static class BallFamily
{
    internal static bool IsBall(CardModel card) => card is TheBall or CannonBall or SpitBall or StarBall or DeathBall or LolBall;
    internal static decimal Value(CardModel card) => card is DeathBall ? card.DynamicVars.Doom.BaseValue : card is SpitBall
        ? card.DynamicVars.Poison.BaseValue : card.DynamicVars.Damage.BaseValue;
}