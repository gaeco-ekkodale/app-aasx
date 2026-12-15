// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using Gaeco.Aasx.Domain.UseCases;
using Gaeco.Graph.Projection;
using Gaeco.UseCase.Projection;
using Microsoft.EntityFrameworkCore;

namespace Gaeco.Aasx.Api.Services;

/// <summary>
/// The use case of a request: the one named by <c>?useCase=</c>, or the only one assigned, among the
/// use cases the graph projection reads (<see cref="GraphProjectionProgress.UseCases"/>). Read anew on each
/// access, so a use case hidden meanwhile (withdrawn, its topic gone) no longer counts, although its rows
/// stay in the tables; every read of the graph and of the app's own rows goes through it.
/// </summary>
public sealed class AasUseCaseSelection(
    IHttpContextAccessor http,
    IGraphProjectionProgress graph,
    UseCaseNames names) : IAasUseCase
{
    public const string QueryParameter = "useCase";

    public UseCaseResolution Current
    {
        get
        {
            var progress = graph.Current;
            var requested = http.HttpContext?.Request.Query[QueryParameter].ToString();
            return UseCaseResolution.Resolve(requested, progress.Listed, progress.UseCases.Select(names.Of));
        }
    }
}

/// <summary>The names of the use cases, from the use case topic; refreshed each time its projection caught up.</summary>
public sealed class UseCaseNames
{
    private volatile IReadOnlyDictionary<Guid, string> _names = new Dictionary<Guid, string>();

    public AssignedUseCase Of(Guid id) =>
        new(id, _names.TryGetValue(id, out var name) && !string.IsNullOrWhiteSpace(name) ? name : id.ToString("D"));

    public void Apply(IReadOnlyDictionary<Guid, string> names) => _names = names;
}

public sealed class UseCaseNamesHandler(IUseCaseQueries useCases, UseCaseNames names) : IUseCaseProjectionHandler
{
    public Task OnBatchAppliedAsync(UseCaseChanges changes, CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task OnCaughtUpAsync(string topic, CancellationToken cancellationToken) =>
        names.Apply(await useCases.UseCases.ToDictionaryAsync(u => u.UseCaseId, u => u.Name, cancellationToken));
}
