using Microsoft.Extensions.DependencyInjection;
using Nuvix.Abstractions;
using Nuvix.Domain.Enums;
using Nuvix.Domain.Models;
using Nuvix.Infrastructure.Configuration;
using Nuvix.Infrastructure.Engine;
using Nuvix.Infrastructure.Engine.Strategies;
using Nuvix.Infrastructure.Security;
using Nuvix.Infrastructure.SysFs;
using Nuvix.Presentation.Commands;
using Nuvix.Presentation.DependencyInjection;
using Nuvix.Presentation.Views;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Nuvix;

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
            services.AddSingleton<ISystemRebooter, SystemdRebooter>();

            // Config Writers & Atomic Writer
            services.AddSingleton<IAtomicFileWriter, AtomicFileWriter>();
            services.AddSingleton<ModprobeConfigWriter>();
            services.AddSingleton<UdevRulesWriter>();
            services.AddSingleton<XorgConfigWriter>();
            services.AddSingleton<IConfigWriter, ConfigWriter>();

            // Strategies (registered as IEnumerable<IOptimusModeStrategy> without reflection)
            services.AddSingleton<IOptimusModeStrategy>(sp => new OptimusModeStrategy(
                OptimusMode.Integrated,
                sp.GetRequiredService<IConfigWriter>(),
                sp.GetRequiredService<IGpuDetector>()));
            services.AddSingleton<IOptimusModeStrategy>(sp => new OptimusModeStrategy(
                OptimusMode.Hybrid,
                sp.GetRequiredService<IConfigWriter>(),
                sp.GetRequiredService<IGpuDetector>()));
            services.AddSingleton<IOptimusModeStrategy>(sp => new OptimusModeStrategy(
                OptimusMode.Nvidia,
                sp.GetRequiredService<IConfigWriter>(),
                sp.GetRequiredService<IGpuDetector>()));

            // Engine
            services.AddSingleton<IOptimusEngine, OptimusEngine>();

            // Presentation
            services.AddSingleton<DashboardView>();
            services.AddTransient<InteractiveCommand>();
            services.AddTransient<SetModeCommand>();
            services.AddTransient<StatusCommand>();

            var app = CreateCommandApp(services);

            return await app.RunAsync(args);
        }
        catch (UnauthorizedAccessException ex)
        {
            AnsiConsole.MarkupLine(FormatErrorMarkup("Permission Error", ex));
            return 1;
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine(FormatErrorMarkup("Unexpected Error", ex));
            return 1;
        }
    }

    internal static CommandApp<InteractiveCommand> CreateCommandApp(IServiceCollection services)
    {
        var registrar = new TypeRegistrar(services);
        var app = new CommandApp<InteractiveCommand>(registrar);

        app.Configure(config =>
        {
            config.SetApplicationName("nuvix");

            config.AddCommand<InteractiveCommand>("tui")
                .WithDescription("Launch interactive TUI dashboard (default)");

            config.AddCommand<SetModeCommand>("set")
                .WithDescription("Set Optimus mode headlessly (--mode integrated|hybrid|nvidia)");

            config.AddCommand<StatusCommand>("status")
                .WithDescription("Display system and GPU status");
        });

        return app;
    }

    internal static string FormatErrorMarkup(string label, Exception ex)
    {
        return $"[bold red]{Markup.Escape(label)}:[/] {Markup.Escape(ex.Message)}";
    }
}
