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
using Gaeco.Aasx.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Gaeco.Aasx.Infrastructure.Repositories;

public class CheckInRepository(AasxDbContext db) : ICheckInRepository
{
    public async Task AddAsync(AasCheckIn checkIn, CancellationToken cancellationToken = default)
    {
        db.CheckIns.Add(checkIn);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AddRemovalAsync(AasCheckIn removal, PendingBasyxDeletion? deletion, CancellationToken cancellationToken = default)
    {
        db.CheckIns.Add(removal);
        if (deletion is not null)
            db.PendingBasyxDeletions.Add(deletion);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> CancelPendingDeletionsAsync(string aasNodeId, CancellationToken cancellationToken = default)
    {
        // The DELETE waits for the row lock of a deletion in progress (BasyxDeletionHandler), so a
        // check-in never uploads before a deletion of the same shell has finished.
        var cancelled = await db.PendingBasyxDeletions.Where(d => d.AasNodeId == aasNodeId).ExecuteDeleteAsync(cancellationToken);
        if (cancelled > 0)
            await db.CheckIns
                .Where(c => c.AasNodeId == aasNodeId && c.BasyxAction == BasyxActions.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.BasyxAction, BasyxActions.Kept), cancellationToken);
        return cancelled;
    }

    public async Task<IReadOnlySet<string>> PendingDeletionNodesAsync(Guid useCaseId, IReadOnlyCollection<string> aasNodeIds,
        CancellationToken cancellationToken = default)
    {
        if (aasNodeIds.Count == 0)
            return new HashSet<string>(StringComparer.Ordinal);
        var pending = await db.PendingBasyxDeletions.AsNoTracking()
            .Where(d => d.UseCaseId == useCaseId && aasNodeIds.Contains(d.AasNodeId))
            .Select(d => d.AasNodeId)
            .Distinct()
            .ToListAsync(cancellationToken);
        return pending.ToHashSet(StringComparer.Ordinal);
    }
}
