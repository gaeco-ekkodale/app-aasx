// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using Gaeco.Aasx.Api.Services;
using Gaeco.Aasx.Domain.Aas;
using Gaeco.Aasx.Domain.Graph;
using Gaeco.Aasx.Domain.UseCases;
using Gaeco.Access.Contracts;
using Gaeco.Access.Projection;

namespace Gaeco.Aasx.Api.Tests.Unit;

public class SetupEvaluatorTests
{
    private const string Ifc = "https://identifier.buildingsmart.org/uri/buildingsmart/ifc/4.3/class/";
    private const string Name = "https://identifier.buildingsmart.org/uri/buildingsmart/ifc/4.3/prop/Name";
    private static readonly Guid UseCaseId = Guid.Parse("5d3a8f0e-6c2b-4b7e-9f1a-2e4c6d8b0a13");
    private static readonly IReadOnlyList<string> Tree = SetupEvaluator.TreeClasses(new GraphVocabulary());
    private static readonly AasTargetClasses Targets = new([Ifc + "IfcDoor", Ifc + "IfcWall"]);
    private static readonly UseCaseResolution Found = UseCaseResolution.Resolve(null, true, [new AssignedUseCase(UseCaseId, "AAS")]);

    private static IEnumerable<ClassificationPropertyRight> AasWrite() =>
        AasVocabulary.AasProperties.Select(p => new ClassificationPropertyRight(AasVocabulary.AasResource, p, AccessRights.Write));

    private static IEnumerable<ClassificationPropertyRight> ReadName(IEnumerable<string> classes) =>
        classes.Select(c => new ClassificationPropertyRight(c, Name, AccessRights.Read));

    [Fact]
    public void EverythingGranted_IsReady()
    {
        var status = SetupEvaluator.Evaluate(Found, true, Targets, [.. AasWrite(), .. ReadName(Tree), .. ReadName([Ifc + "IfcDoor"])],
            Tree, new HashSet<string> { "user", "admin" }, "app-aasx", []);

        status.Requirements.Select(r => (r.Key, r.Ok)).ShouldBe(
            [("use-case", true), ("model", true), ("aas-write", true), ("element-read", true)]);
        status.Requirements.Single(r => r.Key == "element-read").Detail.ShouldContain("1 von 2 Bauteilklassen lesbar");
        status.UseCase.State.ShouldBe("ok");
        status.User.CanCheckIn.ShouldBeTrue();
    }

    [Fact]
    public void MissingRights_AreNamed()
    {
        var status = SetupEvaluator.Evaluate(Found, true, Targets,
            [.. AasWrite().Where(r => r.PropertyIdentifier != AasVocabulary.ContentHash), .. ReadName(Tree.Skip(1))],
            Tree, new HashSet<string> { "user" }, "app-aasx", [AasVocabulary.AasId]);

        var write = status.Requirements.Single(r => r.Key == "aas-write");
        write.Ok.ShouldBeFalse();
        write.Detail.ShouldContain("contentHash");
        var read = status.Requirements.Single(r => r.Key == "element-read");
        read.Ok.ShouldBeFalse();
        read.Detail.ShouldContain("IfcProject");
        status.User.CanCheckIn.ShouldBeFalse();
        status.User.Missing.ShouldBe(["Rolle „admin“ von app-aasx", "Schreibrecht auf AAS Resource im Use Case „AAS“ (keine Ihrer Gruppen; fehlt: aasId)"]);
    }

    [Fact]
    public void SeveralAssigned_AskForAChoice_AndListThem()
    {
        var other = new AssignedUseCase(Guid.Parse("0b6e2c9a-3f71-4d58-8e2a-9c1b7f4d6e25"), "Bau");
        var status = SetupEvaluator.Evaluate(UseCaseResolution.Resolve(null, true, [new AssignedUseCase(UseCaseId, "AAS"), other]), true,
            Targets, null, Tree, new HashSet<string> { "admin" }, "app-aasx", null);

        status.UseCase.State.ShouldBe("choose");
        status.UseCases.Select(u => u.Name).ShouldBe(["AAS", "Bau"]);
        status.Requirements[0].Ok.ShouldBeFalse();
        status.User.CanCheckIn.ShouldBeFalse();
    }

    [Fact]
    public void WithoutUseCaseAndModel_SaysWhatToDoFirst()
    {
        var status = SetupEvaluator.Evaluate(UseCaseResolution.Resolve(null, true, []), false,
            AasTargetClasses.None, null, Tree, new HashSet<string> { "admin" }, "app-aasx", null);

        status.UseCase.State.ShouldBe("missing");
        status.Requirements.ShouldAllBe(r => !r.Ok);
        status.Requirements[0].Detail.ShouldContain("kein Use Case zugewiesen");
        status.Requirements[1].Detail.ShouldContain("mont-aas");
        status.User.Missing.ShouldBe(["Ein zugewiesener Use Case"]);
    }
}
