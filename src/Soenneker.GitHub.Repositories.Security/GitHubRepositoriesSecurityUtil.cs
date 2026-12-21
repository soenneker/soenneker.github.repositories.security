using Microsoft.Extensions.Logging;
using DependabotAlerts = Soenneker.GitHub.OpenApiClient.Repos.Item.Item.Dependabot.Alerts.AlertsRequestBuilder;
using CodeAlerts = Soenneker.GitHub.OpenApiClient.Repos.Item.Item.CodeScanning.Alerts.AlertsRequestBuilder;
using SecretAlerts = Soenneker.GitHub.OpenApiClient.Repos.Item.Item.SecretScanning.Alerts.AlertsRequestBuilder;
using Microsoft.Kiota.Abstractions;
using Soenneker.Extensions.Task;
using Soenneker.Extensions.ValueTask;
using Soenneker.GitHub.ClientUtil.Abstract;
using Soenneker.GitHub.OpenApiClient;
using Soenneker.GitHub.OpenApiClient.Models;
using Soenneker.GitHub.OpenApiClient.Repos.Item.Item.SecretScanning.Alerts;
using Soenneker.GitHub.Repositories.Abstract;
using Soenneker.GitHub.Repositories.Security.Abstract;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.GitHub.Repositories.Security;

public sealed class GitHubRepositoriesSecurityUtil : IGitHubRepositoriesSecurityUtil
{
    private readonly ILogger<GitHubRepositoriesSecurityUtil> _logger;
    private readonly IGitHubOpenApiClientUtil _gitHubClientUtil;
    private readonly IGitHubRepositoriesUtil _gitHubRepositoriesUtil;

    public GitHubRepositoriesSecurityUtil(ILogger<GitHubRepositoriesSecurityUtil> logger, IGitHubOpenApiClientUtil gitHubClientUtil,
        IGitHubRepositoriesUtil gitHubRepositoriesUtil)
    {
        _logger = logger;
        _gitHubClientUtil = gitHubClientUtil;
        _gitHubRepositoriesUtil = gitHubRepositoriesUtil;
    }

    public async ValueTask TogglePushProtection(string owner, string name, bool enable, CancellationToken cancellationToken = default)
    {
        GitHubRepositoriesSecurityLog.TogglePushProtection(_logger, owner, name, enable, null);

        GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken).NoSync();
        var requestBody = new ReposUpdateRequest
        {
            SecurityAndAnalysis = new ReposUpdateRequestSecurityAndAnalysis
            {
                SecretScanningPushProtection = new ReposUpdateRequestSecurityAndAnalysisSecretScanningPushProtection
                {
                    Status = enable ? "enabled" : "disabled"
                }
            }
        };

