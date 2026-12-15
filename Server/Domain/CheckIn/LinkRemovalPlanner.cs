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
using Gaeco.Aasx.Domain.Models;
using Gaeco.Graph.Contracts;

namespace Gaeco.Aasx.Domain.CheckIn;

/// <summary>
/// What to send when a user removes an AAS from an element: <c>RelationDeleted</c> for the isAbout
/// edges to the element, then <c>NodeDeleted</c> for each AAS node left without any isAbout edge.
/// Both withdraw the app's own statement.
/// </summary>
public static class LinkRemovalPlanner
{
    /// <param name="useCaseId">The use case the AAS references are written in.</param>
    /// <param name="elementId">The element the AAS is removed from.</param>
    /// <param name="isAboutEdges">Every isAbout edge of the AAS nodes concerned (to this element and to others).</param>
    public static IReadOnlyList<InboxEvent> Plan(Guid useCaseId, string elementId, IReadOnlyCollection<GraphEdge> isAboutEdges)
    {
        var toElement = isAboutEdges
            .Where(e => e.ObjectId == elementId && e.PropertyUri == AasVocabulary.IsAbout)
            .Select(e => e.SubjectId)
            .Distinct()
            .ToList();

        var events = new List<InboxEvent>();
        events.AddRange(toElement.Select(aas => new RelationDeleted
        {
            UseCaseId = useCaseId,
            Subject = aas,
            Predicate = AasVocabulary.IsAbout,
            Object = elementId,
        }));

        foreach (var aas in toElement)
        {
            var remaining = isAboutEdges.Any(e => e.SubjectId == aas && e.ObjectId != elementId
                                                  && e.PropertyUri == AasVocabulary.IsAbout);
            if (!remaining)
                events.Add(new NodeDeleted { UseCaseId = useCaseId, NodeId = aas });
        }

        return events;
    }
}
