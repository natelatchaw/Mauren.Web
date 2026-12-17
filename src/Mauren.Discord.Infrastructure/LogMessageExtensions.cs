using Microsoft.Extensions.Logging;
using System;

namespace Discord;

/// <summary>
/// Extension methods for converting Discord <see cref="LogSeverity"/> values to <see cref="LogLevel"/>.
/// </summary>
public static class LogMessageExtensions
{
    /// <summary>
    /// Converts a Discord <see cref="LogSeverity"/> to the corresponding <see cref="LogLevel"/>.
    /// </summary>
    /// <param name="severity">The Discord log severity.</param>
    /// <returns>The equivalent <see cref="LogLevel"/>.</returns>
    public static LogLevel Convert(this LogSeverity severity) => severity switch
    {
        Discord.LogSeverity.Critical => LogLevel.Critical,
        Discord.LogSeverity.Error => LogLevel.Error,
        Discord.LogSeverity.Warning => LogLevel.Warning,
        Discord.LogSeverity.Info => LogLevel.Information,
        Discord.LogSeverity.Debug => LogLevel.Debug,
        Discord.LogSeverity.Verbose => LogLevel.Trace,

        _ => throw new NotSupportedException(),
    };
}
