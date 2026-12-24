using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class TalkHistory
{
    private const int MaxLines = 6;
    private const int MaxLineLength = 300;

    private readonly Queue<string> _lines = new();
    private string? _lastLordLine;

    public void AddLord(string line)
    {
        var plain = PlainText.From(line);
        if (plain.Length > 0 && plain != _lastLordLine)
        {
            _lastLordLine = plain;
            Add("Ты", plain);
        }
    }

    public void AddPlayer(string phrase) => Add("Игрок", PlainText.From(phrase));

    public void Clear()
    {
        _lines.Clear();
        _lastLordLine = null;
    }

    public string Describe() => _lines.Count > 0 ? $"Беседа до этого:\n{string.Join("\n", _lines)}" : "";

    private void Add(string speaker, string text)
    {
        _lines.Enqueue($"{speaker}: {PlainText.Shorten(text, MaxLineLength)}");
        while (_lines.Count > MaxLines)
        {
            _lines.Dequeue();
        }
    }
}
