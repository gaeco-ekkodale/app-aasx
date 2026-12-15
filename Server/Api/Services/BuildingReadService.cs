// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using Gaeco.Aasx.Domain.Aas;
using Gaeco.Aasx.Domain.Graph;
using Gaeco.Aasx.Domain.Models;
using Gaeco.Aasx.Domain.Repositories;

namespace Gaeco.Aasx.Api.Services;

public sealed record BuildingModelRef(string Id, string? Name, string? IfcGlobalId);

public sealed record BuildingSummary(
    string Id,
    string? Name,
    string ClassificationIdentifier,
    string Classification,
    bool HasModel,
    IReadOnlyList<BuildingModelRef> IfcBuildings);

public sealed record ElementHit(
    string Id,
    string? Name,
    string ClassificationIdentifier,
    string Classification,
    string? IfcGlobalId,
    bool HasAas,
    string? StoreyId,
    string? StoreyName,
    string? SpaceId,
    string? SpaceName);

public sealed record AasRef(string NodeId, string? AasId, string? IdShort, string? GlobalAssetId);

public sealed record ElementWithAas(
    string Id,
    string? Name,
    string Classification,
    string? IfcGlobalId,
    string? StoreyName,
    string? SpaceName,
    IReadOnlyList<AasRef> Aas);

/// <summary>Buildings, trees and element search from the projection.</summary>
public class BuildingReadService(IGraphReader projection, GraphVocabulary vocabulary,
    IAasTargetCatalog targets)
{
    private const int MaxDepth = 8;

    public async Task<IReadOnlyList<BuildingSummary>> GetBuildingsAsync(CancellationToken cancellationToken)
    {
        var buildings = await projection.GetNodesByClassificationAsync(vocabulary.BuildingClasses, cancellationToken);
        var structure = await projection.GetNodesByClassificationAsync(
            [vocabulary.IfcProjectClass, vocabulary.IfcSiteClass, vocabulary.IfcBuildingClass], cancellationToken);

        var edges = new List<GraphEdge>();
        foreach (var relation in vocabulary.BuildingToModelRelations)
            edges.AddRange(await projection.GetEdgesAsync(relation, cancellationToken: cancellationToken));
        var structureIds = structure.Select(n => n.Id).ToHashSet();
        edges.AddRange((await projection.GetEdgesAsync(vocabulary.AggregatesRelation, cancellationToken: cancellationToken))
            .Where(e => structureIds.Contains(e.SubjectId)));

        var graph = new GraphSnapshot(buildings.Concat(structure), edges);

        var result = new List<BuildingSummary>();
        var covered = new HashSet<string>(StringComparer.Ordinal);

        foreach (var building in buildings)
        {
            var models = BuildingTreeBuilder.FindIfcBuildings(graph, building, vocabulary);
            covered.UnionWith(models.Select(m => m.Id));
            result.Add(Summary(building, models));
        }

        // IFC buildings no portfolio building points at (yet): listed on their own.
        foreach (var ifcBuilding in structure.Where(n => n.ClassificationIdentifier == vocabulary.IfcBuildingClass && !covered.Contains(n.Id)))
            result.Add(Summary(ifcBuilding, [ifcBuilding]));

        return [.. result
            .OrderByDescending(b => b.HasModel)
            .ThenBy(b => b.Name, NaturalComparer.Instance)];
    }

    private static BuildingSummary Summary(GraphNode node, IReadOnlyList<GraphNode> models) =>
        new(node.Id, node.Name ?? models.FirstOrDefault()?.Name, node.ClassificationIdentifier,
            NodeValues.LocalName(node.ClassificationIdentifier), models.Count > 0,
            [.. models.Select(m => new BuildingModelRef(m.Id, m.Name, m.IfcGlobalId))]);

    public async Task<BuildingTree?> GetTreeAsync(string buildingId, CancellationToken cancellationToken)
    {
        var graph = await projection.LoadSubgraphAsync(buildingId, BuildingTreeBuilder.DownwardRelations(vocabulary),
            AasVocabulary.IsAbout, MaxDepth, cancellationToken);
        return BuildingTreeBuilder.Build(graph, buildingId, vocabulary);
    }

    /// <summary>
    /// Elements an AAS can be checked in at (classification in the range of <c>mont:isAbout</c>, see
    /// <see cref="IAasTargetCatalog"/>): within the IFC tree of a building, or across the whole use
    /// case without <paramref name="buildingId"/>, which also finds targets outside the IFC structure.
    /// </summary>
    public async Task<IReadOnlyList<ElementHit>?> SearchAsync(string? buildingId, string? query, int limit, CancellationToken cancellationToken)
    {
        var allowed = await targets.GetAsync(cancellationToken);

        if (buildingId is { } id)
        {
            var tree = await GetTreeAsync(id, cancellationToken);
            if (tree is null)
                return null;

            return [.. tree.AllElements()
                .Where(x => allowed.Allows(x.Element.ClassificationIdentifier) && Matches(x.Element, query))
                .Take(limit)
                .Select(x => new ElementHit(x.Element.Id, x.Element.Name, x.Element.ClassificationIdentifier,
                    x.Element.Classification, x.Element.IfcGlobalId, x.Element.HasAas,
                    x.Storey.Id, x.Storey.Name, x.Space?.Id, x.Space?.Name))];
        }

        var nodes = await projection.SearchNodesAsync(query, [.. allowed.Classes], limit, cancellationToken);
        var withAas = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in nodes)
            if ((await projection.GetEdgesAsync(AasVocabulary.IsAbout, objectId: node.Id, subjectClassification: AasVocabulary.AasResource, cancellationToken: cancellationToken)).Count > 0)
                withAas.Add(node.Id);

        return [.. nodes.Select(n => new ElementHit(n.Id, n.Name, n.ClassificationIdentifier,
            NodeValues.LocalName(n.ClassificationIdentifier), n.IfcGlobalId, withAas.Contains(n.Id), null, null, null, null))];
    }

    private static bool Matches(TreeElement element, string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return true;
        var q = query.Trim();
        return (element.Name?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
               || element.Classification.Contains(q, StringComparison.OrdinalIgnoreCase)
               || (element.IfcGlobalId?.Contains(q, StringComparison.Ordinal) ?? false);
    }

    public async Task<IReadOnlyList<ElementWithAas>?> GetBuildingAasAsync(string buildingId, CancellationToken cancellationToken)
    {
        var tree = await GetTreeAsync(buildingId, cancellationToken);
        if (tree is null)
            return null;

        var linked = tree.AllElements().Where(x => x.Element.HasAas).ToList();
        var aasNodes = (await projection.GetNodesAsync(linked.SelectMany(x => x.Element.AasNodeIds), cancellationToken))
            .ToDictionary(n => n.Id);

        return [.. linked.Select(x => new ElementWithAas(
            x.Element.Id, x.Element.Name, x.Element.Classification, x.Element.IfcGlobalId, x.Storey.Name, x.Space?.Name,
            [.. x.Element.AasNodeIds.Select(id => ToAasRef(id, aasNodes.GetValueOrDefault(id)))]))];
    }

    public static AasRef ToAasRef(string id, GraphNode? node) =>
        new(id,
            node?.Properties.GetValueOrDefault(AasVocabulary.AasId),
            node?.Properties.GetValueOrDefault(AasVocabulary.IdShort),
            node?.Properties.GetValueOrDefault(AasVocabulary.GlobalAssetId));
}
