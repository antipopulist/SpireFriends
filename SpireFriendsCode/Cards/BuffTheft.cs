using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Afflictions;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.ValueProps;
using SpireFriends.SpireFriendsCode.Selection;

namespace SpireFriends.SpireFriendsCode.Cards;

internal sealed class BuffTheft(Player owner, int limit, SleightOfHand? card = null)
{
    internal Player Owner { get; } = owner;
    internal bool ForSelf => card == null;
    private int Limit { get; } = limit;
    internal enum Gift { Protected, Transfer, Cap, Thorns }

    // Keep the list explicit. A new monster or mod can use a visible buff to manage
    // revivals, a player's missing cards, or other state that must survive until death.
    internal static Gift Rule(PowerModel power) => power switch
    {
        HardToKillPower or HardenedShellPower => Gift.Cap,
        StrengthPower or DexterityPower or ArtifactPower or ThornsPower or VigorPower or
        RitualPower or IntangiblePower or PlatingPower or HighVoltagePower or
        TerritorialPower or SlipperyPower or SoarPower or SuckPower or CrabRagePower or
        NemesisPower => Gift.Transfer,
        // Phase transitions, paired boss positioning, and scripted countdowns must
        // stay with their encounter. Some are independent of the displayed amount.
        AdaptablePower or InfestedPower or StockPower or AsleepPower or SteamEruptionPower or WitheringPresencePower or
        BackAttackLeftPower or BackAttackRightPower or BattlewornDummyTimeLimitPower or
        EscapeArtistPower or HatchPower or FlutterPower or SlumberPower => Gift.Protected,
        BurrowedPower or CurlUpPower or ExplosivePower or GalvanicPower or
        EnragePower or PainfulStabsPower or PaperCutsPower or PersonalHivePower or RampartPower or
        RavenousPower or VitalSparkPower => Gift.Thorns,
        ThieveryPower when power.DynamicVars.Gold.BaseValue == 0 => Gift.Thorns,
        _ => Gift.Protected
    };

    internal bool Eligible(PowerModel p) => p.Amount > 0 && p.TypeForCurrentAmount == PowerType.Buff
        && (p is not BurrowedPower || (p.Owner.Monster is Tunneler && p.Owner.Block > 0))
        // IsVisible depends on the local viewer. Use the caster on every peer instead.
        && (p.Target?.Player == null || p.Target.Player == Owner) && Rule(p) != Gift.Protected;

    internal int Take(PowerModel p) => Rule(p) == Gift.Cap || p.StackType == PowerStackType.Single
        ? p.Amount : Math.Min(Limit, p.Amount);

    internal (int Taken, int Granted) PreviewTransfer(PowerModel power)
    {
        int taken = Take(power);
        return (taken, Rule(power) == Gift.Thorns ? Limit : taken);
    }

    internal async Task Transfer(PlayerChoiceContext context, Creature enemy, PowerModel power, Creature recipient)
    {
        if (!enemy.IsAlive || !enemy.Powers.Contains(power) || !Eligible(power) ||
            recipient.Player == null || (recipient.Player == Owner) != ForSelf || !recipient.IsAlive) return;
        var rule = Rule(power);
        var (take, amount) = PreviewTransfer(power);
        var gift = rule == Gift.Thorns ? ModelDb.Power<ThornsPower>() : ModelDb.GetById<PowerModel>(power.Id);
        if (power is BurrowedPower)
        {
            // Break Block while the native listener is still attached. It stuns the
            // Tunneler, sets Bite as its next move and removes Burrowed itself.
            await CreatureCmd.LoseBlock(context, enemy, enemy.Block, Owner.Creature);
            if (enemy.Powers.Contains(power)) return;
        }
        else if (take == power.Amount) await PowerCmd.Remove(power);
        else if (power.AllowNegative) power.SetAmount(power.Amount - take);
        else await PowerCmd.ModifyAmount(context, power, -take, Owner.Creature, card);

        if (power is GalvanicPower && Owner.Creature.CombatState is { } combat)
        {
            // Galvanic deals damage from its current Amount, but Galvanized stores
            // a separate display value on each Power card, even after removal.
            int damage = combat.Enemies.Where(e => e.IsAlive).Sum(e => e.GetPower<GalvanicPower>()?.Amount ?? 0);
            foreach (var card in combat.Players.SelectMany(p => p.PlayerCombatState?.AllCards ?? [])
                .Where(c => c.Affliction is Galvanized).ToArray())
            {
                if (damage == 0) CardCmd.ClearAffliction(card);
                else card.Affliction!.Amount = damage;
            }
        }

        if (!recipient.IsAlive) return;
        var existing = recipient.Powers.FirstOrDefault(p => p.Id == gift.Id);
        if (existing != null && rule == Gift.Cap)
        {
            // A lower ceiling is stronger. Never add two ceilings together.
            existing.SetAmount(Math.Min(existing.Amount, amount));
            return;
        }
        if (existing != null && gift.StackType == PowerStackType.Single) return;
        await PowerCmd.Apply(context, gift.ToMutable(), recipient, amount, Owner.Creature, card);
    }

    internal async Task Steal(PlayerChoiceContext choiceContext, Creature enemy)
    {
        var powers = enemy.Powers.Where(Eligible).ToArray();
        Player[] allies = ForSelf ? [Owner] : Owner.Creature.CombatState!.Players.Where(p => p != Owner && p.Creature.IsAlive).ToArray();
        if (powers.Length > 0 && allies.Length > 0)
        {
            var choice = await SleightPicker.Choose(choiceContext, this, powers, allies);
            if (choice >= 0 && choice < powers.Length * allies.Length)
            {
                var power = powers[choice / allies.Length];
                var ally = allies[choice % allies.Length].Creature;
                if (enemy.IsAlive && enemy.Powers.Contains(power) && Eligible(power) && ally.IsAlive)
                {
                    await SleightGrab.Play(Owner.Creature, enemy, power, ally);
                    await Transfer(choiceContext, enemy, power, ally);
                }
            }
        }
        else if (enemy.IsAlive && Owner.Creature.IsAlive)
            await SleightGrab.Play(Owner.Creature, enemy);
    }
}
