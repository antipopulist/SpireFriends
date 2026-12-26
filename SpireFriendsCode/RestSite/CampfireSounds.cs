using System.Threading;
using MegaCrit.Sts2.Core.Audio.Debug;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.TestSupport;

namespace SpireFriends.SpireFriendsCode.RestSite;

internal static class CampfireSounds
{
    internal const string Replicate = "plasma_orb_evoke.mp3";
    // Presentation hooks run once on the acting client and once on each remote
    // client; no broadcast here (which would multiply sounds by player count).
    internal static async Task Smith(int count, CancellationToken ct = default)
    {
        if (TestMode.IsOn) return;
        for (int i = 0; i < count; i++)
        {
            if (ct.IsCancellationRequested || NRestSiteRoom.Instance == null) return;
            NDebugAudioManager.Instance?.Play(TmpSfx.cardSmith, ModAudio.Gain, PitchVariance.Small);
            if (i + 1 < count) await Task.Delay(180, ct);
        }
    }
    internal static async Task Fax(CancellationToken ct = default)
    {
        if (TestMode.IsOn || NRestSiteRoom.Instance is not { } room) return;
        for (int i = 0; i < 3; i++)
        {
            if (ct.IsCancellationRequested || NRestSiteRoom.Instance != room) return;
            SfxCmd.Play("event:/sfx/characters/defect/defect_lightning_evoke", ModAudio.Gain);
            if (i < 2) await Task.Delay(140, ct);
        }
    }

    internal static Task Pulse(CancellationToken ct = default)
    {
        if (!TestMode.IsOn && !ct.IsCancellationRequested && NRestSiteRoom.Instance != null)
            NDebugAudioManager.Instance?.Play(Replicate, ModAudio.Gain, PitchVariance.Small);
        return Task.CompletedTask;
    }
}