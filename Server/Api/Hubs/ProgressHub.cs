// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using Gaeco.Aasx.Api.Services;
using Microsoft.AspNetCore.SignalR;

namespace Gaeco.Aasx.Api.Hubs;

/// <summary>One stream of <see cref="ProgressHub.ProgressChangedEvent"/>: how far a projection is behind its topics.</summary>
public sealed record ConsumptionProgressDto(
    string Source, long Pending, long Applied, string? SubjectId, bool Retrying, bool Rereading = false);

/// <summary>
/// <c>/hubs/progress</c>: the reading progress of the projections. Sends the current state on connect,
/// then <see cref="ProgressBroadcastWorker"/> sends each change. Anonymous: it carries only counts and ids.
/// </summary>
public sealed class ProgressHub(ConsumptionProgress progress) : Hub
{
    public const string ProgressChangedEvent = "ProgressChanged";

    public override async Task OnConnectedAsync()
    {
        await Clients.Caller.SendAsync(ProgressChangedEvent, progress.Snapshot());
        await base.OnConnectedAsync();
    }
}
