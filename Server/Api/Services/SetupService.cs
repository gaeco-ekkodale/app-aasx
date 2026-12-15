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
using Gaeco.Aasx.Api.Authorization;
using Gaeco.Aasx.Api.Options;
using Gaeco.Aasx.Domain.Aas;
using Gaeco.Aasx.Domain.Graph;
using Gaeco.Aasx.Domain.UseCases;
using Gaeco.Access.Contracts;
using Gaeco.Access.Projection;
using Gaeco.Graph.Projection;
using Gaeco.Ontology.Projection;
using Gaeco.UseCase.Projection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Gaeco.Aasx.Api.Services;

/// <param name="State">ok | listing | missing | choose | not-assigned.</param>
public sealed record SetupUseCase(Guid? Id, string? Name, string State);

public sealed record SetupRequirement(string Key, string Title, string Detail, bool Ok);

public sealed record SetupUser(bool CanCheckIn, IReadOnlyList<string> Missing);

/// <summary>
/// What the admin has to set up before the app works: the app creates no use case and no rights, it
/// shows which are missing. <paramref name="UseCases"/> are the use cases assigned to the app, to choose from.
/// </summary>
public sealed record SetupStatus(SetupUseCase UseCase, IReadOnlyList<AssignedUseCase> UseCases, bool CaughtUp,
    IReadOnlyList<SetupRequirement> Requirements, SetupUser User);

/// <summary>The setup check over the projections of use cases, ontologies and access rights.</summary>
public sealed class SetupService(
    IAasUseCase useCase,
    IAasTargetCatalog targets,
    IAccessCatalog access,
    IAccessQueries accessQueries,
    UserRights userRights,
    GraphVocabulary vocabulary,
    IOptions<AppClientOptions> client,
    IUseCaseProjectionProgress useCaseProgress,
    IGraphProjectionProgress graphProgress,
    IOntologyProjectionProgress ontologyProgress,
    IAccessProjectionProgress accessProgress)
{
    public async Task<SetupStatus> GetAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var resolution = useCase.Current;
        var allowed = await targets.GetAsync(cancellationToken);
        var caughtUp = useCaseProgress.Current.CaughtUp && graphProgress.Current.CaughtUp
                       && ontologyProgress.Current.CaughtUp && accessProgress.Current.CaughtUp;

        IReadOnlyList<ClassificationPropertyRight>? rights = null;
        IReadOnlyList<string>? userMissingWrite = null;
        if (resolution is { State: UseCaseState.Ok, Id: { } id })
        {
            // The use case may do what all its user groups together may.
            var groups = await accessQueries.ClassificationRights
                .Where(r => r.UseCaseId == id)
                .Select(r => r.UserGroupId)
                .Distinct()
                .ToListAsync(cancellationToken);
            var classes = SetupEvaluator.TreeClasses(vocabulary).Concat(allowed.Classes).Append(AasVocabulary.AasResource)
                .Distinct(StringComparer.Ordinal).ToList();
            rights = groups.Count == 0 ? [] : await access.GetEffectiveRightsAsync(id, groups, classes, cancellationToken);
            userMissingWrite = await userRights.MissingAasWriteAsync(user, id, cancellationToken);
        }

        return SetupEvaluator.Evaluate(resolution, caughtUp, allowed, rights, SetupEvaluator.TreeClasses(vocabulary),
            AppRoles.Of(user, client.Value.ClientId ?? string.Empty), client.Value.ClientId ?? string.Empty, userMissingWrite);
    }
}

/// <summary>The setup check as a pure decision, with the German texts the UI shows.</summary>
public static class SetupEvaluator
{
    private const int Examples = 5;

    /// <summary>The IFC structure the building tree walks through; each needs Read on its name.</summary>
    public static IReadOnlyList<string> TreeClasses(GraphVocabulary vocabulary) =>
        [vocabulary.IfcProjectClass, vocabulary.IfcSiteClass, vocabulary.IfcBuildingClass, vocabulary.StoreyClass, vocabulary.SpaceClass];

