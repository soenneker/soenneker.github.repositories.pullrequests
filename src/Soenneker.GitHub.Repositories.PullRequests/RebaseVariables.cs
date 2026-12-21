namespace Soenneker.GitHub.Repositories.PullRequests;

internal sealed record RebaseVariables(string PullRequestId, string ExpectedHeadOid);
