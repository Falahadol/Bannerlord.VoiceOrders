using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Bannerlord.VoiceOrders.Core.Speech;

public sealed class Keyword
{
    private const int ShortestWordWithSlips = 5;

    private static readonly Regex Word = new(@"[\p{L}\p{Nd}]+", RegexOptions.CultureInvariant);

    private readonly string _keyword;
    private readonly int _wordCount;

    public Keyword(string text)
    {
        var words = Word.Matches(text);
        if (words.Count == 0)
        {
            throw new ArgumentException($"The keyword '{text}' has no letters");
        }

        _keyword = Join(words.Cast<Match>());
        _wordCount = words.Count;
    }

    public string? FindOrder(string phrase)
    {
        string? order = null;
        while (Skip(order ?? phrase) is { } rest)
        {
            order = InventedSpeech.Remove(rest);
        }

        return order is { Length: > 0 } ? char.ToUpperInvariant(order[0]) + order.Substring(1) : order;
    }

    private static string Join(IEnumerable<Match> words) =>
        string.Concat(words.Select(word => word.Value)).ToLowerInvariant().Replace('ё', 'е');

    private string? Skip(string phrase)
    {
        var words = Word.Matches(phrase).Cast<Match>().Take(_wordCount + 1).ToList();
        if (words.Count >= _wordCount && IsKeyword(Join(words.Take(_wordCount))))
        {
            return TextAfter(words[_wordCount - 1], phrase);
        }

        return words.Count > _wordCount && Join(words) == _keyword ? TextAfter(words[_wordCount], phrase) : null;
    }

    private static string TextAfter(Match word, string phrase)
    {
        var rest = phrase.Substring(word.Index + word.Length);
        return Word.Match(rest) is { Success: true } next ? rest.Substring(next.Index) : "";
    }

    private bool IsKeyword(string heard) =>
        heard == _keyword || (_keyword.Length >= ShortestWordWithSlips && !IsAnotherForm(heard) && DiffersByOneLetter(heard));

    private bool IsAnotherForm(string heard) => heard.StartsWith(_keyword, StringComparison.Ordinal);

    private bool DiffersByOneLetter(string heard)
    {
        var shorter = heard.Length < _keyword.Length ? heard : _keyword;
        var longer = heard.Length < _keyword.Length ? _keyword : heard;
        if (longer.Length - shorter.Length > 1)
        {
            return false;
        }

        var same = shorter.TakeWhile((letter, index) => letter == longer[index]).Count();
        var skipped = shorter.Length == longer.Length ? 1 : 0;
        return string.CompareOrdinal(shorter, same + skipped, longer, same + 1, longer.Length) == 0;
    }
}
