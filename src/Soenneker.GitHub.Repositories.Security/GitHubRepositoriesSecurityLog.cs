using Microsoft.Extensions.Logging;
using System;

namespace Soenneker.GitHub.Repositories.Security;

internal static class GitHubRepositoriesSecurityLog
{
    internal static readonly Action<ILogger, string?, string?, bool, Exception?> TogglePushProtection =
        LoggerMessage.Define<string?, string?, bool>(LogLevel.Information, default, "Toggling push protection for {Owner}/{Name}: {Enabled}");

    internal static readonly Action<ILogger, string?, int?, string?, string?, DateTimeOffset?, Exception?> Dependabot =
        LoggerMessage.Define<string?, int?, string?, string?, DateTimeOffset?>(LogLevel.Information, default, "{Repo}: [Dependabot] #{Number} severity: {Severity}, summary: {Summary}, updated: {UpdatedAt}");

    internal static readonly Action<ILogger, string?, Exception?> DependabotUnavailable =
        LoggerMessage.Define<string?>(LogLevel.Debug, default, "{Repo}: Could not list Dependabot alerts (security features may be disabled)");

    internal static readonly Action<ILogger, string?, int?, string?, string?, DateTimeOffset?, Exception?> CodeScanning =
        LoggerMessage.Define<string?, int?, string?, string?, DateTimeOffset?>(LogLevel.Information, default, "{Repo}: [CodeScanning] #{Number} rule: {RuleId}, severity: {Severity}, created: {CreatedAt}");

    internal static readonly Action<ILogger, string?, Exception?> CodeScanningUnavailable =
        LoggerMessage.Define<string?>(LogLevel.Debug, default, "{Repo}: Could not list code scanning alerts (code scanning may be disabled)");

    internal static readonly Action<ILogger, string?, int?, string?, DateTimeOffset?, Exception?> SecretScanning =
        LoggerMessage.Define<string?, int?, string?, DateTimeOffset?>(LogLevel.Information, default, "{Repo}: [SecretScanning] #{Number} secret type: {SecretType}, created: {CreatedAt}");

    internal static readonly Action<ILogger, string?, Exception?> SecretScanningUnavailable =
        LoggerMessage.Define<string?>(LogLevel.Debug, default, "{Repo}: Could not list secret scanning alerts (secret scanning may be disabled)");
}
