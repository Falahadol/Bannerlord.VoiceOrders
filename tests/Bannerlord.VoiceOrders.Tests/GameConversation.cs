using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.ViewModelCollection.Conversation;
using TaleWorlds.CampaignSystem.ViewModelCollection.Map.MapConversation;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ScreenSystem;

namespace Bannerlord.VoiceOrders.Tests;

internal sealed class GameConversation : IDisposable
{
    private const string WaitsForClick = "_isProcessingOption";

    private readonly ConversationManager _manager = Internals.CreateWithoutEngine<ConversationManager>()
        .With("IsConversationInProgress", true)
        .With("_conversationAgents", new List<IAgent>())
        .With("CurOptions", OptionsThatStopTheEngine());
    private readonly MissionConversationVM _screen = Internals.CreateWithoutEngine<MissionConversationVM>();
    private readonly MapConversationVM _map = Internals.CreateWithoutEngine<MapConversationVM>();

    public GameConversation()
    {
        Internals.SetStatic(typeof(Campaign), "Current", Internals.CreateWithoutEngine<Campaign>().With("ConversationManager", _manager));
        _map.With("_dialogController", _screen);
        _screen.With("_conversationManager", _manager).With(WaitsForClick, true);
        Offer();
        ShowInMission();
    }

    public MissionConversationVM Screen => _screen;

    public List<string> Clicked { get; } = new();

    public int PagesTurned => Internals.Read<bool>(_screen, WaitsForClick) ? 0 : 1;

    public void Offer(params ConversationItemVM[] items)
    {
        var answers = new MBBindingList<ConversationItemVM>();
        foreach (var item in items)
        {
            answers.Add(item);
        }

        _screen.With("_answerList", answers);
    }

    public ConversationItemVM Item(string text, bool isEnabled = true, string hint = "") =>
        Internals.CreateWithoutEngine<ConversationItemVM>()
            .With("_itemText", text)
            .With("_isEnabled", isEnabled)
            .With("_optionHint", new HintViewModel(new TextObject(hint)))
            .With("ActionWihIntIndex", new Action<int>(_ => Clicked.Add(text)));

    public void TalkTo(Occupation occupation, bool isHero, MobileParty? party = null)
    {
        var character = Internals.CreateWithoutEngine<CharacterObject>().With("_occupation", occupation);
        if (isHero)
        {
            character.With("_heroObject", Internals.CreateWithoutEngine<Hero>().With("Occupation", occupation));
        }

        var agent = (IAgent)Stub.Of(typeof(IAgent), new Dictionary<string, Func<object?[], object?>> { ["get_Character"] = _ => character });
        _manager.With("_conversationAgents", new List<IAgent> { agent }).With("_conversationParty", party);
    }

    public void ShowInMission() => Focus(("SPConversation", _screen));

    public void ShowOnMap(bool isBarterActive = false) => Focus(("MapConversation", _map.With("_isBarterActive", isBarterActive)));

    public void CoverWithAnotherLayer() => Focus(("EscapeMenu", Internals.CreateWithoutEngine<MissionConversationVM>()));

    public void ChooseWithoutMissionTick() => _screen.With("<SelectedAnOptionOrLinkThisFrame>k__BackingField", true);

    public void OfferIds(params string[] ids) =>
        _manager.With("CurOptions", ids.Select(id => new ConversationSentenceOption { Id = id }).ToList());

    public void ShowReplyTo(int index)
    {
        _manager.LastSelectedButtonIndex = index;
        _manager.With("CurOptions", OptionsThatStopTheEngine());
        Offer();
    }

    public void Resume() => _manager.With("IsConversationInProgress", true);

    public void End() => _manager.With("IsConversationInProgress", false);

    public void Dispose()
    {
        Internals.SetStatic(typeof(Campaign), "Current", null);
        Internals.SetStatic(typeof(ScreenManager), "FocusedLayer", null);
    }

    private static List<ConversationSentenceOption> OptionsThatStopTheEngine() => new() { default, default };

    private static void Focus(params (string Movie, ViewModel DataSource)[] movies)
    {
        var identifiers = new MBList<GauntletMovieIdentifier>();
        identifiers.AddRange(movies.Select(movie => (GauntletMovieIdentifier)Activator.CreateInstance(
            typeof(GauntletMovieIdentifier), BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { movie.Movie, movie.DataSource }, null)));
        Internals.SetStatic(typeof(ScreenManager), "FocusedLayer", Internals.CreateWithoutEngine<GauntletLayer>().With("_movieIdentifiers", identifiers));
    }
}
