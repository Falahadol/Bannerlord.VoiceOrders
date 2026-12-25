using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public static class TalkWords
{
    private const string Thanks = "спасибо|благодарю|понял|поняла|понятно|ясно|ага|угу|услышал|услышала";
    private const string Return = "назад|неважно|вернемся|вернемся назад";
    private const string Next = "хорошо|ладно|да|окей|ок|дальше|далее|продолжай|продолжайте|давай дальше|добро|отлично|принято";
    private const string Filler = "большое|вам|вас|тебе|тебя|я|все|ну|и|милорд|миледи";

    private static readonly Regex OnlyThanks = OnlyWords(Thanks);
    private static readonly Regex OnlyReturn = OnlyWords(Return);
    private static readonly Regex OnlyNext = OnlyWords($"{Thanks}|{Return}|{Next}");

    public static bool IsThanks(string phrase) => Matches(OnlyThanks, phrase);

    public static bool IsReturn(string phrase) => Matches(OnlyReturn, phrase);

    public static bool TurnsThePage(string phrase) => Matches(OnlyNext, phrase);

    private static bool Matches(Regex words, string phrase) => !SpokenText.IsQuestion(phrase) && words.IsMatch(SpokenText.Normalize(phrase));

    private static Regex OnlyWords(string words) => new($"^(?:(?:{Filler}),? )*(?:{words})(?:,? (?:{words}|{Filler}))*$", RegexOptions.CultureInvariant);
}
