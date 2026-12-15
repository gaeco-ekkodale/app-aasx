// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

namespace Gaeco.Aasx.Domain.Aas;

/// <summary>One relation as an ontology declares it: the domain classes, the predicate and the range classes.</summary>
public sealed record DeclaredRelation(IReadOnlyCollection<string> Subjects, string Predicate, IReadOnlyCollection<string> Objects);

/// <summary>
/// The classifications an AAS may be linked to: the range of every <c>mont:isAbout</c> whose domain
/// names <c>mont:AASResource</c> itself, with all subclasses of each range class. A domain that only
/// names a superclass (e.g. <c>mont:DigitalResource</c> in the thesis ontology) does not count, so
/// the thesis relations of <c>mont:isAbout</c> do not widen the targets.
/// </summary>
public sealed class AasTargetClasses(IEnumerable<string> classes)
{
    private readonly HashSet<string> _classes = new(classes, StringComparer.Ordinal);

    public static AasTargetClasses None { get; } = new([]);

    public IReadOnlySet<string> Classes => _classes;

    public bool Allows(string? classification) =>
        !string.IsNullOrEmpty(classification) && _classes.Contains(classification);

    /// <param name="relations">The declared relations of all ontologies.</param>
    /// <param name="subClassesOf">All direct and indirect subclasses of a class.</param>
    public static AasTargetClasses From(IEnumerable<DeclaredRelation> relations, Func<string, IEnumerable<string>> subClassesOf)
    {
        var ranges = relations
            .Where(r => r.Predicate == AasVocabulary.IsAbout && r.Subjects.Contains(AasVocabulary.AasResource))
            .SelectMany(r => r.Objects)
            .Where(o => !string.IsNullOrWhiteSpace(o) && o != AasVocabulary.AasResource)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return new AasTargetClasses(ranges.Concat(ranges.SelectMany(subClassesOf))
            .Where(c => c != AasVocabulary.AasResource));
    }
}

/// <summary>Where the allowed AAS targets come from (the ontology projection, cached per ontology version).</summary>
public interface IAasTargetCatalog
{
    Task<AasTargetClasses> GetAsync(CancellationToken cancellationToken = default);
}
