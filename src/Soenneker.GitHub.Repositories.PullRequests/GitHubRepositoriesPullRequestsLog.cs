using Microsoft.Extensions.Logging;
using System;

namespace Soenneker.GitHub.Repositories.PullRequests;

internal static class GitHubRepositoriesPullRequestsLog
{
    internal static readonly Action<ILogger, string?, Exception?> List =
        LoggerMessage.Define<string?>(LogLevel.Information, default, "Getting all PRs for owner {owner}...");

    internal static readonly Action<ILogger, int, string?, Exception?> Listed =
        LoggerMessage.Define<int, string?>(LogLevel.Information, default, "Found {count} PRs for owner {owner}");

    internal static readonly Action<ILogger, string?, string?, Exception?> ListOwner =
        LoggerMessage.Define<string?, string?>(LogLevel.Information, default, "Getting all PRs for {owner}/{name}...");

    internal static readonly Action<ILogger, int, string?, string?, Exception?> ListedOwner =
        LoggerMessage.Define<int, string?, string?>(LogLevel.Information, default, "Found {count} PRs for {owner}/{name}");

    internal static readonly Action<ILogger, string?, int, Exception?> RepositoryCount =
        LoggerMessage.Define<string?, int>(LogLevel.Information, default, "-- {repo} has {count} PRs open --");

    internal static readonly Action<ILogger, string?, int?, string?, Exception?> OpenPullRequest =
        LoggerMessage.Define<string?, int?, string?>(LogLevel.Information, default, "Repository {RepoFullName} has a PR #{PrNumber} ({PrTitle}) with a failed build");

    internal static readonly Action<ILogger, int, int, Exception?> OpenRepositories =
        LoggerMessage.Define<int, int>(LogLevel.Information, default, "Found {Count} repositories with failed builds out of {TotalRepos} repositories");

    internal static readonly Action<ILogger, string?, int, DateTimeOffset?, DateTimeOffset?, Exception?> ListFailed =
        LoggerMessage.Define<string?, int, DateTimeOffset?, DateTimeOffset?>(LogLevel.Information, default, "Getting all repositories with failed builds on open PRs for owner {Owner} with up to {MaxDegreeOfParallelism} repositories in parallel (Start: {StartAt}, End: {EndAt})...");

    internal static readonly Action<ILogger, int, string?, Exception?> FetchRepositories =
        LoggerMessage.Define<int, string?>(LogLevel.Information, default, "Fetched {Count} repositories for {Owner}");

    internal static readonly Action<ILogger, int, string?, Exception?> FailedRepositories =
        LoggerMessage.Define<int, string?>(LogLevel.Information, default, "Found {Count} repositories with failed builds on open PRs for owner {Owner}");

    internal static readonly Action<ILogger, string?, Exception?> ListOpen =
        LoggerMessage.Define<string?>(LogLevel.Information, default, "Getting all repositories with open PRs for owner {owner}...");

    internal static readonly Action<ILogger, int, string?, Exception?> OpenCount =
        LoggerMessage.Define<int, string?>(LogLevel.Information, default, "Found {count} repositories with open PRs for owner {owner}");

    internal static readonly Action<ILogger, string?, string?, Exception?> ListUnapproved =
        LoggerMessage.Define<string?, string?>(LogLevel.Information, default, "Getting all non-approved PRs for {owner}/{name}...");

    internal static readonly Action<ILogger, int, string?, string?, Exception?> UnapprovedCount =
        LoggerMessage.Define<int, string?, string?>(LogLevel.Information, default, "Found {count} non-approved PRs for {owner}/{name}");

    internal static readonly Action<ILogger, string?, Exception?> ListUnapprovedForOwner =
        LoggerMessage.Define<string?>(LogLevel.Information, default, "Getting all non-approved PRs for owner {owner}...");

    internal static readonly Action<ILogger, int, string?, Exception?> UnapprovedOwnerCount =
        LoggerMessage.Define<int, string?>(LogLevel.Information, default, "Found {count} non-approved PRs for owner {owner}");

    internal static readonly Action<ILogger, int?, string?, Exception?> Approve =
        LoggerMessage.Define<int?, string?>(LogLevel.Information, default, "Approving PR #{number} ({message})...");

    internal static readonly Action<ILogger, int?, string?, Exception?> Approved =
        LoggerMessage.Define<int?, string?>(LogLevel.Information, default, "Approved PR #{number} ({message})");

    internal static readonly Action<ILogger, string?, string?, Exception?> ApproveAll =
        LoggerMessage.Define<string?, string?>(LogLevel.Information, default, "Approving all PRs for {owner}/{name}...");

