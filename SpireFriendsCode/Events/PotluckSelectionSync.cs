using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Runs;

namespace SpireFriends.SpireFriendsCode.Events;

public struct PotluckLockedMessage : INetMessage, IPacketSerializable, IRunLocationTargetedMessage
{
    public int[] Indices;
    public RunLocation Location { get; set; }
    public bool ShouldBroadcast => false;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.VeryDebug;
    public bool ShouldBuffer => true;
    public void Serialize(PacketWriter writer)
    {
        writer.Write(Location);
        writer.WriteUInt((uint)Indices.Length, 4);
        foreach (var index in Indices) writer.WriteUInt((uint)index, 4);
    }
    public void Deserialize(PacketReader reader)
    {
        Location = reader.Read<RunLocation>();
        var count = reader.ReadUInt(4);
        if (count > 4) throw new InvalidOperationException("Invalid Potluck player count.");
        Indices = new int[count];
        for (int i = 0; i < Indices.Length; i++) Indices[i] = checked((int)reader.ReadUInt(4));
    }
}

internal static class PotluckSelectionSync
{
    internal static void SendLock(int[] indices)
    {
        var sync = RunManager.Instance.EventSynchronizer;
        var buffer = (RunLocationTargetedMessageBuffer)AccessTools.Field(typeof(EventSynchronizer), "_messageBuffer").GetValue(sync)!;
        RunManager.Instance.NetService.SendMessage(new PotluckLockedMessage { Indices = indices, Location = buffer.CurrentLocation });
    }
    internal static void Receive(PotluckLockedMessage message, ulong senderId)
    {
        if (RunManager.Instance.NetService.Type != NetGameType.Client ||
            !EventSynchronizerCompat.CurrentEvents.Any(e => e is RelicPotluck)) return;
        var task = TaskHelper.RunSafely(RelicPotluck.LockContributions(message.Indices));
        var pending = (List<Task>)AccessTools.Field(typeof(EventSynchronizer), "_pendingOptionTasks")
            .GetValue(RunManager.Instance.EventSynchronizer)!;
        pending.Add(task);
    }
}

[HarmonyPatch]
internal static class PotluckRegisterMessages
{
    private static System.Reflection.MethodBase TargetMethod() => typeof(EventSynchronizer).GetConstructors().Single();
    private static void Postfix(RunLocationTargetedMessageBuffer messageBuffer) =>
        messageBuffer.RegisterMessageHandler<PotluckLockedMessage>(PotluckSelectionSync.Receive);
}
[HarmonyPatch(typeof(EventSynchronizer), nameof(EventSynchronizer.Dispose))]
internal static class PotluckUnregisterMessages
{
    private static void Prefix(RunLocationTargetedMessageBuffer ____messageBuffer) =>
        ____messageBuffer.UnregisterMessageHandler<PotluckLockedMessage>(PotluckSelectionSync.Receive);
}
