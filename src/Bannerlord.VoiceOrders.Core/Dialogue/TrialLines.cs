using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class TrialLines
{
    private readonly IReadOnlyList<string> _lines;
    private string _original = "";
    private string? _lastShown;
    private int _next;

    public TrialLines(params string[] lines) => _lines = lines;

    public string Replace(string line)
    {
        if (line != _lastShown)
        {
            _original = line;
            _next = 0;
        }

        _lastShown = _next < _lines.Count ? _lines[_next] : _original;
        _next = (_next + 1) % (_lines.Count + 1);
        return _lastShown;
    }
}
