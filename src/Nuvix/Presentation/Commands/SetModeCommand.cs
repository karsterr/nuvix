using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using Nuvix.Abstractions;
using Nuvix.Domain.Enums;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Nuvix.Presentation.Commands;

public sealed class SetModeCommandSettings : CommandSettings
{
    [Description("Target Optimus mode: integrated, hybrid, or nvidia")]
    [CommandOption("-m|--mode <MODE>")]
    public string? Mode { get; set; }

    [Description("Initiate a graceful system reboot via systemctl after applying settings")]
    [CommandOption("--reboot")]
    public bool Reboot { get; set; }

    [Description("Skip automatic reboot after applying settings (default)")]
    [CommandOption("--no-reboot")]
    public bool NoReboot { get; set; }
}

public sealed class SetModeCommand : AsyncCommand<SetModeCommandSettings>
{
    private readonly IOptimusEngine _optimusEngine;
    private readonly IRootAccessValidator _rootValidator;

    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(SetModeCommandSettings))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(SetModeCommand))]
    public SetModeCommand(IOptimusEngine optimusEngine, IRootAccessValidator rootValidator)
    {
        _optimusEngine = optimusEngine;
        _rootValidator = rootValidator;
    }

    public override async Task<int> ExecuteAsync(CommandContext context, SetModeCommandSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Mode))
        {
            AnsiConsole.MarkupLine("[bold red]Error:[/] Please specify a target mode using '--mode <integrated|hybrid|nvidia>'.");
            return 1;
        }

        if (!_rootValidator.IsRunningAsRoot())
        {
            AnsiConsole.MarkupLine("[bold red]Error:[/] Modifying Optimus configurations requires root privileges. Please rerun with 'sudo'.");
            return 1;
        }

        var targetMode = settings.Mode.Trim().ToLowerInvariant() switch
        {
            "integrated" => OptimusMode.Integrated,
            "hybrid" => OptimusMode.Hybrid,
            "nvidia" => OptimusMode.Nvidia,
            _ => (OptimusMode?)null
        };

        if (!targetMode.HasValue)
        {
            AnsiConsole.MarkupLine($"[bold red]Error:[/] Invalid mode '{Markup.Escape(settings.Mode)}'. Valid options are: integrated, hybrid, nvidia.");
            return 1;
        }

        var configuredMode = _optimusEngine.GetConfiguredMode();
        if (configuredMode == targetMode.Value)
        {
            AnsiConsole.MarkupLine($"[yellow]System is already configured in {targetMode.Value} mode.[/]");
            return 0;
        }

        var currentMode = _optimusEngine.GetCurrentMode();
        if (!configuredMode.HasValue && currentMode == targetMode.Value)
        {
            AnsiConsole.MarkupLine($"[bold green]Applying explicit Optimus mode configuration:[/] [bold yellow]{targetMode.Value}[/]");
        }
        else
        {
            AnsiConsole.MarkupLine($"[bold green]Switching Optimus mode to:[/] [bold yellow]{targetMode.Value}[/]");
        }
        await _optimusEngine.SetModeAsync(targetMode.Value, noReboot: true);

        var shouldReboot = settings.Reboot && !settings.NoReboot;
        if (shouldReboot)
        {
            AnsiConsole.MarkupLine("[bold yellow]Initiating graceful system reboot via systemctl...[/]");
            var rebooted = await _optimusEngine.RebootAsync();
            if (!rebooted)
            {
                AnsiConsole.MarkupLine("[bold yellow]Warning:[/] Automatic reboot via systemctl is unavailable or failed. Please reboot manually (e.g. 'sudo systemctl reboot').");
            }
        }
        else
        {
            AnsiConsole.MarkupLine("[bold cyan]Configuration written successfully. Please reboot manually when ready (e.g. 'sudo systemctl reboot').[/]");
        }

        return 0;
    }
}
