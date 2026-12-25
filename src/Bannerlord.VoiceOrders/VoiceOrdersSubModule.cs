using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Director;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Settings;
using Bannerlord.VoiceOrders.Core.Speech;
using Bannerlord.VoiceOrders.Events;
using Bannerlord.VoiceOrders.Sieges;
using Newtonsoft.Json;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.ModuleManager;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace Bannerlord.VoiceOrders;

public sealed class VoiceOrdersSubModule : MBSubModuleBase
{
    private const string ModuleId = "Bannerlord.VoiceOrders";
    private const string EventsFolderName = "Events";
    private const string SettingsFileName = "settings.json";
    private const string NotDoneFileName = "VoiceOrdersNotDone.txt";
    private const string JournalFileName = "VoiceOrdersLog.txt";
    private const long MaxJournalBytes = 1024 * 1024;

    private static readonly TimeSpan InterpretationTimeout = TimeSpan.FromSeconds(20);

    private readonly NoticePanel _notices = new();
    private readonly HttpClient _http = new(new HttpClientHandler { UseProxy = false });
    private readonly JournalFile _notDoneFile = new(() => FindPath(NotDoneFileName), MaxJournalBytes, GameLog.Show);
    private readonly JournalFile _journalFile = new(() => FindPath(JournalFileName), MaxJournalBytes, GameLog.Show);
    private ITalkKey? _talkKey;
    private SpeechInterpreter? _interpreter;
    private IVoice? _voice;
    private MicrophoneControl? _microphoneControl;
    private ConversationWarmUp? _conversationWarmUp;
    private FarewellPages? _farewells;
    private ModelServers? _servers;
    private StoryTeller? _storyTeller;
    private int? _directorIntervalDays;
    private string? _startupProblem;
    private bool _isMenuShown;

    protected override void OnSubModuleLoad()
    {
        base.OnSubModuleLoad();
        GameLog.Shown += _notices.Add;

        try
        {
            var path = Path.Combine(ModuleHelper.GetModuleFullPath(ModuleId), SettingsFileName);
            var settings = VoiceOrdersSettings.Parse(File.ReadAllText(path));
            if (settings.StartServersScript is { } script)
            {
                _servers = new ModelServers(new[] { settings.WhisperUrl, settings.QwenUrl }, new PowerShellScript(script).Run, GameLog.Show);
                _ = _servers.StartMissing();
            }

            var qwen = new QwenClient(_http, settings.QwenUrl);
            _storyTeller = qwen.TellStoryAsync;
            _directorIntervalDays = settings.DirectorIntervalDays;
            _interpreter = new SpeechInterpreter(
                new WhisperClient(_http, settings.WhisperUrl, GameLanguage.ReadCode),
                qwen,
                InterpretationTimeout);
            var talks = new TalkJournal(_journalFile.Write, () => DateTime.Now);
            var key = new KeyboardTalkKey(ReadTalkKey(settings));
            if (settings.MicrophoneMode != MicrophoneMode.PushToTalk)
            {
                var microphone = new MicrophoneSwitch(new HandsFreeListening(OpenMicrophone, GameLog.Show, _interpreter.StartTranscribing));
                _microphoneControl = new MicrophoneControl(microphone, key, IsTyping, new MicrophoneIcon());
                var keyword = new Keyword(settings.Keyword);
                _voice = new HandsFreeVoice(microphone, _interpreter, keyword, settings.MicrophoneMode, SpokenTalk.HandsFree(new ConversationLord(), _interpreter, keyword, settings.MicrophoneMode, GameLog.Show, talks), new SpokenPages(_interpreter, keyword, settings.MicrophoneMode, talks), () => CharacterVoice.IsPlaying);
            }
            else
            {
                _talkKey = key;
                _voice = CreateConversationVoice(_interpreter, key, talks);
            }

            var clock = Stopwatch.StartNew();
            _farewells = new FarewellPages(() => clock.Elapsed, () => CharacterVoice.IsPlaying);
            _conversationWarmUp = new ConversationWarmUp(_interpreter.WarmUpForAnswersAsync);
        }
        catch (Exception exception) when (exception is IOException or JsonException or NotSupportedException or ArgumentException)
        {
            _startupProblem = exception.Message;
        }
    }

