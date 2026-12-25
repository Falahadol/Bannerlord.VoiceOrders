using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public static class DiscussionDoor
{
    public const string RoomState = "lord_talk_speak_diplomacy_2";

    public const string PeacefulDoor = "main_option_discussions_3";
    public const string WayBack = "hero_special_request";

    private static readonly HashSet<string> Doors = new() { PeacefulDoor, "main_option_discussions_4", "547" };

    public static TalkOption? FindIn(IEnumerable<TalkOption> options) =>
        options.FirstOrDefault(option => Doors.Contains(option.Id) && option.Answer.IsAvailable);

    public static IReadOnlyList<TalkOption> Open(IReadOnlyList<TalkOption> visible, TalkOption door, IEnumerable<TalkOption> room) =>
        visible
            .Concat(room.Where(option => option.Id != WayBack).Select(option => option.BehindDoor(door)))
            .ToList();
}
