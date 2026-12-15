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
using Gaeco.Aasx.Domain.CheckIn;
using Gaeco.Aasx.Domain.Models;
using Gaeco.Graph.Contracts;

namespace Gaeco.Aasx.Api.Tests.Unit;

public class CheckInPlannerTests
{
    private const string Element = "a64aca2f-571a-4e13-b033-87265334de9f";
    private static readonly Guid UseCase = Guid.Parse("4b0c3b2e-1d6f-4e55-9a0e-3c1f2b7d8e90");
    private const string Endpoint = "http://aasx-basyx:8082/shells/x";

    private static AasxPackage Package(string hash = "h1") =>
        new("urn:aas:1", "Closer", "urn:asset:1", [], hash, "aasx/a.aas.xml", "xml", 1, true);

    private static Dictionary<string, string> Existing(string hash = "h1") => new()
    {
        [AasVocabulary.AasId] = "urn:aas:1",
        [AasVocabulary.GlobalAssetId] = "urn:asset:1",
        [AasVocabulary.IdShort] = "Closer",
        [AasVocabulary.AasEndpoint] = Endpoint,
        [AasVocabulary.ContentHash] = hash,
        [AasVocabulary.Name] = "Closer",
    };

    [Fact]
    public void FirstUpload_CreatesNodeAndRelation()
    {
        var input = new CheckInInput(Package(), Element, null, false, Endpoint);

        var plan = CheckInPlanner.Plan(input, shellExistsInBasyx: false);

        plan.Status.ShouldBe(CheckInStatus.Created);
        plan.Basyx.ShouldBe(BasyxAction.Upload);
        plan.NodeId.ShouldBe(AasVocabulary.NodeId("urn:aas:1"));
        var events = plan.Events(UseCase, Element);
        events.Select(GraphEventTypes.Of).ShouldBe([GraphEventTypes.NodeUpserted, GraphEventTypes.RelationUpserted]);
        var node = events[0].ShouldBeOfType<NodeUpserted>();
        node.UseCaseId.ShouldBe(UseCase);
        node.NodeId.ShouldBe(plan.NodeId);
        node.Classification.ShouldBe(AasVocabulary.AasResource);
        node.Values!.Keys.ShouldBe(AasVocabulary.AasProperties, ignoreOrder: true);
        node.Values[AasVocabulary.ContentHash].ShouldBe("h1");
        var relation = events[1].ShouldBeOfType<RelationUpserted>();
        relation.Subject.ShouldBe(plan.NodeId);
        relation.Predicate.ShouldBe(AasVocabulary.IsAbout);
        relation.Object.ShouldBe(Element);
    }

