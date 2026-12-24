using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class CampaignMeetings
{
    private const string MarksFolder = "Saves";

    private readonly MeetingArchive _archive;
    private readonly string _marksFolder;
    private readonly Action<string> _report;
    private KnownMeetings _known = new();
    private SaveMark? _markInProgress;

    public CampaignMeetings(string folder, Action<string> report)
    {
        _archive = new MeetingArchive(folder);
        _marksFolder = Path.Combine(folder, MarksFolder);
        _report = report;
    }

    public LordMemory Open(string lordId, double today) => new(_archive, _known, lordId, today, _report);

    public void StartSaving(double today) => _markInProgress = new SaveMark(today, _known.Ids);

    public void FinishSaving(bool isSuccessful, string saveName)
    {
        var mark = _markInProgress;
        _markInProgress = null;
        if (!isSuccessful || mark is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(_marksFolder);
            File.WriteAllText(PathOf(saveName), JsonConvert.SerializeObject(mark));
        }
        catch (Exception exception) when (IsFileProblem(exception))
        {
            _report($"lords may forget their talks after this save is loaded: {exception.Message}");
        }
    }

    public void Load(string? saveName, double today)
    {
        try
        {
            _known = new KnownMeetings(
                saveName is not null && ReadMark(saveName) is { } mark && mark.Day.Equals(today)
                    ? mark.Meetings
                    : _archive.ReadAll().Where(meeting => meeting.Day <= today).Select(meeting => meeting.Id));
        }
        catch (Exception exception) when (IsFileProblem(exception))
        {
            _known = new KnownMeetings();
            _report($"lords do not remember earlier talks: {exception.Message}");
        }
    }

    private static bool IsFileProblem(Exception exception) => exception is IOException or UnauthorizedAccessException;

    private SaveMark? ReadMark(string saveName)
    {
        var path = PathOf(saveName);
        try
        {
            return File.Exists(path) ? JsonConvert.DeserializeObject<SaveMark>(File.ReadAllText(path)) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private string PathOf(string saveName) => Path.Combine(_marksFolder, $"{saveName}.json");
}
