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
using Gaeco.Aasx.Infrastructure.Basyx;
using FastEndpoints;

namespace Gaeco.Aasx.Api.Endpoints;

public sealed class AasFileRequest
{
    public string AasNodeId { get; set; } = string.Empty;

    public string Path { get; set; } = string.Empty;
}

/// <summary>
/// GET /api/aas/{aasNodeId}/files/{*path} - streams a file of the AAS from BaSyx.
/// <c>path = {base64url(submodelId)}/{idShortPath}</c>, as returned in <c>documents[].files[].url</c>.
/// </summary>
public sealed class GetAasFileEndpoint(AasReadService aas) : Endpoint<AasFileRequest>
{
    public override void Configure()
    {
        Get("aas/{aasNodeId}/files/{*path}");
        Policies(AppRoles.ReadPolicy);
        Summary(s => s.Summary = "Proxy for files inside the AAS (e.g. PDFs of the handover documentation). path = {base64url(submodelId)}/{idShortPath}.");
    }

    public override async Task HandleAsync(AasFileRequest req, CancellationToken ct)
    {
        try
        {
            var (file, error) = await aas.GetFileAsync(req.AasNodeId, req.Path, ct);
            if (error is not null)
            {
                await Send.ResultAsync(Results.Problem(detail: error, statusCode: 400));
                return;
            }

            if (file is null)
            {
                await Send.NotFoundAsync(ct);
                return;
            }

            await using (file)
            {
                HttpContext.Response.Headers.ContentDisposition = $"inline; filename=\"{file.FileName ?? "file"}\"";
                await Send.StreamAsync(file.Content, fileName: null, fileLengthBytes: file.Length, contentType: file.ContentType,
                    cancellation: ct);
            }
        }
        catch (BasyxException ex)
        {
            await Send.ResultAsync(Results.Problem(detail: ex.Message, statusCode: 502));
        }
    }
}

public sealed class AasRequest
{
    public string AasNodeId { get; set; } = string.Empty;

    [QueryParam]
    public string? Lang { get; set; }
}

/// <summary>GET /api/aas/{aasNodeId} - one AAS node with live nameplate and documents.</summary>
public sealed class GetAasEndpoint(AasReadService aas) : Endpoint<AasRequest, AasLinkView>
{
    public override void Configure()
    {
        Get("aas/{aasNodeId}");
        Policies(AppRoles.ReadPolicy);
        Summary(s => s.Summary = "One AAS node (mont:AASResource): link values from the graph plus live Digital Nameplate and Handover Documentation from BaSyx.");
    }

    public override async Task HandleAsync(AasRequest req, CancellationToken ct)
    {
        var view = await aas.GetAasAsync(req.AasNodeId, req.Lang, ct);
        if (view is null)
            await Send.NotFoundAsync(ct);
        else
            await Send.OkAsync(view, ct);
    }
}
