using Microsoft.Extensions.DependencyInjection;
using Nuvix.Abstractions;
using Nuvix.Domain.Enums;
using Nuvix.Domain.Models;
using Nuvix.Presentation.Commands;
using Nuvix.Presentation.Views;
using Spectre.Console;
using Spectre.Console.Cli;
using Xunit;

namespace Nuvix.Tests;

public sealed class PresentationTests
{
    private sealed class StubEngine : IOptimusEngine
    {
        public OptimusMode CurrentMode { get; set; } = OptimusMode.Hybrid;
        public OptimusMode? ConfiguredMode { get; set; }
        public List<OptimusMode> AppliedModes { get; } = [];
        public int RebootCalls { get; private set; }
        public bool RebootResult { get; set; } = true;

        public OptimusMode GetCurrentMode() => CurrentMode;
        public OptimusMode? GetConfiguredMode() => ConfiguredMode;

        public Task<bool> SetModeAsync(OptimusMode targetMode, bool noReboot = true, CancellationToken ct = default)
        {
            AppliedModes.Add(targetMode);
            CurrentMode = targetMode;
            ConfiguredMode = targetMode;
            return Task.FromResult(true);
        }

        public Task<bool> RebootAsync(CancellationToken ct = default)
        {
            RebootCalls++;
            return Task.FromResult(RebootResult);
        }

        public IReadOnlyList<GpuDeviceInfo> GetGpus() => [];
        public PowerSupplyInfo GetPowerStatus() => new();
    }

    private sealed class StubRootValidator(bool isRoot) : IRootAccessValidator
    {
        public bool IsRunningAsRoot() => isRoot;
        public void EnsureRootAccess()
        {
            if (!isRoot) throw new UnauthorizedAccessException("Not root");
        }
    }

    private sealed class EmptyRemainingArgs : IRemainingArguments
    {
        public ILookup<string, string?> Parsed => Enumerable.Empty<string>().ToLookup(x => x, _ => (string?)null);
        public IReadOnlyList<string> Raw => [];
    }

    [Theory]
    [InlineData("[red]broken[/] [unclosed")]
    [InlineData("Cannot write /etc/modprobe.d/[nuvix].conf")]
    [InlineData("[[double]] [brackets]")]
    public void FormatErrorMarkup_EscapesSpectreMarkupBracketsSafely(string rawExceptionMessage)
    {
        var ex = new InvalidOperationException(rawExceptionMessage);
        var formatted = Program.FormatErrorMarkup("Unexpected Error", ex);

        // Constructing Spectre.Console.Markup parses markup tokens and throws if unescaped brackets break syntax.
        var rendered = new Markup(formatted);
        Assert.NotNull(rendered);
    }

    [Fact]
    public async Task SetModeCommand_HandlesInvalidModeWithBrackets_WithoutCrashing()
    {
        var engine = new StubEngine();
        var cmd = new SetModeCommand(engine, new StubRootValidator(isRoot: true));
        var ctx = new CommandContext([], new EmptyRemainingArgs(), "set", null);

        var exitCode = await cmd.ExecuteAsync(ctx, new SetModeCommandSettings { Mode = "[broken-markup]" });

        Assert.Equal(1, exitCode);
        Assert.Empty(engine.AppliedModes);
    }

    [Fact]
    public async Task SetModeCommand_DoesNotRebootByDefault()
    {
        var engine = new StubEngine();
        var cmd = new SetModeCommand(engine, new StubRootValidator(isRoot: true));
        var ctx = new CommandContext([], new EmptyRemainingArgs(), "set", null);

        var exitCode = await cmd.ExecuteAsync(ctx, new SetModeCommandSettings { Mode = "integrated" });

        Assert.Equal(0, exitCode);
        Assert.Single(engine.AppliedModes, OptimusMode.Integrated);
        Assert.Equal(0, engine.RebootCalls);
    }

    [Fact]
    public async Task SetModeCommand_FreshSystemHybrid_AppliesExplicitly_ThenSkipsSecondInvocation()
    {
        var engine = new StubEngine { CurrentMode = OptimusMode.Hybrid, ConfiguredMode = null };
        var cmd = new SetModeCommand(engine, new StubRootValidator(isRoot: true));
        var ctx = new CommandContext([], new EmptyRemainingArgs(), "set", null);

        // First call on fresh system must NOT silently no-op.
        var firstExit = await cmd.ExecuteAsync(ctx, new SetModeCommandSettings { Mode = "hybrid" });
        Assert.Equal(0, firstExit);
        Assert.Single(engine.AppliedModes, OptimusMode.Hybrid);
        Assert.Equal(OptimusMode.Hybrid, engine.ConfiguredMode);

        // Second call once explicitly configured should short-circuit without reapplying.
        var secondExit = await cmd.ExecuteAsync(ctx, new SetModeCommandSettings { Mode = "hybrid" });
        Assert.Equal(0, secondExit);
        Assert.Single(engine.AppliedModes);
    }

    [Fact]
    public async Task SetModeCommand_RebootsOnlyWhenRebootFlagIsSetAndNotOverridden()
    {
        var engine = new StubEngine();
        var cmd = new SetModeCommand(engine, new StubRootValidator(isRoot: true));
        var ctx = new CommandContext([], new EmptyRemainingArgs(), "set", null);

        var exitCode = await cmd.ExecuteAsync(ctx, new SetModeCommandSettings { Mode = "nvidia", Reboot = true });
        Assert.Equal(0, exitCode);
        Assert.Equal(1, engine.RebootCalls);

        // --no-reboot overrides --reboot
        var exitCode2 = await cmd.ExecuteAsync(ctx, new SetModeCommandSettings { Mode = "integrated", Reboot = true, NoReboot = true });
        Assert.Equal(0, exitCode2);
        Assert.Equal(1, engine.RebootCalls);
    }

    [Fact]
    public async Task DashboardView_RunCancellableCountdownAsync_CompletesAndSupportsCancellation()
    {
        var ticks = 0;
        var cancelled = await DashboardView.RunCancellableCountdownAsync(
            seconds: 3,
            CancellationToken.None,
            delayAsync: (_, _) =>
            {
                ticks++;
                return Task.CompletedTask;
            });

        Assert.False(cancelled);
        Assert.Equal(3, ticks);

        using var cts = new CancellationTokenSource();
        var cancelTicks = 0;
        var wasCancelled = await DashboardView.RunCancellableCountdownAsync(
            seconds: 5,
            cts.Token,
            delayAsync: (_, token) =>
            {
                cancelTicks++;
                cts.Cancel();
                token.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            });

        Assert.True(wasCancelled);
        Assert.Equal(1, cancelTicks);
    }

    [Fact]
    public async Task CommandApp_HelpOutput_RendersWithoutSpectreMarkupErrors()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IOptimusEngine>(new StubEngine());
        services.AddSingleton<IRootAccessValidator>(new StubRootValidator(isRoot: true));
        services.AddSingleton<DashboardView>();
        services.AddTransient<InteractiveCommand>();
        services.AddTransient<SetModeCommand>();
        services.AddTransient<StatusCommand>();

        var app = Program.CreateCommandApp(services);

        Assert.Equal(0, await app.RunAsync(["--help"]));
        Assert.Equal(0, await app.RunAsync(["set", "--help"]));
        Assert.Equal(0, await app.RunAsync(["status", "--help"]));
        Assert.Equal(0, await app.RunAsync(["status"]));
    }
}
