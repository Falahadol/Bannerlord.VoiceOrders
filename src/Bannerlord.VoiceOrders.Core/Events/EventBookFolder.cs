using System;
using System.IO;
using Newtonsoft.Json;

namespace Bannerlord.VoiceOrders.Core.Events;

public sealed class EventBookFolder
{
    private readonly string _folder;
    private readonly Action<string> _report;
    private SavedBook? _saving;

    public EventBookFolder(string folder, Action<string> report)
    {
        _folder = folder;
        _report = report;
    }

    public void StartSaving(EventBook book, double today) => _saving = new SavedBook(today, book.Write());

    public void FinishSaving(bool isSuccessful, string saveName)
    {
        var saving = _saving;
        _saving = null;
        if (!isSuccessful || saving is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(PathOf(saveName), JsonConvert.SerializeObject(saving));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _report($"events may be forgotten after this save is loaded: {exception.Message}");
        }
    }

    public EventBook Load(string? saveName, double today)
    {
        try
        {
            if (saveName is null || !File.Exists(PathOf(saveName)))
            {
                return new EventBook();
            }

            var saved = JsonConvert.DeserializeObject<SavedBook>(File.ReadAllText(PathOf(saveName)));
            return saved is not null && saved.Day.Equals(today) ? EventBook.Read(saved.Book) : new EventBook();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            _report($"events of this save are lost: {exception.Message}");
            return new EventBook();
        }
    }

    private string PathOf(string saveName) => Path.Combine(_folder, $"{Uri.EscapeDataString(saveName)}.json");

    private sealed class SavedBook
    {
        public SavedBook(double day, string book)
        {
            Day = day;
            Book = book;
        }

        [JsonProperty("day", Required = Required.Always)]
        public double Day { get; }

        [JsonProperty("book", Required = Required.Always)]
        public string Book { get; }
    }
}
