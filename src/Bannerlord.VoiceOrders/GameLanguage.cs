using TaleWorlds.Localization;

namespace Bannerlord.VoiceOrders;

internal static class GameLanguage
{
    private const string JapaneseSubtitles = "jp";
    private const string Japanese = "ja";

    public static string ReadCode() => CodeOf(LocalizedTextManager.GetSubtitleExtensionOfLanguage(MBTextManager.ActiveTextLanguage));

    internal static string CodeOf(string subtitleExtension)
    {
        var code = subtitleExtension.Split('-')[0].ToLowerInvariant();
        return code == JapaneseSubtitles ? Japanese : code;
    }
}
