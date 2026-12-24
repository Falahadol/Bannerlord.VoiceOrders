using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.Conversation;
using TaleWorlds.CampaignSystem.ViewModelCollection.Map.MapConversation;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace Bannerlord.VoiceOrders;

internal static class Conversation
{
    private const string MissionMovie = "SPConversation";
    private const string MapMovie = "MapConversation";

    public static bool IsInProgress => Campaign.Current?.ConversationManager is { IsConversationInProgress: true };

    public static MissionConversationVM? FocusedScreen =>
        IsInProgress && ScreenManager.FocusedLayer is GauntletLayer layer
            ? ScreenOf(layer.GetMovieIdentifier(MissionMovie)?.DataSource ?? layer.GetMovieIdentifier(MapMovie)?.DataSource)
            : null;

    public static MissionConversationVM? ScreenOf(ViewModel? dataSource) =>
        dataSource switch
        {
            MissionConversationVM screen => screen,
            MapConversationVM { IsBarterActive: false } map => map.DialogController,
            _ => null
        };
}
