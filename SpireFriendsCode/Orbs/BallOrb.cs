using BaseLib.Abstracts;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Orbs;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using SpireFriends.SpireFriendsCode.Powers;

namespace SpireFriends.SpireFriendsCode.Orbs;

public sealed class BallOrb : CustomOrbModel
{
    public decimal Charge { get; private set; }

    public decimal Growth => IsMutable && Owner != null ? Math.Max(0, ModifyOrbValue(2m)) : 2m;
    public override decimal PassiveVal => Growth;
    public override decimal EvokeVal => Charge;
    public override Color DarkenedColor => new("98662c");
    public override string CustomIconPath => "res://SpireFriends/images/relics/the_ball_relic.png";
    public override string CustomSpritePath => "res://scenes/orbs/orb_visuals/dark_orb.tscn";
    public override string CustomChannelSfx => "event:/sfx/characters/defect/defect_dark_channel";

    public override Node2D CreateCustomSprite()
    {
        // Retain the native skeleton/VFX nodes expected by NOrb's animation code.
        var root = GD.Load<PackedScene>(CustomSpritePath).Instantiate<Node2D>();
        root.GetNode<CanvasItem>("SpineSkeleton").Visible = false;
        root.GetNode<GpuParticles2D>("idle_particles").Visible = false;
        var texture = GD.Load<Texture2D>("res://SpireFriends/images/relics/big/the_ball_relic.png");
        root.AddChild(new FloatingBall { Texture = texture, Scale = Vector2.One * (64f / texture.GetWidth()) });
        // A separate foreground emitter keeps sparks outside the opaque Ball
        // sprite and avoids the native Dark orb's hidden particle configuration.
        var spark = new GradientTexture2D
        {
            Width = 12, Height = 12, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f),
            Gradient = new Gradient { Colors = [Colors.White, new Color(1f, 1f, 1f, 0f)] }
        };
        var sparks = new CpuParticles2D
        {
            Name = "BallSparks", Emitting = true, Amount = 24, Lifetime = 1.4,
            Preprocess = 1.4, LocalCoords = true, Texture = spark,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Points,
            EmissionPoints = Enumerable.Range(0, 32).Select(i => Vector2.FromAngle(i * Mathf.Tau / 32f) * 36f).ToArray(),
            Direction = Vector2.Up, Spread = 180f, Gravity = Vector2.Zero,
            InitialVelocityMin = 7f, InitialVelocityMax = 14f,
            ScaleAmountMin = 0.5f, ScaleAmountMax = 0.85f,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
            ColorRamp = new Gradient
            {
                Offsets = [0f, 0.2f, 1f],
                Colors = [new Color(1f, 0.85f, 0.25f, 0f), new Color(1f, 0.85f, 0.3f, 1f), new Color(1f, 0.35f, 0.05f, 0f)]
            }
        };
        root.AddChild(sparks);
        return root;
    }

    public override Task BeforeTurnEndOrbTrigger(PlayerChoiceContext choiceContext) => TriggerPassive(choiceContext, null);
    public override Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertMutable();
        ActivatePassive();

        Charge += Growth;
        NCombatRoom.Instance?.GetCreatureNode(Owner.Creature)?.OrbManager?.UpdateVisuals(OrbEvokeType.None);
        return Task.CompletedTask;
    }

    internal TheBall CreateBall()
    {
        var ball = CombatState.CreateCard<TheBall>(Owner);
        BallPartyDamage.AddDamage(ball, 2m * Charge);
        BallOrbBonuses.AddScaling(ball, Charge);
        return ball;
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext choiceContext)
    {
        var enemies = CombatState.HittableEnemies;
        if (enemies.Count == 0 || !Owner.Creature.IsAlive) return Array.Empty<Creature>();
        var target = Owner.RunState.Rng.CombatTargets.NextItem(enemies)!;
        ActivateEvoke([target]);
        var ball = CreateBall();
        await CardPileCmd.AddGeneratedCardToCombat(ball, PileType.Play, Owner);
        await CardCmd.AutoPlay(choiceContext, ball, target);
        return [target];
    }
}

// Only animate the artwork. Keep the native orb slot and labels anchored.
internal partial class FloatingBall : Sprite2D
{
    private double _phase;

    public override void _Ready() => _phase = GetInstanceId() % 101 * Math.Tau / 101;

    public override void _Process(double delta)
    {
        _phase = (_phase + delta * Math.Tau / 2.8) % (Math.Tau * 2);
        Position = new Vector2(1.25f * (float)Math.Sin(_phase * 1.5), 2.5f * (float)Math.Sin(_phase));
        Rotation = Mathf.DegToRad(4f) * (float)Math.Sin(_phase + 0.8);
    }
}
