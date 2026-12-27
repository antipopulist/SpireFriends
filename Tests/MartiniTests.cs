using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using SpireFriends.SpireFriendsCode.Relics;

public partial class Runner
{
    private void CheckMartini()
    {
        foreach (int count in new[] { 1, 2, 3, 4 })
        {
            var team = Enumerable.Range(1, count).Select(i =>
                Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i)).ToArray();
            var run = RunState.CreateForTest(team, seed: "MARTINI");
            Check(ModelDb.Relic<Martini>().IsAllowed(run) == (count > 1), "Martini multiplayer eligibility");
            if (count == 1) continue;
            var owner = team[0];
            var slots = owner.MaxPotionCount;
            var relic = RelicCmd.Obtain<Martini>(owner).GetAwaiter().GetResult();
            Check(relic.Rarity == RelicRarity.Uncommon && owner.MaxPotionCount == slots + 1, "Martini slot");
            Check(RelicModel.FromSerializable(relic.ToSerializable()) is Martini && owner.MaxPotionCount == slots + 1, "Martini reload");
            RelicCmd.Obtain<Martini>(team[1]).GetAwaiter().GetResult();
            var hp = team.Select(p => p.Creature.MaxHp).ToArray();
            var juice = ModelDb.Potion<FruitJuice>().ToMutable();
            juice.Owner = owner;
            Hook.AfterPotionUsed(run, null, juice, team[1].Creature).GetAwaiter().GetResult();
            Check(team.Select(p => p.Creature.MaxHp).SequenceEqual(hp), "Potion thrown to ally was shared");
            Hook.AfterPotionUsed(run, null, juice, owner.Creature).GetAwaiter().GetResult();
            int amount = team[1].Creature.MaxHp - hp[1];
            Check(amount > 0 && owner.Creature.MaxHp == hp[0], "Martini should only apply extra effects to teammates");
            Check(team.Skip(1).All(p => p.Creature.MaxHp == hp[1] + amount), "Each ally gets exactly one effect");
            team[1].Creature.SetCurrentHpInternal(0);
            Hook.AfterPotionUsed(run, null, juice, owner.Creature).GetAwaiter().GetResult();
            Check(team[1].Creature.MaxHp == hp[1] + amount && team.Skip(2).All(p => p.Creature.MaxHp == hp[1] + 2*amount),
                "Only living allies should receive another effect");
        }
        if (Environment.GetEnvironmentVariable("SPIREFRIENDS_TEST_PACK") != null)
            foreach (string image in new[] { "martini", "martini_outline", "big/martini" })
                Check(Godot.GD.Load<Godot.Texture2D>("res://SpireFriends/images/relics/" + image + ".png") != null, image);
    }
}
