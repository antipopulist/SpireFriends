using System.Reflection;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;

namespace SpireFriends.SpireFriendsCode.Events;

// v0.115 changed Events from IReadOnlyList<EventModel> to IEnumerable<EventModel>.
// Resolve the property at runtime so its binary return-type change cannot break
// unrelated relic pickups or chest entry on either API shape.
internal static class EventSynchronizerCompat
{
    private static readonly PropertyInfo EventsProperty = typeof(EventSynchronizer).GetProperty("Events")
        ?? throw new MissingMemberException(typeof(EventSynchronizer).FullName, "Events");
    internal static IEnumerable<EventModel> CurrentEvents
    {
        get
        {
            var sync = RunManager.Instance?.EventSynchronizer;
            return sync == null ? Array.Empty<EventModel>() :
                (IEnumerable<EventModel>)EventsProperty.GetValue(sync)!;
        }
    }
}
