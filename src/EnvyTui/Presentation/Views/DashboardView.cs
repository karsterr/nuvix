using EnvyTui.Abstractions;
using EnvyTui.Domain.Enums;
using Spectre.Console;

namespace EnvyTui.Presentation.Views;

public sealed class DashboardView
{
    private readonly IOptimusEngine _optimusEngine;
    private readonly IRootAccessValidator _rootValidator;

    public DashboardView(IOptimusEngine optimusEngine, IRootAccessValidator rootValidator)
    {
        _optimusEngine = optimusEngine;
        _rootValidator = rootValidator;
    }

    public async Task<int> RenderAsync(CancellationToken ct = default)
    {
        AnsiConsole.Clear();

        // 1. Header Banner
        AnsiConsole.Write(
            new FigletText("envytui")
                .LeftJustified()
                .Color(Color.Green));

        AnsiConsole.MarkupLine("[grey]NVIDIA Optimus Session Manager for Linux (Wayland / Hyprland)[/]\n");

        var currentMode = _optimusEngine.GetCurrentMode();
        var gpus = _optimusEngine.GetGpus();
        var power = _optimusEngine.GetPowerStatus();

        var dGpu = gpus.FirstOrDefault(g => g.IsDiscrete) ?? gpus.FirstOrDefault(g => g.Vendor == GpuVendor.Nvidia);
        var iGpu = gpus.FirstOrDefault(g => !g.IsDiscrete) ?? gpus.FirstOrDefault(g => g.Vendor == GpuVendor.Amd || g.Vendor == GpuVendor.Intel);

        // 2. Hardware Dashboard Table
        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderColor(Color.Green)
            .Title("[bold white]System Status & Hardware Info[/]");

        table.AddColumn(new TableColumn("[bold yellow]Component[/]").LeftAligned());
        table.AddColumn(new TableColumn("[bold yellow]Details[/]").LeftAligned());

        // Mode row
        var modeMarkup = currentMode switch
        {
            OptimusMode.Integrated => "[bold green]Integrated Mode[/] (iGPU Only - Power Saver)",
            OptimusMode.Hybrid => "[bold cyan]Hybrid Mode[/] (PRIME Offload - Dynamic PM)",
            OptimusMode.Nvidia => "[bold red]NVIDIA Mode[/] (dGPU Primary - Maximum Performance)",
            _ => "[bold grey]Unknown Mode[/]"
        };

        table.AddRow("[bold white]Active Mode[/]", modeMarkup);

        // Power Status
        var acMarkup = power.IsAcConnected ? "[bold green]Plugged In (AC)[/]" : "[bold yellow]On Battery[/]";
        var battMarkup = power.BatteryLevel.HasValue ? $"{power.BatteryLevel.Value}% ({power.Status})" : "N/A";
        table.AddRow("[bold white]Power Supply[/]", $"{acMarkup} | Battery: {battMarkup}");

        // iGPU Row
        if (iGpu != null)
        {
            table.AddRow("[bold white]Integrated iGPU[/]", $"{iGpu.DisplayName} [grey]({iGpu.PciPath})[/] | Driver: [blue]{iGpu.Driver ?? "N/A"}[/]");
        }

        // dGPU Row
        if (dGpu != null)
        {
            var pwrStateColor = dGpu.PowerState switch
            {
                GpuPowerState.Active => "green",
                GpuPowerState.RuntimeD3 => "cyan",
                GpuPowerState.Suspended => "yellow",
                GpuPowerState.Off => "red",
                _ => "grey"
            };

            table.AddRow("[bold white]Discrete dGPU[/]", $"{dGpu.DisplayName} [grey]({dGpu.PciPath})[/] | Driver: [blue]{dGpu.Driver ?? "N/A"}[/] | PM: [{pwrStateColor}]{dGpu.PowerState}[/]");
        }

        AnsiConsole.Write(table);
        AnsiConsole.WriteLine();

        // 3. Mode Selection Prompt
        var choice = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold white]Select Optimus GPU Mode:[/]")
                .PageSize(6)
                .AddChoices(new[]
                {
                    "Integrated Mode (iGPU Only - Max Battery Life)",
                    "Hybrid Mode     (PRIME Offload - Dynamic Power Management)",
                    "Nvidia Mode     (dGPU Primary - Max Performance)",
                    "Exit / Cancel"
                }));

        OptimusMode? targetMode = choice switch
        {
            var c when c.StartsWith("Integrated") => OptimusMode.Integrated,
            var c when c.StartsWith("Hybrid") => OptimusMode.Hybrid,
            var c when c.StartsWith("Nvidia") => OptimusMode.Nvidia,
            _ => null
        };

        if (!targetMode.HasValue)
        {
            AnsiConsole.MarkupLine("[yellow]Operation cancelled.[/]");
            return 0;
        }

        if (targetMode.Value == currentMode)
        {
            AnsiConsole.MarkupLine($"[yellow]System is already in {targetMode.Value} mode.[/]");
            return 0;
        }

        // Check root permission
        if (!_rootValidator.IsRunningAsRoot())
        {
            AnsiConsole.MarkupLine("\n[bold red]Error:[/] Changing GPU mode requires [bold yellow]root (sudo)[/] privileges!");
            AnsiConsole.MarkupLine("[grey]Please rerun the application with 'sudo envytui'[/]");
            return 1;
        }

        // Ask for reboot preference
        var rebootChoice = AnsiConsole.Confirm("Reboot system immediately after applying configuration?", defaultValue: true);
        var noReboot = !rebootChoice;

        // Apply configuration with spinner
        await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .SpinnerStyle(Style.Parse("green bold"))
            .StartAsync($"Applying {targetMode.Value} mode configuration...", async ctx =>
            {
                await _optimusEngine.SetModeAsync(targetMode.Value, noReboot: noReboot, ct: ct);
            });

        AnsiConsole.MarkupLine($"\n[bold green]Success:[/] Switched to [bold yellow]{targetMode.Value}[/] mode!");

        if (!noReboot)
        {
            AnsiConsole.MarkupLine("[bold red]System reboot initiated in 5 seconds... Press Ctrl+C to cancel.[/]");
            for (int i = 5; i > 0; i--)
            {
                AnsiConsole.Markup($"\rRebooting in [bold yellow]{i}[/] seconds...");
                await Task.Delay(1000, ct);
            }
            AnsiConsole.WriteLine();
        }
        else
        {
            AnsiConsole.MarkupLine("[bold cyan]Configurations written successfully. Please reboot manually when ready.[/]");
        }

        return 0;
    }
}
