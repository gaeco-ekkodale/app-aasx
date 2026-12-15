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
using Gaeco.Aasx.Infrastructure.Repositories;
using Gaeco.Graph.Contracts;

namespace Gaeco.Aasx.Api.Tests.Unit;

public class GraphWriterTests
{
    private static readonly Guid UseCase = Guid.Parse("4b0c3b2e-1d6f-4e55-9a0e-3c1f2b7d8e90");

    [Fact]
    public void Batch_StampsEveryEvent_AndEndsWithAChangeBatchCompleted()
    {
        InboxEvent[] events =
        [
            new NodeUpserted { UseCaseId = Guid.Empty, NodeId = "a", Classification = AasVocabulary.AasResource },
            new RelationUpserted { UseCaseId = Guid.Empty, Subject = "a", Predicate = AasVocabulary.IsAbout, Object = "e" },
        ];

        var batch = GraphWriter.Batch(UseCase, "b1", events, "user-sub");

        batch.Select(GraphEventTypes.Of).ShouldBe(
            [GraphEventTypes.NodeUpserted, GraphEventTypes.RelationUpserted, GraphEventTypes.BatchCompleted]);
        batch.ShouldAllBe(e => e.UseCaseId == UseCase && e.BatchId == "b1" && e.Actor == "user-sub" && e.Source == null);
        batch[^1].ShouldBeOfType<BatchCompleted>().Mode.ShouldBe(BatchMode.Changes);
    }

    [Fact]
    public void Config_IsTransactionalAsTheAppClient_WithTheKafkaLogin()
    {
        var config = GraphWriter.ConfigFor(
            new KafkaOptions { Address = "gaeco-broker:29092", TokenEndpoint = "http://kc/realms/gaeco/protocol/openid-connect/token" },
            new AppClientOptions { ClientId = "app-aasx", ClientSecret = "s" });

        config.TransactionalId.ShouldBe("app-aasx.checkin");
        config.AllowAutoCreateTopics.ShouldBe(false);
        config.SaslOauthbearerClientId.ShouldBe("app-aasx");
        config.SaslOauthbearerScope.ShouldBe("kafka");
        new AppClientOptions { ClientId = "app-aasx" }.Module.ShouldBe("app-aasx");
        GraphTopics.Inbox("app-aasx").ShouldBe("ekkodale.gaeco.graph.inbox.app-aasx");
    }

    [Fact]
    public void StateValues_LeaveOutExplicitlyEmptyValues() =>
        GraphReader.Values("""{"https://x/Name":"Tür","https://x/GlobalId":null,"https://x/Note":""}""")
            .ShouldBe(new Dictionary<string, string> { ["https://x/Name"] = "Tür" });
}
