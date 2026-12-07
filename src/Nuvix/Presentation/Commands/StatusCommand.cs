using System.Diagnostics.CodeAnalysis;
using Nuvix.Abstractions;
using Nuvix.Domain.Enums;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Nuvix.Presentation.Commands;

public sealed class StatusCommand : Command
{
    private readonly IOptimusEngine _optimusEngine;

    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(StatusCommand))]
    public StatusCommand(IOptimusEngine optimusEngine)
    {
        _optimusEngine = optimusEngine;
    }

    public override int Execute(CommandContext context)
    {
        var currentMode = _optimusEngine.GetCurrentMode();
        var gpus = _optimusEngine.GetGpus();
        var power = _optimusEngine.GetPowerStatus();

        var dGpu = gpus.FirstOrDefault(g => g.IsDiscrete) ?? gpus.FirstOrDefault(g => g.Vendor == GpuVendor.Nvidia);
        var iGpu = gpus.FirstOrDefault(g => !g.IsDiscrete) ?? gpus.FirstOrDefault(g => g.Vendor == GpuVendor.Amd || g.Vendor == GpuVendor.Intel);

        AnsiConsole.MarkupLine($"[bold white]Current Optimus Mode:[/] [bold yellow]{currentMode}[/]");

        if (iGpu != null)
        {
            AnsiConsole.MarkupLine(
                $"[bold white]Integrated iGPU:[/] {Markup.Escape(iGpu.DisplayName)} [grey]({Markup.Escape(iGpu.PciPath)})[/] - Driver: [blue]{Markup.Escape(iGpu.Driver ?? "N/A")}[/]");
        }

        if (dGpu != null)
        {
            AnsiConsole.MarkupLine(
                $"[bold white]Discrete dGPU:[/]   {Markup.Escape(dGpu.DisplayName)} [grey]({Markup.Escape(dGpu.PciPath)})[/] - Driver: [blue]{Markup.Escape(dGpu.Driver ?? "N/A")}[/] - State: [cyan]{dGpu.PowerState}[/]");
        }

        var acState = power.IsAcConnected ? "AC (Plugged In)" : "Battery";
        var batVal = power.BatteryLevel.HasValue ? $"{power.BatteryLevel.Value}%" : "N/A";
        AnsiConsole.MarkupLine(
            $"[bold white]Power Source:[/]    {acState} (Battery: {batVal}, Status: {Markup.Escape(power.Status)})");

        return 0;
    }
}
