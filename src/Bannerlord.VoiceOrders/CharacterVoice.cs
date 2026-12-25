using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Engine;

namespace Bannerlord.VoiceOrders;

internal static class CharacterVoice
{
    private const BindingFlags AnyMember = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public static bool IsPlaying => CampaignMission.Current is { } mission && FindSound(mission) is { } sound && sound.IsPlaying();

    private static SoundEvent? FindSound(object mission) =>
        ReadField(mission, "_soundEvent")
        ?? (mission.GetType().GetProperty("ConversationTableau", AnyMember)?.GetValue(mission) is { } tableau ? ReadField(tableau, "_conversationSoundEvent") : null);

    private static SoundEvent? ReadField(object owner, string name) => owner.GetType().GetField(name, AnyMember)?.GetValue(owner) as SoundEvent;
}
