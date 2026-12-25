using System;
using System.IO;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class PowerShellScriptTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"voice orders {Guid.NewGuid():N}");

    public PowerShellScriptTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public async Task Finished_script_has_no_problem()
    {
        var problem = await Run("Set-Content -Path (Join-Path $PSScriptRoot 'done.txt') -Value 'done'");

        problem.Should().BeNull();
        File.Exists(Path.Combine(_folder, "done.txt")).Should().BeTrue();
    }

    [Fact]
    public async Task Error_of_the_script_is_returned() => (await Run("throw 'Port 8179 is already in use.'")).Should().Contain("Port 8179 is already in use.");

    [Fact]
    public async Task Missing_script_is_named()
    {
        var path = Path.Combine(_folder, "missing.ps1");

        (await new PowerShellScript(path).Run()).Should().Be($"file not found: {path}");
    }

    private Task<string?> Run(string text)
    {
        var path = Path.Combine(_folder, "script.ps1");
        File.WriteAllText(path, text);
        return new PowerShellScript(path).Run();
    }
}
