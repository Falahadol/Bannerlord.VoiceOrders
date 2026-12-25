using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Bannerlord.VoiceOrders.Core.Speech;

public sealed class PowerShellScript
{
    private readonly string _path;

    public PowerShellScript(string path) => _path = path;

    public async Task<string?> Run()
    {
        if (!File.Exists(_path))
        {
            return $"file not found: {_path}";
        }

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -File \"{_path}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            }
        };
        process.Start();
        var output = process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();
        await output;
        process.WaitForExit();
        return process.ExitCode == 0 ? null : FirstLine(error) ?? $"exit code {process.ExitCode}";
    }

    private static string? FirstLine(string text) =>
        text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(line => line.Trim()).FirstOrDefault(line => line.Length > 0);
}
