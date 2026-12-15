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
using FastEndpoints;

namespace Gaeco.Aasx.Api.Endpoints;

/// <summary>GET /api/setup - what the admin still has to set up, and what the user may do.</summary>
public sealed class GetSetupEndpoint(SetupService setup) : EndpointWithoutRequest<SetupStatus>
{
    public override void Configure()
    {
        Get("setup");
        Policies(AppRoles.ReadPolicy);
        Summary(s => s.Summary = "The use cases assigned to the app, the one chosen with ?useCase= (or the only one), the model and the rights the app needs there (German texts), whether the projections are caught up, and whether the user may check in.");
    }

    public override async Task HandleAsync(CancellationToken ct) =>
        await Send.OkAsync(await setup.GetAsync(User, ct), ct);
}
