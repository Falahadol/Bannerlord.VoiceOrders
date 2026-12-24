using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public static class NumberedAnswers
{
    private const string Last = "last";

    private static readonly Regex Number = BuildNumber();

    public static AnswerChoice? Find(IReadOnlyList<string> answers, string phrase)
    {
        var words = SpokenText.Normalize(phrase);
        if (SpokenText.IsQuestion(phrase) || Number.Match(words) is not { Success: true } match)
        {
            return null;
        }

        var sameText = answers.TakeWhile(answer => SpokenText.Normalize(answer) != words).Count();
        if (sameText < answers.Count)
        {
            return AnswerChoice.Of(sameText);
        }

        var number = match.Groups[Last].Success ? answers.Count : Enumerable.Range(1, NumberWords.Greatest).Single(value => match.Groups[GroupOf(value)].Success);
        return number > 0 && number <= answers.Count ? AnswerChoice.Of(number - 1) : null;
    }

    private static Regex BuildNumber()
    {
        var numbers = Enumerable.Range(1, NumberWords.Greatest).ToList();
        var ordinal = OrderWords.AnyOf(numbers.Select(number => $"(?<{GroupOf(number)}>{number}|{NumberWords.Ordinal(number)})").Append($"(?<{Last}>последн(?:ий|яя|ее))"));
        var cardinal = OrderWords.AnyOf(numbers.Select(number => $"(?<{GroupOf(number)}>{NumberWords.Cardinal(number)})"));
        return new Regex($"^(?:(?:вариант |ответ )?(?:номер )?(?:{ordinal}|{cardinal})|{ordinal} (?:вариант|ответ))$", RegexOptions.CultureInvariant);
    }

    private static string GroupOf(int number) => $"number{number}";
}
