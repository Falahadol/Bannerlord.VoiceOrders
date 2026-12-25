using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Director;

public static class StoryEventFolder
{
    public static IReadOnlyList<StoryEvent> Read(string folder, Action<string> report)
    {
        var events = new List<StoryEvent>();
        if (!Directory.Exists(folder))
        {
            report($"director has no events, folder not found: {folder}");
            return events;
        }

        foreach (var path in Directory.GetFiles(folder, "*.json").OrderBy(path => path, StringComparer.Ordinal))
        {
            try
            {
                events.Add(StoryEvent.Parse(Path.GetFileNameWithoutExtension(path), File.ReadAllText(path)));
            }
            catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
            {
                report($"event {Path.GetFileName(path)} is skipped: {exception.Message}");
            }
        }

        return events;
    }
}
