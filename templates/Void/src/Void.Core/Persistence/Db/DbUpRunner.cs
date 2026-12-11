using System.Globalization;
using DbUp;
using DbUp.Engine.Output;
using DbUp.ScriptProviders;
using Microsoft.Extensions.Logging;

namespace Void.Core.Persistence.Db;

public sealed class DbUpRunner(string connectionString, ILogger<DbUpRunner> logger)
{
    public void Run()
    {
        var scriptPath = Path.Combine(AppContext.BaseDirectory, "Persistence", "Db", "Scripts");
        var upgradeLog = new DbUpLoggerAdapter(logger);

        EnsureDatabase.For.PostgresqlDatabase(connectionString, upgradeLog);

        if (!Directory.Exists(scriptPath)
            || !Directory.EnumerateFiles(scriptPath, "*.sql", SearchOption.AllDirectories).Any())
        {
            logger.LogInformation("No SQL migration scripts found under {ScriptPath}; skipping database upgrade.", scriptPath);
            return;
        }

        var scriptOptions = new FileSystemScriptOptions
        {
            IncludeSubDirectories = true
        };

        var upgradeEngine = DeployChanges.To
            .PostgresqlDatabase(connectionString)
            .WithScriptsFromFileSystem(scriptPath, scriptOptions)
            .WithTransaction()
            .WithExecutionTimeout(TimeSpan.FromMinutes(3))
            .LogTo(upgradeLog)
            .Build();

        var result = upgradeEngine.PerformUpgrade();

        if (!result.Successful)
            throw new InvalidOperationException("Database migration failed.", result.Error);
    }

    private sealed class DbUpLoggerAdapter(ILogger logger) : IUpgradeLog
    {
        private static readonly Func<string, Exception?, string> Formatter = static (state, _) => state;

        public void LogTrace(string format, params object[] args) => Write(LogLevel.Trace, null, format, args);

        public void LogDebug(string format, params object[] args) => Write(LogLevel.Debug, null, format, args);

        public void LogInformation(string format, params object[] args) => Write(LogLevel.Information, null, format, args);

        public void LogWarning(string format, params object[] args) => Write(LogLevel.Warning, null, format, args);

        public void LogError(string format, params object[] args) => Write(LogLevel.Error, null, format, args);

        public void LogError(Exception ex, string format, params object[] args) => Write(LogLevel.Error, ex, format, args);

        private void Write(LogLevel level, Exception? exception, string format, object[]? args)
        {
            if (!logger.IsEnabled(level))
                return;

            var message = FormatMessage(format, args);
            logger.Log(level, default, message, exception, Formatter);
        }

        private static string FormatMessage(string format, object[]? args)
        {
            if (string.IsNullOrEmpty(format) || args is not { Length: > 0 })
                return format ?? string.Empty;

            try
            {
                return string.Format(CultureInfo.InvariantCulture, format, args);
            }
            catch (FormatException)
            {
                return format;
            }
        }
    }
}