    protected override void OnBeforeInitialModuleScreenSetAsRoot()
    {
        base.OnBeforeInitialModuleScreenSetAsRoot();
        GameLog.Show(_startupProblem is null ? "loaded" : $"disabled, {_startupProblem}");
        _isMenuShown = true;
    }

    protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
    {
        base.OnGameStart(game, gameStarterObject);
        if (gameStarterObject is CampaignGameStarter starter)
        {
            var meetings = LordMeetings.FollowNewCampaign();
            HuntCampaign.Follow(starter, meetings, _journalFile.Write);
            if (_directorIntervalDays is { } intervalDays && _storyTeller is { } tell)
            {
                FollowNewCampaign(meetings, intervalDays, tell);
            }
        }
    }

    protected override void OnApplicationTick(float dt)
    {
        base.OnApplicationTick(dt);
        if (_isMenuShown)
        {
            _servers?.Tick();
            _notices.Tick();
            RealisticBattleButtons.Hide();
        }

        _conversationWarmUp?.Tick();
        _microphoneControl?.Tick();
        _voice?.Tick();
        _farewells?.Tick();
        _notDoneFile.Tick();
        _journalFile.Tick();
    }

    protected override void OnSubModuleUnloaded()
    {
        _voice?.Close();
        base.OnSubModuleUnloaded();
    }

    public override void OnMissionBehaviorInitialize(Mission mission)
    {
        base.OnMissionBehaviorInitialize(mission);

        if (_voice is not null && _interpreter is { } interpreter && !GameNetwork.IsMultiplayer)
        {
            var talk = _talkKey is null ? null : CreatePushToTalk(_talkKey);
            mission.AddMissionBehavior(new VoiceOrdersMissionBehavior(mission, talk, interpreter, new OrderJournal(_notDoneFile.Write, _journalFile.Write, () => DateTime.Now)));
        }

        if (!GameNetwork.IsMultiplayer)
        {
            mission.AddMissionBehavior(new SiegeWatchBehavior(_ => false));
        }
    }

    private void FollowNewCampaign(LordMeetings meetings, int intervalDays, StoryTeller tell)
    {
        var events = StoryEventFolder.Read(Path.Combine(ModuleHelper.GetModuleFullPath(ModuleId), EventsFolderName), GameLog.Show);
        var random = new Random();
        var director = new StoryDirector(events, new StoryPacing(intervalDays, random), tell, new CampaignStoryWorld(meetings, random), random, GameLog.Show, _journalFile.Write);
        CampaignEvents.DailyTickEvent.AddNonSerializedListener(director, director.StartDay);
        CampaignEvents.TickEvent.AddNonSerializedListener(director, _ => director.Tick());
    }

    private static ConversationVoice CreateConversationVoice(SpeechInterpreter interpreter, ITalkKey key, TalkJournal talks) =>
        new(
            CreatePushToTalk(key),
            async (utterance, question, cancellation) => await interpreter.InterpretAnswerAsync(utterance, question, cancellation),
            SpokenTalk.WithTalkKey(new ConversationLord(), interpreter, GameLog.Show, talks),
            new SpokenPages(interpreter, null, MicrophoneMode.PushToTalk, talks));

    private static PushToTalk CreatePushToTalk(ITalkKey key) => new(key, OpenMicrophone, GameLog.Show);

    private static IMicrophone OpenMicrophone(IAudioSink sink) => new Microphone(sink);

    private static string FindPath(string fileName) =>
        new PlatformFilePath(new PlatformDirectoryPath(PlatformFileType.User, ""), fileName).FileFullPath;

    private static bool IsTyping() => ScreenManager.FocusedLayer is { } layer && layer.IsFocusedOnInput();

    private static InputKey ReadTalkKey(VoiceOrdersSettings settings) =>
        Enum.TryParse<InputKey>(settings.PushToTalkKey, out var key) && Enum.IsDefined(typeof(InputKey), key)
            ? key
            : throw new NotSupportedException($"unknown key '{settings.PushToTalkKey}' in {SettingsFileName}");
}