        await client.Repos[owner][name]
                    .PatchAsync(requestBody, cancellationToken: cancellationToken)
                    .NoSync();
    }

    public async ValueTask<List<DependabotAlert>> GetDependabotAlerts(string owner, string name, string? state = "open",
        CancellationToken cancellationToken = default)
    {
        GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken)
                                                            .NoSync();

        var endpoint = client.Repos[owner][name].Dependabot.Alerts;
        List<DependabotAlert>? response = await endpoint.GetAsync(state == "open" ? ConfigureOpen : ConfigureState(state), cancellationToken).NoSync();
        return response ?? [];
    }

    private static void ConfigureOpen(RequestConfiguration<DependabotAlerts.AlertsRequestBuilderGetQueryParameters> config)
    {
        config.QueryParameters.PerPage = 100;
        config.QueryParameters.State = "open";
    }

    private static Action<RequestConfiguration<DependabotAlerts.AlertsRequestBuilderGetQueryParameters>> ConfigureState(string? state) => config =>
    {
        config.QueryParameters.PerPage = 100;
        if (!string.IsNullOrEmpty(state))
            config.QueryParameters.State = state;
    };

    public async ValueTask<List<CodeScanningAlertItems>> GetCodeScanningAlerts(string owner, string name, CancellationToken cancellationToken = default)
    {
        GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken)
                                                            .NoSync();

        List<CodeScanningAlertItems>? alerts = null;
        var page = 1;
        const int perPage = 100;

        var endpoint = client.Repos[owner][name].CodeScanning.Alerts;
        Action<RequestConfiguration<CodeAlerts.AlertsRequestBuilderGetQueryParameters>> configurePage = config =>
        {
            config.QueryParameters.Page = page;
            config.QueryParameters.PerPage = perPage;
            config.QueryParameters.State = CodeScanningAlertStateQuery.Open;
        };

        while (true)
        {
            List<CodeScanningAlertItems>? response = await endpoint.GetAsync(configurePage, cancellationToken).NoSync();

            if (response == null || response.Count == 0)
                break;

            if (alerts == null) alerts = response;
            else alerts.AddRange(response);

            if (response.Count < perPage)
                break;

            page++;
        }

        return alerts ?? [];
    }

    public async ValueTask<List<SecretScanningAlert>> GetSecretScanningAlerts(string owner, string name, string? state = "open",
        CancellationToken cancellationToken = default)
    {
        GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken)
                                                            .NoSync();

        List<SecretScanningAlert>? alerts = null;
        var page = 1;
        const int perPage = 100;

        var endpoint = client.Repos[owner][name].SecretScanning.Alerts;
        Action<RequestConfiguration<SecretAlerts.AlertsRequestBuilderGetQueryParameters>> configurePage = config =>
        {
            config.QueryParameters.Page = page;
            config.QueryParameters.PerPage = perPage;
            if (!string.IsNullOrEmpty(state))
                config.QueryParameters.State = string.Equals(state, "resolved", StringComparison.OrdinalIgnoreCase)
                    ? SecretScanningAlertStateEnum.Resolved
                    : SecretScanningAlertStateEnum.Open;
        };

        while (true)
        {
            List<SecretScanningAlert>? response = await endpoint.GetAsync(configurePage, cancellationToken).NoSync();

            if (response == null || response.Count == 0)
                break;

            if (alerts == null) alerts = response;
            else alerts.AddRange(response);

            if (response.Count < perPage)
                break;

            page++;
        }

        return alerts ?? [];
    }

    public async ValueTask LogAllSecurityAlerts(string owner, string name, CancellationToken cancellationToken = default)
    {
        await LogDependabotAlerts(owner, name, cancellationToken)
            .NoSync();
        await LogCodeScanningAlerts(owner, name, cancellationToken)
            .NoSync();
        await LogSecretScanningAlerts(owner, name, cancellationToken)
            .NoSync();
    }

    public async ValueTask LogAllSecurityAlertsForAllRepos(string owner, DateTimeOffset? startAt = null, DateTimeOffset? endAt = null,
        CancellationToken cancellationToken = default)
    {
        List<MinimalRepository> repositories = await _gitHubRepositoriesUtil.GetAllForOwner(owner, startAt, endAt, cancellationToken)
                                                                            .NoSync();

        if (repositories.Count == 0)
            return;

        foreach (MinimalRepository repo in repositories)
        {
            if (string.IsNullOrEmpty(repo.Name))
                continue;
            await LogAllSecurityAlerts(owner, repo.Name, cancellationToken)
                .NoSync();
        }
    }

    public async ValueTask LogDependabotAlertsForAllRepos(string owner, DateTimeOffset? startAt = null, DateTimeOffset? endAt = null,
        CancellationToken cancellationToken = default)
    {
        List<MinimalRepository> repositories = await _gitHubRepositoriesUtil.GetAllForOwner(owner, startAt, endAt, cancellationToken)
                                                                            .NoSync();

        if (repositories.Count == 0)
            return;

        foreach (MinimalRepository repo in repositories)
        {
            if (string.IsNullOrEmpty(repo.Name))
                continue;
            await LogDependabotAlerts(owner, repo.Name, cancellationToken)
                .NoSync();
        }
    }

    public async ValueTask LogCodeScanningAlertsForAllRepos(string owner, DateTimeOffset? startAt = null, DateTimeOffset? endAt = null,
        CancellationToken cancellationToken = default)
    {
        List<MinimalRepository> repositories = await _gitHubRepositoriesUtil.GetAllForOwner(owner, startAt, endAt, cancellationToken)
                                                                            .NoSync();

        if (repositories.Count == 0)
            return;

        foreach (MinimalRepository repo in repositories)
        {
            if (string.IsNullOrEmpty(repo.Name))
                continue;
            await LogCodeScanningAlerts(owner, repo.Name, cancellationToken)
                .NoSync();
        }
    }

    public async ValueTask LogSecretScanningAlertsForAllRepos(string owner, DateTimeOffset? startAt = null, DateTimeOffset? endAt = null,
        CancellationToken cancellationToken = default)
    {
        List<MinimalRepository> repositories = await _gitHubRepositoriesUtil.GetAllForOwner(owner, startAt, endAt, cancellationToken)
                                                                            .NoSync();

        if (repositories.Count == 0)
            return;

        foreach (MinimalRepository repo in repositories)
        {
            if (string.IsNullOrEmpty(repo.Name))
                continue;
            await LogSecretScanningAlerts(owner, repo.Name, cancellationToken)
                .NoSync();
        }
    }

    private async ValueTask LogDependabotAlerts(string owner, string name, CancellationToken cancellationToken)
    {
        try
        {
            List<DependabotAlert> alerts = await GetDependabotAlerts(owner, name, "open", cancellationToken)
                .NoSync();

            if (alerts.Count == 0)
                return;

            if (_logger.IsEnabled(LogLevel.Information))
            {
                foreach (DependabotAlert alert in alerts)
                {
                    string? summary = alert.SecurityAdvisory?.Summary;
                    string? severity = alert.SecurityVulnerability?.Severity?.ToString();
                    GitHubRepositoriesSecurityLog.Dependabot(_logger, name, alert.Number, severity, summary ?? "(none)", alert.UpdatedAt, null);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            GitHubRepositoriesSecurityLog.DependabotUnavailable(_logger, name, ex);
        }
    }

    private async ValueTask LogCodeScanningAlerts(string owner, string name, CancellationToken cancellationToken)
    {
        try
        {
            GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken).NoSync();
            var page = 1;
            List<CodeScanningAlertItems>? alerts;

            var endpoint = client.Repos[owner][name].CodeScanning.Alerts;
            Action<RequestConfiguration<CodeAlerts.AlertsRequestBuilderGetQueryParameters>> configurePage = config =>
            {
                config.QueryParameters.PerPage = 100;
                config.QueryParameters.Page = page;
                config.QueryParameters.State = CodeScanningAlertStateQuery.Open;
            };

            do
            {
                alerts = await endpoint.GetAsync(configurePage, cancellationToken)
                    .NoSync();

                if (alerts is not { Count: > 0 })
                    break;

                if (_logger.IsEnabled(LogLevel.Information))
                {
                    foreach (CodeScanningAlertItems alert in alerts)
                    {
                        GitHubRepositoriesSecurityLog.CodeScanning(_logger, name, alert.Number, alert.Rule?.Id, alert.Rule?.SecuritySeverityLevel?.ToString(), alert.CreatedAt, null);
                    }
                }

                page++;
            } while (alerts.Count == 100 && !cancellationToken.IsCancellationRequested);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            GitHubRepositoriesSecurityLog.CodeScanningUnavailable(_logger, name, ex);
        }
    }

    private async ValueTask LogSecretScanningAlerts(string owner, string name, CancellationToken cancellationToken)
    {
        try
        {
            GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken).NoSync();
            var page = 1;
            List<SecretScanningAlert>? alerts;

            var endpoint = client.Repos[owner][name].SecretScanning.Alerts;
            Action<RequestConfiguration<SecretAlerts.AlertsRequestBuilderGetQueryParameters>> configurePage = config =>
            {
                config.QueryParameters.PerPage = 100;
                config.QueryParameters.Page = page;
                config.QueryParameters.State = SecretScanningAlertStateEnum.Open;
            };

            do
            {
                alerts = await endpoint.GetAsync(configurePage, cancellationToken)
                    .NoSync();

                if (alerts is not { Count: > 0 })
                    break;

                if (_logger.IsEnabled(LogLevel.Information))
                {
                    foreach (SecretScanningAlert alert in alerts)
                    {
                        GitHubRepositoriesSecurityLog.SecretScanning(_logger, name, alert.Number, alert.SecretType, alert.CreatedAt, null);
                    }
                }

                page++;
            } while (alerts.Count == 100 && !cancellationToken.IsCancellationRequested);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            GitHubRepositoriesSecurityLog.SecretScanningUnavailable(_logger, name, ex);
        }
    }
}
