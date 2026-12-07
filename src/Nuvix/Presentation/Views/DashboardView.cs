using Nuvix.Abstractions;
using Nuvix.Domain.Enums;
using Spectre.Console;

namespace Nuvix.Presentation.Views;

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
            new FigletText("nuvix")
                .LeftJustified()
                .Color(Color.Green));

        AnsiConsole.MarkupLine("[grey]NVIDIA Optimus GPU Session Manager for Linux[/]\n");

        var currentMode = _optimusEngine.GetCurrentMode();
        var configuredMode = _optimusEngine.GetConfiguredMode();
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

        var modeMarkup = currentMode switch
        {
            OptimusMode.Integrated => "[bold green]Integrated Mode[/] (iGPU Only - Power Saver)",
            OptimusMode.Hybrid => "[bold cyan]Hybrid Mode[/] (PRIME Offload - Dynamic PM)",
            OptimusMode.Nvidia => "[bold red]NVIDIA Mode[/] (dGPU Primary - Maximum Performance)",
            _ => "[bold grey]Unknown Mode[/]"
        };

        table.AddRow("[bold white]Active Mode[/]", modeMarkup);

        var acMarkup = power.IsAcConnected ? "[bold green]Plugged In (AC)[/]" : "[bold yellow]On Battery[/]";
        var battMarkup = power.BatteryLevel.HasValue
            ? $"{power.BatteryLevel.Value}% ({Markup.Escape(power.Status)})"
            : "N/A";
        table.AddRow("[bold white]Power Supply[/]", $"{acMarkup} | Battery: {battMarkup}");

        if (iGpu != null)
        {
            table.AddRow(
                "[bold white]Integrated iGPU[/]",
                $"{Markup.Escape(iGpu.DisplayName)} [grey]({Markup.Escape(iGpu.PciPath)})[/] | Driver: [blue]{Markup.Escape(iGpu.Driver ?? "N/A")}[/]");
        }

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

            table.AddRow(
                "[bold white]Discrete dGPU[/]",
                $"{Markup.Escape(dGpu.DisplayName)} [grey]({Markup.Escape(dGpu.PciPath)})[/] | Driver: [blue]{Markup.Escape(dGpu.Driver ?? "N/A")}[/] | PM: [{pwrStateColor}]{dGpu.PowerState}[/]");
        }

        AnsiConsole.Write(table);
        AnsiConsole.WriteLine();

        // 3. Mode Selection Prompt
        var choice = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold white]Select Optimus GPU Mode:[/]")
                .PageSize(6)
                .AddChoices(
                [
                    "Integrated Mode (iGPU Only - Max Battery Life)",
                    "Hybrid Mode     (PRIME Offload - Dynamic Power Management)",
                    "Nvidia Mode     (dGPU Primary - Max Performance)",
                    "Exit / Cancel"
                ]));

        OptimusMode? targetMode = choice switch
        {
            var c when c.StartsWith("Integrated", StringComparison.Ordinal) => OptimusMode.Integrated,
            var c when c.StartsWith("Hybrid", StringComparison.Ordinal) => OptimusMode.Hybrid,
            var c when c.StartsWith("Nvidia", StringComparison.Ordinal) => OptimusMode.Nvidia,
            _ => null
        };

        if (!targetMode.HasValue)
        {
            AnsiConsole.MarkupLine("[yellow]Operation cancelled.[/]");
            return 0;
        }

        if (targetMode.Value == configuredMode)
        {
            AnsiConsole.MarkupLine($"[yellow]System is already configured in {targetMode.Value} mode.[/]");
            return 0;
        }

        if (!_rootValidator.IsRunningAsRoot())
        {
            AnsiConsole.MarkupLine("\n[bold red]Error:[/] Changing GPU mode requires [bold yellow]root (sudo)[/] privileges!");
            AnsiConsole.MarkupLine("[grey]Please rerun the application with 'sudo nuvix'.[/]");
            return 1;
        }

        // Ask for reboot preference (default false for safety).
        var rebootRequested = AnsiConsole.Confirm(
            "Gracefully reboot the system after applying configuration?",
            defaultValue: false);

        // Apply configuration files first without triggering an immediate reboot.
        await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .SpinnerStyle(Style.Parse("green bold"))
            .StartAsync($"Applying {targetMode.Value} mode configuration...", async _ =>
            {
                await _optimusEngine.SetModeAsync(targetMode.Value, noReboot: true, ct: ct);
            });

        AnsiConsole.MarkupLine($"\n[bold green]Success:[/] Switched to [bold yellow]{targetMode.Value}[/] mode!");

        if (rebootRequested)
        {
            var cancelled = await RunCancellableCountdownAsync(seconds: 5, ct);
            if (cancelled)
            {
                AnsiConsole.MarkupLine("\n[yellow]Reboot cancelled. Configurations were saved; please reboot manually when ready (e.g. 'sudo systemctl reboot').[/]");
                return 0;
            }

            AnsiConsole.MarkupLine("[bold yellow]Initiating graceful system reboot via systemctl...[/]");
            var rebooted = await _optimusEngine.RebootAsync(ct);
            if (!rebooted)
            {
                AnsiConsole.MarkupLine("[bold yellow]Warning:[/] Automatic reboot via systemctl is unavailable or failed. Please reboot manually (e.g. 'sudo systemctl reboot').");
            }
        }
        else
        {
            AnsiConsole.MarkupLine("[bold cyan]Configurations written successfully. Please reboot manually when ready (e.g. 'sudo systemctl reboot').[/]");
        }

        return 0;
    }

    internal static async Task<bool> RunCancellableCountdownAsync(int seconds, CancellationToken externalCt, Func<int, CancellationToken, Task>? delayAsync = null)
    {
        delayAsync ??= static (ms, token) => Task.Delay(ms, token);

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
        ConsoleCancelEventHandler cancelHandler = (_, e) =>
        {
            e.Cancel = true;
            linkedCts.Cancel();
        };

        Console.CancelKeyPress += cancelHandler;
        try
        {
            AnsiConsole.MarkupLine($"[bold red]System reboot will begin in {seconds} seconds... Press Ctrl+C to cancel.[/]");
            for (int i = seconds; i > 0; i--)
            {
                AnsiConsole.Markup($"\rRebooting in [bold yellow]{i}[/] seconds... ");
                await delayAsync(1000, linkedCts.Token);
            }
            AnsiConsole.WriteLine();
            return false;
        }
        catch (OperationCanceledException)
        {
            return true;
        }
        finally
        {
            Console.CancelKeyPress -= cancelHandler;
        }
    }
}
