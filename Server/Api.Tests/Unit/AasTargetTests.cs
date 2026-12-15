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
using Gaeco.Aasx.Infrastructure.Ontology;
using Gaeco.Ontology.Projection;

namespace Gaeco.Aasx.Api.Tests.Unit;

public class AasTargetTests
{
    private const string Ifc = "https://identifier.buildingsmart.org/uri/buildingsmart/ifc/4.3/class/";
    private const string S223 = "http://data.ashrae.org/standard223#";
    private const string Mont = "https://gaeco.ekkodale.com/ontology/mont#";

    private static DeclaredRelation IsAbout(string[] objects, params string[] subjects) =>
        new(subjects.Length == 0 ? [AasVocabulary.AasResource] : subjects, AasVocabulary.IsAbout, objects);

    private static readonly Dictionary<string, string[]> SubClasses = new()
    {
        [Ifc + "IfcElement"] = [Ifc + "IfcDoor", Ifc + "IfcDoorDOOR", Ifc + "IfcWall"],
    };

    private static IEnumerable<string> Below(string uri) => SubClasses.GetValueOrDefault(uri) ?? [];

    [Fact]
    public void From_TakesTheRangeOfIsAboutFromTheAasResource_WithItsSubclasses()
    {
        var targets = AasTargetClasses.From(
        [
            IsAbout([Ifc + "IfcElement"]),
            IsAbout([S223 + "Damper"]),
            IsAbout([Ifc + "IfcSpace"], Mont + "BACtwinDataPoint"),
            new DeclaredRelation([AasVocabulary.AasResource], Mont + "other", [Ifc + "IfcWindow"]),
            IsAbout([AasVocabulary.AasResource, ""]),
        ], Below);

        targets.Classes.ShouldBe(
            [Ifc + "IfcElement", Ifc + "IfcDoor", Ifc + "IfcDoorDOOR", Ifc + "IfcWall", S223 + "Damper"], ignoreOrder: true);
        targets.Allows(Ifc + "IfcDoorDOOR").ShouldBeTrue();
        targets.Allows(Ifc + "IfcSpace").ShouldBeFalse();
        targets.Allows(null).ShouldBeFalse();
    }

    [Fact]
    public void From_IgnoresADomainThatOnlyNamesASuperclass()
    {
        // mont.ttl: mont:isAbout from mont:DigitalResource to the geometric place expressions.
        var targets = AasTargetClasses.From([IsAbout([Mont + "Viewpoint"], Mont + "DigitalResource")], Below);

        targets.Classes.ShouldBeEmpty();
    }

    [Fact]
    public void Cache_AnswersOnlyForTheSameOntologyVersion()
    {
        var cache = new AasTargetCache();
        var version = new OntologyProjectionVersion(2, new DateTimeOffset(2026, 11, 18, 8, 0, 0, TimeSpan.Zero));
        var targets = new AasTargetClasses([Ifc + "IfcDoor"]);

        cache.Get(version).ShouldBeNull();
        cache.Set(version, targets);

        cache.Get(version with { }).ShouldBeSameAs(targets);
        cache.Get(version with { OntologyCount = 3 }).ShouldBeNull();
        cache.Get(version with { UpdatedAt = version.UpdatedAt!.Value.AddSeconds(1) }).ShouldBeNull();
    }
}
