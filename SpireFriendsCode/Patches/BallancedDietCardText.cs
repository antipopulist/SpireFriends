using HarmonyLib;
using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards;
using SpireFriends.SpireFriendsCode.Powers;

namespace SpireFriends.SpireFriendsCode.Patches;

[HarmonyPatch]
internal static class BallancedDietCardText
{
    private static MethodBase TargetMethod() => AccessTools.GetDeclaredMethods(typeof(CardModel))
        .Single(m => m.Name == "GetDescriptionForPile" && m.GetParameters().Length == 3);

    private static void Postfix(CardModel __instance, ref string __result)
    {
        string text = GetBonusText(__instance);
        if (text.Length > 0) __result += "\n" + text;
    }

    internal static string GetBonusText(CardModel card)
    {
        if (!BallFamily.IsBall(card) || !card.IsMutable || card.Owner == null) return "";
        var combat = card.CombatState ?? card.Owner.Creature.CombatState;
        // Exclude permanent deck cards and collection/reward previews. Combat
        // copies and combat upgrade previews should show the live owner's bonus.
        if (combat == null || (card.CombatState == null && !combat.ContainsCard(card))) return "";
        var power = card.Owner.Creature.GetPower<BallancedDietPower>();
        if (!card.Owner.Creature.IsAlive) return "";
        string text = "";
        if (power != null && power.Amount > 0)
        {
            var draw = new LocString("cards", "SPIREFRIENDS-BALLANCED_DIET.ballDraw");
            draw.Add("Cards", power.Amount);
            text = draw.GetFormattedText();
            decimal energy = power.DynamicVars["BonusEnergy"].BaseValue;
            if (energy > 0)
            {
                var gain = new LocString("cards", "SPIREFRIENDS-BALLANCED_DIET.ballEnergy");
                gain.Add(new MegaCrit.Sts2.Core.Localization.DynamicVars.EnergyVar((int)energy) { ColorPrefix = MegaCrit.Sts2.Core.Helpers.EnergyIconHelper.GetPrefix(card) });
                text += "\n" + gain.GetFormattedText();
            }
        }
        var steel = card.Owner.Creature.GetPower<BallsOfSteelPower>();
        if (steel != null && steel.Amount > 0)
        {
            var block = new LocString("cards", "SPIREFRIENDS-BALLS_OF_STEEL.ballBlock");
            block.Add("Block", steel.BlockFor(card));
            if (text.Length > 0) text += "\n";
            text += block.GetFormattedText();
        }
        return text;
    }

    internal static void RefreshHand(Player? player)
    {
        if (player?.PlayerCombatState == null) return;
        foreach (var ball in player.PlayerCombatState.Hand.Cards.Where(BallFamily.IsBall))
            NCard.FindOnTable(ball)?.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
    }
}
