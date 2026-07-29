using EnvyTui.Abstractions;
using EnvyTui.Domain.Models;
using EnvyTui.Infrastructure.Configuration;
using EnvyTui.Infrastructure.Engine;
using EnvyTui.Infrastructure.Engine.Strategies;
using EnvyTui.Infrastructure.Security;
using EnvyTui.Infrastructure.SysFs;
using EnvyTui.Presentation.Commands;
using EnvyTui.Presentation.DependencyInjection;
using EnvyTui.Presentation.Views;
using Microsoft.Extensions.DependencyInjection;
using Spectre.Console;
using Spectre.Console.Cli;

namespace EnvyTui;

internal class Program
{
    private static async Task<int> Main(string[] args)
    {
        try
        {
            var services = new ServiceCollection();

            // Core Options & SysFs
            services.AddSingleton<OptimusConfigPathOptions>();
            services.AddSingleton<ISysFsReader, SysFsReader>();
            services.AddSingleton<IGpuDetector, SysFsGpuDetector>();
            services.AddSingleton<IPowerManager, SysFsPowerManager>();
            services.AddSingleton<IRootAccessValidator, LinuxRootAccessValidator>();

            // Config Writers & Atomic Writer
            services.AddSingleton<IAtomicFileWriter, AtomicFileWriter>();
            services.AddSingleton<ModprobeConfigWriter>();
            services.AddSingleton<UdevRulesWriter>();
            services.AddSingleton<XorgConfigWriter>();
            services.AddSingleton<IConfigWriter, ConfigWriter>();

            // Strategies (registered as IEnumerable<IOptimusModeStrategy>)
            services.AddSingleton<IOptimusModeStrategy, IntegratedModeStrategy>();
            services.AddSingleton<IOptimusModeStrategy, HybridModeStrategy>();
            services.AddSingleton<IOptimusModeStrategy, NvidiaModeStrategy>();

            // Engine
            services.AddSingleton<IOptimusEngine, OptimusEngine>();

            // Presentation
            services.AddSingleton<DashboardView>();
            services.AddTransient<InteractiveCommand>();
            services.AddTransient<SetModeCommand>();
            services.AddTransient<StatusCommand>();

            var registrar = new TypeRegistrar(services);
            var app = new CommandApp<InteractiveCommand>(registrar);

            app.Configure(config =>
            {
                config.SetApplicationName("envytui");

                config.AddCommand<InteractiveCommand>("tui")
                    .WithDescription("Launch interactive TUI dashboard (Default)");

                config.AddCommand<SetModeCommand>("set")
                    .WithDescription("Set Optimus mode headlessly (--mode integrated|hybrid|nvidia)");

                config.AddCommand<StatusCommand>("status")
                    .WithDescription("Display system and GPU status");
            });

            return await app.RunAsync(args);
        }
        catch (UnauthorizedAccessException ex)
        {
            AnsiConsole.MarkupLine($"[bold red]Permission Error:[/] {ex.Message}");
            return 1;
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[bold red]Unexpected Error:[/] {ex.Message}");
            return 1;
        }
    }
}