    internal static readonly Action<ILogger, string?, string?, Exception?> ApprovedAll =
        LoggerMessage.Define<string?, string?>(LogLevel.Information, default, "Approved all PRs for {owner}/{name}");

    internal static readonly Action<ILogger, string?, string?, Exception?> RebaseAll =
        LoggerMessage.Define<string?, string?>(LogLevel.Information, default, "Rebasing open PR branches that are behind for {owner}/{name}...");

    internal static readonly Action<ILogger, int?, int?, Exception?> Rebase =
        LoggerMessage.Define<int?, int?>(LogLevel.Information, default, "Rebasing PR #{number}, which is {behindBy} commits behind its base branch...");

    internal static readonly Action<ILogger, int, string?, string?, Exception?> Rebased =
        LoggerMessage.Define<int, string?, string?>(LogLevel.Information, default, "Rebased {count} open PR branches that were behind for {owner}/{name}");

    internal static readonly Action<ILogger, int?, string?, Exception?> Merge =
        LoggerMessage.Define<int?, string?>(LogLevel.Information, default, "Merging PR #{number} ({message})...");

    internal static readonly Action<ILogger, int?, string?, Exception?> Merged =
        LoggerMessage.Define<int?, string?>(LogLevel.Information, default, "Merged PR #{number} ({message})");

    internal static readonly Action<ILogger, string?, string?, Exception?> MergeAll =
        LoggerMessage.Define<string?, string?>(LogLevel.Information, default, "Merging all PRs for {owner}/{name}...");

    internal static readonly Action<ILogger, string?, string?, Exception?> MergedAll =
        LoggerMessage.Define<string?, string?>(LogLevel.Information, default, "Merged all PRs for {owner}/{name}");

    internal static readonly Action<ILogger, string?, string?, Exception?> MergeWithChecks =
        LoggerMessage.Define<string?, string?>(LogLevel.Information, default, "Merging all PRs with passing checks for {owner}/{name}...");

    internal static readonly Action<ILogger, string?, string?, Exception?> MergedWithChecks =
        LoggerMessage.Define<string?, string?>(LogLevel.Information, default, "Merged all PRs with passing checks for {owner}/{name}");

    internal static readonly Action<ILogger, string?, string?, int, Exception?> StartIncremental =
        LoggerMessage.Define<string?, string?, int>(LogLevel.Information, default, "Starting incremental merge for owner ({owner}) and PR author ({author}) with up to {maxDegreeOfParallelism} repository passes in parallel...");

    internal static readonly Action<ILogger, string?, Exception?> NoRepositories =
        LoggerMessage.Define<string?>(LogLevel.Information, default, "No repositories found for owner {owner}");

    internal static readonly Action<ILogger, int, string?, Exception?> RepositoryCountIncremental =
        LoggerMessage.Define<int, string?>(LogLevel.Information, default, "Found {count} repositories for owner {owner}");

    internal static readonly Action<ILogger, string?, int, Exception?> Processing =
        LoggerMessage.Define<string?, int>(LogLevel.Information, default, "Processing repository {repoName} (queue pass {repoPass})...");

    internal static readonly Action<ILogger, string?, Exception?> NoOpenPullRequests =
        LoggerMessage.Define<string?>(LogLevel.Information, default, "No open PRs found for {repoName}, continuing...");

    internal static readonly Action<ILogger, int, string?, Exception?> OpenPullRequests =
        LoggerMessage.Define<int, string?>(LogLevel.Information, default, "Found {count} open PRs to consider for {repoName}");

    internal static readonly Action<ILogger, int?, string?, int, int, Exception?> RetryMergeability =
        LoggerMessage.Define<int?, string?, int, int>(LogLevel.Information, default, "Mergeability for PR #{number} in {repoName} is unknown; retry {retry}/3 in {delayMs}ms");

    internal static readonly Action<ILogger, string?, int?, Exception?> MergeAttempt =
        LoggerMessage.Define<string?, int?>(LogLevel.Information, default, "Pull request ({name}) #{prNumber} merging now...");

    internal static readonly Action<ILogger, int?, string?, int, int, Exception?> MergedIncremental =
        LoggerMessage.Define<int?, string?, int, int>(LogLevel.Information, default, "Merged PR #{number} in {repoName} ({mergedForRepo}/{repoTotal})");

    internal static readonly Action<ILogger, int, string?, Exception?> RepositoryMerged =
        LoggerMessage.Define<int, string?>(LogLevel.Information, default, "Merged {merged} PRs for {repoName}");

    internal static readonly Action<ILogger, int?, string?, Exception?> FailedBuild =
        LoggerMessage.Define<int?, string?>(LogLevel.Information, default, "Repository has a PR #{PrNumber} ({PrTitle}) with a failed build");
}
