// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using Gaeco.Aasx.Domain.Models;
using Gaeco.Aasx.Infrastructure;
using Gaeco.Aasx.Infrastructure.Basyx;
using Gaeco.Graph.Contracts;
using Gaeco.Graph.Projection;
using Microsoft.EntityFrameworkCore;

namespace Gaeco.Aasx.Api.Services;

/// <summary>
/// Deletes shell and submodels in BaSyx once the removal batch that withdrew the AAS node is applied
/// in the use case (<c>BatchApplied</c>, <see cref="IGraphQueries.Batches"/>). The batch rows raise no
/// handler call of their own, so every applied batch and every catch-up looks for released deletions.
/// A rejected batch never shows up: its deletion stays pending and BaSyx keeps the content the graph
/// still links to. BaSyx is shared by all use cases: an AAS node still active in another use case keeps
/// it, also in a hidden one, whose rows stay until it is assigned again or deleted. A failed BaSyx call
/// keeps the row and does not hold up the projection.
/// </summary>
public sealed class BasyxDeletionHandler(
    AasxDbContext db,
    IGraphQueries graph,
    IBasyxClient basyx,
    ILogger<BasyxDeletionHandler> logger) : IGraphProjectionHandler
{
    public Task OnBatchAppliedAsync(GraphChanges changes, CancellationToken cancellationToken) =>
        RunAsync(changes.UseCaseId, cancellationToken);

    public Task OnCaughtUpAsync(Guid useCaseId, CancellationToken cancellationToken) =>
        RunAsync(useCaseId, cancellationToken);

    private async Task RunAsync(Guid useCaseId, CancellationToken cancellationToken)
    {
        var pending = await db.PendingBasyxDeletions.AsNoTracking()
            .Where(d => d.UseCaseId == useCaseId)
            .ToListAsync(cancellationToken);
        if (pending.Count == 0)
            return;

        var batchIds = pending.Select(d => d.BatchId).Distinct().ToList();
        var applied = (await graph.Batches
                .Where(b => b.UseCaseId == useCaseId && batchIds.Contains(b.BatchId))
                .Select(b => b.BatchId)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var deletion in pending.Where(d => applied.Contains(d.BatchId)))
            await DeleteAsync(deletion, cancellationToken);
    }

    private async Task DeleteAsync(PendingBasyxDeletion deletion, CancellationToken cancellationToken)
    {
        // Locks the row until the projection commits; a check-in that cancelled it first leaves none.
        var row = db.PendingBasyxDeletions.Where(d => d.Id == deletion.Id);
        if (await row.ExecuteUpdateAsync(s => s.SetProperty(d => d.Attempts, d => d.Attempts + 1), cancellationToken) == 0)
            return;

        string action;
        if (await graph.Nodes.AnyAsync(n => n.NodeId == deletion.AasNodeId && n.Status == NodeStatus.Active, cancellationToken))
        {
            action = BasyxActions.Kept;
        }
        else
        {
            try
            {
                action = await DeleteFromBasyxAsync(deletion.AasId, cancellationToken) ? BasyxActions.Delete : BasyxActions.None;
            }
            catch (BasyxException ex)
            {
                logger.LogWarning(ex, "Deleting {AasId} from BaSyx failed after batch {BatchId}; it stays pending.",
                    deletion.AasId, deletion.BatchId);
                await row.ExecuteUpdateAsync(s => s.SetProperty(d => d.LastError, ex.Message), cancellationToken);
                return;
            }
        }

        await row.ExecuteDeleteAsync(cancellationToken);
        await db.CheckIns
            .Where(c => c.BatchId == deletion.BatchId && c.AasNodeId == deletion.AasNodeId && c.BasyxAction == BasyxActions.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.BasyxAction, action), cancellationToken);
        logger.LogInformation("Removal batch {BatchId} applied: BaSyx {Action} for {AasId}.", deletion.BatchId, action, deletion.AasId);
    }

    /// <summary>Submodels first, then the shell, so a failure leaves the shell to retry with.</summary>
    private async Task<bool> DeleteFromBasyxAsync(string aasId, CancellationToken cancellationToken)
    {
        var shell = await basyx.GetShellAsync(aasId, cancellationToken);
        if (shell is null)
            return false;

        foreach (var submodelId in AasReadService.SubmodelIds(shell))
            await basyx.DeleteSubmodelAsync(submodelId, cancellationToken);

        return await basyx.DeleteShellAsync(aasId, cancellationToken);
    }
}
