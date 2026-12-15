// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using System.Text.Json;
using Gaeco.Aasx.Domain.Graph;
using Gaeco.Aasx.Domain.Models;
using Gaeco.Aasx.Domain.Repositories;
using Gaeco.Aasx.Domain.UseCases;
using Gaeco.Graph.Contracts;
using Gaeco.Graph.Projection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;
using StateNode = Gaeco.Graph.Projection.Entities.ProjectedNode;
using StateRelation = Gaeco.Graph.Projection.Entities.ProjectedRelation;

namespace Gaeco.Aasx.Infrastructure.Repositories;

/// <summary>
/// The graph of the request's use case from the graph projection (<c>Gaeco.Graph.Projection</c>):
/// active nodes, and relations whose two ends are active.
/// </summary>
/// <remarks>Every method throws <see cref="UseCaseNotReadyException"/> while no assigned use case is chosen.</remarks>
public sealed class GraphReader(IGraphQueries graph, AasxDbContext db, IAasUseCase useCase) : IGraphReader
{
    private IQueryable<StateNode> Nodes()
    {
        var id = useCase.RequireId();
        return graph.Nodes.Where(n => n.UseCaseId == id && n.Status == NodeStatus.Active);
    }

    private IQueryable<StateRelation> Relations()
    {
        var id = useCase.RequireId();
        return graph.VisibleRelations.Where(r => r.UseCaseId == id);
    }

    public async Task<GraphNode?> GetNodeAsync(string id, CancellationToken cancellationToken = default)
    {
        var node = await Nodes().FirstOrDefaultAsync(n => n.NodeId == id, cancellationToken);
        return node is null ? null : ToNode(node);
    }

    public async Task<IReadOnlyList<GraphNode>> GetNodesAsync(IEnumerable<string> ids, CancellationToken cancellationToken = default)
    {
        var list = ids.Distinct(StringComparer.Ordinal).ToList();
        if (list.Count == 0)
            return [];
        return [.. (await Nodes().Where(n => list.Contains(n.NodeId)).ToListAsync(cancellationToken)).Select(ToNode)];
    }

    public async Task<IReadOnlyList<GraphNode>> GetNodesByClassificationAsync(IEnumerable<string> classifications,
        CancellationToken cancellationToken = default)
    {
        var list = classifications.Distinct(StringComparer.Ordinal).ToList();
        return [.. (await Nodes().Where(n => list.Contains(n.Classification)).ToListAsync(cancellationToken)).Select(ToNode)];
    }

    public async Task<IReadOnlyList<GraphEdge>> GetEdgesAsync(string? propertyUri, string? subjectId = null, string? objectId = null,
        string? subjectClassification = null, CancellationToken cancellationToken = default)
    {
        var query = Relations();
        if (propertyUri is not null)
            query = query.Where(r => r.Predicate == propertyUri);
        if (subjectId is not null)
            query = query.Where(r => r.Subject == subjectId);
        if (objectId is not null)
            query = query.Where(r => r.Object == objectId);
        if (subjectClassification is not null)
        {
            var nodes = Nodes();
            query = query.Where(r => nodes.Any(n => n.NodeId == r.Subject && n.Classification == subjectClassification));
        }

        return await query.Select(r => new GraphEdge(r.Subject, r.Predicate, r.Object)).ToListAsync(cancellationToken);
    }

    public async Task<GraphSnapshot> LoadSubgraphAsync(string rootId, IReadOnlyCollection<string> downwardRelations,
        string incomingPropertyUri, int maxDepth, CancellationToken cancellationToken = default)
    {
        var relations = downwardRelations.ToList();
        var reached = new HashSet<string>(StringComparer.Ordinal) { rootId };
        var edges = new List<GraphEdge>();
        var frontier = new List<string> { rootId };

        for (var depth = 0; depth < maxDepth && frontier.Count > 0; depth++)
        {
            var current = frontier;
            var next = await Relations()
                .Where(r => current.Contains(r.Subject) && relations.Contains(r.Predicate))
                .Select(r => new GraphEdge(r.Subject, r.Predicate, r.Object))
                .ToListAsync(cancellationToken);

            edges.AddRange(next);
            frontier = [.. next.Select(e => e.ObjectId).Where(reached.Add)];
        }

        var reachedList = reached.ToList();
        var incoming = await Relations()
            .Where(r => r.Predicate == incomingPropertyUri && reachedList.Contains(r.Object))
            .Select(r => new GraphEdge(r.Subject, r.Predicate, r.Object))
            .ToListAsync(cancellationToken);
        edges.AddRange(incoming);

        var nodes = await GetNodesAsync(reached.Concat(incoming.Select(e => e.SubjectId)), cancellationToken);
        return new GraphSnapshot(nodes, edges);
    }

    public async Task<IReadOnlyList<GraphNode>> SearchNodesAsync(string? query, IReadOnlyCollection<string> classifications,
        int limit, CancellationToken cancellationToken = default)
    {
        var useCaseId = useCase.RequireId();
        if (classifications.Count == 0)
            return [];

        var pattern = string.IsNullOrWhiteSpace(query)
            ? null
            : "%" + query.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

        // Name and GlobalId are values in the jsonb column: the properties whose identifier ends in
        // /Name or /GlobalId (NodeValues). Only the table name, from the model, goes into the SQL.
        var entity = db.Model.FindEntityType(typeof(StateNode))
                     ?? throw new InvalidOperationException($"{nameof(StateNode)} is not mapped.");
        var table = db.GetService<ISqlGenerationHelper>().DelimitIdentifier(entity.GetTableName()!, entity.GetSchema());
        var sql = $"""
            SELECT n.* FROM {table} n
            WHERE n.use_case_id = @useCase AND n.status = @active AND n.classification = ANY(@classes)
              AND (@pattern IS NULL OR n.classification ILIKE @pattern OR EXISTS (
                  SELECT 1 FROM jsonb_each_text(n.property_values) v
                  WHERE v.value ILIKE @pattern AND (lower(v.key) LIKE '%/name' OR lower(v.key) LIKE '%/globalid')))
            ORDER BY (SELECT v.value FROM jsonb_each_text(n.property_values) v
                      WHERE lower(v.key) LIKE '%/name' AND v.value <> '' ORDER BY v.key LIMIT 1) NULLS LAST
            LIMIT @limit
            """;

        var nodes = await db.Set<StateNode>().FromSqlRaw(sql,
                new NpgsqlParameter("useCase", useCaseId),
                new NpgsqlParameter("active", NpgsqlDbType.Text) { Value = NodeStatus.Active },
                new NpgsqlParameter("classes", classifications.ToArray()),
                new NpgsqlParameter("pattern", NpgsqlDbType.Text) { Value = (object?)pattern ?? DBNull.Value },
                new NpgsqlParameter("limit", limit))
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        return [.. nodes.Select(ToNode)];
    }

    internal static GraphNode ToNode(StateNode node) => new(node.NodeId, node.Classification, Values(node.Values));

    /// <summary>The values of the jsonb column; a value that is explicitly empty (null) is left out.</summary>
    internal static IReadOnlyDictionary<string, string> Values(string json)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(json))
            return values;
        foreach (var (key, value) in JsonSerializer.Deserialize<Dictionary<string, string?>>(json) ?? [])
            if (!string.IsNullOrEmpty(value))
                values[key] = value;
        return values;
    }
}
