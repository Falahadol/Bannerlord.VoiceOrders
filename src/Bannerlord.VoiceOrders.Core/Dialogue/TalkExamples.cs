using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class TalkExamples
{
    private static readonly Lazy<TalkExamples> Known = new(Read);

    [JsonProperty("always", Required = Required.Always)]
    private readonly IReadOnlyList<string> _unrelated = Array.Empty<string>();

    [JsonProperty("options", Required = Required.Always)]
    private readonly IReadOnlyDictionary<string, OptionPhrases> _options = new Dictionary<string, OptionPhrases>();

    [JsonConstructor]
    private TalkExamples()
    {
    }

    public static IEnumerable<string> OptionIds => Known.Value._options.Keys;

    public static IReadOnlyList<string> For(IReadOnlyList<TalkOption> menu) => Known.Value.Describe(menu);

    private IReadOnlyList<string> Describe(IReadOnlyList<TalkOption> menu)
    {
        var known = menu
            .Select((option, index) => (Number: index + 1, Phrases: _options.TryGetValue(option.Id, out var phrases) ? phrases : OptionPhrases.None))
            .ToList();
        return known.SelectMany(option => option.Phrases.Fitting.Select(phrase => (Phrase: phrase, option.Number)))
            .Concat(known.SelectMany(option => option.Phrases.Misleading).Concat(_unrelated).Select(phrase => (Phrase: phrase, Number: 0)))
            .GroupBy(example => example.Phrase)
            .Select(same => $"«{same.Key}» — {same.First().Number}")
            .ToList();
    }

    private static TalkExamples Read()
    {
        using var reader = new StreamReader(typeof(TalkExamples).Assembly.GetManifestResourceStream("Bannerlord.VoiceOrders.Core.Speech.talk-examples.json")!);
        return JsonConvert.DeserializeObject<TalkExamples>(reader.ReadToEnd())!;
    }

    private sealed class OptionPhrases
    {
        public static readonly OptionPhrases None = new();

        [JsonProperty("is")]
        public IReadOnlyList<string> Fitting { get; private set; } = Array.Empty<string>();

        [JsonProperty("not")]
        public IReadOnlyList<string> Misleading { get; private set; } = Array.Empty<string>();
    }
}
