using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using EnvyTui.Abstractions;
using EnvyTui.Domain.Enums;
using Spectre.Console;
using Spectre.Console.Cli;

namespace EnvyTui.Presentation.Commands;

public sealed class StatusCommandSettings : CommandSettings
{
    [Description("Show current Optimus status and hardware information")]
    [CommandOption("-s|--status")]
    public bool Status { get; set; }
}

public sealed class StatusCommand : Command<StatusCommandSettings>
{
    private readonly IOptimusEngine _optimusEngine;

    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(StatusCommandSettings))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(StatusCommand))]
    public StatusCommand(IOptimusEngine optimusEngine)
    {
        _optimusEngine = optimusEngine;
    }

    public override int Execute(CommandContext context, StatusCommandSettings settings)
    {
        var currentMode = _optimusEngine.GetCurrentMode();
        var gpus = _optimusEngine.GetGpus();
        var power = _optimusEngine.GetPowerStatus();

        var dGpu = gpus.FirstOrDefault(g => g.IsDiscrete) ?? gpus.FirstOrDefault(g => g.Vendor == GpuVendor.Nvidia);
        var iGpu = gpus.FirstOrDefault(g => !g.IsDiscrete) ?? gpus.FirstOrDefault(g => g.Vendor == GpuVendor.Amd || g.Vendor == GpuVendor.Intel);

        AnsiConsole.MarkupLine($"[bold white]Current Optimus Mode:[/] [bold yellow]{currentMode}[/]");
        
        if (iGpu != null)
        {
            AnsiConsole.MarkupLine($"[bold white]Integrated iGPU:[/] {iGpu.DisplayName} [grey]({iGpu.PciPath})[/] - Driver: [blue]{iGpu.Driver ?? "N/A"}[/]");
        }

        if (dGpu != null)
        {
            AnsiConsole.MarkupLine($"[bold white]Discrete dGPU:[/]   {dGpu.DisplayName} [grey]({dGpu.PciPath})[/] - Driver: [blue]{dGpu.Driver ?? "N/A"}[/] - State: [cyan]{dGpu.PowerState}[/]");
        }

        var acState = power.IsAcConnected ? "AC (Plugged In)" : "Battery";
        var batVal = power.BatteryLevel.HasValue ? $"{power.BatteryLevel.Value}%" : "N/A";
        AnsiConsole.MarkupLine($"[bold white]Power Source:[/]    {acState} (Battery: {batVal}, Status: {power.Status})");

        return 0;
    }
}
