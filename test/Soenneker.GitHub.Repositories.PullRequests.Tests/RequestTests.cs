using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Soenneker.GitHub.Repositories.PullRequests.Tests;

public sealed class RequestTests
{
    [Test]
    public async Task Only_unapproved_requests_fetch_details(CancellationToken cancellationToken)
    {
        using var client = new LocalGitHubClient(uri => uri.AbsolutePath switch
        {
            "/repos/owner/repo/pulls" => uri.Query.Contains("page=2", StringComparison.Ordinal) ? "[]" : """[{"number":1},{"number":2}]""",
            "/repos/owner/repo/pulls/1/reviews" => """[{"state":"APPROVED"}]""",
            "/repos/owner/repo/pulls/2/reviews" => "[]",
            "/repos/owner/repo/pulls/2" => """{"number":2}""",
            _ => throw new InvalidOperationException(uri.AbsolutePath)
        });
        var util = new GitHubRepositoriesPullRequestsUtil(NullLogger<GitHubRepositoriesPullRequestsUtil>.Instance, null!, client, null!, null!);
        var result = await util.GetAllNonApproved("owner", "repo", cancellationToken: cancellationToken);
        if (client.Calls != 4 || result.Count != 1 || result[0].Number != 2)
            throw new InvalidOperationException("Unexpected unapproved requests.");
    }
}
