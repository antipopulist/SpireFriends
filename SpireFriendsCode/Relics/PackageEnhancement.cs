using BaseLib.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Runs;
using SpireFriends.SpireFriendsCode.Cards;

namespace SpireFriends.SpireFriendsCode.Relics;

[Pool(typeof(SharedRelicPool))]
public sealed class PackageEnhancement : SpireFriendsRelic
{
    public override RelicRarity Rarity => RelicRarity.Ancient;
    public override bool HasUponPickupEffect => true;
    protected override bool IsAllowedInternal(IRunState runState) => runState.Players.Count > 1;
    internal static CardModel[] PowerOptions => [ModelDb.Card<BallParty>(), ModelDb.Card<SplitMyBalls>(), ModelDb.Card<BallStimulation>(), ModelDb.Card<BallsOfSteel>()];

    public override async Task AfterObtained()
    {
        var options = Configuration.ContentSettings.Powers(Owner.RunState);
        if (options.Length == 0) return;
        int count = Math.Min(2, Owner.Deck.Cards.Count(c => c.IsTransformable));
        if (count == 0) return;
        var selected = (await CardSelectCmd.FromDeckForTransformation(Owner,
            new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt, count),
            c => new CardTransformation(c, options))).ToList();
        foreach (var original in selected)
        {
            var model = Owner.PlayerRng.Transformations.NextItem(options)!;
            var replacement = Owner.RunState.CreateCard(model, Owner);
            await CardCmd.Transform(original, replacement);
        }
    }
}
