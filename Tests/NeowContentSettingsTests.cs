using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Configuration;

public partial class Runner
{
    private void CheckNeowContentSettings()
    {
        foreach (var count in new[] { 1, 2, 3, 4 })
        foreach (var disabled in new[] { "||", "|CrustyBagel|BallParty|" })
        for (uint seed = 0; seed < 30; seed++)
        {
            (string[], string) Offers(bool withSettings)
            {
                var players = Enumerable.Range(1, count).Select(i =>
                    Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i)).ToList();
                var settings = (SpireFriendsContentSettings)ModelDb.GetById<ModifierModel>(
                    ModelDb.GetId<SpireFriendsContentSettings>()).ToMutable();
                settings.DisabledContent = disabled;
                var run = RunState.CreateForTest(players, modifiers: withSettings ? [settings] : [], seed: "NEOW_SETTINGS");
                var neow = (Neow)ModelDb.Event<Neow>().ToMutable();
                AccessTools.Property(typeof(EventModel), "Owner").SetValue(neow, players[0]);
                AccessTools.Property(typeof(EventModel), "Rng").SetValue(neow, new Rng(seed));
                var options = (IReadOnlyList<EventOption>)AccessTools.Method(typeof(Neow), "GenerateInitialOptions").Invoke(neow, null)!;
                Check(options.Count == 3 && options.All(o => o.Relic != null), "Settings suppressed Neow relic choices");
                Check(run.Modifiers.Count == (withSettings ? 1 : 0), "Neow mutated saved settings");
                if (withSettings) Check(settings.DisabledContent == disabled, "Neow changed content toggles");
                if (count == 1 || (withSettings && disabled.Contains("|CrustyBagel|")))
                    Check(options.All(o => o.Relic is not SpireFriends.SpireFriendsCode.Relics.CrustyBagel), "Bagel offered when excluded");
                return (options.Select(o => o.Relic!.Id.ToString()).ToArray(), neow.InitialDescription.LocEntryKey);
            }
            var baseline = Offers(false);
            var configured = Offers(true);
            if (disabled == "||" || count == 1)
                Check(baseline.Item1.SequenceEqual(configured.Item1), "Settings changed seeded Neow choices");
            Check(baseline.Item2 == configured.Item2, "Settings changed Neow introduction");
        }
        foreach (var count in new[] { 1, 2, 4 })
        {
            (string[], string) CustomOffers(bool withSettings)
            {
                var players = Enumerable.Range(1, count).Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i)).ToList();
                var real = ModelDb.GetById<ModifierModel>(ModelDb.GetId<MegaCrit.Sts2.Core.Models.Modifiers.AllStar>()).ToMutable();
                var settings = ModelDb.GetById<ModifierModel>(ModelDb.GetId<SpireFriendsContentSettings>()).ToMutable();
                var run = RunState.CreateForTest(players, modifiers: withSettings ? [real, settings] : [real]);
                var neow = (Neow)ModelDb.Event<Neow>().ToMutable();
                AccessTools.Property(typeof(EventModel), "Owner").SetValue(neow, players[0]);
                AccessTools.Property(typeof(EventModel), "Rng").SetValue(neow, new Rng(1));
                var options = (IReadOnlyList<EventOption>)AccessTools.Method(typeof(Neow), "GenerateInitialOptions").Invoke(neow, null)!;
                Check(run.Modifiers.Contains(real), "Neow removed genuine modifier");
                return (options.Select(o => o.GetType().Name + ":" + o.Relic?.Id).ToArray(), neow.InitialDescription.LocEntryKey);
            }
            var before = CustomOffers(false);
            var after = CustomOffers(true);
            Check(before.Item1.Length > 0 && before.Item1.SequenceEqual(after.Item1) && before.Item2 == after.Item2,
                "Settings changed genuine custom-modifier rewards/introduction");
        }
        Godot.GD.Print("PASS: Neow settings regression, solo and 2-4 players, seeded choices, introduction and preserved snapshot.");
    }
}
