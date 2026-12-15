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
using Gaeco.Aasx.Domain.Aasx;
using Gaeco.Graph.Contracts;

namespace Gaeco.Aasx.Domain.CheckIn;

public enum CheckInStatus
{
    /// <summary>The AAS node did not exist in the graph.</summary>
    Created,

    /// <summary>The AAS node existed with other content (or other link values).</summary>
    Updated,

    /// <summary>Same content, the link to this element was new.</summary>
    Linked,

    /// <summary>Same content and link already present: nothing was done.</summary>
    Unchanged,

    /// <summary>
    /// A removal of the AAS was pending: node and link are sent again in full, so the graph has them
    /// whether the router applied the removal or rejected it.
    /// </summary>
    Restored,
}

public enum BasyxAction
{
    None,

    /// <summary>The shell is not in BaSyx yet.</summary>
    Upload,

    /// <summary>The shell is in BaSyx with other (or unknown) content; the upload overwrites it.</summary>
    Replace,
}

/// <summary>What the check-in knows before deciding.</summary>
/// <param name="Package">The parsed upload.</param>
/// <param name="ElementId">The graph node id of the element to link to.</param>
/// <param name="ExistingNodeProperties">Current values of the AAS node in the projection; null if the node is unknown.</param>
/// <param name="LinkExists">Whether the isAbout edge AAS node -> element is in the projection.</param>
/// <param name="AasEndpoint">The endpoint URL of the shell to store on the node.</param>
/// <param name="DeletionPending">
/// A removal of the AAS node waits for the router (its BaSyx deletion is pending). The projection may
/// not show the removal yet, or the router rejected it; either way node and link are sent again.
/// </param>
public sealed record CheckInInput(
    AasxPackage Package,
    string ElementId,
    IReadOnlyDictionary<string, string>? ExistingNodeProperties,
    bool LinkExists,
    string AasEndpoint,
    bool DeletionPending = false);

public sealed record CheckInPlan(
    CheckInStatus Status,
    BasyxAction Basyx,
    string NodeId,
    IReadOnlyDictionary<string, string?> NodeChanges,
    bool UpsertNode,
    bool UpsertRelation)
{
    /// <summary>
    /// The inbox events of this plan in the use case: the node upsert (changed values only), then the
    /// relation. Empty when nothing changes.
    /// </summary>
    public IReadOnlyList<InboxEvent> Events(Guid useCaseId, string elementId)
    {
        var events = new List<InboxEvent>(2);
        if (UpsertNode)
            events.Add(new NodeUpserted
            {
                UseCaseId = useCaseId,
                NodeId = NodeId,
                Classification = AasVocabulary.AasResource,
                Values = new Dictionary<string, string?>(NodeChanges, StringComparer.Ordinal),
            });
        if (UpsertRelation)
            events.Add(new RelationUpserted
            {
                UseCaseId = useCaseId,
                Subject = NodeId,
                Predicate = AasVocabulary.IsAbout,
                Object = elementId,
            });
        return events;
    }
}

/// <summary>
/// The lifecycle table of docs/developer/01-architecture.md as a pure decision. Two steps, because BaSyx only has to be
/// asked when the answer is not already "unchanged":
/// <see cref="IsUnchanged"/> first, then <see cref="Plan"/> with the BaSyx lookup result.
/// </summary>
public static class CheckInPlanner
{
    /// <summary>The values the AAS node should carry after this check-in.</summary>
    public static Dictionary<string, string?> DesiredProperties(CheckInInput input)
    {
        var package = input.Package;
        var desired = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [AasVocabulary.AasId] = package.AasId,
            [AasVocabulary.GlobalAssetId] = package.GlobalAssetId,
            [AasVocabulary.IdShort] = package.IdShort,
            [AasVocabulary.AasEndpoint] = input.AasEndpoint,
            [AasVocabulary.ContentHash] = package.ContentHash,
            [AasVocabulary.Name] = package.DisplayName,
        };

        return desired;
    }

    /// <summary>
    /// Only the values that differ from the node in the graph. A value that disappeared is sent as
    /// null (the field is empty now); a value that is null and not in the graph is not mentioned at all.
    /// </summary>
    public static Dictionary<string, string?> Changes(CheckInInput input)
    {
        var desired = DesiredProperties(input);
        var existing = input.ExistingNodeProperties;
        var changes = new Dictionary<string, string?>(StringComparer.Ordinal);

        foreach (var (key, value) in desired)
        {
            var current = existing?.GetValueOrDefault(key);
            if (string.IsNullOrEmpty(value))
            {
                if (!string.IsNullOrEmpty(current))
                    changes[key] = null;
                continue;
            }

            if (!string.Equals(current, value, StringComparison.Ordinal))
                changes[key] = value;
        }

        return changes;
    }

    /// <summary>
    /// Same content hash, link present, nothing else to update and no removal pending: no BaSyx call,
    /// no events.
    /// </summary>
    public static bool IsUnchanged(CheckInInput input) =>
        !input.DeletionPending
        && input.ExistingNodeProperties is not null
        && input.LinkExists
        && SameContent(input)
        && Changes(input).Count == 0;

    public static bool SameContent(CheckInInput input) =>
        input.ExistingNodeProperties?.GetValueOrDefault(AasVocabulary.ContentHash) is { } hash
        && string.Equals(hash, input.Package.ContentHash, StringComparison.OrdinalIgnoreCase);

    /// <param name="input">The check-in.</param>
    /// <param name="shellExistsInBasyx">Result of <c>GET /shells/{id}</c>; ignored when unchanged.</param>
    public static CheckInPlan Plan(CheckInInput input, bool shellExistsInBasyx)
    {
        var nodeId = AasVocabulary.NodeId(input.Package.AasId);

        if (IsUnchanged(input))
            return new CheckInPlan(CheckInStatus.Unchanged, BasyxAction.None, nodeId,
                new Dictionary<string, string?>(), UpsertNode: false, UpsertRelation: false);

        var sameContent = SameContent(input);
        var basyx = shellExistsInBasyx
            ? sameContent ? BasyxAction.None : BasyxAction.Replace
            : BasyxAction.Upload;

        if (input.DeletionPending)
            return new CheckInPlan(CheckInStatus.Restored, basyx, nodeId,
                Changes(input with { ExistingNodeProperties = null }), UpsertNode: true, UpsertRelation: true);

        var changes = Changes(input);
        var nodeIsNew = input.ExistingNodeProperties is null;

        var status = nodeIsNew ? CheckInStatus.Created
            : !sameContent || changes.Count > 0 ? CheckInStatus.Updated
            : !input.LinkExists ? CheckInStatus.Linked
            : CheckInStatus.Unchanged;

        return new CheckInPlan(status, basyx, nodeId, changes,
            UpsertNode: nodeIsNew || changes.Count > 0,
            UpsertRelation: !input.LinkExists);
    }
}
