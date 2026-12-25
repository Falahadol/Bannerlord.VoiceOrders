using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Plans;
using Newtonsoft.Json.Linq;

namespace Bannerlord.VoiceOrders.Core.Speech;

internal sealed class LostOrders
{
    private static readonly char[] Separators = [' ', ','];
    private static readonly Regex Meaningless = new($"^(?:{LostNumbers.Callings}|.{{1,2}})$", RegexOptions.CultureInvariant);

    private readonly IReadOnlyList<Call> _calls;

    private LostOrders(IReadOnlyList<Call> calls) => _calls = calls;

    public string To => string.Join("; ", _calls.Where(call => call.IsLost).Select(call => call.To));

    public static LostOrders? In(string answer, string phrase)
    {
        if (JToken.Parse(answer) is not JArray groups || !groups.Any(IsSilent))
        {
            return null;
        }

        var words = WordsOf(phrase);
        var places = PlacesOf(groups.Select(group => WordsOf(NameOf(group))).ToList(), words);
        if (places is null)
        {
            return null;
        }

        var calls = groups.Select((group, index) => new Call(NameOf(group), !IsSilent(group), IsSilent(group) && NamesTroops(group) && HasOwnWords(index, places, words))).ToList();
        return calls.Any(call => call.IsLost) ? new LostOrders(calls) : null;
    }

    public VoicePlan RestoredIn(VoicePlan repeated) =>
        VoicePlan.Of(_calls.Where(call => call.IsLost).Select(call => Find(call, repeated)).OfType<GroupPlan>().ToList());

    public VoicePlan Merge(VoicePlan plan, VoicePlan restored)
    {
        var understood = new Queue<GroupPlan>(plan.Groups);
        return VoicePlan.Of(_calls.Select(call => call.HasOrder ? understood.Dequeue() : call.IsLost ? Find(call, restored) : null).OfType<GroupPlan>().ToList());
    }

    private static GroupPlan? Find(Call call, VoicePlan plan) =>
        plan.Groups.FirstOrDefault(group => group.Formations.Count > 0 && SpokenText.Normalize(group.To ?? "") == SpokenText.Normalize(call.To));

    private static bool IsSilent(JToken group) => group["do"] is JArray { Count: 0 };

    private static bool NamesTroops(JToken group) => group["who"] is JArray { Count: > 0 };

    private static string NameOf(JToken group) => group["to"]?.ToString() ?? "";

    private static IReadOnlyList<string> WordsOf(string text) => SpokenText.Normalize(text).Split(Separators, StringSplitOptions.RemoveEmptyEntries);

    private static IReadOnlyList<(int Start, int End)>? PlacesOf(IReadOnlyList<IReadOnlyList<string>> names, IReadOnlyList<string> words)
    {
        var places = new List<(int Start, int End)>();
        foreach (var name in names)
        {
            var from = places.Select(place => place.End).LastOrDefault();
            var starts = Enumerable.Range(from, words.Count - from).Where(start => words.Skip(start).Take(name.Count).SequenceEqual(name)).ToList();
            if (name.Count == 0 || starts.Count == 0)
            {
                return null;
            }

            places.Add((starts[0], starts[0] + name.Count));
        }

        return places;
    }

    private static bool HasOwnWords(int index, IReadOnlyList<(int Start, int End)> places, IReadOnlyList<string> words)
    {
        var next = index + 1 < places.Count ? places[index + 1].Start : words.Count;
        return HasMeaning(words, places[index].End, next) || (index == 0 && HasMeaning(words, 0, places[0].Start));
    }

    private static bool HasMeaning(IReadOnlyList<string> words, int from, int to) => words.Skip(from).Take(to - from).Any(word => !Meaningless.IsMatch(word));

    private sealed class Call
    {
        public Call(string to, bool hasOrder, bool isLost)
        {
            To = to;
            HasOrder = hasOrder;
            IsLost = isLost;
        }

        public string To { get; }

        public bool HasOrder { get; }

        public bool IsLost { get; }
    }
}
