using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Newtonsoft.Json.Linq;

namespace Bannerlord.VoiceOrders.Core.Speech;

public sealed class WhisperClient
{
    private readonly HttpClient _http;
    private readonly Uri _endpoint;

    public WhisperClient(HttpClient http, Uri serverUrl)
    {
        _http = http;
        _endpoint = new Uri(serverUrl, "/inference");
    }

    public async Task<string> TranscribeAsync(Utterance utterance, CancellationToken cancellation, string hint = "")
    {
        using var audio = new ByteArrayContent(utterance.ToWav());
        audio.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
        using var form = new MultipartFormDataContent
        {
            { audio, "file", "speech.wav" },
            { new StringContent("json"), "response_format" },
            { new StringContent("0"), "temperature" },
            { new StringContent("0"), "temperature_inc" }
        };
        if (hint.Length > 0)
        {
            form.Add(new StringContent(hint), "prompt");
        }

        using var response = await _http.PostAsync(_endpoint, form, cancellation).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var body = JObject.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
        var text = body.Value<string>("text")?.Trim() ?? throw new HttpRequestException($"Whisper returned no text: {body}");
        return InventedSpeech.Remove(text);
    }
}
