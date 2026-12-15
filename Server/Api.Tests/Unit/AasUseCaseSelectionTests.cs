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
using Gaeco.Aasx.Domain.UseCases;
using Gaeco.Graph.Contracts;
using Gaeco.Graph.Projection;
using Microsoft.AspNetCore.Http;

namespace Gaeco.Aasx.Api.Tests.Unit;

public class AasUseCaseSelectionTests
{
    private static readonly Guid Visible = Guid.Parse("5d3a8f0e-6c2b-4b7e-9f1a-2e4c6d8b0a13");
    private static readonly Guid Hidden = Guid.Parse("0b6e2c9a-3f71-4d58-8e2a-9c1b7f4d6e25");

    [Fact]
    public void AHiddenUseCase_IsNotListed_AndARequestForItIsRefused()
    {
        var progress = new Progress(Visible, Hidden);
        var names = new UseCaseNames();
        names.Apply(new Dictionary<Guid, string> { [Visible] = "AAS", [Hidden] = "Bau" });

        Selection(progress, names, Hidden).Current.State.ShouldBe(UseCaseState.Ok);

        // The topic of the hidden use case leaves the progress; its rows stay in the tables.
        progress.Current = Progress.Of(Visible);

        var requested = Selection(progress, names, Hidden).Current;
        requested.State.ShouldBe(UseCaseState.NotAssigned);
        requested.Id.ShouldBeNull();
        requested.Assigned.Select(u => u.Id).ShouldBe([Visible]);
        Selection(progress, names, null).Current.Id.ShouldBe(Visible);
    }

    private static AasUseCaseSelection Selection(Progress progress, UseCaseNames names, Guid? requested)
    {
        var context = new DefaultHttpContext();
        if (requested is { } id)
            context.Request.QueryString = new QueryString($"?{AasUseCaseSelection.QueryParameter}={id:D}");
        return new AasUseCaseSelection(new HttpContextAccessor { HttpContext = context }, progress, names);
    }

    private sealed class Progress(params Guid[] useCases) : IGraphProjectionProgress
    {
        public GraphProjectionProgress Current { get; set; } = Of(useCases);

        public event EventHandler? Changed { add { } remove { } }

        public static GraphProjectionProgress Of(params Guid[] useCases) => new()
        {
            Listed = true,
            Topics = useCases.ToDictionary(GraphTopics.Current, _ => new GraphTopicProgress { CaughtUp = true }),
        };
    }
}
