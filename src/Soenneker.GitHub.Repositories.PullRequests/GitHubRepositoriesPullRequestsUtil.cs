using System.Net.Http.Headers;
using Microsoft.Extensions.Logging;
using Microsoft.Kiota.Abstractions;
using Soenneker.Extensions.List;
using Soenneker.Extensions.String;
using Soenneker.Extensions.Task;
using Soenneker.Extensions.ValueTask;
using Soenneker.GitHub.Client.Http.Abstract;
using Soenneker.GitHub.ClientUtil.Abstract;
using Soenneker.GitHub.OpenApiClient;
using Soenneker.GitHub.OpenApiClient.Repos.Item.Item.Compare;
using Soenneker.GitHub.OpenApiClient.Repos.Item.Item.Pulls;
using Soenneker.GitHub.OpenApiClient.Models;
using Soenneker.GitHub.Repositories.Abstract;
using Soenneker.GitHub.Repositories.PullRequests.Abstract;
using Soenneker.GitHub.Repositories.Runs.Abstract;
using Soenneker.Utils.Delay;
using Soenneker.Utils.Random;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.GitHub.Repositories.PullRequests;

/// <inheritdoc cref="IGitHubRepositoriesPullRequestsUtil" />
public sealed class GitHubRepositoriesPullRequestsUtil : IGitHubRepositoriesPullRequestsUtil
{
    private readonly ILogger<GitHubRepositoriesPullRequestsUtil> _logger;
    private readonly IGitHubHttpClient _gitHubHttpClient;
    private readonly IGitHubOpenApiClientUtil _gitHubOpenApiClientUtil;
    private readonly IGitHubRepositoriesUtil _gitHubRepositoriesUtil;
    private readonly IGitHubRepositoriesRunsUtil _gitHubRepositoriesRunsUtil;

    public GitHubRepositoriesPullRequestsUtil(ILogger<GitHubRepositoriesPullRequestsUtil> logger,
        IGitHubHttpClient gitHubHttpClient, IGitHubOpenApiClientUtil gitHubOpenApiClientUtil, IGitHubRepositoriesUtil gitHubRepositoriesUtil,
        IGitHubRepositoriesRunsUtil gitHubRepositoriesRunsUtil)
    {
        _logger = logger;
        _gitHubHttpClient = gitHubHttpClient;
        _gitHubOpenApiClientUtil = gitHubOpenApiClientUtil;
        _gitHubRepositoriesUtil = gitHubRepositoriesUtil;
        _gitHubRepositoriesRunsUtil = gitHubRepositoriesRunsUtil;
    }

    private static List<Repository> ConvertToRepositories(List<MinimalRepository> minimalRepositories)
    {
        if (minimalRepositories.Count == 0)
            return [];

        var list = new List<Repository>(minimalRepositories.Count);

        for (var i = 0; i < minimalRepositories.Count; i++)
        {
            MinimalRepository r = minimalRepositories[i];

            list.Add(new Repository
            {
                Name = r.Name,
                FullName = r.FullName,
                Owner = r.Owner,
                Private = r.Private,
                Description = r.Description,
                Fork = r.Fork,
                CreatedAt = r.CreatedAt,
                UpdatedAt = r.UpdatedAt,
                PushedAt = r.PushedAt,
                DefaultBranch = r.DefaultBranch,
                Language = r.Language,
                Visibility = r.Visibility,
                ForksCount = r.ForksCount,
                StargazersCount = r.StargazersCount,
                WatchersCount = r.WatchersCount,
                OpenIssuesCount = r.OpenIssuesCount,
                Topics = r.Topics,
                Archived = r.Archived,
                Disabled = r.Disabled,
                AllowForking = r.AllowForking,
                IsTemplate = r.IsTemplate,
                WebCommitSignoffRequired = r.WebCommitSignoffRequired
            });
        }

        return list;
    }

    public ValueTask<List<PullRequest>> GetAll(Repository repository, string? username = null,
        DateTimeOffset? startAt = null, DateTimeOffset? endAt = null, bool log = true,
        CancellationToken cancellationToken = default)
    {
        return GetAll(repository.Owner.Login, repository.Name, username, startAt, endAt, log, cancellationToken);
    }

    public async ValueTask<List<PullRequest>> GetAllForOwner(string owner, string? username = null,
        DateTimeOffset? startAt = null, DateTimeOffset? endAt = null, bool log = false,
        CancellationToken cancellationToken = default)
    {
        if (log)
            GitHubRepositoriesPullRequestsLog.List(_logger, owner, null);

        List<MinimalRepository> minimalRepositories =
            await _gitHubRepositoriesUtil.GetAllForOwner(owner, startAt, endAt, cancellationToken).NoSync();
        List<PullRequest>? allPullRequests = null;
        foreach (MinimalRepository repo in minimalRepositories)
        {
            List<PullRequest> prs = await GetAll(repo.Owner.Login, repo.Name, username, startAt, endAt, false, cancellationToken).NoSync();
            if (prs.Count == 0)
                continue;

            if (allPullRequests is null) allPullRequests = prs;
            else allPullRequests.AddRange(prs);
        }

        if (log)
            GitHubRepositoriesPullRequestsLog.Listed(_logger, allPullRequests?.Count ?? 0, owner, null);

        return allPullRequests ?? [];
    }

