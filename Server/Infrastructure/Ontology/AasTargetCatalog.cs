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
using Gaeco.Ontology.Projection;
using Microsoft.Extensions.Logging;

namespace Gaeco.Aasx.Infrastructure.Ontology;

/// <summary>
/// The allowed AAS targets from the ontology projection. Kept in memory until the projection holds
/// another version of the ontologies (count or last change), which is one small query per call.
/// </summary>
public sealed class AasTargetCatalog(IOntologyCatalog catalog, AasTargetCache cache, ILogger<AasTargetCatalog> logger) : IAasTargetCatalog
{
    public async Task<AasTargetClasses> GetAsync(CancellationToken cancellationToken = default)
    {
        var version = await catalog.GetVersionAsync(cancellationToken);
        if (cache.Get(version) is { } cached)
            return cached;

        var relations = await catalog.GetRelationsOfClassesAsync([AasVocabulary.AasResource], cancellationToken);
        var hierarchy = await catalog.GetClassHierarchyAsync(cancellationToken);
        var targets = AasTargetClasses.From(
            relations.Select(r => new DeclaredRelation(r.Subjects, r.PropertyUri, r.Objects)),
            hierarchy.GetSubClasses);

        if (targets.Classes.Count == 0)
            logger.LogWarning("The ontologies declare no {IsAbout} from {AasResource}; no element accepts an AAS.",
                AasVocabulary.IsAbout, AasVocabulary.AasResource);
        else
            logger.LogInformation("{Count} classifications accept an AAS (range of {IsAbout} with its subclasses).",
                targets.Classes.Count, AasVocabulary.IsAbout);

        cache.Set(version, targets);
        return targets;
    }
}

/// <summary>The last computed targets and the ontology version they belong to (singleton).</summary>
public sealed class AasTargetCache
{
    private (OntologyProjectionVersion Version, AasTargetClasses Targets)? _entry;

    public AasTargetClasses? Get(OntologyProjectionVersion version) =>
        _entry is { } entry && entry.Version == version ? entry.Targets : null;

    public void Set(OntologyProjectionVersion version, AasTargetClasses targets) => _entry = (version, targets);
}
