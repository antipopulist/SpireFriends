using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Cards;

public partial class Runner
{
    private static readonly List<(Creature Target, decimal Amount)> MedicHeals = new();
    private static bool CaptureMedicHeal(Creature creature, decimal amount, ref Task __result)
    {
        MedicHeals.Add((creature, amount));
        __result = Task.CompletedTask;
        return false;
    }
    private void CheckTeamMedic()
    {
        var harmony = new Harmony("SpireFriends.TeamMedicTests");
        var heal = AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.Heal));
        harmony.Patch(heal, prefix: new HarmonyMethod(typeof(Runner), nameof(CaptureMedicHeal)));
        try
        {
            foreach (int count in new[] { 2, 3, 4 })
            {
                var players = Enumerable.Range(1, count).Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i)).ToList();
                var run = RunState.CreateForTest(players, seed: "MEDIC");
                var combat = new CombatState(runState: run);
                foreach (var p in players) { combat.AddPlayer(p); p.ResetCombatState(); }
                foreach (var actor in players)
                foreach (bool upgrade in new[] { false, true })
                {
                    var card = combat.CreateCard<TeamMedic>(actor);
                    if (upgrade) { card.UpgradeInternal(); card.FinalizeUpgradeInternal(); }
                    Check(card.EnergyCost.GetResolved() == 0 && card.Type == CardType.Skill && card.Rarity == CardRarity.Uncommon, "Medic stats");
                    Check(card.TargetType == TargetType.AnyAlly && card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly, "Medic targeting and eligibility");
                    var location = (CardLocation)AccessTools.Method(typeof(CardModel), "GetResultLocationForCardPlay").Invoke(card, null)!;
                    Check(location.pileType == PileType.Exhaust, "Medic must Exhaust on play, upgraded too");
                    foreach (var recipient in players)
                    {
                        MedicHeals.Clear();
                        var play = new CardPlay { Card = card, Player = actor, Target = recipient.Creature, ResultPile = PileType.Exhaust,
                            Resources = default, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
                        ((Task)AccessTools.Method(typeof(TeamMedic), "OnPlay").Invoke(card, [new ThrowingPlayerChoiceContext(), play])!).GetAwaiter().GetResult();
                        if (actor == recipient) Check(MedicHeals.Count == 0, "Medic healed its caster");
                        else Check(MedicHeals.Count == 1 && MedicHeals[0] == (recipient.Creature, upgrade ? 8m : 6m), "Wrong recipient or healing amount");
                    }
                }
            }
            foreach (var lang in new[] { "deu", "eng", "esp", "fra", "ind", "ita", "jpn", "kor", "pol", "ptb", "rus", "spa", "tha", "tur", "zhs", "zht" })
            {
                var data = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText($"../SpireFriends/localization/{lang}/cards.json"))!;
                Check(!string.IsNullOrWhiteSpace(data["SPIREFRIENDS-TEAM_MEDIC.title"]) && data["SPIREFRIENDS-TEAM_MEDIC.description"].Contains("{Heal:diff()}"), "Medic localization " + lang);
            }
        }
        finally { harmony.Unpatch(heal, HarmonyPatchType.Prefix, harmony.Id); }
        Godot.GD.Print("PASS: Team Medic: 2-4 players, selected teammate only, no self-heal, 6/8 HP, 0 energy, Exhaust both versions, multiplayer-only and 16 languages");
    }
}
