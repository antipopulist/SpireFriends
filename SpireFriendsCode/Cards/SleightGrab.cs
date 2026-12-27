using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using SpireFriends.SpireFriendsCode.Patches;

namespace SpireFriends.SpireFriendsCode.Cards;

internal sealed partial class SleightGrab : Node2D
{
    // Accents in thieving_hopper_steal, in seconds from the start of playback.
    private const float Grab = .90f, Carry = 1.12f, Handoff = 1.70f, Finish = 2.08f;
    private ulong _started;
    private Vector2 _tip, _wrist;
    private float _open;
    private Sprite2D? _icon;
    private Vector2 _start, _end;
    private float _age;

    internal static async Task Play(Creature caster, Creature enemy, PowerModel? power = null, Creature? recipient = null)
    {
        if (TestMode.IsOn || NCombatRoom.Instance is not { } room) return;
        SleightGrab? fx = null;
        try
        {
            if (room.GetCreatureNode(caster) is not { } actor ||
                room.GetCreatureNode(enemy) is not { } from) return;
            var to = recipient == null ? null : room.GetCreatureNode(recipient);
            if (power != null && to == null) return;
            fx = new SleightGrab { ZIndex = 70, ProcessPriority = 100 };
            room.CombatVfxContainer.AddChild(fx);
            fx.Transform = fx.GetParent<CanvasItem>().GetGlobalTransformWithCanvas().AffineInverse();
            var icon = power == null ? null : TeamPowerIcons.FindIcon(power);
            fx._start = icon != null ? icon.GetGlobalTransformWithCanvas() * (icon.Size * .5f)
                : from.Hitbox.GetGlobalTransformWithCanvas() * (from.Hitbox.Size * new Vector2(.5f, power == null ? .5f : 1f));
            fx._end = to == null ? fx._start : to.Hitbox.GetGlobalTransformWithCanvas() * (to.Hitbox.Size * .45f);
            // Anchor at the shoulder facing the target, including reversed encounters.
            var box = actor.Hitbox;
            var transform = box.GetGlobalTransformWithCanvas();
            float side = (transform.AffineInverse() * fx._start).X >= box.Size.X * .5f ? .72f : .28f;
            fx._wrist = transform * (box.Size * new Vector2(side, .42f));
            if (power != null)
            {
                fx._icon = new Sprite2D { Texture = power.Icon, Visible = false };
                fx.AddChild(fx._icon);
            }
            fx._started = Time.GetTicksMsec();
            SfxCmd.Play("event:/sfx/enemy/enemy_attacks/thieving_hopper/thieving_hopper_steal");
            // Match real-time audio even when combat animations are sped up.
            var timer = fx.GetTree().CreateTimer(power == null ? Grab : Handoff, ignoreTimeScale: true);
            await room.ToSignal(timer, SceneTreeTimer.SignalName.Timeout);
        }
        catch (Exception e)
        {
            GD.PushWarning($"SpireFriends Sleight of Hand animation: {e.Message}");
            if (IsInstanceValid(fx)) fx!.QueueFree();
        }
    }

    public override void _Process(double delta)
    {
        _age = (Time.GetTicksMsec() - _started) / 1000f;
        if (_age >= Finish) { QueueFree(); return; }
        float reach = Mathf.SmoothStep(.14f, Grab, _age);
        float travel = Mathf.SmoothStep(Carry, Handoff, _age);
        float retract = Mathf.SmoothStep(_icon == null ? Carry : Handoff, _icon == null ? Handoff : Finish, _age);
        Vector2 point = _wrist.Lerp(_start, reach).Lerp(_end, travel)
            - new Vector2(0, 110f * Mathf.Sin(travel * Mathf.Pi));
        _tip = point.Lerp(_wrist, retract);
        _open = 1f - Mathf.SmoothStep(Grab - .12f, Grab + .04f, _age)
            + Mathf.SmoothStep(Handoff - .06f, Handoff + .08f, _age);
        QueueRedraw();
        if (_icon == null) return;
        _icon.Visible = _age >= Grab;
        _icon.Position = point;
        float impact = Mathf.SmoothStep(Handoff - .06f, Handoff + .08f, _age);
        _icon.Scale = Vector2.One * ((44f + 20f * travel + 36f * impact) / _icon.Texture.GetWidth());
        _icon.Modulate = new Color(1, 1, 1, 1 - Mathf.SmoothStep(Handoff + .05f, Finish, _age));
    }

    // The Hopper's extended antenna renders as a hairline at combat scale.
    // Keep the jaws anchored to the same point as the icon throughout the grab.
    public override void _Draw()
    {
        float distance = _tip.DistanceTo(_wrist);
        if (distance < 2f) return;
        float size = Math.Min(1f, distance / 105f);
        var ink = new Color("191329");
        var axis = (_tip - _wrist).Normalized();
        var normal = axis.Orthogonal();
        var cuff = _tip - axis * (52f * size);
        var length = _wrist.DistanceTo(cuff);
        int count = Math.Max(3, (int)(length / 26));
        var curve = new Vector2[count + 1];
        for (int i = 0; i <= count; i++)
        {
            float t = (float)i / count;
            curve[i] = _wrist.Lerp(cuff, t) + normal * (Mathf.Sin(t * Mathf.Pi) * Math.Min(1f, length / 340f)
                * (38f + 24f * Mathf.Sin(t * 7f - _age * 7f)));
        }
        DrawPolyline(curve, ink, 21 * size, true);
        DrawPolyline(curve, new Color("575536"), 14 * size, true);
        DrawPolyline(curve, new Color("b9b64b"), 6 * size, true);
        for (int i = 1; i < count; i++)
            DrawLine(curve[i] - normal * (8f * size), curve[i] + normal * (8f * size), ink, 4 * size, true);

        foreach (int side in new[] { -1, 1 })
        {
            DrawSetTransform(cuff, axis.Angle() + side * _open * .42f, new Vector2(1, side) * size);
            Vector2[] jaw = [new(-14, 0), new(0, 24), new(32, 43), new(66, 39),
                new(85, 16), new(58, 26), new(37, 23), new(15, 3), new(-14, 0)];
            DrawColoredPolygon(jaw[..^1], new Color(side < 0 ? "dad445" : "aaa32c"));
            DrawColoredPolygon([new(0, 24), new(32, 43), new(66, 39), new(85, 16),
                new(60, 32), new(32, 33)], new Color("fff08e"));
            DrawPolyline(jaw, ink, 5, true);
        }
        DrawSetTransform(cuff, axis.Angle(), Vector2.One * size);
        DrawCircle(Vector2.Zero, 23, ink);
        DrawCircle(Vector2.Zero, 18, new Color("96882b"));
        DrawCircle(Vector2.Zero, 12, ink);
        DrawCircle(Vector2.Zero, 8, new Color("ffa52b"));
        DrawCircle(new Vector2(-2,-3), 3, Colors.White);
        DrawSetTransform(Vector2.Zero);
    }
}
