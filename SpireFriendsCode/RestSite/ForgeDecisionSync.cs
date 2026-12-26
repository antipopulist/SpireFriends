using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Runs;

namespace SpireFriends.SpireFriendsCode.RestSite;

// The card owner decides whether the upgrade actually happened. The Forge owner
// records that result as a native player choice, so replays use the same outcome.
public struct ForgeDecisionMessage : INetMessage, IPacketSerializable, IRunLocationTargetedMessage
{
    public uint OwnerSlot;
    public uint ChoiceId;
    public bool Accepted;
    public RunLocation Location { get; set; }
    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.VeryDebug;
    public bool ShouldBuffer => true;
    public void Serialize(PacketWriter writer)
    {
        writer.Write(Location);
        writer.WriteUInt(OwnerSlot);
        writer.WriteUInt(ChoiceId);
        writer.WriteUInt(Accepted ? 1u : 0u, 1);
    }
    public void Deserialize(PacketReader reader)
    {
        Location = reader.Read<RunLocation>();
        OwnerSlot = reader.ReadUInt();
        ChoiceId = reader.ReadUInt();
        Accepted = reader.ReadUInt(1) != 0;
    }
}

internal static class ForgeDecisionSync
{
    private sealed record Pending(ulong Target, TaskCompletionSource<bool> Completion);
    private static readonly Dictionary<(uint, uint), Pending> PendingDecisions = new();
    private static uint Slot(Player owner) => (uint)owner.RunState.Players.ToList().IndexOf(owner);

    internal static Task<bool> Expect(Player owner, Player target, uint choiceId)
    {
        var completion = new TaskCompletionSource<bool>();
        PendingDecisions.Add((Slot(owner), choiceId), new(target.NetId, completion));
        return completion.Task;
    }

    internal static void Send(Player owner, uint choiceId, bool accepted)
    {
        var sync = RunManager.Instance.RestSiteSynchronizer;
        var buffer = (RunLocationTargetedMessageBuffer)AccessTools.Field(typeof(RestSiteSynchronizer), "_messageBuffer").GetValue(sync)!;
        RunManager.Instance.NetService.SendMessage(new ForgeDecisionMessage
        { OwnerSlot = Slot(owner), ChoiceId = choiceId, Accepted = accepted, Location = buffer.CurrentLocation });
    }

    internal static void Receive(ForgeDecisionMessage message, ulong senderId)
    {
        var key = (message.OwnerSlot, message.ChoiceId);
        if (!PendingDecisions.TryGetValue(key, out var pending) || pending.Target != senderId) return;
        PendingDecisions.Remove(key);
        pending.Completion.TrySetResult(message.Accepted);
    }

    internal static void Clear()
    {
        foreach (var pending in PendingDecisions.Values) pending.Completion.TrySetCanceled();
        PendingDecisions.Clear();
    }
}

[HarmonyPatch]
internal static class ForgeRegisterMessages
{
    private static System.Reflection.MethodBase TargetMethod() => typeof(RestSiteSynchronizer).GetConstructors().Single();
    private static void Postfix(RunLocationTargetedMessageBuffer messageBuffer) =>
        messageBuffer.RegisterMessageHandler<ForgeDecisionMessage>(ForgeDecisionSync.Receive);
}

[HarmonyPatch(typeof(RestSiteSynchronizer), nameof(RestSiteSynchronizer.Dispose))]
internal static class ForgeUnregisterMessages
{
    private static void Prefix(RunLocationTargetedMessageBuffer ____messageBuffer)
    {
        ____messageBuffer.UnregisterMessageHandler<ForgeDecisionMessage>(ForgeDecisionSync.Receive);
        ForgeDecisionSync.Clear();
    }
}
