using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Bannerlord.VoiceOrders.Core.Speech;

public sealed class KnownNames
{
    private const int MaxHinted = 40;
    private const int MaxWords = 3;
    private const int LeastLetters = 4;
    private const int LeastConsonants = 3;
    private const int LeastConsonantsInOrdinaryWords = 4;
    private const double Similar = 0.85;
    private const string VowelSounds = "аиу";
    private const string FinalVowels = "аяоеиыуюйь";

    private static readonly Regex Word = new(@"\p{L}+", RegexOptions.CultureInvariant);

    private static readonly HashSet<string> Endings = new()
    {
        "", "а", "я", "у", "ю", "е", "и", "ы", "о", "й", "ь", "ом", "ем", "ой", "ей", "ою", "ею", "ам", "ям", "ах", "ях", "ым", "им", "ами", "ями"
    };

    private static readonly Dictionary<char, char> Sounds = new()
    {
        ['о'] = 'а', ['я'] = 'а', ['е'] = 'и', ['э'] = 'и', ['ы'] = 'и', ['й'] = 'и', ['ю'] = 'у',
        ['б'] = 'п', ['в'] = 'ф', ['г'] = 'к', ['д'] = 'т', ['ж'] = 'ш', ['щ'] = 'ш', ['з'] = 'с'
    };

    private readonly IReadOnlyList<Name> _names;

    public KnownNames(IEnumerable<string> names)
    {
        var known = names.Where(name => name.Length > 0).Distinct().ToList();
        _names = known.Select(name => new Name(name)).Where(name => name.Consonants.Length >= LeastConsonants).ToList();
        Hint = known.Count > 0 ? $"Разговор в Кальрадии. Имена: {string.Join(", ", known.Take(MaxHinted))}." : "";
    }

    public static KnownNames None { get; } = new(Array.Empty<string>());

    public string Hint { get; }

    public string Restore(string text)
    {
        if (_names.Count == 0)
        {
            return text;
        }

        var words = Word.Matches(text).Cast<Match>().ToList();
        var chosen = new List<Finding>();
        foreach (var finding in FindIn(text, words).OrderByDescending(finding => finding.Score).ThenByDescending(finding => finding.Length))
        {
            if (chosen.All(other => finding.End <= other.Start || finding.Start >= other.End))
            {
                chosen.Add(finding);
            }
        }

        var restored = new StringBuilder(text);
        foreach (var finding in chosen.OrderByDescending(finding => finding.Start))
        {
            restored.Remove(finding.Start, finding.Length).Insert(finding.Start, finding.Text);
        }

        return restored.ToString();
    }

    private static string LettersOf(string text) =>
        string.Concat(Word.Matches(text).Cast<Match>().Select(word => word.Value)).ToLowerInvariant().Replace('ё', 'е');

    private static string SoundOf(string letters)
    {
        var sound = new StringBuilder();
        foreach (var letter in letters)
        {
            var heard = Sounds.TryGetValue(letter, out var similar) ? similar : letter;
            if (letter is not ('ь' or 'ъ') && (sound.Length == 0 || sound[sound.Length - 1] != heard))
            {
                sound.Append(heard);
            }
        }

        return sound.ToString();
    }

    private static string ConsonantsOf(string sound) => string.Concat(sound.Where(letter => VowelSounds.IndexOf(letter) < 0));

    private IEnumerable<Finding> FindIn(string text, IReadOnlyList<Match> words)
    {
        for (var first = 0; first < words.Count; first++)
        {
            for (var last = first; last < Math.Min(words.Count, first + MaxWords) && AreTogether(text, words, first, last); last++)
            {
                var start = words[first].Index;
                var length = words[last].Index + words[last].Length - start;
                var letters = LettersOf(text.Substring(start, length));
                var isOrdinary = char.IsLower(text[words[last].Index]);
                var found = _names
                    .Select(name => name.Compare(letters, isOrdinary))
                    .Where(match => match is not null)
                    .Select(match => new Finding(start, length, match!.Value.Text, match.Value.Score))
                    .OrderByDescending(finding => finding.Score)
                    .FirstOrDefault();
                if (found is not null)
                {
                    yield return found;
                }
            }
        }
    }

    private static bool AreTogether(string text, IReadOnlyList<Match> words, int first, int last) =>
        last == first || string.IsNullOrWhiteSpace(text.Substring(words[last - 1].Index + words[last - 1].Length, words[last].Index - words[last - 1].Index - words[last - 1].Length));

    private sealed class Name
    {
        private const double SameLetters = 0.01;

        private readonly string _text;
        private readonly string _stemText;
        private readonly string _stem;
        private readonly string _stemSound;

        public Name(string text)
        {
            _text = text;
            var letters = LettersOf(text);
            var isInflectedAtTheEnd = letters.Length > LeastLetters && FinalVowels.IndexOf(letters[letters.Length - 1]) >= 0;
            _stem = isInflectedAtTheEnd ? letters.Substring(0, letters.Length - 1) : letters;
            _stemText = isInflectedAtTheEnd ? text.Substring(0, text.Length - 1) : text;
            _stemSound = SoundOf(_stem);
            Consonants = ConsonantsOf(_stemSound);
        }

        public string Consonants { get; }

        public (string Text, double Score)? Compare(string heard, bool isOrdinary)
        {
            if (isOrdinary && Consonants.Length < LeastConsonantsInOrdinaryWords)
            {
                return null;
            }

            (string Text, double Score)? best = null;
            foreach (var ending in Endings)
            {
                if (heard.Length - ending.Length < LeastLetters - 1 || !heard.EndsWith(ending, StringComparison.Ordinal))
                {
                    continue;
                }

                var stem = heard.Substring(0, heard.Length - ending.Length);
                var sound = SoundOf(stem);
                if (ConsonantsOf(sound) != Consonants)
                {
                    continue;
                }

                var score = WordDistance.Similarity(sound, _stemSound) + (stem == _stem ? SameLetters : 0);
                if (score >= Similar && (best is not { } known || score > known.Score))
                {
                    best = (ending.Length == 0 ? _text : _stemText + ending, score);
                }
            }

            return best;
        }
    }

    private sealed class Finding
    {
        public Finding(int start, int length, string text, double score)
        {
            Start = start;
            Length = length;
            Text = text;
            Score = score;
        }

        public int Start { get; }

        public int Length { get; }

        public int End => Start + Length;

        public string Text { get; }

        public double Score { get; }
    }
}
