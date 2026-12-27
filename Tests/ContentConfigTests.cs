using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Configuration;
using SpireFriends.SpireFriendsCode.Cards;
using SpireFriends.SpireFriendsCode.Relics;
using SpireFriends.SpireFriendsCode.Potions;
using SpireFriends.SpireFriendsCode.Events;

public partial class Runner
{
    private void CheckContentConfiguration()
    {
        var config = typeof(SpireFriendsConfig);
        var toggles = config.GetProperties(BindingFlags.Public | BindingFlags.Static).Where(p => p.PropertyType == typeof(bool)).ToArray();
        var originals = toggles.Select(p => p.GetValue(null)).ToArray();
        var policy = config.Assembly.GetType("SpireFriends.SpireFriendsCode.Configuration.ContentSettings")!;
        var capture = AccessTools.Method(policy, "WithHostSettings");
        var enabled = AccessTools.Method(policy, "Enabled", [typeof(AbstractModel), typeof(IRunState)]);
        bool Allowed(AbstractModel model, IRunState run) => (bool)enabled.Invoke(null, [model,run])!;
        List<ModifierModel> Capture() => (List<ModifierModel>)capture.Invoke(null, [Array.Empty<ModifierModel>()])!;
        RunState Run(List<ModifierModel> modifiers) => RunState.CreateForTest([
            Player.CreateForNewRun<Ironclad>(UnlockState.all, 1),
            Player.CreateForNewRun<Silent>(UnlockState.all, 2)], modifiers: modifiers, seed: "CONTENTCONFIG");
        try
        {
            Check(toggles.Length == 43, "Missing content config toggles");
            var contentTypes = config.Assembly.GetTypes().Where(t => !t.IsAbstract && t != typeof(StrawberryGoblin) && t != typeof(PearOni) && t != typeof(TeamTimeWarp) && t != typeof(ShieldWall) && t != typeof(HeartAttack) && t != typeof(ChoicesChoices) && t != typeof(DemesneExpansion) && t != typeof(GrandFestival) &&
                (typeof(SpireFriendsCard).IsAssignableFrom(t) || typeof(SpireFriendsRelic).IsAssignableFrom(t) ||
                 typeof(SpireFriendsPotion).IsAssignableFrom(t) || (typeof(EventModel).IsAssignableFrom(t)))).ToArray();
            Check(contentTypes.Length == toggles.Length && contentTypes.All(t => toggles.Any(p => p.Name == t.Name)),
                "Some mod content has no toggle");
            foreach(var prop in toggles) prop.SetValue(null,true);
            var host = Capture();
            Check(((SpireFriendsContentSettings)host.Single()).DisabledContent == "||", "All-on default differs");
            foreach(var prop in toggles) prop.SetValue(null,false);
            var allOff = Capture();
            var onRun = Run(host);
            var offRun = Run(allOff);
            Check(Allowed(ModelDb.Card<BallParty>(), onRun), "Changing preferences changed an existing run");
            Check(!ModelDb.Card<GreaterReflect>().IsAllowedInRun(offRun), "Disabled Greater Reflect still eligible");
            Check(!ModelDb.Card<LeadByExample>().IsAllowedInRun(offRun), "Disabled Lead by Example still eligible");
            Check(!ModelDb.Card<TrashCompactor>().IsAllowedInRun(offRun), "Disabled Trash Compactor still eligible");
            Check(!ModelDb.Card<SleightOfHand>().IsAllowedInRun(offRun), "Disabled Sleight of Hand still eligible");
            Check(!ModelDb.Card<Ostybound>().IsAllowedInRun(offRun), "Disabled Ostybound still eligible");
            Check(!ModelDb.Card<EvasionTank>().IsAllowedInRun(offRun), "Disabled Evasion Tank still eligible");
            Check(!ModelDb.Card<MinorTeamBuff>().IsAllowedInRun(offRun), "Disabled Minor Team Buff still eligible");
            Check(!ModelDb.Card<BallParty>().IsAllowedInRun(offRun), "Disabled card still eligible");
            Check(!ModelDb.Relic<Martini>().IsAllowed(offRun), "Disabled Martini still eligible");
            Check(!ModelDb.Relic<LootOni>().IsAllowed(offRun), "Disabled relic still eligible");
            Check(!ModelDb.Event<BloodyBallMall>().IsAllowed(offRun), "Disabled event still eligible");
            Check(!Allowed(ModelDb.Potion<OmnimimicPotion>(), offRun), "Disabled Omnimimic Potion still eligible");
            Check(!Allowed(ModelDb.Potion<TheClaw>(), offRun), "Disabled Claw still eligible");
            Check(!Allowed(ModelDb.Potion<MimicPotion>(), offRun), "Disabled Mimic Potion still eligible");
            Check(!Allowed(ModelDb.Potion<BallInAJar>(), offRun), "Disabled potion still eligible");
            Check(ModelDb.Card<TheBall>().IsAllowedInRun(offRun), "Vanilla Ball disabled by mod config");
            Check(Allowed(ModelDb.Card<BallParty>(), Run([])), "Pre-existing saves should remain all-on");
            var serialized = allOff.Single().ToSerializable();
            var writer = new PacketWriter(); serialized.Serialize(writer);
            var reader = new PacketReader(); reader.Reset(writer.Buffer);
            var received = new SerializableModifier(); received.Deserialize(reader);
            var restored = (SpireFriendsContentSettings)ModifierModel.FromSerializable(received);
            Check(restored.DisabledContent == ((SpireFriendsContentSettings)allOff.Single()).DisabledContent,
                "Host snapshot changed during native network/save serialization");
            foreach(var prop in toggles) prop.SetValue(null,true); // Opposite client preferences.
            var clientRun = Run([restored]);
            Check(!Allowed(ModelDb.Card<BallParty>(), clientRun), "Client preferences replaced the host snapshot");
            var powers = (CardModel[])AccessTools.Method(policy,"Powers").Invoke(null,[offRun])!;
            Check(powers.Length == 0, "Disabled powers leaked into generators");
            var cocktail = (PowerballCocktail)ModelDb.Potion<PowerballCocktail>().ToMutable();
            var choices = (List<CardModel>)AccessTools.Method(typeof(PowerballCocktail),"CreateChoices").Invoke(cocktail,[offRun.Players[0]])!;
            Check(choices.Count == 0, "Empty cocktail power pool did not terminate");
            var enabledOnlyParty = (SpireFriendsContentSettings)allOff.Single();
            enabledOnlyParty.DisabledContent = enabledOnlyParty.DisabledContent.Replace("|BallParty|", "|");
            powers = (CardModel[])AccessTools.Method(policy,"Powers").Invoke(null,[offRun])!;
            Check(powers.Length == 1 && powers[0] is BallParty, "Partial power pool ignores individual toggles");
            foreach(var prop in toggles)
            {
                foreach(var other in toggles) other.SetValue(null,true);
                prop.SetValue(null,false);
                var snapshot = (SpireFriendsContentSettings)Capture().Single();
                Check(snapshot.DisabledContent == "|" + prop.Name + "|", "Toggle captures unrelated content: " + prop.Name);
                var type = contentTypes.Single(t => t.Name == prop.Name);
                var run = Run([snapshot]);
                var typedEnabled = AccessTools.Method(policy,"Enabled",[typeof(Type), typeof(IRunState)]);
                Check(!(bool)typedEnabled.Invoke(null,[type,run])!, "Disabled model still allowed: " + prop.Name);
                foreach(var other in contentTypes.Where(t => t != type))
                    Check((bool)typedEnabled.Invoke(null,[other,run])!, "Toggle affected a different model");
            }
            Godot.GD.Print("PASS: 42 content toggles, immutable host policy, network/save snapshot, old-save defaults, eligibility and empty Power pools.");
        }
        finally { for(int i=0;i<toggles.Length;i++) toggles[i].SetValue(null,originals[i]); }
    }
}
