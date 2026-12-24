using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Bannerlord.VoiceOrders.Core.Journal;

public sealed class JournalFile
{
    private readonly Func<string> _findPath;
    private readonly long _maxBytes;
    private readonly Action<string> _report;
    private readonly List<string> _unwritten = new();
    private Task _lastWrite = Task.CompletedTask;
    private volatile Exception? _failure;
    private bool _isFailureReported;

    public JournalFile(Func<string> findPath, long maxBytes, Action<string> report)
    {
        _findPath = findPath;
        _maxBytes = maxBytes;
        _report = report;
    }

    public void Write(string line) =>
        _lastWrite = _lastWrite.ContinueWith(_ => TryAppend(line), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);

    public void Tick()
    {
        if (!_isFailureReported && _failure is { } failure)
        {
            _isFailureReported = true;
            _report($"cannot write down the orders that were not understood: {failure.Message}");
        }
    }

    private void TryAppend(string line)
    {
        _unwritten.Add(line);
        try
        {
            AppendUnwritten();
        }
        catch (Exception exception)
        {
            _failure = exception;
        }
    }

    private void AppendUnwritten()
    {
        var path = _findPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.AppendAllLines(path, _unwritten, Encoding.UTF8);
        _unwritten.Clear();
        if (new FileInfo(path).Length > _maxBytes)
        {
            DropOldLines(path);
        }
    }

    private void DropOldLines(string path)
    {
        var kept = new Stack<string>();
        var size = 0L;
        foreach (var line in File.ReadAllLines(path, Encoding.UTF8).Reverse())
        {
            size += Encoding.UTF8.GetByteCount(line + Environment.NewLine);
            if (size > _maxBytes / 2)
            {
                break;
            }

            kept.Push(line);
        }

        var rewritten = path + ".new";
        File.WriteAllLines(rewritten, kept, Encoding.UTF8);
        File.Replace(rewritten, path, null);
    }
}
