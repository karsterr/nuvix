using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using EnvyTui.Abstractions;
using EnvyTui.Domain.Enums;
using Spectre.Console;
using Spectre.Console.Cli;

namespace EnvyTui.Presentation.Commands;

public sealed class SetModeCommandSettings : CommandSettings
{
    [Description("Set Optimus Mode: integrated, hybrid, or nvidia")]
    [CommandOption("-m|--mode <MODE>")]
    public string? Mode { get; set; }

    [Description("Skip automatic system reboot after applying settings")]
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
            AnsiConsole.MarkupLine("[bold red]Error:[/] Please specify a target mode using '--mode <integrated|hybrid|nvidia>'");
            return 1;
        }

        if (!_rootValidator.IsRunningAsRoot())
        {
            AnsiConsole.MarkupLine("[bold red]Error:[/] Modifying Optimus configurations requires root privileges. Please run with 'sudo'.");
            return 1;
        }

        var targetMode = settings.Mode.ToLowerInvariant() switch
        {
            "integrated" => OptimusMode.Integrated,
            "hybrid" => OptimusMode.Hybrid,
            "nvidia" => OptimusMode.Nvidia,
            _ => (OptimusMode?)null
        };

        if (!targetMode.HasValue)
        {
            AnsiConsole.MarkupLine($"[bold red]Error:[/] Invalid mode '{settings.Mode}'. Valid options are: integrated, hybrid, nvidia.");
            return 1;
        }

        var currentMode = _optimusEngine.GetCurrentMode();
        if (currentMode == targetMode.Value)
        {
            AnsiConsole.MarkupLine($"[yellow]System is already running in {targetMode.Value} mode.[/]");
            return 0;
        }

        AnsiConsole.MarkupLine($"[bold green]Switching Optimus mode to:[/] [bold yellow]{targetMode.Value}[/]");
        await _optimusEngine.SetModeAsync(targetMode.Value, noReboot: settings.NoReboot);

        if (settings.NoReboot)
        {
            AnsiConsole.MarkupLine("[bold cyan]Configuration written successfully (No reboot requested).[/]");
        }
        else
        {
            AnsiConsole.MarkupLine("[bold red]System reboot initiated...[/]");
        }

        return 0;
    }
}
