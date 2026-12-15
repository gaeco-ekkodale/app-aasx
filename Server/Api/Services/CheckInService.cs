// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using Gaeco.Aasx.Api.Messaging;
using Gaeco.Aasx.Api.Options;
using Gaeco.Aasx.Domain.Aas;
using Gaeco.Aasx.Domain.Aasx;
using Gaeco.Aasx.Domain.CheckIn;
using Gaeco.Aasx.Domain.Graph;
using Gaeco.Aasx.Domain.Models;
using Gaeco.Aasx.Domain.Repositories;
using Gaeco.Aasx.Domain.UseCases;
using Gaeco.Graph.Contracts;
using Gaeco.Aasx.Infrastructure.Basyx;
using Microsoft.Extensions.Options;

namespace Gaeco.Aasx.Api.Services;

public sealed record CheckInResult(string Status, string AasId, string? GlobalAssetId, string NodeId,
    string? IdShort, string ContentHash, string BasyxAction, int EventCount);

/// <param name="NodeDeleted">The AAS had no other link, so its node was removed from the graph.</param>
/// <param name="BasyxAction">pending (shell and submodels are deleted once the router has applied the
/// removal) | none (still linked elsewhere).</param>
public sealed record RemoveResult(string Status, string NodeId, string? AasId, bool NodeDeleted, string BasyxAction,
    int EventCount);

public sealed class CheckInException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

