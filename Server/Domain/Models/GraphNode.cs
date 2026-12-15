// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using Gaeco.Aasx.Domain.Graph;

namespace Gaeco.Aasx.Domain.Models;

/// <summary>An active node of the use case graph, as the state topic of the use case holds it.</summary>
public sealed class GraphNode
{
    public GraphNode(string id, string classificationIdentifier, IReadOnlyDictionary<string, string> properties)
    {
        Id = id;
        ClassificationIdentifier = classificationIdentifier;
        Properties = properties;
        Name = NodeValues.Name(properties);
        IfcGlobalId = NodeValues.IfcGlobalId(properties);
    }

    public string Id { get; }

    /// <summary>The guideline class identifier, e.g. <c>.../ifc/4.3/class/IfcDoor</c>.</summary>
    public string ClassificationIdentifier { get; }

    /// <summary>The values the use case may read, keyed by the guideline property identifier; empty values left out.</summary>
    public IReadOnlyDictionary<string, string> Properties { get; }

    /// <summary>Derived from the property whose identifier ends in <c>/Name</c>.</summary>
    public string? Name { get; }

    /// <summary>Derived from the property whose identifier ends in <c>/GlobalId</c>.</summary>
    public string? IfcGlobalId { get; }
}

/// <summary>A relation of the use case graph whose two ends are active: subject -propertyUri-> object.</summary>
public sealed record GraphEdge(string SubjectId, string PropertyUri, string ObjectId);
