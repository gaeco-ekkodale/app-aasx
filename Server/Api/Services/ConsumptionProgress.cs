// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using Gaeco.Aasx.Api.Hubs;
using Gaeco.Access.Projection;
using Gaeco.Graph.Projection;
using Gaeco.Ontology.Projection;
using Gaeco.UseCase.Projection;

namespace Gaeco.Aasx.Api.Services;

/// <summary>
/// The progress of the four projections as the hub sends it: per stream the messages still to read
/// (<c>pending</c>), the read position (<c>applied</c>) and whether it reads its topics again. The graph
/// stream covers every use case assigned to the app.
/// </summary>
public sealed class ConsumptionProgress(
    IUseCaseProjectionProgress useCases,
    IGraphProjectionProgress graph,
    IOntologyProjectionProgress ontologies,
    IAccessProjectionProgress access)
{
    /// <summary>Raised after any projection's progress changed.</summary>
    public event EventHandler? Changed
    {
        add
        {
            useCases.Changed += value;
            graph.Changed += value;
            ontologies.Changed += value;
            access.Changed += value;
        }
        remove
        {
            useCases.Changed -= value;
            graph.Changed -= value;
            ontologies.Changed -= value;
            access.Changed -= value;
        }
    }

    public IReadOnlyList<ConsumptionProgressDto> Snapshot()
    {
        var useCase = useCases.Current;
        var state = graph.Current;
        var ontology = ontologies.Current;
        var rights = access.Current;
        return
        [
            new("usecases", useCase.Pending, useCase.Topics.Values.Sum(t => t.Position), null, false, useCase.Rebuilding),
            new("graph", state.Pending, state.Topics.Values.Sum(t => t.Position), null, false, state.Rebuilding),
            new("ontology", ontology.Pending, ontology.Topics.Values.Sum(t => t.Position), null, false, ontology.Rebuilding),
            new("access", rights.Pending, rights.Topics.Values.Sum(t => t.Position), null, false, rights.Rebuilding),
        ];
    }
}