    [Fact]
    public void SameContentAndLink_IsUnchanged_WithoutBasyxOrEvents()
    {
        var input = new CheckInInput(Package(), Element, Existing(), true, Endpoint);

        CheckInPlanner.IsUnchanged(input).ShouldBeTrue();
        var plan = CheckInPlanner.Plan(input, shellExistsInBasyx: true);

        plan.Status.ShouldBe(CheckInStatus.Unchanged);
        plan.Basyx.ShouldBe(BasyxAction.None);
        plan.Events(UseCase, Element).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, BasyxAction.None)]
    [InlineData(false, BasyxAction.Upload)]
    public void PendingRemoval_IsNotUnchanged_AndSendsNodeAndLinkInFull(bool shellExists, BasyxAction basyx)
    {
        var input = new CheckInInput(Package(), Element, Existing(), true, Endpoint, DeletionPending: true);

        CheckInPlanner.IsUnchanged(input).ShouldBeFalse();
        var plan = CheckInPlanner.Plan(input, shellExists);

        plan.Status.ShouldBe(CheckInStatus.Restored);
        plan.Basyx.ShouldBe(basyx);
        var events = plan.Events(UseCase, Element);
        events.Select(GraphEventTypes.Of).ShouldBe([GraphEventTypes.NodeUpserted, GraphEventTypes.RelationUpserted]);
        // A withdrawn node takes back none of the old values, so every value goes again.
        events[0].ShouldBeOfType<NodeUpserted>().Values!.Keys.ShouldBe(
            CheckInPlanner.DesiredProperties(input).Where(p => !string.IsNullOrEmpty(p.Value)).Select(p => p.Key), ignoreOrder: true);
    }

    [Fact]
    public void SameContentOtherElement_OnlyLinks()
    {
        var other = Guid.NewGuid().ToString();
        var input = new CheckInInput(Package(), other, Existing(), false, Endpoint);

        var plan = CheckInPlanner.Plan(input, shellExistsInBasyx: true);

        plan.Status.ShouldBe(CheckInStatus.Linked);
        plan.Basyx.ShouldBe(BasyxAction.None);
        // The node is about many elements: a further element is only a further edge.
        plan.Events(UseCase, other).Select(GraphEventTypes.Of).ShouldBe([GraphEventTypes.RelationUpserted]);
    }

    [Fact]
    public void ChangedContent_ReplacesInBasyx_AndSendsOnlyTheChangedValues()
    {
        var input = new CheckInInput(Package("h2"), Element, Existing("h1"), true, Endpoint);

        CheckInPlanner.IsUnchanged(input).ShouldBeFalse();
        var plan = CheckInPlanner.Plan(input, shellExistsInBasyx: true);

        plan.Status.ShouldBe(CheckInStatus.Updated);
        plan.Basyx.ShouldBe(BasyxAction.Replace);
        var events = plan.Events(UseCase, Element);
        events.Count.ShouldBe(1);
        events[0].ShouldBeOfType<NodeUpserted>().Values.ShouldBe(
            new Dictionary<string, string?> { [AasVocabulary.ContentHash] = "h2" });
    }

    [Fact]
    public void ShellMissingInBasyx_IsUploadedAgain()
    {
        var input = new CheckInInput(Package(), Guid.NewGuid().ToString(), Existing(), false, Endpoint);

        CheckInPlanner.Plan(input, shellExistsInBasyx: false).Basyx.ShouldBe(BasyxAction.Upload);
    }

    [Fact]
    public void ShellInBasyxButUnknownInGraph_IsCreatedAndReplaced()
    {
        var plan = CheckInPlanner.Plan(new CheckInInput(Package(), Element, null, false, Endpoint), true);

        plan.Status.ShouldBe(CheckInStatus.Created);
        plan.Basyx.ShouldBe(BasyxAction.Replace);
    }

    [Fact]
    public void NodeIsNamedAfterTheProduct()
    {
        var package = Package() with { ProductDesignation = "LED-Einbaupanel LP 625" };

        CheckInPlanner.DesiredProperties(new CheckInInput(package, Element, null, false, Endpoint))[AasVocabulary.Name]
            .ShouldBe("LED-Einbaupanel LP 625");
        CheckInPlanner.DesiredProperties(new CheckInInput(Package(), Element, null, false, Endpoint))[AasVocabulary.Name]
            .ShouldBe("Closer");
    }

    [Fact]
    public void NodeWithoutName_IsUpdatedOnReupload()
    {
        var existing = Existing();
        existing.Remove(AasVocabulary.Name);

        var plan = CheckInPlanner.Plan(new CheckInInput(Package(), Element, existing, true, Endpoint), true);

        plan.Status.ShouldBe(CheckInStatus.Updated);
        plan.NodeChanges.Keys.ShouldBe([AasVocabulary.Name]);
        plan.Basyx.ShouldBe(BasyxAction.None);
    }

    [Fact]
    public void RemovedGlobalAssetId_IsSentAsNull()
    {
        var package = Package() with { GlobalAssetId = null };
        var changes = CheckInPlanner.Changes(new CheckInInput(package, Element, Existing(), true, Endpoint));

        changes.ShouldContainKey(AasVocabulary.GlobalAssetId);
        changes[AasVocabulary.GlobalAssetId].ShouldBeNull();
    }

    [Fact]
    public void LinkRemoval_DeletesRelation_AndOrphanedNodeOnly()
    {
        const string element = "e1", otherElement = "e2", orphan = "a1", shared = "a2";
        static GraphEdge Edge(string s, string o) => new(s, AasVocabulary.IsAbout, o);

        var events = LinkRemovalPlanner.Plan(UseCase, element, [Edge(orphan, element), Edge(shared, element), Edge(shared, otherElement)]);

        events.OfType<RelationDeleted>().Select(r => r.Subject).ShouldBe([orphan, shared], ignoreOrder: true);
        events.OfType<NodeDeleted>().Select(n => n.NodeId).ShouldBe([orphan]);
        events.Last().ShouldBeOfType<NodeDeleted>();
        events.ShouldAllBe(e => e.UseCaseId == UseCase);
    }

    [Fact]
    public void LinkRemoval_KeepsANodeLinkedElsewhere()
    {
        var events = LinkRemovalPlanner.Plan(UseCase, "e1",
            [new GraphEdge("a", AasVocabulary.IsAbout, "e1"), new GraphEdge("a", AasVocabulary.IsAbout, "e2")]);

        events.Select(GraphEventTypes.Of).ShouldBe([GraphEventTypes.RelationDeleted]);
    }

    [Fact]
    public void LinkRemoval_LastLink_DeletesTheNodeAfterTheRelation()
    {
        var events = LinkRemovalPlanner.Plan(UseCase, "e1", [new GraphEdge("a", AasVocabulary.IsAbout, "e1")]);

        events.Select(GraphEventTypes.Of).ShouldBe([GraphEventTypes.RelationDeleted, GraphEventTypes.NodeDeleted]);
    }

    [Fact]
    public void LinkRemoval_WithoutLinks_SendsNothing() =>
        LinkRemovalPlanner.Plan(UseCase, "e1", []).ShouldBeEmpty();
}
