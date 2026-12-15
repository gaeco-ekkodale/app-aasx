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
using System.Security.Claims;
using Gaeco.Aasx.Api.Options;
using Gaeco.Aasx.Api.Services;
using Gaeco.Aasx.Infrastructure.Basyx;
using FastEndpoints;
using Microsoft.Extensions.Options;

namespace Gaeco.Aasx.Api.Endpoints;

public sealed class SearchElementsRequest
{
    [QueryParam]
    public string? BuildingId { get; set; }

    [QueryParam]
    public string? Q { get; set; }

    [QueryParam]
    public int? Limit { get; set; }
}

/// <summary>GET /api/elements/search?buildingId=&amp;q=&amp;limit=</summary>
public sealed class SearchElementsEndpoint(BuildingReadService buildings) : Endpoint<SearchElementsRequest, IReadOnlyList<ElementHit>>
{
    public override void Configure()
    {
        Get("elements/search");
        Policies(AppRoles.ReadPolicy);
        Summary(s => s.Summary = "Element search by name, class (e.g. IfcDoor) or GlobalId; within a building when buildingId is given.");
    }

    public override async Task HandleAsync(SearchElementsRequest req, CancellationToken ct)
    {
        var limit = Math.Clamp(req.Limit ?? 100, 1, 1000);
        var buildingId = string.IsNullOrWhiteSpace(req.BuildingId) ? null : req.BuildingId;
        var result = await buildings.SearchAsync(buildingId, req.Q, limit, ct);

        if (result is null)
            await Send.NotFoundAsync(ct);
        else
            await Send.OkAsync(result, ct);
    }
}

public sealed class CheckInRequest
{
    public string ElementId { get; set; } = string.Empty;

    public IFormFile? File { get; set; }
}

/// <summary>POST /api/elements/{elementId}/aasx (multipart, field <c>file</c>).</summary>
public sealed class CheckInEndpoint(CheckInService checkIn, CheckInPermission permission, IOptions<CheckInOptions> options) : Endpoint<CheckInRequest, CheckInResult>
{
    public override void Configure()
    {
        Post("elements/{elementId}/aasx");
        Policies(AppRoles.EditPolicy);
        AllowFileUploads();
        Summary(s =>
        {
            s.Summary = "Check in an .aasx at an element: upload to BaSyx if new/changed, link in the graph (mont:isAbout).";
            s.Description = "status: created | updated | linked | unchanged.";
        });
    }

    public override async Task HandleAsync(CheckInRequest req, CancellationToken ct)
    {
        if (await permission.DeniedAsync(User, ct) is { } denied)
        {
            await Problem(403, denied, ct);
            return;
        }

        var file = req.File ?? Files.FirstOrDefault();
        if (file is null || file.Length == 0)
        {
            await Problem(400, "Multipart field 'file' with the .aasx is missing or empty.", ct);
            return;
        }

        if (file.Length > options.Value.MaxFileBytes)
        {
            await Problem(413, $"The file is larger than {options.Value.MaxFileBytes} bytes.", ct);
            return;
        }

        byte[] bytes;
        await using (var stream = file.OpenReadStream())
        using (var buffer = new MemoryStream((int)file.Length))
        {
            await stream.CopyToAsync(buffer, ct);
            bytes = buffer.ToArray();
        }

        try
        {
            var result = await checkIn.CheckInAsync(req.ElementId, bytes, file.FileName, Actor(User), ct);
            await Send.OkAsync(result, ct);
        }
        catch (CheckInException ex)
        {
            await Problem(ex.StatusCode, ex.Message, ct);
        }
        catch (BasyxException ex)
        {
            await Problem(502, ex.Message, ct);
        }
    }

    private Task Problem(int status, string detail, CancellationToken ct) =>
        Send.ResultAsync(Results.Problem(detail: detail, statusCode: status));

    /// <summary>The Keycloak <c>sub</c> of the user, written as <c>Actor</c> of the graph changes.</summary>
    internal static string? Actor(ClaimsPrincipal user) =>
        user.FindFirst("sub")?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
}

public sealed class ElementAasRequest
{
    public string ElementId { get; set; } = string.Empty;

    [QueryParam]
    public string? Lang { get; set; }
}

/// <summary>GET /api/elements/{elementId}/aas - linked AAS with live nameplate and documents.</summary>
public sealed class GetElementAasEndpoint(AasReadService aas) : Endpoint<ElementAasRequest, ElementAasView>
{
    public override void Configure()
    {
        Get("elements/{elementId}/aas");
        Policies(AppRoles.ReadPolicy);
        Summary(s => s.Summary = "Linked AAS of the element: link values from the graph plus live Digital Nameplate and Handover Documentation from BaSyx.");
    }

    public override async Task HandleAsync(ElementAasRequest req, CancellationToken ct)
    {
        var view = await aas.GetElementAasAsync(req.ElementId, req.Lang, ct);
        if (view is null)
            await Send.NotFoundAsync(ct);
        else
            await Send.OkAsync(view, ct);
    }
}

public sealed class RemoveAasRequest
{
    public string ElementId { get; set; } = string.Empty;

    public string AasNodeId { get; set; } = string.Empty;
}

/// <summary>DELETE /api/elements/{elementId}/aas/{aasNodeId} - removes a wrongly attached AAS.</summary>
public sealed class RemoveAasEndpoint(CheckInService checkIn, CheckInPermission permission) : Endpoint<RemoveAasRequest, RemoveResult>
{
    public override void Configure()
    {
        Delete("elements/{elementId}/aas/{aasNodeId}");
        Policies(AppRoles.EditPolicy);
        Summary(s =>
        {
            s.Summary = "Remove the AAS from the element: delete the mont:isAbout link; without other links also the AAS node and the shell in BaSyx.";
            s.Description = "basyxAction: delete | none | failed.";
        });
    }

    public override async Task HandleAsync(RemoveAasRequest req, CancellationToken ct)
    {
        if (await permission.DeniedAsync(User, ct) is { } denied)
        {
            await Send.ResultAsync(Results.Problem(detail: denied, statusCode: 403));
            return;
        }

        try
        {
            await Send.OkAsync(await checkIn.RemoveAsync(req.ElementId, req.AasNodeId, CheckInEndpoint.Actor(User), ct), ct);
        }
        catch (CheckInException ex)
        {
            await Send.ResultAsync(Results.Problem(detail: ex.Message, statusCode: ex.StatusCode));
        }
    }
}
