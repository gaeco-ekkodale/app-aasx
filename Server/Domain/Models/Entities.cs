// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

namespace Gaeco.Aasx.Domain.Models;

/// <summary>Audit record of one check-in or removal: what was uploaded, decided and sent.</summary>
public class AasCheckIn
{
    public long Id { get; set; }

    public Guid UseCaseId { get; set; }

    public string ElementId { get; set; } = string.Empty;

    public string AasNodeId { get; set; } = string.Empty;

    public string AasId { get; set; } = string.Empty;

    public string? GlobalAssetId { get; set; }

    public string? IdShort { get; set; }

    public string ContentHash { get; set; } = string.Empty;

    public string? FileName { get; set; }

    public long FileSize { get; set; }

    /// <summary>created | updated | linked | unchanged | removed.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// none | upload | replace; for a removal pending (BaSyx deletion waits for the router), then delete,
    /// none (not in BaSyx) or kept (checked in again).
    /// </summary>
    public string BasyxAction { get; set; } = string.Empty;

    /// <summary>The batch written into the inbox; null when nothing was sent.</summary>
    public string? BatchId { get; set; }

    public int EventCount { get; set; }

    /// <summary>The Keycloak <c>sub</c> of the user.</summary>
    public string? Actor { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// A BaSyx deletion that waits for the router: the removal batch sent <c>NodeDeleted</c> for the AAS
/// node, and the shell and its submodels are deleted only once the batch shows up as applied in the use
/// case. A rejected batch leaves the row, and with it the BaSyx content the graph still links to.
/// </summary>
public class PendingBasyxDeletion
{
    public long Id { get; set; }

    public Guid UseCaseId { get; set; }

    /// <summary>The removal batch whose <c>BatchApplied</c> releases the deletion.</summary>
    public string BatchId { get; set; } = string.Empty;

    public string AasNodeId { get; set; } = string.Empty;

    public string AasId { get; set; } = string.Empty;

    /// <summary>The Keycloak <c>sub</c> of the user who removed the AAS.</summary>
    public string? Actor { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>How often the deletion was tried after the batch was applied.</summary>
    public int Attempts { get; set; }

    /// <summary>Why the last attempt failed; the next applied batch or catch-up tries again.</summary>
    public string? LastError { get; set; }
}

/// <summary>The <see cref="AasCheckIn.BasyxAction"/> values of a removal.</summary>
public static class BasyxActions
{
    public const string None = "none";
    public const string Pending = "pending";
    public const string Delete = "delete";
    public const string Kept = "kept";
}
