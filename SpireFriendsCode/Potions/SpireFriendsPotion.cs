using BaseLib.Abstracts;
using BaseLib.Extensions;
using SpireFriends.SpireFriendsCode.Extensions;

namespace SpireFriends.SpireFriendsCode.Potions;

public abstract class SpireFriendsPotion : CustomPotionModel
{
    public override bool PassesCustomUsabilityCheck => Owner.RunState.Players.Count > 1;
    private string FileName => Id.Entry.RemovePrefix().ToLowerInvariant();
    public override string CustomPackedImagePath => $"res://SpireFriends/images/potions/{FileName}.png";
    public override string CustomPackedOutlinePath => $"res://SpireFriends/images/potions/{FileName}_outline.png";
    public override string CustomLargeImagePath => $"res://SpireFriends/images/potions/big/{FileName}.png";
}