    public async ValueTask<List<PullRequest>> GetAll(string owner, string name, string? username = null,
        DateTimeOffset? startAt = null, DateTimeOffset? endAt = null, bool log = true,
        CancellationToken cancellationToken = default)
    {
        if (log)
            GitHubRepositoriesPullRequestsLog.ListOwner(_logger, owner, name, null);

        GitHubOpenApiClient client = await _gitHubOpenApiClientUtil.Get(cancellationToken).NoSync();

        var allPullRequests = new List<PullRequest>();
        var page = 1;
        const int perPage = 100;

        var endpoint = client.Repos[owner][name].Pulls;
        Action<RequestConfiguration<PullsRequestBuilder.PullsRequestBuilderGetQueryParameters>> configurePage = config =>
        {
            config.QueryParameters.Page = page;
            config.QueryParameters.PerPage = perPage;
            config.QueryParameters.State = PullsListStateParameter.Open;
        };

        while (true)
        {
            List<PullRequestSimple>? pullRequests = await endpoint.GetAsync(configurePage, cancellationToken).NoSync();

            if (pullRequests == null || pullRequests.Count == 0)
                break;

            foreach (PullRequestSimple pr in pullRequests)
            {
                if (username != null && !string.Equals(pr.User?.Login, username, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (startAt != null && pr.CreatedAt < startAt)
                    continue;

                if (endAt != null && pr.CreatedAt > endAt)
                    continue;

                if (pr.Number is not int pullRequestNumber)
                    continue;

                // Get full pull request details
                PullRequest? fullPr = await endpoint[pullRequestNumber]
                                                  .GetAsync(cancellationToken: cancellationToken).NoSync();

                if (fullPr != null)
                    allPullRequests.Add(fullPr);
            }

            if (pullRequests.Count < perPage)
                break;

            page++;
        }

        if (log)
            GitHubRepositoriesPullRequestsLog.ListedOwner(_logger, allPullRequests.Count, owner, name, null);

        return allPullRequests;
    }

    /// <summary>
    /// Lists open PRs (simple) for a repo without fetching full PR details. Use when only PR number/head SHA is needed (e.g. failed-build check).
    /// </summary>
    private async ValueTask<List<PullRequestSimple>> GetOpenPullRequestsSimple(string owner, string name,
        DateTimeOffset? startAt, DateTimeOffset? endAt, CancellationToken cancellationToken)
    {
        GitHubOpenApiClient client = await _gitHubOpenApiClientUtil.Get(cancellationToken).NoSync();

        List<PullRequestSimple>? list = null;
        var page = 1;
        const int perPage = 100;

        var endpoint = client.Repos[owner][name].Pulls;
        Action<RequestConfiguration<PullsRequestBuilder.PullsRequestBuilderGetQueryParameters>> configurePage = config =>
        {
            config.QueryParameters.Page = page;
            config.QueryParameters.PerPage = perPage;
            config.QueryParameters.State = PullsListStateParameter.Open;
        };

        while (true)
        {
            List<PullRequestSimple>? pullRequests = await endpoint.GetAsync(configurePage, cancellationToken).NoSync();

            if (pullRequests == null || pullRequests.Count == 0)
                break;

            if (startAt is null && endAt is null)
            {
                if (list is null) list = pullRequests;
                else list.AddRange(pullRequests);
            }
            else
            {
                foreach (PullRequestSimple pr in pullRequests)
                {
                    if (startAt != null && pr.CreatedAt < startAt)
                        continue;

                    if (endAt != null && pr.CreatedAt > endAt)
                        continue;

                    (list ??= []).Add(pr);
                }
            }

            if (pullRequests.Count < perPage)
                break;

            page++;
        }

        return list ?? [];
    }

    private async ValueTask<Dictionary<Repository, List<PullRequestSimple>>> GetOpenPullRequestsSimpleForRepositories(
        IEnumerable<Repository> repositories, DateTimeOffset? startAt, DateTimeOffset? endAt,
        CancellationToken cancellationToken)
    {
        var dict = new Dictionary<Repository, List<PullRequestSimple>>(repositories is ICollection<Repository> collection ? collection.Count : 0);

        foreach (Repository repo in repositories)
        {
            List<PullRequestSimple> prs =
                await GetOpenPullRequestsSimple(repo.Owner.Login, repo.Name, startAt, endAt, cancellationToken)
                    .NoSync();
            dict[repo] = prs;
        }

        return dict;
    }

    public async ValueTask<List<Repository>> FilterRepositoriesWithOpenPullRequests(List<Repository> repositories,
        DateTimeOffset? startAt = null, DateTimeOffset? endAt = null, bool log = true,
        CancellationToken cancellationToken = default)
    {
        var result = new List<Repository>(repositories.Count);
        Dictionary<Repository, List<PullRequestSimple>> pullRequestsByRepo =
            await GetOpenPullRequestsSimpleForRepositories(repositories, startAt, endAt, cancellationToken).NoSync();

        foreach ((Repository repo, List<PullRequestSimple> prs) in pullRequestsByRepo)
            if (prs.Count > 0)
            {
                if (log)
                    GitHubRepositoriesPullRequestsLog.RepositoryCount(_logger, repo.Name, prs.Count, null);

                result.Add(repo);
            }

        return result;
    }

    public async ValueTask<List<Repository>> FilterRepositoriesWithFailedBuilds(List<Repository> repositories,
        DateTimeOffset? startAt = null, DateTimeOffset? endAt = null, bool log = true,
        CancellationToken cancellationToken = default)
    {
        var result = new List<Repository>(repositories.Count);
        Dictionary<Repository, List<PullRequestSimple>> pullRequestsByRepo =
            await GetOpenPullRequestsSimpleForRepositories(repositories, startAt, endAt, cancellationToken).NoSync();

        foreach ((Repository repo, List<PullRequestSimple> prs) in pullRequestsByRepo)
            try
            {
                foreach (PullRequestSimple pr in prs)
                {
                    string? headSha = pr.Head?.Sha;
                    if (string.IsNullOrEmpty(headSha))
                        continue;

                    bool failed = await _gitHubRepositoriesRunsUtil
                                        .HasCommitFailure(repo.Owner.Login, repo.Name, headSha, cancellationToken)
                                        .NoSync();

                    if (failed)
                    {
                        if (log)
                            GitHubRepositoriesPullRequestsLog.OpenPullRequest(_logger, repo.FullName, pr.Number, pr.Title, null);
                        result.Add(repo);
                        break;
                    }
                }
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex,
                    "Failed to deserialize check run data for repository {RepoFullName}. Error: {ErrorMessage}. Path: {JsonPath}",
                    repo.FullName, ex.Message, ex.Path);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Failed to process repository {RepoFullName}. Error: {ErrorMessage}. Exception Type: {ExceptionType}",
                    repo.FullName, ex.Message, ex.GetType().Name);
            }

        if (log)
            GitHubRepositoriesPullRequestsLog.OpenRepositories(_logger, result.Count, repositories.Count, null);

        return result;
    }

