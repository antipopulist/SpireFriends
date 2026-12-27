using BaseLib.Config;
using Godot;
using System.Reflection;

namespace SpireFriends.SpireFriendsCode.Configuration;

public sealed class SpireFriendsConfig : SimpleModConfig
{
    [ConfigSection("Cards")]
    public static bool BallParty { get; set; } = true;
    public static bool SplitMyBalls { get; set; } = true;
    public static bool BallStimulation { get; set; } = true;
    public static bool BallsOfSteel { get; set; } = true;
    public static bool MinorTeamBuff { get; set; } = true;
    public static bool LeadByExample { get; set; } = true;
    public static bool SleightOfHand { get; set; } = true;
    public static bool TeamMedic { get; set; } = true;
    public static bool EvasionTank { get; set; } = true;
    public static bool SpitBall { get; set; } = true;
    public static bool CannonBall { get; set; } = true;
    public static bool GreaterReflect { get; set; } = true;
    public static bool StarBall { get; set; } = true;
    public static bool Ostybound { get; set; } = true;
    public static bool DeathBall { get; set; } = true;
    public static bool TrashCompactor { get; set; } = true;
    public static bool Borb { get; set; } = true;
    public static bool LolBall { get; set; } = true;
    [ConfigSection("Relics")]
    public static bool FriendlyFrog { get; set; } = true;
    public static bool TwistedTwig { get; set; } = true;
    public static bool SleeveAce { get; set; } = true;
    public static bool BrokenBranch { get; set; } = true;
    public static bool CorruptedCucumber { get; set; } = true;
    public static bool Tentlet { get; set; } = true;
    public static bool Martini { get; set; } = true;
    public static bool LootGoblin { get; set; } = true;
    public static bool LootOni { get; set; } = true;
    public static bool TheBallRelic { get; set; } = true;
    public static bool SquareWatermelon { get; set; } = true;
    public static bool FaxMachine { get; set; } = true;
    public static bool KlinkHammer { get; set; } = true;
    public static bool SmithsMallet { get; set; } = true;
    public static bool RedSpade { get; set; } = true;
    public static bool CrustyBagel { get; set; } = true;
    public static bool FamilyJewels { get; set; } = true;
    public static bool PackageEnhancement { get; set; } = true;
    [ConfigSection("Events")]
    public static bool BloodyBallMall { get; set; } = true;
    public static bool RelicPotluck { get; set; } = true;
    [ConfigSection("Potions")]
    public static bool TheClaw { get; set; } = true;
    public static bool BallInAJar { get; set; } = true;
    public static bool OmnimimicPotion { get; set; } = true;
    public static bool MimicPotion { get; set; } = true;
    public static bool PowerballCocktail { get; set; } = true;

    internal static readonly PropertyInfo[] Toggles = typeof(SpireFriendsConfig)
        .GetProperties(BindingFlags.Public | BindingFlags.Static)
        .Where(p => p.PropertyType == typeof(bool) && p.CanWrite).OrderBy(p => p.Name, StringComparer.Ordinal).ToArray();
    internal static string Snapshot() => "|" + string.Join("|", Toggles.Where(p => !(bool)p.GetValue(null)!).Select(p => p.Name)) + "|";

    public override void SetupConfigUI(Control optionContainer)
    {
        optionContainer.AddChild(CreateRawLabelControl(
            "Host settings apply to new runs and are saved with the run. Other players use the host's choices.\n" +
            "Off removes future offers and random generation; owned items and fixed card effects still work.\n" +
            "If all four Ball Powers are off, their random-Power relics and potion are also excluded.", 22));
        base.SetupConfigUI(optionContainer);
    }
}
