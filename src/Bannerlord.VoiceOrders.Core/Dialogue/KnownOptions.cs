using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class KnownOptions
{
    private static readonly Lazy<KnownOptions> Book = new(Read);

    [JsonProperty("always", Required = Required.Always)]
    private readonly IReadOnlyList<string> _unrelated = Array.Empty<string>();

    [JsonProperty("options", Required = Required.Always)]
    private readonly IReadOnlyDictionary<string, KnownOption> _options = new Dictionary<string, KnownOption>();

    [JsonConstructor]
    private KnownOptions()
    {
    }

    public static IReadOnlyDictionary<string, KnownOption> All => Book.Value._options;

    public static IReadOnlyList<string> UnrelatedPhrases => Book.Value._unrelated;

    public static KnownOption Find(string id) => All.TryGetValue(id, out var option) ? option : KnownOption.Unknown;

    private static KnownOptions Read()
    {
        using var reader = new StreamReader(typeof(KnownOptions).Assembly.GetManifestResourceStream("Bannerlord.VoiceOrders.Core.Speech.talk-options.json")!);
        return JsonConvert.DeserializeObject<KnownOptions>(reader.ReadToEnd(), new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error })!;
    }
}
