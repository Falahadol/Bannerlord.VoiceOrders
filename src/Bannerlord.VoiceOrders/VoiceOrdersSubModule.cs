using System;
using System.IO;
using System.Net.Http;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Settings;
using Bannerlord.VoiceOrders.Core.Speech;
using Newtonsoft.Json;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.InputSystem;
using TaleWorlds.ModuleManager;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders;

public sealed class VoiceOrdersSubModule : MBSubModuleBase
{
    private const string ModuleId = "Bannerlord.VoiceOrders";
    private const string SettingsFileName = "settings.json";

    private static readonly TimeSpan InterpretationTimeout = TimeSpan.FromSeconds(20);

    private readonly HttpClient _http = new(new HttpClientHandler { UseProxy = false });
    private ITalkKey? _talkKey;
    private SpeechInterpreter? _interpreter;
    private IVoice? _voice;
    private string? _startupProblem;

    protected override void OnSubModuleLoad()
    {
        base.OnSubModuleLoad();

        try
        {
            var path = Path.Combine(ModuleHelper.GetModuleFullPath(ModuleId), SettingsFileName);
            var settings = VoiceOrdersSettings.Parse(File.ReadAllText(path));
            _interpreter = new SpeechInterpreter(
                new WhisperClient(_http, settings.WhisperUrl),
                new QwenClient(_http, settings.QwenUrl),
                InterpretationTimeout);
            _voice = settings.MicrophoneMode == MicrophoneMode.Keyword
                ? new HandsFreeVoice(new HandsFreeListening(OpenMicrophone, GameLog.Show), _interpreter, new Keyword(settings.Keyword))
                : CreateConversationVoice(_interpreter, _talkKey = new KeyboardTalkKey(ReadTalkKey(settings)));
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
    }

    protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
    {
        base.OnGameStart(game, gameStarterObject);
        if (gameStarterObject is CampaignGameStarter campaign)
        {
            campaign.AddBehavior(new LordMeetingsBehavior());
        }
    }

    protected override void OnApplicationTick(float dt)
    {
        base.OnApplicationTick(dt);
        _voice?.Tick();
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
            mission.AddMissionBehavior(new VoiceOrdersMissionBehavior(mission, talk, interpreter));
        }
    }

    private static ConversationVoice CreateConversationVoice(SpeechInterpreter interpreter, ITalkKey key) =>
        new(
            CreatePushToTalk(key),
            async (utterance, answers, cancellation) => await interpreter.InterpretAnswerAsync(utterance, answers, cancellation),
            SpokenTalk.WithTalkKey(new ConversationLord(), interpreter, GameLog.Show));

    private static PushToTalk CreatePushToTalk(ITalkKey key) => new(key, OpenMicrophone, GameLog.Show);

    private static IMicrophone OpenMicrophone(IAudioSink sink) => new Microphone(sink);

    private static InputKey ReadTalkKey(VoiceOrdersSettings settings) =>
        Enum.TryParse<InputKey>(settings.PushToTalkKey, out var key) && Enum.IsDefined(typeof(InputKey), key)
            ? key
            : throw new NotSupportedException($"unknown key '{settings.PushToTalkKey}' in {SettingsFileName}");
}
