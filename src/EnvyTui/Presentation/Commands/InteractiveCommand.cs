using System.Diagnostics.CodeAnalysis;
using EnvyTui.Presentation.Views;
using Spectre.Console.Cli;

namespace EnvyTui.Presentation.Commands;

public sealed class InteractiveCommand : AsyncCommand<EmptyCommandSettings>
{
    private readonly DashboardView _dashboardView;

    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(EmptyCommandSettings))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(InteractiveCommand))]
    public InteractiveCommand(DashboardView dashboardView)
    {
        _dashboardView = dashboardView;
    }

    public override async Task<int> ExecuteAsync(CommandContext context, EmptyCommandSettings settings)
    {
        return await _dashboardView.RenderAsync();
    }
}
