// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using Gaeco.Aasx.Api.Authorization;
using Gaeco.Aasx.Api.Services;
using Gaeco.Aasx.Domain.Graph;
using FastEndpoints;

namespace Gaeco.Aasx.Api.Endpoints;

public sealed class BuildingRequest
{
    public string BuildingId { get; set; } = string.Empty;
}

/// <summary>GET /api/buildings - buildings known from the graph.</summary>
public sealed class GetBuildingsEndpoint(BuildingReadService buildings) : EndpointWithoutRequest<IReadOnlyList<BuildingSummary>>
{
    public override void Configure()
    {
        Get("buildings");
        Policies(AppRoles.ReadPolicy);
        Summary(s => s.Summary = "Buildings of the use case (IBPDI buildings, plus IFC buildings no IBPDI building points at). Buildings with an IFC model first.");
    }

    public override async Task HandleAsync(CancellationToken ct) =>
        await Send.OkAsync(await buildings.GetBuildingsAsync(ct), ct);
}

/// <summary>GET /api/buildings/{buildingId}/tree - storeys, spaces and elements.</summary>
public sealed class GetBuildingTreeEndpoint(BuildingReadService buildings) : Endpoint<BuildingRequest, BuildingTree>
{
    public override void Configure()
    {
        Get("buildings/{buildingId}/tree");
        Policies(AppRoles.ReadPolicy);
        Summary(s => s.Summary = "Storey -> space -> element tree derived from aggregates/containsElement. Elements contained directly in a storey are listed under storeys[].elements.");
    }

    public override async Task HandleAsync(BuildingRequest req, CancellationToken ct)
    {
        var tree = await buildings.GetTreeAsync(req.BuildingId, ct);
        if (tree is null)
            await Send.NotFoundAsync(ct);
        else
            await Send.OkAsync(tree, ct);
    }
}

/// <summary>GET /api/buildings/{buildingId}/aas - elements of the building that have an AAS.</summary>
public sealed class GetBuildingAasEndpoint(BuildingReadService buildings) : Endpoint<BuildingRequest, IReadOnlyList<ElementWithAas>>
{
    public override void Configure()
    {
        Get("buildings/{buildingId}/aas");
        Policies(AppRoles.ReadPolicy);
        Summary(s => s.Summary = "Elements of the building with at least one linked AAS.");
    }

    public override async Task HandleAsync(BuildingRequest req, CancellationToken ct)
    {
        var result = await buildings.GetBuildingAasAsync(req.BuildingId, ct);
        if (result is null)
            await Send.NotFoundAsync(ct);
        else
            await Send.OkAsync(result, ct);
    }
}
