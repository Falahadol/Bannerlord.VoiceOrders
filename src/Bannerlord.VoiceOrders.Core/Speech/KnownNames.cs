using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Bannerlord.VoiceOrders.Core.Speech;

public sealed class KnownNames
{
    private const int MaxHinted = 30;
    private const int MaxRepeated = 8;
    private const string HintText = "Разговор в Кальрадии. Имена: {0}. Баттанцы, вландийцы, стургийцы, асераи, хузаиты, динары, фианн, вассал, феод. {1}.";
    private const int MaxWords = 3;
    private const int LeastLetters = 4;
    private const int LeastConsonants = 3;
    private const int LeastConsonantsInOrdinaryWords = 4;
    private const double Similar = 0.85;
    private const double TheSameSound = 1;
    private const string VowelSounds = "аиу";
    private const string FinalVowels = "аяоеиыуюйь";

    private static readonly Regex Word = new(@"\p{L}+", RegexOptions.CultureInvariant);

    private static readonly HashSet<string> Endings = new()
    {
        "", "а", "я", "у", "ю", "е", "и", "ы", "о", "й", "ь", "ом", "ем", "ой", "ей", "ою", "ею", "ам", "ям", "ах", "ях", "ым", "им", "ами", "ями", "ов", "ев", "ия", "ию", "ии", "ием", "ией", "ий", "ый", "ого", "его", "ому", "ему", "ими", "ыми", "их", "ых", "ая", "ую", "ое", "ые", "ие"
    };

    private static readonly Dictionary<char, char> Sounds = new()
    {
        ['о'] = 'а', ['я'] = 'а', ['е'] = 'и', ['э'] = 'и', ['ы'] = 'и', ['й'] = 'и', ['ю'] = 'у',
        ['б'] = 'п', ['в'] = 'ф', ['г'] = 'к', ['д'] = 'т', ['ж'] = 'ш', ['щ'] = 'ш', ['з'] = 'с'
    };

    private static readonly IReadOnlyDictionary<string, string> Misheard = new Dictionary<string, string>
    {
        ["эфиот"] = "феод", ["эфиод"] = "феод", ["эфэот"] = "феод", ["фиот"] = "феод", ["фиод"] = "феод", ["фэот"] = "феод", ["феот"] = "феод",
        ["вассел"] = "вассал", ["эфьян"] = "фианн", ["фьян"] = "фианн", ["фъян"] = "фианн"
    };

    private static readonly Regex MisheardWord = new($@"\b(?<word>{string.Join("|", Misheard.Keys)})(?<ending>|а|у|ом|е|ы|ов|ам|ами|ах)\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly string[] LongEndings = { "ий", "ый" };
    private static readonly IReadOnlyList<Name> GameWords = ReadGameWords();

    private readonly IReadOnlyList<Name> _names;

    public KnownNames(IEnumerable<string> names)
    {
        var known = names.Where(name => name.Length > 0).Distinct().ToList();
        _names = known.Count > 0 ? Choose(known.Select(name => new Name(name, false))).Concat(GameWords).ToList() : new List<Name>();
        Hint = known.Count > 0 ? string.Format(HintText, Listed(known.Take(MaxHinted)), Listed(known.Take(MaxRepeated))) : "";
    }

    public static KnownNames None { get; } = new(Array.Empty<string>());

    public string Hint { get; }

    public string Restore(string text)
    {
        if (_names.Count == 0)
        {
            return text;
        }

        text = MisheardWord.Replace(text, match => Misheard[match.Groups["word"].Value.ToLowerInvariant()] + match.Groups["ending"].Value);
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

    private static string Listed(IEnumerable<string> names) => string.Join(", ", names.Reverse());

    private static List<Name> ReadGameWords()
    {
        using var reader = new StreamReader(typeof(KnownNames).Assembly.GetManifestResourceStream(typeof(KnownNames), "game-words.txt")!);
        return Choose(reader.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(word => new Name(word, true)));
    }

    private static List<Name> Choose(IEnumerable<Name> names) => names.Where(name => name.Consonants.Length >= LeastConsonants).ToList();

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
                var stems = StemsOf(letters);
                var isOrdinary = char.IsLower(text[words[last].Index]);
                var found = _names
                    .Select(name => name.Compare(stems, isOrdinary, first == last))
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

    private static IReadOnlyList<Stem> StemsOf(string letters) =>
        Endings
            .Where(ending => letters.Length - ending.Length >= LeastLetters - 1 && letters.EndsWith(ending, StringComparison.Ordinal))
            .Select(ending => new Stem(letters.Substring(0, letters.Length - ending.Length), ending))
            .ToList();

    private static bool AreTogether(string text, IReadOnlyList<Match> words, int first, int last) =>
        last == first || string.IsNullOrWhiteSpace(text.Substring(words[last - 1].Index + words[last - 1].Length, words[last].Index - words[last - 1].Index - words[last - 1].Length));

    private sealed class Name
    {
        private const double SameLetters = 0.01;

        private readonly string _text;
        private readonly bool _isGameWord;
        private readonly string _stemText;
        private readonly string _stem;
        private readonly string _stemSound;

        public Name(string text, bool isGameWord)
        {
            _text = text;
            _isGameWord = isGameWord;
            var letters = LettersOf(text);
            var ending = letters.Length <= LeastLetters ? 0
                : letters.Length > LeastLetters + 2 && LongEndings.Any(longEnding => letters.EndsWith(longEnding, StringComparison.Ordinal)) ? 2
                : FinalVowels.IndexOf(letters[letters.Length - 1]) >= 0 ? 1
                : 0;
            _stem = letters.Substring(0, letters.Length - ending);
            _stemText = text.Substring(0, text.Length - ending);
            _stemSound = SoundOf(_stem);
            Consonants = ConsonantsOf(_stemSound);
        }

        public string Consonants { get; }

        public (string Text, double Score)? Compare(IReadOnlyList<Stem> stems, bool isOrdinary, bool isOneWord)
        {
            var isTooShort = isOrdinary && Consonants.Length < LeastConsonantsInOrdinaryWords;
            if (isTooShort && !_isGameWord)
            {
                return null;
            }

            var least = isTooShort || (isOrdinary && isOneWord) ? TheSameSound : Similar;
            (string Text, double Score)? best = null;
            foreach (var stem in stems)
            {
                if (stem.Consonants != Consonants)
                {
                    continue;
                }

                var score = WordDistance.Similarity(stem.Sound, _stemSound) + (stem.Letters == _stem ? SameLetters : 0);
                if (score >= least && (best is not { } known || score > known.Score))
                {
                    var text = stem.Ending.Length == 0 ? _text : _stemText + stem.Ending;
                    best = (_isGameWord && !isOrdinary ? char.ToUpperInvariant(text[0]) + text.Substring(1) : text, score);
                }
            }

            return best;
        }
    }

    private sealed class Stem
    {
        public Stem(string letters, string ending)
        {
            Letters = letters;
            Ending = ending;
            Sound = SoundOf(letters);
            Consonants = ConsonantsOf(Sound);
        }

        public string Letters { get; }

        public string Ending { get; }

        public string Sound { get; }

        public string Consonants { get; }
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
