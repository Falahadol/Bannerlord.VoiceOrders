using System;
using System.IO;
using Bannerlord.VoiceOrders.Core.Settings;
using FluentAssertions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class VoiceOrdersSettingsTests
{
    private readonly JObject _json = new()
    {
        ["microphoneMode"] = "PushToTalk",
        ["pushToTalkKey"] = "T",
        ["keyword"] = "отряд",
        ["whisperUrl"] = "http://whisper.test/",
        ["qwenUrl"] = "http://qwen.test/"
    };

    [Fact]
    public void Reads_every_value()
    {
        var settings = VoiceOrdersSettings.Parse(_json.ToString());

        settings.MicrophoneMode.Should().Be(MicrophoneMode.PushToTalk);
        settings.PushToTalkKey.Should().Be("T");
        settings.Keyword.Should().Be("отряд");
        settings.WhisperUrl.Should().Be(new Uri("http://whisper.test/"));
        settings.QwenUrl.Should().Be(new Uri("http://qwen.test/"));
    }

    [Fact]
    public void Shipped_file_is_complete()
    {
        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "shipped-settings.json");

        var settings = VoiceOrdersSettings.Parse(File.ReadAllText(path));

        settings.MicrophoneMode.Should().Be(MicrophoneMode.PushToTalk);
        settings.PushToTalkKey.Should().Be("V");
        settings.Keyword.Should().Be("приказ");
    }

    [Theory]
    [InlineData("microphoneMode")]
    [InlineData("pushToTalkKey")]
    [InlineData("keyword")]
    [InlineData("whisperUrl")]
    [InlineData("qwenUrl")]
    public void Names_the_missing_key(string key)
    {
        _json.Remove(key);

        Parsing().Should().Throw<JsonException>("there is no hidden fallback for a missing key").WithMessage($"*{key}*");
    }

    [Fact]
    public void Servers_are_started_only_by_a_named_script()
    {
        VoiceOrdersSettings.Parse(_json.ToString()).StartServersScript.Should().BeNull("without the key the player starts the servers");

        _json["startServersScript"] = @"D:\speech\start-servers.ps1";

        VoiceOrdersSettings.Parse(_json.ToString()).StartServersScript.Should().Be(@"D:\speech\start-servers.ps1");
    }

    [Fact]
    public void Director_works_only_with_an_interval()
    {
        VoiceOrdersSettings.Parse(_json.ToString()).DirectorIntervalDays.Should().BeNull("without the key there are no events");

        _json["directorIntervalDays"] = 7;
        VoiceOrdersSettings.Parse(_json.ToString()).DirectorIntervalDays.Should().Be(7);

        _json["directorIntervalDays"] = 0;
        Parsing().Should().Throw<JsonException>().WithMessage("*directorIntervalDays*");
    }

    [Fact]
    public void Reads_the_keyword_mode()
    {
        _json["microphoneMode"] = "Keyword";

        VoiceOrdersSettings.Parse(_json.ToString()).MicrophoneMode.Should().Be(MicrophoneMode.Keyword);
    }

    [Fact]
    public void Rejects_an_unknown_microphone_mode()
    {
        _json["microphoneMode"] = "Telepathy";

        Parsing().Should().Throw<JsonException>().WithMessage("*Telepathy*");
    }

    [Fact]
    public void Rejects_a_misspelled_key()
    {
        _json["whisperUrI"] = "http://whisper.test/";

        Parsing().Should().Throw<JsonException>().WithMessage("*whisperUrI*");
    }

    private Action Parsing() => () => VoiceOrdersSettings.Parse(_json.ToString());
}
