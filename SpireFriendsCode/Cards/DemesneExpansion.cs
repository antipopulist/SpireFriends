using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Nodes.Vfx.Cards;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;

namespace SpireFriends.SpireFriendsCode.Cards;

// Sleeve Ace grants this event card. Keep it out of character draws such as Dusty Tome.
[Pool(typeof(EventCardPool))]
public sealed class DemesneExpansion : SpireFriendsCard
{
    public DemesneExpansion() : base(1, CardType.Skill, CardRarity.Ancient, TargetType.Self, false) { }
    public override CardPoolModel Pool => ModelDb.CardPool<NecrobinderCardPool>();
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<Demesne>(IsUpgraded)];
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override bool IsAllowedInBlitz => false;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = CombatState!;
        var team = combat.Players.Where(p => p.Creature.IsAlive).ToArray();
        PlayEffects();
        foreach (var player in team)
        {
            var demesne = combat.CreateCard<Demesne>(player);
            if (IsUpgraded) CardCmd.Upgrade(demesne);
            CardCmd.Enchant<Sown>(demesne, 1);
            await CardPileCmd.AddGeneratedCardToCombat(demesne, PileType.Hand, Owner);
        }
    }

    private static void PlayEffects()
    {
        if (TestMode.IsOn || NGame.Instance?.CurrentRunNode?.GlobalUi is not { } ui) return;
        // Tint only this instance, leaving Nightmare's shared materials untouched.
        var smoke = NSmokyVignetteVfx.Create(new Color(.54f,.08f,.88f,.66f), new Color(1.8f,.18f,3.8f,.33f));
        ui.AddChildSafely(smoke);
        var hands = NNightmareHandsVfx.Create();
        if (hands != null)
        {
            hands.Modulate = new Color(.88f,.42f,1.42f);
            ui.AddChildSafely(hands);
        }
        var settings = SaveManager.Instance.SettingsSave;
        float volume = Mathf.Clamp(settings.VolumeMaster * settings.VolumeSfx, 0f, 1f);
        if (volume <= 0) return;
        var sound = new AudioStreamPlayer {
            Stream = GD.Load<AudioStreamMP3>("res://SpireFriends/effects/demesne_expansion/ghostly.mp3"),
            VolumeDb = ModAudio.AncientVolumeDb(volume)
        };
        ui.AddChild(sound);
        sound.Finished += sound.QueueFree;
        sound.Play(.10f);
    }
}
