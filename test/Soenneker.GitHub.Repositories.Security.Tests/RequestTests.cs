using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using System.Linq;

namespace Soenneker.GitHub.Repositories.Security.Tests;

public sealed class RequestTests
{
    [Test]
    public async Task Alerts_keep_state_and_pagination(CancellationToken cancellationToken)
    {
        string full = "[" + string.Join(",", Enumerable.Repeat("{}", 100)) + "]";
        using var client = new LocalGitHubClient(request =>
        {
            string query = request.RequestUri!.Query;
            if (!query.Contains("state=open", StringComparison.Ordinal))
                throw new InvalidOperationException("Missing open state.");
            return query.Contains("page=1&", StringComparison.Ordinal) || query.EndsWith("page=1", StringComparison.Ordinal) ? full : "[{}]";
        });
        var util = new GitHubRepositoriesSecurityUtil(NullLogger<GitHubRepositoriesSecurityUtil>.Instance, client, null!);
        var code = await util.GetCodeScanningAlerts("owner", "repo", cancellationToken);
        var secrets = await util.GetSecretScanningAlerts("owner", "repo", cancellationToken: cancellationToken);
        var dependencies = await util.GetDependabotAlerts("owner", "repo", cancellationToken: cancellationToken);
        if (code.Count != 101 || secrets.Count != 101 || dependencies.Count != 1 || client.Calls != 5)
            throw new InvalidOperationException("Unexpected alert counts.");
    }
}
