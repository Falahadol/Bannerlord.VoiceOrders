using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class MeetingArchive
{
    private readonly string _folder;

    public MeetingArchive(string folder) => _folder = folder;

    public IReadOnlyList<Meeting> Read(string lordId)
    {
        var path = PathOf(lordId);
        return File.Exists(path)
            ? File.ReadLines(path).Select(Parse).OfType<Meeting>().ToList()
            : Array.Empty<Meeting>();
    }

    public void Add(string lordId, Meeting meeting)
    {
        Directory.CreateDirectory(_folder);
        File.AppendAllText(PathOf(lordId), $"\n{JsonConvert.SerializeObject(meeting)}\n");
    }

    private static Meeting? Parse(string line)
    {
        try
        {
            return JsonConvert.DeserializeObject<Meeting>(line);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private string PathOf(string lordId) => Path.Combine(_folder, $"{Uri.EscapeDataString(lordId)}.jsonl");
}
