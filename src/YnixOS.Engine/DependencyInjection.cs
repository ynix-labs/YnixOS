using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace YnixOS.Engine;

/// <summary>Routes Microsoft.Extensions.Logging events to the bounded JSONL operation log without persisting message text or paths.</summary>
public sealed class StructuredLoggerProvider(StructuredFileLogger fileLogger) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new StructuredLogger(fileLogger, categoryName);
    public void Dispose() { }

    private sealed class StructuredLogger(StructuredFileLogger fileLogger, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            var failed = logLevel >= LogLevel.Error || exception is not null;
            var entry = new OperationLogEntry(DateTimeOffset.UtcNow, Guid.NewGuid().ToString("N"), "engine", $"{category}.{logLevel}.event-{eventId.Id}", failed ? 1 : 0, 0, failed ? "failed" : "observed", exception?.GetType().Name, []);
            try { fileLogger.WriteAsync(entry).GetAwaiter().GetResult(); }
            catch { /* Logging must not make image servicing fail when the log disk is full. */ }
        }
    }
}

public static class YnixServiceCollectionExtensions
{
    public static IServiceCollection AddYnixBuilderServices(this IServiceCollection services, string? logDirectory = null, string? workDirectory = null)
    {
        var logPath = logDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YnixOS Builder", "logs");
        var workspace = workDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YnixOS Builder", "work");
        services.AddSingleton(new StructuredFileLogger(logPath));
        services.AddSingleton<ILoggerProvider, StructuredLoggerProvider>();
        services.AddLogging();
        services.AddSingleton<IDismImageInspector, DismImageInspector>();
        services.AddSingleton<IDismCommandRunner, DismCommandRunner>();
        services.AddSingleton<IAdministratorProbe, WindowsAdministratorProbe>();
        services.AddSingleton<IIsoImageWriter, WindowsIsoImageWriter>();
        services.AddSingleton<IFinalIsoInspector, FinalIsoInspector>();
        services.AddSingleton<IIsoMediaProvider, PowerShellIsoMediaProvider>();
        services.AddSingleton<ProfileService>();
        services.AddSingleton<ImageInspector>();
        services.AddSingleton<ProvisionedAppService>();
        services.AddSingleton<IsoInspectionService>();
        services.AddSingleton<DryRunService>();
        services.AddSingleton<UnattendService>();
        services.AddSingleton<UnattendFileService>();
        services.AddSingleton(sp => new UnattendMediaService(sp.GetRequiredService<UnattendService>(), workspace));
        services.AddSingleton<ProfileCustomizationService>();
        services.AddSingleton(sp => new IsoWorkspaceService(workspace, sp.GetRequiredService<IIsoMediaProvider>(), sp.GetRequiredService<ILogger<IsoWorkspaceService>>()));
        services.AddSingleton(sp => new IsoBuildService(sp.GetRequiredService<IIsoImageWriter>(), sp.GetRequiredService<IFinalIsoInspector>(), workspaceRoot: workspace, logger: sp.GetRequiredService<ILogger<IsoBuildService>>()));
        services.AddSingleton(sp => new ImageMountService(sp.GetRequiredService<IDismCommandRunner>(), sp.GetRequiredService<IAdministratorProbe>(), sp.GetRequiredService<IDismImageInspector>(), sp.GetRequiredService<ILogger<ImageMountService>>()));
        return services;
    }
}
