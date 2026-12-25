using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public static class TalkWords
{
    private const string Thanks = "спасибо|благодарю|понял|поняла|понятно|ясно|ага|угу|услышал|услышала";
    private const string Return = "назад|неважно|вернемся|вернемся назад";
    private const string Next = "хорошо|ладно|да|окей|ок|дальше|далее|продолжай|продолжайте|давай дальше|добро|отлично|принято";
    private const string Farewell = "до свидания|до встречи|до новых встреч|до скорого|прощай|прощайте|прощаюсь|пока|бывай|бывайте|всего доброго|всего хорошего|удачи|счастливо|увидимся|свидимся|ступай|ступайте|мне пора|пора идти|пойду|ухожу|уходим|уйти|пошли|поехали|идем дальше|выйти|выход|закончим|закончили|заканчиваем|закрыть|закрой|конец";
    private const int MaxWordsWithPage = 7;
    private const string Filler = "большое|вам|вас|тебе|тебя|я|все|ну|и|милорд|миледи";

    private static readonly Regex OnlyDiscussion = new(
        "^(?:(?:ну|хорошо|ладно|да|тогда|что ж|давай|давайте|я|мы|хочу|хотел бы|хотела бы|надо|нужно|нам|есть|с вами|с тобой|кое,? что|кое,? о чем),? )*(?:обсудим|обсудить|поговорим|поговорить|разговор)(?: (?:кое,? что|кое,? о чем|с вами|с тобой|к вам|к тебе))*$",
        RegexOptions.CultureInvariant);
    private static readonly Regex Invitation = new(
        @"(?<!\w)(?:пойд|пойти|пошли|поед|поехали|отправ|выступ|идем|идите|иди|едем|скач).*(?<!\w)(?:со мной|с нами|вместе)(?!\w)|(?<!\w)(?:со мной|с нами|вместе) (?:пойд|поед|отправ|выступ)",
        RegexOptions.CultureInvariant);
    private static readonly Regex OwnBounty = new(
        @"(?<!\w)(?:мо(?:я|ю|ей) голов|наград\w* за меня|за меня (?:\w+ )?наград|(?:заказал\w*|заказыва\w*|оплатил\w*) меня|меня (?:\w+ )?(?:заказал|заказыва|оплатил)|за мной (?:\w+ )?(?:охот|гоня)|охот\w* за мной|(?:послал|подослал|нанял|отправил|прислал)\w* (?:\w+ ){0,3}охотник|охотник\w* (?:\w+ ){0,2}(?:послал|подослал|нанял|отправил|прислал))",
        RegexOptions.CultureInvariant);
    private static readonly Regex OnlyThanks = OnlyWords(Thanks);
    private static readonly Regex OnlyReturn = OnlyWords(Return);
    private static readonly Regex OnlyNext = OnlyWords($"{Thanks}|{Return}|{Next}|{Farewell}");
    private static readonly Regex AnyNext = new($@"(?<!\w)(?:{Thanks}|{Return}|{Next}|{Farewell})(?!\w)", RegexOptions.CultureInvariant);

    public static bool IsThanks(string phrase) => Matches(OnlyThanks, phrase);

    public static bool IsReturn(string phrase) => Matches(OnlyReturn, phrase);

    public static bool AsksForDiscussion(string phrase) => Matches(OnlyDiscussion, phrase);

    public static bool InvitesAlong(string phrase) => Invitation.IsMatch(SpokenText.Normalize(phrase));

    public static bool AsksAboutOwnBounty(string phrase) => OwnBounty.IsMatch(SpokenText.Normalize(phrase));

    public static bool OnlyTurnsThePage(string phrase) => Matches(OnlyNext, phrase);

    public static bool TurnsThePage(string phrase) =>
        Matches(AnyNext, phrase) && SpokenText.Normalize(phrase).Split(' ').Length <= MaxWordsWithPage;

    private static bool Matches(Regex words, string phrase) => !SpokenText.IsQuestion(phrase) && words.IsMatch(SpokenText.Normalize(phrase));

    private static Regex OnlyWords(string words) => new($"^(?:(?:{Filler}),? )*(?:{words})(?:,? (?:{words}|{Filler}))*$", RegexOptions.CultureInvariant);
}