    public ValueTask<List<Repository>> GetAllRepositoriesWithFailedBuildsOnOpenPullRequests(string owner,
        DateTimeOffset? startAt = null, DateTimeOffset? endAt = null, bool log = true,
        CancellationToken cancellationToken = default)
    {
        return GetAllRepositoriesWithFailedBuildsOnOpenPullRequests(owner, 1, startAt, endAt, log, cancellationToken);
    }

    public async ValueTask<List<Repository>> GetAllRepositoriesWithFailedBuildsOnOpenPullRequests(string owner,
        int maxDegreeOfParallelism, DateTimeOffset? startAt = null, DateTimeOffset? endAt = null, bool log = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDegreeOfParallelism, 1);

        if (log)
            GitHubRepositoriesPullRequestsLog.ListFailed(_logger, owner, maxDegreeOfParallelism, startAt, endAt, null);

        try
        {
            List<MinimalRepository> minimalRepositories = await _gitHubRepositoriesUtil
                                                                .GetAllForOwner(owner, startAt, endAt,
                                                                    cancellationToken).NoSync();
            List<Repository> repositories = ConvertToRepositories(minimalRepositories);

            if (log)
                GitHubRepositoriesPullRequestsLog.FetchRepositories(_logger, repositories.Count, owner, null);

            List<Repository> result = maxDegreeOfParallelism == 1
                ? await FilterRepositoriesWithFailedBuilds(repositories, startAt, endAt, log, cancellationToken).NoSync()
                : await FilterRepositoriesWithFailedBuildsInParallel(repositories, maxDegreeOfParallelism, startAt,
                    endAt, log, cancellationToken).NoSync();

            if (log)
                GitHubRepositoriesPullRequestsLog.FailedRepositories(_logger, result.Count, owner, null);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to get repositories with failed builds for owner {Owner}. Error: {ErrorMessage}", owner,
                ex.Message);
            throw;
        }
    }

    private async ValueTask<List<Repository>> FilterRepositoriesWithFailedBuildsInParallel(
        List<Repository> repositories, int maxDegreeOfParallelism, DateTimeOffset? startAt, DateTimeOffset? endAt,
        bool log, CancellationToken cancellationToken)
    {
        var result = new List<Repository>(repositories.Count);

        async Task<Repository?> ProcessRepository(Repository repo)
        {
            try
            {
                List<PullRequestSimple> pullRequests = await GetOpenPullRequestsSimple(repo.Owner.Login, repo.Name,
                    startAt, endAt, cancellationToken).NoSync();

                foreach (PullRequestSimple pullRequest in pullRequests)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    string? headSha = pullRequest.Head?.Sha;
                    if (string.IsNullOrEmpty(headSha))
                        continue;

                    bool failed = await _gitHubRepositoriesRunsUtil
                                        .HasCommitFailure(repo.Owner.Login, repo.Name, headSha, cancellationToken)
                                        .NoSync();

                    if (!failed)
                        continue;

                    if (log)
                        GitHubRepositoriesPullRequestsLog.OpenPullRequest(_logger, repo.FullName, pullRequest.Number, pullRequest.Title, null);

                    return repo;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex,
                    "Failed to deserialize check run data for repository {RepoFullName}. Error: {ErrorMessage}. Path: {JsonPath}",
                    repo.FullName, ex.Message, ex.Path);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Failed to process repository {RepoFullName}. Error: {ErrorMessage}. Exception Type: {ExceptionType}",
                    repo.FullName, ex.Message, ex.GetType().Name);
            }

            return null;
        }

        for (var startIndex = 0; startIndex < repositories.Count; startIndex += maxDegreeOfParallelism)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int batchSize = Math.Min(maxDegreeOfParallelism, repositories.Count - startIndex);
            var tasks = new Task<Repository?>[batchSize];

            for (var offset = 0; offset < batchSize; offset++)
                tasks[offset] = ProcessRepository(repositories[startIndex + offset]);

            Repository?[] batchResults = await Task.WhenAll(tasks).NoSync();

            foreach (Repository? repository in batchResults)
                if (repository != null)
                    result.Add(repository);
        }

        if (log)
            GitHubRepositoriesPullRequestsLog.OpenRepositories(_logger, result.Count, repositories.Count, null);

        return result;
    }

    public async ValueTask<List<Repository>> GetAllRepositoriesWithOpenPullRequests(string owner,
        DateTimeOffset? startAt = null, DateTimeOffset? endAt = null, bool log = true,
        CancellationToken cancellationToken = default)
    {
        if (log)
            GitHubRepositoriesPullRequestsLog.ListOpen(_logger, owner, null);

        List<MinimalRepository> minimalRepositories =
            await _gitHubRepositoriesUtil.GetAllForOwner(owner, startAt, endAt, cancellationToken).NoSync();
        List<Repository> repositories = ConvertToRepositories(minimalRepositories);

        List<Repository> result =
            await FilterRepositoriesWithOpenPullRequests(repositories, startAt, endAt, log, cancellationToken).NoSync();

        if (log)
            GitHubRepositoriesPullRequestsLog.OpenCount(_logger, result.Count, owner, null);

        return result;
    }

    public async ValueTask<bool> IsApproved(string owner, string repo, int pullRequestNumber,
        CancellationToken cancellationToken = default)
    {
        GitHubOpenApiClient client = await _gitHubOpenApiClientUtil.Get(cancellationToken).NoSync();

        List<PullRequestReview>? reviews = await client.Repos[owner][repo].Pulls[pullRequestNumber].Reviews
                                                       .GetAsync(cancellationToken: cancellationToken).NoSync();

        return reviews?.Exists(static r => r.State == "APPROVED") == true;
    }

    public async ValueTask<List<PullRequest>> GetAllNonApproved(string owner, string name, string? username = null,
        DateTimeOffset? startAt = null, DateTimeOffset? endAt = null, bool log = true,
        CancellationToken cancellationToken = default)
    {
        if (log)
            GitHubRepositoriesPullRequestsLog.ListUnapproved(_logger, owner, name, null);

        List<PullRequestSimple> simplePrs =
            await GetOpenPullRequestsSimple(owner, name, startAt, endAt, cancellationToken).NoSync();

        GitHubOpenApiClient client = await _gitHubOpenApiClientUtil.Get(cancellationToken).NoSync();

        var result = new List<PullRequest>(simplePrs.Count);
        PullsRequestBuilder? pulls = null;

        foreach (PullRequestSimple simplePr in simplePrs)
        {
            if (username != null && simplePr.User?.Login != username)
                continue;

            pulls ??= client.Repos[owner][name].Pulls;
            var pull = pulls[simplePr.Number ?? 0];
            List<PullRequestReview>? reviews = await pull.Reviews.GetAsync(cancellationToken: cancellationToken)
                                                           .NoSync();

            if (reviews?.Exists(static r => r.State == "APPROVED") == true)
                continue;

            PullRequest? fullPr = await pull.GetAsync(cancellationToken: cancellationToken).NoSync();

            if (fullPr != null)
                result.Add(fullPr);
        }

        if (log)
            GitHubRepositoriesPullRequestsLog.UnapprovedCount(_logger, result.Count, owner, name, null);

        return result;
    }

    public async ValueTask<List<PullRequest>> GetAllNonApprovedForOwner(string owner, string? username = null,
        DateTimeOffset? startAt = null, DateTimeOffset? endAt = null, bool log = true,
        CancellationToken cancellationToken = default)
    {
        if (log)
            GitHubRepositoriesPullRequestsLog.ListUnapprovedForOwner(_logger, owner, null);

        List<MinimalRepository> repos =
            await _gitHubRepositoriesUtil.GetAllForOwner(owner, startAt, endAt, cancellationToken).NoSync();
        List<PullRequest>? result = null;

        foreach (MinimalRepository repo in repos)
        {
            List<PullRequest> prs = await GetAllNonApproved(repo.Owner.Login, repo.Name, username, startAt, endAt,
                false, cancellationToken).NoSync();
            if (prs.Count == 0)
                continue;

            if (result is null) result = prs;
            else result.AddRange(prs);
        }

        if (log)
            GitHubRepositoriesPullRequestsLog.UnapprovedOwnerCount(_logger, result?.Count ?? 0, owner, null);

        return result ?? [];
    }

    public ValueTask Approve(Repository repository, PullRequest pullRequest, string message,
        CancellationToken cancellationToken = default)
    {
        return Approve(repository.Owner.Login, repository.Name, pullRequest, message, cancellationToken);
    }

    public async ValueTask Approve(string owner, string name, PullRequest pullRequest, string message,
        CancellationToken cancellationToken = default)
    {
        GitHubRepositoriesPullRequestsLog.Approve(_logger, pullRequest.Number, message, null);

        GitHubOpenApiClient client = await _gitHubOpenApiClientUtil.Get(cancellationToken).NoSync();

        var review = new PullsCreateReviewRequest
        {
            Body = message,
            Event = PullsCreateReviewRequestEvent.Approve
        };

        await client.Repos[owner][name].Pulls[(pullRequest.Number ?? 0)].Reviews
                    .PostAsync(review, cancellationToken: cancellationToken).NoSync();

        GitHubRepositoriesPullRequestsLog.Approved(_logger, pullRequest.Number, message, null);
    }

    public async ValueTask ApproveAll(string owner, string name, string message, DateTimeOffset? startAt = null,
        DateTimeOffset? endAt = null, string? username = null, int delayMs = 0,
        CancellationToken cancellationToken = default)
    {
        GitHubRepositoriesPullRequestsLog.ApproveAll(_logger, owner, name, null);

        List<PullRequest> pullRequests =
            await GetAllNonApproved(owner, name, username, startAt, endAt, false, cancellationToken).NoSync();

        foreach (PullRequest pr in pullRequests)
        {
            await Approve(owner, name, pr, message, cancellationToken).NoSync();

            if (delayMs > 0)
                await DelayUtil.Delay(delayMs, _logger, cancellationToken).NoSync();
        }

        GitHubRepositoriesPullRequestsLog.ApprovedAll(_logger, owner, name, null);
    }

    public ValueTask ApproveAll(Repository repository, string message, string? username = null,
        DateTimeOffset? startAt = null, DateTimeOffset? endAt = null, int delayMs = 0,
        CancellationToken cancellationToken = default)
    {
        return ApproveAll(repository.Owner.Login, repository.Name, message, startAt, endAt, username, delayMs,
            cancellationToken);
    }

    public async ValueTask<int> RebaseAllBehind(string owner, string name, string? username = null,
        DateTimeOffset? startAt = null, DateTimeOffset? endAt = null, int delayMs = 0, bool log = true,
        CancellationToken cancellationToken = default)
    {
        if (log)
            GitHubRepositoriesPullRequestsLog.RebaseAll(_logger, owner, name, null);

        List<PullRequestSimple> pullRequests =
            await GetOpenPullRequestsSimple(owner, name, startAt, endAt, cancellationToken).NoSync();
        GitHubOpenApiClient client = await _gitHubOpenApiClientUtil.Get(cancellationToken).NoSync();
        var rebased = 0;
        CompareRequestBuilder? comparisons = null;

        foreach (PullRequestSimple pullRequest in pullRequests)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (username != null && !string.Equals(pullRequest.User?.Login, username, StringComparison.OrdinalIgnoreCase))
                continue;

            int? number = pullRequest.Number;
            string? nodeId = pullRequest.NodeId;
            string? baseSha = pullRequest.Base?.Sha;
            string? headSha = pullRequest.Head?.Sha;

            if (number == null || nodeId.IsNullOrEmpty() || baseSha.IsNullOrEmpty() || headSha.IsNullOrEmpty())
            {
                if (log)
                    _logger.LogWarning("Skipping PR #{number} because its number, node ID, base SHA, or head SHA is unavailable", number);

                continue;
            }

            comparisons ??= client.Repos[owner][name].Compare;
            CommitComparison? comparison = await comparisons[$"{baseSha}...{headSha}"]
                                                        .GetAsync(config => config.Headers.Add("Accept", "application/vnd.github+json"),
                                                            cancellationToken).NoSync();

            if (comparison?.BehindBy is not > 0)
                continue;

            if (log)
                GitHubRepositoriesPullRequestsLog.Rebase(_logger, number, comparison.BehindBy, null);

            const string query = "mutation($pullRequestId:ID!,$expectedHeadOid:GitObjectID!){updatePullRequestBranch(input:{pullRequestId:$pullRequestId,expectedHeadOid:$expectedHeadOid,updateMethod:REBASE}){pullRequest{id}}}";
            var payload = new RebaseRequest(query, new RebaseVariables(nodeId, headSha));
            using var request = new HttpRequestMessage(HttpMethod.Post, "graphql")
            {
                Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(payload, RebaseJsonContext.Default.RebaseRequest))
            };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };

            HttpClient httpClient = await _gitHubHttpClient.Get(cancellationToken).NoSync();
            using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken).NoSync();
            response.EnsureSuccessStatusCode();

            await using Stream json = await response.Content.ReadAsStreamAsync(cancellationToken).NoSync();
            using JsonDocument document = await JsonDocument.ParseAsync(json, cancellationToken: cancellationToken).NoSync();

            if (document.RootElement.TryGetProperty("errors", out JsonElement errors) && errors.GetArrayLength() > 0)
                throw new InvalidOperationException($"GitHub could not rebase PR #{number}: {errors}");

            rebased++;

            if (delayMs > 0)
                await DelayUtil.Delay(delayMs, _logger, cancellationToken).NoSync();
        }

        if (log)
            GitHubRepositoriesPullRequestsLog.Rebased(_logger, rebased, owner, name, null);

        return rebased;
    }

    public async ValueTask Merge(string owner, string name, PullRequest pullRequest, string message,
        CancellationToken cancellationToken = default)
    {
        GitHubRepositoriesPullRequestsLog.Merge(_logger, pullRequest.Number, message, null);

        GitHubOpenApiClient client = await _gitHubOpenApiClientUtil.Get(cancellationToken).NoSync();

        var mergeRequest = new PullsMergeRequest
        {
            MergeMethod = PullsMergeRequestMergeMethod.Squash,
            CommitMessage = message
        };

        await client.Repos[owner][name].Pulls[(pullRequest.Number ?? 0)].Merge
                    .PutAsync(mergeRequest, cancellationToken: cancellationToken).NoSync();

        GitHubRepositoriesPullRequestsLog.Merged(_logger, pullRequest.Number, message, null);
    }

    public async ValueTask MergeAll(string owner, string name, string message, DateTimeOffset? startAt = null,
        DateTimeOffset? endAt = null, string? username = null, int delayMs = 0,
        CancellationToken cancellationToken = default)
    {
        GitHubRepositoriesPullRequestsLog.MergeAll(_logger, owner, name, null);

        List<PullRequest> pullRequests = await GetAll(owner, name, username, startAt, endAt, false, cancellationToken)
            .NoSync();

        foreach (PullRequest pr in pullRequests)
        {
            await Merge(owner, name, pr, message, cancellationToken).NoSync();

            if (delayMs > 0)
                await DelayUtil.Delay(delayMs, _logger, cancellationToken).NoSync();
        }

        GitHubRepositoriesPullRequestsLog.MergedAll(_logger, owner, name, null);
    }

    public async ValueTask MergeAllWithPassingChecks(string owner, string name, string message,
        DateTimeOffset? startAt = null, DateTimeOffset? endAt = null, string? username = null, int delayMs = 0,
        CancellationToken cancellationToken = default)
    {
        GitHubRepositoriesPullRequestsLog.MergeWithChecks(_logger, owner, name, null);

        List<PullRequest> pullRequests = await GetAll(owner, name, username, startAt, endAt, false, cancellationToken)
            .NoSync();

        foreach (PullRequest pr in pullRequests)
            // Check if the PR has any failed runs
            if (!await _gitHubRepositoriesRunsUtil
                       .HasFailedRun(new Repository { Owner = new SimpleUser { Login = owner }, Name = name }, pr,
                           cancellationToken).NoSync())
            {
                await Merge(owner, name, pr, message, cancellationToken).NoSync();

                if (delayMs > 0)
                    await DelayUtil.Delay(delayMs, _logger, cancellationToken).NoSync();
            }
            else
            {
                _logger.LogWarning("Skipping PR #{number} due to failed checks", pr.Number);
            }

        GitHubRepositoriesPullRequestsLog.MergedWithChecks(_logger, owner, name, null);
    }

    public ValueTask MergeForOwnerIncrementally(string owner, string message, string? author = null,
        DateTimeOffset? startAt = null, DateTimeOffset? endAt = null, bool checkForPassingChecks = true,
        int delayMs = 0, int minDelayMs = 0, int maxDelayMs = 0, bool log = true,
        CancellationToken cancellationToken = default)
    {
        return MergeForOwnerIncrementally(owner, message, 1, author, startAt, endAt, checkForPassingChecks, delayMs,
            minDelayMs, maxDelayMs, log, cancellationToken);
    }

    public async ValueTask MergeForOwnerIncrementally(string owner, string message, int maxDegreeOfParallelism,
        string? author = null, DateTimeOffset? startAt = null, DateTimeOffset? endAt = null,
        bool checkForPassingChecks = true, int delayMs = 0, int minDelayMs = 0, int maxDelayMs = 0, bool log = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDegreeOfParallelism, 1);

        if (log)
            GitHubRepositoriesPullRequestsLog.StartIncremental(_logger, owner, author, maxDegreeOfParallelism, null);

        // Get all repositories for the owner/org
        List<MinimalRepository> minimalRepositories =
            await _gitHubRepositoriesUtil.GetAllForOwner(owner, startAt, endAt, cancellationToken).NoSync();

        if (minimalRepositories.Count == 0)
        {
            if (log)
                GitHubRepositoriesPullRequestsLog.NoRepositories(_logger, owner, null);
            return;
        }

        List<Repository> repositories = ConvertToRepositories(minimalRepositories);

        if (log)
            GitHubRepositoriesPullRequestsLog.RepositoryCountIncremental(_logger, repositories.Count, owner, null);

        repositories.Shuffle();

        if (log)
            _logger.LogInformation("Repositories shuffled, processing incrementally...");

        var repositoryQueue = new Queue<Repository>(repositories);
        var mergedPullRequests = new HashSet<(string Owner, string Repository, int Number)>();
        var totalMerged = 0;
        var reposProcessed = 0;
        var prsConsidered = 0;
        var skippedNotMergeable = 0;
        var skippedUnknownMergeability = 0;
        var skippedFailedChecks = 0;
        var errors = 0;

        async Task<IncrementalMergeResult> ProcessRepository(Repository repo, int repositoryPass)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var result = new IncrementalMergeResult(repo);

            try
            {
                if (log)
                    GitHubRepositoriesPullRequestsLog.Processing(_logger, repo.Name, repositoryPass, null);

                List<PullRequest> pullRequests = await GetAll(repo.Owner.Login, repo.Name, username: author,
                    startAt: startAt, endAt: endAt, log: false, cancellationToken: cancellationToken).NoSync();

                pullRequests.RemoveAll(pr => pr.Number.HasValue &&
                                             mergedPullRequests.Contains((repo.Owner.Login, repo.Name, pr.Number.Value)));

                if (pullRequests.Count == 0)
                {
                    if (log)
                        GitHubRepositoriesPullRequestsLog.NoOpenPullRequests(_logger, repo.Name, null);
                    return result;
                }

                if (log)
                    GitHubRepositoriesPullRequestsLog.OpenPullRequests(_logger, pullRequests.Count, repo.Name, null);

                var mergedForRepo = 0;

                foreach (PullRequest candidate in pullRequests)
                {
                    PullRequest pr = candidate;
                    cancellationToken.ThrowIfCancellationRequested();
                    result.PullRequestsConsidered++;

                    try
                    {
                        // GitHub calculates mergeability asynchronously. Null is unknown, not a conflict.
                        for (var retry = 0; pr.Mergeable == null && retry < 3; retry++)
                        {
                            int retryDelayMs = 1000 << retry;
                            if (log)
                                GitHubRepositoriesPullRequestsLog.RetryMergeability(_logger, pr.Number, repo.Name, retry + 1, retryDelayMs, null);

                            await Task.Delay(retryDelayMs, cancellationToken).NoSync();
                            GitHubOpenApiClient client = await _gitHubOpenApiClientUtil.Get(cancellationToken).NoSync();
                            pr = await client.Repos[repo.Owner.Login][repo.Name].Pulls[pr.Number!.Value]
                                             .GetAsync(cancellationToken: cancellationToken).NoSync()
                                 ?? throw new InvalidOperationException("GitHub returned no pull request while refreshing mergeability.");
                        }

                        if (pr.Mergeable == null)
                        {
                            result.SkippedUnknownMergeability++;
                            if (log)
                                _logger.LogWarning("Skipping PR #{number} in {repoName}: mergeability is still unknown after 3 retries",
                                    pr.Number, repo.Name);
                            continue;
                        }

                        if (pr.Mergeable == false)
                        {
                            result.SkippedNotMergeable++;
                            if (log)
                                _logger.LogWarning("Skipping PR #{number} in {repoName}: GitHub reports merge conflicts",
                                    pr.Number, repo.Name);
                            continue;
                        }

                        // Optional passing-checks gate
                        if (checkForPassingChecks)
                        {
                            bool hasFailedRun = await _gitHubRepositoriesRunsUtil
                                                      .HasFailedRun(repo, pr, cancellationToken).NoSync();

                            if (hasFailedRun)
                            {
                                result.SkippedFailedChecks++;

                                if (log)
                                    _logger.LogWarning("Skipping PR #{number} in {repoName} due to failed checks",
                                        pr.Number, pr.Base?.Repo?.Name ?? repo.Name);

                                continue;
                            }
                        }

                        // Merge using PR.Base.Repo just like your test (avoids any owner/login ambiguity)
                        string mergeOwner = pr.Base!.Repo!.Owner!.Login!;
                        string mergeRepo = pr.Base!.Repo!.Name!;

                        if (log)
                            GitHubRepositoriesPullRequestsLog.MergeAttempt(_logger, mergeRepo, pr.Number, null);

                        await Merge(mergeOwner, mergeRepo, pr, message, cancellationToken).NoSync();

                        mergedForRepo++;
                        result.MergedPullRequest = (mergeOwner, mergeRepo, pr.Number!.Value);

                        if (log)
                            GitHubRepositoriesPullRequestsLog.MergedIncremental(_logger, pr.Number, mergeRepo, mergedForRepo, pullRequests.Count, null);

                        // Delay: prefer random (min/max) if provided, else fixed delayMs
                        if (minDelayMs > 0 || maxDelayMs > 0)
                        {
                            int min = Math.Max(0, minDelayMs);
                            int max = Math.Max(min, maxDelayMs);

                            if (max > 0)
                                await RandomUtil.Delay(min, max, _logger, cancellationToken).NoSync();
                        }
                        else if (delayMs > 0)
                        {
                            await DelayUtil.Delay(delayMs, _logger, cancellationToken).NoSync();
                        }

                        // Merge at most one PR from a repository per pass. On the next pass, refetch
                        // the remaining PRs so GitHub has a chance to recalculate their mergeability.
                        if (pullRequests.Count > 1)
                            result.Requeue = true;

                        break;
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        result.Errors++;
                        _logger.LogError(ex, "Failed to merge PR #{number} in {repoName}. Error: {error}", pr.Number,
                            repo.Name, ex.Message);
                    }
                }

                if (log && mergedForRepo > 0)
                    GitHubRepositoriesPullRequestsLog.RepositoryMerged(_logger, mergedForRepo, repo.Name, null);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                result.Errors++;
                _logger.LogError(ex, "Failed to process repository {repoName}. Error: {error}", repo.Name, ex.Message);
            }

            return result;
        }

        while (repositoryQueue.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int batchSize = Math.Min(maxDegreeOfParallelism, repositoryQueue.Count);
            var tasks = new List<Task<IncrementalMergeResult>>(batchSize);

            for (var i = 0; i < batchSize; i++)
            {
                Repository repo = repositoryQueue.Dequeue();
                reposProcessed++;
                tasks.Add(ProcessRepository(repo, reposProcessed));
            }

            IncrementalMergeResult[] results = await Task.WhenAll(tasks).NoSync();

            foreach (IncrementalMergeResult result in results)
            {
                prsConsidered += result.PullRequestsConsidered;
                skippedNotMergeable += result.SkippedNotMergeable;
                skippedUnknownMergeability += result.SkippedUnknownMergeability;
                skippedFailedChecks += result.SkippedFailedChecks;
                errors += result.Errors;

                if (result.MergedPullRequest is { } mergedPullRequest)
                {
                    totalMerged++;
                    mergedPullRequests.Add(mergedPullRequest);
                }

                if (result.Requeue)
                    repositoryQueue.Enqueue(result.Repository);
            }
        }

        if (log && _logger.IsEnabled(LogLevel.Information))
            _logger.LogInformation(
                "Incremental merge completed for owner {owner}. Total merged: {totalMerged}. Repository passes: {reposProcessed}. PRs considered: {prsConsidered}. " +
                "Skipped not-mergeable: {skippedNotMergeable}. Skipped unknown-mergeability: {skippedUnknownMergeability}. Skipped failed-checks: {skippedFailedChecks}. Errors: {errors}",
                owner, totalMerged, reposProcessed, prsConsidered, skippedNotMergeable, skippedUnknownMergeability, skippedFailedChecks, errors);
    }

    private sealed class IncrementalMergeResult(Repository repository)
    {
        public Repository Repository { get; } = repository;
        public (string Owner, string Repository, int Number)? MergedPullRequest { get; set; }
        public bool Requeue { get; set; }
        public int PullRequestsConsidered { get; set; }
        public int SkippedNotMergeable { get; set; }
        public int SkippedUnknownMergeability { get; set; }
        public int SkippedFailedChecks { get; set; }
        public int Errors { get; set; }
    }

    public async ValueTask<bool> HasFailedRunOnOpenPullRequests(string owner, string name, bool log,
        CancellationToken cancellationToken)
    {
        List<PullRequestSimple> simplePrs =
            await GetOpenPullRequestsSimple(owner, name, null, null, cancellationToken).NoSync();

        foreach (PullRequestSimple pr in simplePrs)
        {
            string? headSha = pr.Head?.Sha;

            if (headSha.IsNullOrEmpty())
                continue;

            bool failed = await _gitHubRepositoriesRunsUtil
                .HasCommitFailure(owner, name, headSha, cancellationToken).NoSync();

            if (failed)
            {
                if (log)
                    GitHubRepositoriesPullRequestsLog.FailedBuild(_logger, pr.Number, pr.Title, null);

                return true;
            }
        }

        return false;
    }
}
