namespace Bannerlord.VoiceOrders.Core.Speech;

internal sealed class ProblemReports
{
    private string? _last;

    public bool IsRepeated(string? problem)
    {
        var isRepeated = problem is not null && problem == _last;
        _last = problem;
        return isRepeated;
    }
}
