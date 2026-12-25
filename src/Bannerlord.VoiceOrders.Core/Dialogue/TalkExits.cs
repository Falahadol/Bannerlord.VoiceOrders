using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public static class TalkExits
{
    private static readonly HashSet<string> Farewells = new()
    {
        "common_encounter_fight",
        "player_caravan_nevermind",
        "caravan_talk_leave",
        "blacksmith_leave",
        "disbanding_leaderless_party_answer_2",
        "player_is_leaving_neutral_or_friendly",
        "player_is_leaving_enemy_polite",
        "player_is_leaving_enemy_prisoner",
        "patrol_talk_start_leave",
        "mercenary_recruit_reject",
        "village_farmer_leave",
        "workshop_4",
        "workshop_30",
        "alley_talk_start_player_owned_alley_manager_answer_5",
        "alley_start_3",
        "arena_master_leave",
        "taverngamehost_player_reject",
        "player_run_along_children",
        "town_or_village_player",
        "prison_guard_talk_end",
        "player_ask_for_permission_to_enter_lords_hall_2",
        "tavernkeeper_talk_to_leave",
        "tavernmaid_leave",
        "talk_bard_player_leave",
        "vo_squad_leave"
    };

    private static readonly HashSet<string> WaysBack = new() { DiscussionDoor.WayBack, "lord_talk_ask_something_2_4" };

    public static bool IsFarewell(TalkOption option) => IsFarewell(option.Id);

    public static bool IsFarewell(string? optionId) => optionId is not null && Farewells.Contains(optionId);

    public static TalkOption? FindWayBack(IEnumerable<TalkOption> visible) =>
        visible.FirstOrDefault(option => WaysBack.Contains(option.Id) && option.Answer.IsAvailable);
}
