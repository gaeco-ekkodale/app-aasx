// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using Gaeco.Aasx.Domain.UseCases;

namespace Gaeco.Aasx.Api.Tests.Unit;

public class UseCaseResolutionTests
{
    private static readonly AssignedUseCase Aas = new(Guid.Parse("5d3a8f0e-6c2b-4b7e-9f1a-2e4c6d8b0a13"), "AAS");
    private static readonly AssignedUseCase Building = new(Guid.Parse("0b6e2c9a-3f71-4d58-8e2a-9c1b7f4d6e25"), "Building");

    [Fact]
    public void TheOnlyAssignedUseCase_IsUsedWithoutChoice()
    {
        var resolution = UseCaseResolution.Resolve(null, true, [Aas]);

        resolution.State.ShouldBe(UseCaseState.Ok);
        resolution.Id.ShouldBe(Aas.Id);
        resolution.Name.ShouldBe("AAS");
        resolution.Problem.ShouldBeNull();
    }

    [Fact]
    public void SeveralAssigned_TheRequestChoosesOne_OrIsAskedTo()
    {
        UseCaseResolution.Resolve(Building.Id.ToString().ToUpperInvariant(), true, [Aas, Building]).Id.ShouldBe(Building.Id);

        var open = UseCaseResolution.Resolve(" ", true, [Building, Aas]);
        open.State.ShouldBe(UseCaseState.Choose);
        open.Id.ShouldBeNull();
        open.Assigned.ShouldBe([Aas, Building]);
    }

    [Fact]
    public void AUseCaseNotAssigned_IsRefused()
    {
        var other = UseCaseResolution.Resolve(Building.Id.ToString(), true, [Aas]);
        other.State.ShouldBe(UseCaseState.NotAssigned);
        other.Id.ShouldBeNull();

        UseCaseResolution.Resolve("AAS", true, [Aas]).State.ShouldBe(UseCaseState.NotAssigned);
    }

    [Fact]
    public void NoneAssigned_IsMissingOnceListed()
    {
        UseCaseResolution.Resolve(null, false, []).State.ShouldBe(UseCaseState.Listing);
        UseCaseResolution.Resolve(null, true, []).Problem.ShouldBe("Der App ist kein Use Case zugewiesen.");
    }

    [Fact]
    public void RequireId_ThrowsWithoutAssignedUseCase()
    {
        var useCase = new Fixed(UseCaseResolution.Resolve(null, true, []));

        Should.Throw<UseCaseNotReadyException>(() => useCase.RequireId())
            .Message.ShouldBe("AASX kann hier nicht arbeiten: Der App ist kein Use Case zugewiesen.");
    }

    [Fact]
    public void RequireAssigned_ThrowsOnceTheUseCaseIsWithdrawn()
    {
        var useCase = new Fixed(UseCaseResolution.Resolve(Aas.Id.ToString(), true, [Aas]));
        var target = useCase.RequireId();
        useCase.RequireAssigned(target);

        useCase.Current = UseCaseResolution.Resolve(Aas.Id.ToString(), true, [Building]);
        Should.Throw<UseCaseNotReadyException>(() => useCase.RequireAssigned(target))
            .Resolution.State.ShouldBe(UseCaseState.NotAssigned);

        // Without a choice the only assigned use case is another one now.
        useCase.Current = UseCaseResolution.Resolve(null, true, [Building]);
        Should.Throw<UseCaseNotReadyException>(() => useCase.RequireAssigned(target))
            .Message.ShouldContain(Aas.Id.ToString());
    }

    private sealed class Fixed(UseCaseResolution current) : IAasUseCase
    {
        public UseCaseResolution Current { get; set; } = current;
    }
}
