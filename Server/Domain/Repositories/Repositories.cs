// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using Gaeco.Aasx.Domain.Graph;
using Gaeco.Aasx.Domain.Models;

namespace Gaeco.Aasx.Domain.Repositories;

/// <summary>
/// The graph of the request's use case, read from its state topic. Only active nodes and relations whose
/// two ends are active.
/// </summary>
public interface IGraphReader
{
    Task<GraphNode?> GetNodeAsync(string id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GraphNode>> GetNodesAsync(IEnumerable<string> ids, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GraphNode>> GetNodesByClassificationAsync(IEnumerable<string> classifications,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Edges with the given property, filtered by subject and/or object when given, and by the
    /// classification of the subject node: <c>mont:isAbout</c> is shared with the BACtwin data points,
    /// so every AASX query of it names <c>mont:AASResource</c>.
    /// </summary>
    Task<IReadOnlyList<GraphEdge>> GetEdgesAsync(string? propertyUri, string? subjectId = null, string? objectId = null,
        string? subjectClassification = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads the part of the graph reachable from <paramref name="rootId"/> along the given relations
    /// (subject to object), plus the edges with <paramref name="incomingPropertyUri"/> pointing at any
    /// reached node and the nodes at their subject end.
    /// </summary>
    Task<GraphSnapshot> LoadSubgraphAsync(string rootId, IReadOnlyCollection<string> downwardRelations,
        string incomingPropertyUri, int maxDepth, CancellationToken cancellationToken = default);

    /// <summary>
    /// Case-insensitive search over name, classification and GlobalId of the nodes whose
    /// classification is one of <paramref name="classifications"/>, ordered by name.
    /// </summary>
    Task<IReadOnlyList<GraphNode>> SearchNodesAsync(string? query, IReadOnlyCollection<string> classifications,
        int limit, CancellationToken cancellationToken = default);
}

public interface ICheckInRepository
{
    Task AddAsync(AasCheckIn checkIn, CancellationToken cancellationToken = default);

    /// <summary>The audit record of a removal and, when BaSyx is to be cleaned up, its pending deletion, saved together.</summary>
    Task AddRemovalAsync(AasCheckIn removal, PendingBasyxDeletion? deletion, CancellationToken cancellationToken = default);

    /// <summary>
    /// Drops the pending BaSyx deletions of an AAS node, because it is checked in again; their audit
    /// records become <c>kept</c>. Returns how many there were. Waits for a deletion that is running.
    /// </summary>
    Task<int> CancelPendingDeletionsAsync(string aasNodeId, CancellationToken cancellationToken = default);

    /// <summary>Of the given AAS nodes, those with a pending BaSyx deletion from a removal in the use case.</summary>
    Task<IReadOnlySet<string>> PendingDeletionNodesAsync(Guid useCaseId, IReadOnlyCollection<string> aasNodeIds,
        CancellationToken cancellationToken = default);
}