    /// <param name="resolution">The use case of the request among the assigned ones.</param>
    /// <param name="caughtUp">Whether every projection has read to the end of its topics.</param>
    /// <param name="targets">The classes an AAS may be linked to, from the ontologies.</param>
    /// <param name="useCaseRights">The rights of all user groups of the use case together; null without use case.</param>
    /// <param name="treeClasses">The IFC structure classes the tree needs.</param>
    /// <param name="roles">The user's roles of the app client.</param>
    /// <param name="clientId">The app client, for the texts.</param>
    /// <param name="userMissingWrite">The AAS properties the user's groups may not write; null without use case.</param>
    public static SetupStatus Evaluate(
        UseCaseResolution resolution,
        bool caughtUp,
        AasTargetClasses targets,
        IReadOnlyList<ClassificationPropertyRight>? useCaseRights,
        IReadOnlyList<string> treeClasses,
        IReadOnlySet<string> roles,
        string clientId,
        IReadOnlyList<string>? userMissingWrite)
    {
        var name = resolution.Name ?? string.Empty;
        var requirements = new List<SetupRequirement>
        {
            resolution.State switch
            {
                UseCaseState.Ok => new("use-case", $"Use Case „{name}“", "Der Use Case ist der App zugewiesen.", true),
                UseCaseState.Listing => new("use-case", "Use Case", "Die zugewiesenen Use Cases werden noch gelesen.", false),
                UseCaseState.Choose => new("use-case", "Use Case",
                    $"Der App sind {resolution.Assigned.Count} Use Cases zugewiesen. Bitte einen wählen.", false),
                UseCaseState.NotAssigned => new("use-case", "Use Case",
                    "Der gewählte Use Case ist der App nicht zugewiesen. Bitte einen der zugewiesenen wählen.", false),
                _ => new("use-case", "Use Case",
                    "Der App ist kein Use Case zugewiesen. Ein Administrator weist ihn in der Plattformkonfiguration zu.", false),
            },
            targets.Classes.Count > 0
                ? new("model", "Modell mont-aas", $"{targets.Classes.Count} Klassen können eine AAS tragen (mont:isAbout von mont:AASResource).", true)
                : new("model", "Modell mont-aas",
                    "Keine Ontologie erklärt mont:isAbout von mont:AASResource. Das Modell des Pakets (mont-aas) ist nicht veröffentlicht.", false),
        };

        if (useCaseRights is null)
        {
            const string later = "Wird geprüft, sobald ein zugewiesener Use Case gewählt ist.";
            requirements.Add(new("aas-write", "Schreibrecht auf AAS Resource", later, false));
            requirements.Add(new("element-read", "Leserecht auf Gebäude und Bauteile", later, false));
        }
        else
        {
            requirements.Add(AasWrite(name, useCaseRights));
            requirements.Add(ElementRead(name, useCaseRights, treeClasses, targets));
        }

        var missing = new List<string>();
        if (!roles.Contains(AppRoles.Admin))
            missing.Add($"Rolle „{AppRoles.Admin}“ von {clientId}");
        if (userMissingWrite is null)
            missing.Add("Ein zugewiesener Use Case");
        else if (userMissingWrite.Count > 0)
            missing.Add($"Schreibrecht auf AAS Resource im Use Case „{name}“ (keine Ihrer Gruppen; fehlt: {Labels(userMissingWrite)})");

        return new SetupStatus(
            new SetupUseCase(resolution.Id, resolution.Name, StateName(resolution.State)),
            resolution.Assigned,
            caughtUp,
            requirements,
            new SetupUser(missing.Count == 0, missing));
    }

    private static string StateName(UseCaseState state) => state switch
    {
        UseCaseState.Ok => "ok",
        UseCaseState.Listing => "listing",
        UseCaseState.Choose => "choose",
        UseCaseState.NotAssigned => "not-assigned",
        _ => "missing",
    };

    private static SetupRequirement AasWrite(string useCase, IReadOnlyList<ClassificationPropertyRight> rights)
    {
        var missing = UserRights.MissingWrite(
            rights.Where(r => r.ClassificationIdentifier == AasVocabulary.AasResource)
                .Select(r => new PropertyAccessRight(r.PropertyIdentifier, r.Right)),
            AasVocabulary.AasProperties);

        return missing.Count == 0
            ? new("aas-write", "Schreibrecht auf AAS Resource", $"Der Use Case „{useCase}“ darf alle Eigenschaften von AAS Resource schreiben.", true)
            : new("aas-write", "Schreibrecht auf AAS Resource",
                $"Der Use Case „{useCase}“ braucht im Access-Modul Schreibrecht auf AAS Resource (mont:AASResource) für: {Labels(missing)}.", false);
    }

    private static SetupRequirement ElementRead(string useCase, IReadOnlyList<ClassificationPropertyRight> rights,
        IReadOnlyList<string> treeClasses, AasTargetClasses targets)
    {
        var readable = rights
            .Where(r => (r.Right == AccessRights.Read || r.Right == AccessRights.Write) && IsName(r.PropertyIdentifier))
            .Select(r => r.ClassificationIdentifier)
            .ToHashSet(StringComparer.Ordinal);

        var missingTree = treeClasses.Where(c => !readable.Contains(c)).ToList();
        var readableTargets = targets.Classes.Count(readable.Contains);
        var ok = missingTree.Count == 0 && readableTargets > 0;

        var parts = new List<string>();
        if (missingTree.Count > 0)
            parts.Add($"Leserecht auf den Namen fehlt für die Gebäudestruktur: {string.Join(", ", missingTree.Select(NodeValues.LocalName))}");
        if (targets.Classes.Count > 0)
        {
            var unreadable = targets.Classes.Where(c => !readable.Contains(c)).Select(NodeValues.LocalName).Order(StringComparer.Ordinal).ToList();
            parts.Add(unreadable.Count == 0
                ? $"alle {targets.Classes.Count} Bauteilklassen lesbar"
                : $"{readableTargets} von {targets.Classes.Count} Bauteilklassen lesbar; ohne Leserecht auf den Namen z. B. {string.Join(", ", unreadable.Take(Examples))}");
        }

        var detail = ok
            ? $"Der Use Case „{useCase}“ darf die Gebäudestruktur lesen; {string.Join("; ", parts)}."
            : $"Der Use Case „{useCase}“ braucht im Access-Modul Leserecht auf Name und GlobalId der Gebäudestruktur und der Bauteile. {string.Join("; ", parts)}.";
        return new("element-read", "Leserecht auf Gebäude und Bauteile", detail, ok);
    }

    private static bool IsName(string propertyIdentifier) =>
        NodeValues.LocalName(propertyIdentifier).Equals("Name", StringComparison.OrdinalIgnoreCase);

    private static string Labels(IEnumerable<string> properties) => string.Join(", ", properties.Select(UserRights.Label));
}
