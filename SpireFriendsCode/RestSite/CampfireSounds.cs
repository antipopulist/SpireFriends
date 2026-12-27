using System.Threading;
using MegaCrit.Sts2.Core.Audio.Debug;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.TestSupport;

namespace SpireFriends.SpireFriendsCode.RestSite;

internal static class CampfireSounds
{
    internal const string Replicate = "plasma_orb_evoke.mp3";
    internal const string Printer = "res://SpireFriends/effects/fax_machine/printer.wav";
    private const float HammerPitch = 1.189207f; // three semitones up
    private const float MalletPitch = 1f / HammerPitch;

    // Each client's presentation hook plays its own cue on the native SFX bus.
    private static void Play(NRestSiteRoom room, string path, float pitch)
    {
        var voice = new AudioStreamPlayer {
            Stream = PreloadManager.Cache.GetAsset<AudioStream>(path),
            Bus = "SFX", VolumeLinear = ModAudio.Gain, PitchScale = pitch
        };
        room.AddChild(voice);
        voice.Finished += voice.QueueFree;
        voice.Play();
    }

    internal static Task Forge(CancellationToken ct = default)
    {
        if (!TestMode.IsOn && !ct.IsCancellationRequested && NRestSiteRoom.Instance is { } room)
            Play(room, TmpSfx.GetPath(TmpSfx.cardSmith), HammerPitch);
        return Task.CompletedTask;
    }

    internal static async Task Smith(int count, CancellationToken ct = default)
    {
        if (TestMode.IsOn || NRestSiteRoom.Instance is not { } room) return;
        for (int i = 0; i < count; i++)
        {
            if (ct.IsCancellationRequested || NRestSiteRoom.Instance != room) return;
            Play(room, TmpSfx.GetPath(TmpSfx.cardSmith), MalletPitch);
            if (i + 1 < count) await Task.Delay(180, ct);
        }
    }

    internal static Task Fax(CancellationToken ct = default)
    {
        if (!TestMode.IsOn && !ct.IsCancellationRequested && NRestSiteRoom.Instance is { } room)
            Play(room, Printer, 1f);
        return Task.CompletedTask;
    }

    internal static Task Pulse(CancellationToken ct = default)
    {
        if (!TestMode.IsOn && !ct.IsCancellationRequested && NRestSiteRoom.Instance != null)
            NDebugAudioManager.Instance?.Play(Replicate, ModAudio.Gain, PitchVariance.Small);
        return Task.CompletedTask;
    }
}