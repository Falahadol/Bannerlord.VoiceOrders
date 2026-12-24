using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Journal;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class JournalFileTests : IDisposable
{
    private const int MaxBytes = 2000;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly List<string> _messages = new();
    private readonly JournalFile _file;

    public JournalFileTests() => _file = new JournalFile(() => FilePath, MaxBytes, _messages.Add);

    private string FilePath => Path.Combine(_folder, "game", "journal.txt");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Fact]
    public async Task Lines_are_added_in_order_to_what_was_there()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllLines(FilePath, ["вчера"]);

        _file.Write("раз");
        _file.Write("два");

        await Expect(() => Lines().SequenceEqual(["вчера", "раз", "два"]));
    }

    [Fact]
    public async Task Old_lines_give_way_to_new_ones()
    {
        for (var number = 0; number < 200; number++)
        {
            _file.Write($"приказ {number}");
        }

        await Expect(() => Lines().LastOrDefault() == "приказ 199");
        new FileInfo(FilePath).Length.Should().BeLessThanOrEqualTo(MaxBytes);
        var last = Lines();
        last.Length.Should().BeGreaterThan(20);
        last.Should().Equal(Enumerable.Range(200 - last.Length, last.Length).Select(number => $"приказ {number}"));
        Directory.GetFiles(Path.GetDirectoryName(FilePath)!).Should().ContainSingle();
    }

    [Fact]
    public async Task Failure_is_reported_once_and_loses_nothing()
    {
        File.WriteAllText(_folder, "a file in place of the folder");
        _file.Write("раз");
        await Expect(() => HasReported());
        _file.Write("два");
        await Task.Delay(100);
        _file.Tick();
        _messages.Should().ContainSingle().Which.Should().StartWith("cannot write down the orders that were not understood: ");

        File.Delete(_folder);
        _file.Write("три");

        await Expect(() => Lines().SequenceEqual(["раз", "два", "три"]));
        _file.Tick();
        _messages.Should().ContainSingle();
    }

    private bool HasReported()
    {
        _file.Tick();
        return _messages.Count > 0;
    }

    private string[] Lines()
    {
        try
        {
            using var reader = new StreamReader(new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            return reader.ReadToEnd().Split([Environment.NewLine], StringSplitOptions.RemoveEmptyEntries);
        }
        catch (IOException)
        {
            return [];
        }
    }

    private static async Task Expect(Func<bool> condition) => (await Eventually.IsTrue(condition)).Should().BeTrue();
}
