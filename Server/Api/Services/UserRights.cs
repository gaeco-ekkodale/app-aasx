// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using System.Security.Claims;
using Gaeco.Aasx.Api.Options;
using Gaeco.Aasx.Domain.Aas;
using Gaeco.Aasx.Domain.Graph;
using Gaeco.Aasx.Domain.UseCases;
using Gaeco.Access.Projection;
using Microsoft.Extensions.Options;

namespace Gaeco.Aasx.Api.Services;

/// <summary>
/// What the user's groups may do in the use case (access projection). The router only checks the use
/// case; the app checks the user, so nobody writes through the rights of the whole use case.
/// </summary>
public sealed class UserRights(IAccessCatalog catalog)
{
    // Written by the Keycloak group membership mapper, with full paths such as /Planners.
    private const string GroupsClaim = "groups";

    /// <summary>
    /// The AAS properties the user's groups may not write on <c>mont:AASResource</c> in the use case;
    /// empty when the user may check in and remove AAS.
    /// </summary>
    public async Task<IReadOnlyList<string>> MissingAasWriteAsync(ClaimsPrincipal user, Guid useCaseId, CancellationToken cancellationToken)
    {
        var groups = await catalog.ResolveUserGroupIdsAsync(user.FindAll(GroupsClaim).Select(c => c.Value), cancellationToken);
        if (groups.Count == 0)
            return AasVocabulary.AasProperties;

        var rights = await catalog.GetEffectiveRightsAsync(useCaseId, groups, AasVocabulary.AasResource, cancellationToken);
        return MissingWrite(rights, AasVocabulary.AasProperties);
    }

    /// <summary>The properties of <paramref name="required"/> without Write in <paramref name="rights"/>.</summary>
    public static IReadOnlyList<string> MissingWrite(IEnumerable<PropertyAccessRight> rights, IEnumerable<string> required)
    {
        var writable = rights.Where(r => r.CanWrite).Select(r => r.PropertyIdentifier).ToHashSet(StringComparer.Ordinal);
        return [.. required.Where(p => !writable.Contains(p))];
    }

    /// <summary>The short name of a property identifier for messages: <c>aasId</c>, <c>Name</c>.</summary>
    public static string Label(string identifier) => NodeValues.LocalName(identifier);
}

/// <summary>Whether the user may check in and remove AAS in the use case, beyond the role <c>admin</c>.</summary>
public sealed class CheckInPermission(
    UserRights rights,
    IAasUseCase useCase,
    IOptions<KeycloakOptions> keycloak)
{
    /// <summary>Why the user may not, in German; null when the user may (or nobody signs in: tests).</summary>
    public async Task<string?> DeniedAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        if (!keycloak.Value.RequireAuthentication)
            return null;

        var useCaseId = useCase.RequireId();
        var name = useCase.Current.Name;
        var missing = await rights.MissingAasWriteAsync(user, useCaseId, cancellationToken);
        return missing.Count == 0
            ? null
            : $"Keine Ihrer Gruppen darf im Use Case „{name}“ AAS Resource schreiben (fehlt: {string.Join(", ", missing.Select(UserRights.Label))}). Ein Administrator vergibt das Recht im Access-Modul.";
    }
}