/// <summary>
/// Check-in of an .aasx at an element (PBI 9791/9792): parse, compare with the graph and BaSyx,
/// upload only when needed, send only the graph changes that are missing. Removal of a wrongly
/// attached AAS (PBI 9811) undoes it; its BaSyx part waits for the router (<see cref="BasyxDeletionHandler"/>).
/// </summary>
public class CheckInService(
    IGraphReader projection,
    ICheckInRepository checkIns,
    IBasyxClient basyx,
    IGraphWriter writer,
    IOptions<BasyxOptions> basyxOptions,
    IAasUseCase useCase,
    IAasTargetCatalog targets,
    TimeProvider clock,
    ILogger<CheckInService> logger)
{
    public async Task<CheckInResult> CheckInAsync(string elementId, byte[] file, string? fileName, string? actor,
        CancellationToken cancellationToken)
    {
        var useCaseId = useCase.RequireId();
        var element = await projection.GetNodeAsync(elementId, cancellationToken)
                      ?? throw new CheckInException(404, $"Element {elementId} is not known in use case {useCase.Current.Name}.");

        // What an AAS may be linked to is the ontology's decision (range of mont:isAbout), not this service's.
        if (!(await targets.GetAsync(cancellationToken)).Allows(element.ClassificationIdentifier))
            throw new CheckInException(422,
                $"{NodeValues.LocalName(element.ClassificationIdentifier)} does not accept an AAS: the ontology has no mont:isAbout from mont:AASResource to {element.ClassificationIdentifier}.");

        AasxPackage package;
        try
        {
            package = AasxPackageReader.Read(file);
        }
        catch (AasxFormatException ex)
        {
            throw new CheckInException(400, $"Not a valid .aasx: {ex.Message}");
        }

        var nodeId = AasVocabulary.NodeId(package.AasId);
        var existing = await projection.GetNodeAsync(nodeId, cancellationToken);
        var links = await projection.GetEdgesAsync(AasVocabulary.IsAbout, subjectId: nodeId, objectId: elementId, subjectClassification: AasVocabulary.AasResource, cancellationToken: cancellationToken);

        // A pending removal ends here: the check-in sends node and link again, so BaSyx keeps the content.
        var deletionPending = await checkIns.CancelPendingDeletionsAsync(nodeId, cancellationToken) > 0;
        var input = new CheckInInput(package, elementId, existing?.Properties, links.Count > 0,
            basyxOptions.Value.ShellEndpoint(package.AasId), deletionPending);

        CheckInPlan plan;
        if (CheckInPlanner.IsUnchanged(input))
        {
            plan = CheckInPlanner.Plan(input, shellExistsInBasyx: true);
        }
        else
        {
            var shell = await basyx.GetShellAsync(package.AasId, cancellationToken);
            plan = CheckInPlanner.Plan(input, shell is not null);

            if (plan.Basyx != BasyxAction.None)
                await basyx.UploadAsync(file, fileName ?? $"{package.IdShort ?? "upload"}.aasx", package.Format, cancellationToken);
        }

        var events = plan.Events(useCaseId, elementId);
        useCase.RequireAssigned(useCaseId);
        var batchId = await writer.SendChangesAsync(useCaseId, events, actor, cancellationToken);

        var status = plan.Status.ToString().ToLowerInvariant();
        var action = plan.Basyx.ToString().ToLowerInvariant();

        await checkIns.AddAsync(new AasCheckIn
        {
            UseCaseId = useCaseId,
            ElementId = elementId,
            AasNodeId = nodeId,
            AasId = package.AasId,
            GlobalAssetId = package.GlobalAssetId,
            IdShort = package.IdShort,
            ContentHash = package.ContentHash,
            FileName = fileName,
            FileSize = file.LongLength,
            Status = status,
            BasyxAction = action,
            BatchId = batchId,
            EventCount = events.Count,
            Actor = actor,
            CreatedAt = clock.GetUtcNow(),
        }, cancellationToken);

        logger.LogInformation(
            "Check-in of {AasId} at element {Element}: {Status}, BaSyx {Action}, {Count} graph event(s).",
            package.AasId, elementId, status, action, events.Count);

        return new CheckInResult(status, package.AasId, package.GlobalAssetId, nodeId, package.IdShort,
            package.ContentHash, action, events.Count);
    }

    /// <summary>
    /// Removes the AAS from the element: <c>RelationDeleted</c> for the isAbout edge. When no other
    /// element links the AAS, also <c>NodeDeleted</c> for the AAS node and a pending deletion of the
    /// shell and its submodels in BaSyx, carried out once the router has applied the batch, so a wrong
    /// upload leaves nothing behind and a rejected batch leaves the link working.
    /// </summary>
    public async Task<RemoveResult> RemoveAsync(string elementId, string aasNodeId, string? actor, CancellationToken cancellationToken)
    {
        var useCaseId = useCase.RequireId();
        var edges = await projection.GetEdgesAsync(AasVocabulary.IsAbout, subjectId: aasNodeId, subjectClassification: AasVocabulary.AasResource, cancellationToken: cancellationToken);
        if (!edges.Any(e => e.ObjectId == elementId))
            throw new CheckInException(404, $"AAS {aasNodeId} is not linked to element {elementId}.");

        var node = await projection.GetNodeAsync(aasNodeId, cancellationToken);
        var aasId = node?.Properties.GetValueOrDefault(AasVocabulary.AasId);

        var events = LinkRemovalPlanner.Plan(useCaseId, elementId, edges);
        var nodeDeleted = events.Any(e => e is NodeDeleted);
        useCase.RequireAssigned(useCaseId);
        var batchId = await writer.SendChangesAsync(useCaseId, events, actor, cancellationToken);

        var now = clock.GetUtcNow();
        var deletion = nodeDeleted && aasId is not null && batchId is not null
            ? new PendingBasyxDeletion
            {
                UseCaseId = useCaseId,
                BatchId = batchId,
                AasNodeId = aasNodeId,
                AasId = aasId,
                Actor = actor,
                CreatedAt = now,
            }
            : null;
        var action = deletion is null ? BasyxActions.None : BasyxActions.Pending;

        await checkIns.AddRemovalAsync(new AasCheckIn
        {
            UseCaseId = useCaseId,
            ElementId = elementId,
            AasNodeId = aasNodeId,
            AasId = aasId ?? string.Empty,
            GlobalAssetId = node?.Properties.GetValueOrDefault(AasVocabulary.GlobalAssetId),
            IdShort = node?.Properties.GetValueOrDefault(AasVocabulary.IdShort),
            ContentHash = node?.Properties.GetValueOrDefault(AasVocabulary.ContentHash) ?? string.Empty,
            Status = "removed",
            BasyxAction = action,
            BatchId = batchId,
            EventCount = events.Count,
            Actor = actor,
            CreatedAt = now,
        }, deletion, cancellationToken);

        logger.LogInformation(
            "Removed AAS {AasNode} ({AasId}) from element {Element}: node deleted {NodeDeleted}, BaSyx {Action}, {Count} graph event(s).",
            aasNodeId, aasId, elementId, nodeDeleted, action, events.Count);

        return new RemoveResult("removed", aasNodeId, aasId, nodeDeleted, action, events.Count);
    }
}
