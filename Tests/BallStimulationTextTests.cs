using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Powers;

public partial class Runner
{
    private void CheckBallStimulationText()
    {
        // Use the actual game formatter and Harmony-patched description getter,
        // with isolated tables so these tests never read/write player settings.
        var instance = AccessTools.Property(typeof(LocManager), nameof(LocManager.Instance));
        var previous = instance.GetValue(null);
        var formatter = AccessTools.Field(typeof(LocManager), "_smartFormatter");
        var previousFormatter = formatter.GetValue(null);
        var loc = (LocManager)RuntimeHelpers.GetUninitializedObject(typeof(LocManager));
        instance.SetValue(null, loc);
        AccessTools.Property(typeof(LocManager), nameof(LocManager.CultureInfo)).SetValue(loc, CultureInfo.GetCultureInfo("en"));
        AccessTools.Method(typeof(LocManager), "LoadLocFormatters").Invoke(loc, null);
        try
        {
            void SetLanguage(string lang)
            {
                var data = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText($"../SpireFriends/localization/{lang}/cards.json"))!;
                data["SPIT_BALL.description"] = data["SPIREFRIENDS-SPIT_BALL.description"];
                data["BALL_STIMULATION.description"] = data["SPIREFRIENDS-BALL_STIMULATION.description"];
                data["THE_BALL.description"] = "Deal {Damage:diff()} damage.\nIncrease this card's damage by {Increase:diff()} this combat and give it to a random ally.";
                AccessTools.Field(typeof(LocManager), "_tables").SetValue(loc, new Dictionary<string, LocTable> { ["cards"] = new LocTable("cards", data) });
            }
            SetLanguage("eng");
            var p1 = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
            var p2 = Player.CreateForNewRun<Ironclad>(UnlockState.all, 2);
            var run = RunState.CreateForTest([p1, p2], seed: "DIETTEXT");
            var combat = new CombatState(runState: run);
            foreach (var p in new[] { p1, p2 }) { combat.AddPlayer(p); p.ResetCombatState(); }
            var ball = combat.CreateCard<TheBall>(p1);
            string Description(CardModel c) => c.GetDescriptionForPile(PileType.Hand);
            string baseline = Description(ball);
            Check(!baseline.Contains("Draw "), "Bonus text appeared before Power played");
            var power = (BallStimulationPower)ModelDb.Power<BallStimulationPower>().ToMutable();
            power.ApplyInternal(p1.Creature, 1, silent: true);
            Check(!power.IsVisible, "Diet buff icon must be hidden");
            string energy = Description(ball).Split("\n").Last();
            Check(energy.StartsWith("Gain [img]res://images/packed/sprite_fonts/") && energy.EndsWith("_energy_icon.png[/img].") && Description(ball)==baseline+"\n"+energy, "Base Stimulation should only give Energy");
            var upgrade = AccessTools.Method(typeof(BallStimulationPower), "AddUpgradedStack");
            upgrade.Invoke(power, null);
            Check(Description(ball).EndsWith(energy + "\nDraw [blue]1[/blue] card."), "Upgraded Stimulation order");
            power.SetAmount(2, silent: true);
            Check(Description(ball).Split("_energy_icon.png").Length==3 && Description(ball).EndsWith("Draw [blue]1[/blue] card."), "Mixed stacks must show 2 energy and 1 draw");
            upgrade.Invoke(power, null);
            const string energySuffix = "Draw [blue]2[/blue] cards.";
            ball.UpgradeInternal(); ball.FinalizeUpgradeInternal();
            Check(Description(ball).Contains("15") && Description(ball).EndsWith(energySuffix), "The Ball+ lost native text or appended bonuses");
            var generated = combat.CreateCard<TheBall>(p1);
            var clone = (TheBall)ball.CreateClone();
            Check(Description(generated).Contains("Draw [blue]2[/blue] cards."), "New Ball missing bonus text");
            Check(Description(clone).EndsWith(energySuffix), "Cloned Ball missing bonus text");
            Check(Description(clone).Split("Draw ").Length == 2, "Clone duplicated appended text");
            ball.GiveToAnotherPlayer(p2);
            Check(!Description(ball).Contains("Draw "), "Description used previous owner's buff");
            ball.GiveToAnotherPlayer(p1);
            var deckBall = run.CreateCard<TheBall>(p1);
            Check(!deckBall.GetDescriptionForPile(PileType.Deck).Contains("Draw "), "Combat buff leaked onto permanent deck card");
            Check(!ModelDb.Card<TheBall>().GetDescriptionForPile(PileType.None).Contains("Draw "), "Combat buff leaked onto canonical Ball");
            foreach (var lang in new[] { "deu", "eng", "esp", "fra", "ind", "ita", "jpn", "kor", "pol", "ptb", "rus", "spa", "tha", "tur", "zhs", "zht" })
            {
                SetLanguage(lang);
                var dietCard = combat.CreateCard<SpireFriends.SpireFriendsCode.Cards.BallStimulation>(p1);
                Check(Description(dietCard).Contains("_energy_icon.png"), "Base Stimulation must show energy bonus: " + lang);
                dietCard.UpgradeInternal(); dietCard.FinalizeUpgradeInternal();
                Check(Description(dietCard).Contains("_energy_icon.png[/img]") && !Description(dietCard).Contains("{energyPrefix"), "Upgraded Diet energy icon formatting: " + lang);
                string text = Description(generated);
                Check(text.Contains("[blue]2[/blue]") && text.Contains("_energy_icon.png[/img]") && !text.Contains("{Cards") && !text.Contains("{Energy"), "Unformatted bonus text in " + lang);
            }
            SetLanguage("eng");
            var steel = (BallsOfSteelPower)ModelDb.Power<BallsOfSteelPower>().ToMutable();
            steel.ApplyInternal(p1.Creature, 1, silent: true);
            var spit = combat.CreateCard<SpireFriends.SpireFriendsCode.Cards.SpitBall>(p1);
            spit.DynamicVars.Poison.BaseValue = 33;
            foreach (var language in new[] { "deu", "eng", "esp", "fra", "ind", "ita", "jpn", "kor", "pol", "ptb", "rus", "spa", "tha", "tur", "zhs", "zht" })
            {
                SetLanguage(language);
                string spitText = Description(spit);
                Check(spitText.Contains("33") && spitText.Contains("[blue]7[/blue]") && spitText.Contains("_energy_icon.png[/img]") && !spitText.Contains("{Poison"), "Spit Ball live description " + language);
            }
            SetLanguage("eng");
            Check(Description(spit).Contains("Draw [blue]2[/blue] cards."), "Spit Ball draw text");
            generated.DynamicVars.Damage.BaseValue = 33;
            Check(Description(generated).EndsWith("Gain [blue]7[/blue] Block."), "Steel text must round 6.6 to 7");
            generated.DynamicVars.Damage.BaseValue = 32;
            Check(Description(generated).EndsWith("Gain [blue]6[/blue] Block."), "Steel text must round 6.4 to 6");
            AccessTools.Method(typeof(BallsOfSteelPower), "AddUpgradedStack").Invoke(steel, null);
            Check(Description(generated).EndsWith("Gain [blue]11[/blue] Block."), "Steel+ flat bonus after rounding");
            steel.RemoveInternal();
            generated = combat.CreateCard<TheBall>(p1);
            power.RemoveInternal();
            Check(Description(generated) == baseline, "Bonus text stayed after Power removed");
        }
        finally
        {
            instance.SetValue(null, previous);
            formatter.SetValue(null, previousFormatter);
        }
        Godot.GD.Print("PASS: Ball Stimulation text: native description patch, recipient icon hidden, singular/plural/mixed stacks, upgrades, clones, ownership, removal, deck isolation and all 16 languages");
    }
}
