using SpireFriends.SpireFriendsCode.Cards;
using SpireFriends.SpireFriendsCode.Relics;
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
    private void CheckSleeveAceText()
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

            foreach (string dir in Directory.GetDirectories("../SpireFriends/localization"))
            {
                var tables = new Dictionary<string,LocTable>();
                foreach (string table in new[]{"cards","relics"})
                {
                    var data = JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(dir,table+".json")))!;
                    tables[table] = new LocTable(table,data.ToDictionary(k=>k.Key.Replace("SPIREFRIENDS-",""),k=>k.Value));
                }
                AccessTools.Field(typeof(LocManager), "_tables").SetValue(loc,tables);
                var ace = (SleeveAce)ModelDb.Relic<SleeveAce>().ToMutable();
                string fallback = ace.DynamicDescription.GetFormattedText();
                Check(!fallback.Contains("{") && fallback.Length>5, "Sleeve Ace fallback "+dir);
                foreach (CardModel card in new CardModel[]{ModelDb.Card<ShieldWall>(),ModelDb.Card<HeartAttack>(),ModelDb.Card<TeamTimeWarp>(),ModelDb.Card<ChoicesChoices>(),ModelDb.Card<DemesneExpansion>(),ModelDb.Card<GrandFestival>()})
                {
                    ace.SleeveCardId = card.Id.Entry;
                    var name = "[gold]"+card.Title+"[/gold]";
                    var offer = ace.DynamicEventDescription.GetFormattedText();
                    var restored = RelicModel.FromSerializable(ace.ToSerializable());
                    var pickup = restored.DynamicDescription.GetFormattedText();
                    Check(offer.Contains(name) && pickup.Contains(name) && offer!=pickup && !offer.Contains("{"), $"Sleeve Ace {dir} {name}: {offer} / {pickup}");
                }
            }
        }
        finally
        {
            instance.SetValue(null,previous);
            formatter.SetValue(null,previousFormatter);
        }
    }
}

