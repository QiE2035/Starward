using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Starward.GameInstall;
using ZiggyCreatures.Caching.Fusion;

namespace Starward.Linux.GameInstall;

/// <summary>
/// Builds the service container the upstream install stack expects.
/// </summary>
/// <remarks>
/// The install pipeline lives in <c>Starward.GameInstall</c>, which targets plain <c>net11.0</c> and builds on
/// Linux — the Windows-only calls inside it are guarded at runtime. Rather than reimplementing Sophon downloads,
/// file verification and the step machine, the port hosts that library: this type only supplies the pieces the
/// container does not create for itself (logging bridged to our own log file, an HTTP client factory and a cache).
/// </remarks>
public static class GameInstallHost
{
    /// <summary>The launcher id of the mainland official launcher (<c>hyp-connector</c> config id).</summary>
    public const string ChinaLauncherId = "jGHBHlcOq1";

    /// <summary>The launcher id of the global official launcher.</summary>
    public const string GlobalLauncherId = "VYTpXlbWo8";

    /// <summary>Creates a container with the install stack registered.</summary>
    /// <param name="configure">Extra registrations, applied last.</param>
    public static ServiceProvider Create(Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Information);
            // FusionCache logs every cache operation at information level, which would bury the pipeline's own lines.
            builder.AddFilter("ZiggyCreatures.Caching.Fusion", LogLevel.Warning);
            builder.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);
            builder.AddProvider(new StarwardLoggerProvider());
        });
        services.AddHttpClient();
        services.AddFusionCache();
        services.AddStarwardGameInstall();
        configure?.Invoke(services);
        return services.BuildServiceProvider();
    }


    /// <summary>Forwards the install stack's own log records into the port's single log.</summary>
    private sealed class StarwardLoggerProvider : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new ForwardingLogger(categoryName);

        public void Dispose()
        {
        }
    }


    private sealed class ForwardingLogger : ILogger
    {
        private readonly string _category;

        public ForwardingLogger(string category)
        {
            // "Starward.GameInstall.HoYoPlayService" is noise in the app log; the type name is enough.
            int dot = category.LastIndexOf('.');
            _category = dot >= 0 ? category[(dot + 1)..] : category;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            string message = $"[{_category}] {formatter(state, exception)}";
            if (logLevel >= LogLevel.Warning)
            {
                Logger.Warn(message);
            }
            else
            {
                Logger.Info(message);
            }
        }
    }
}
