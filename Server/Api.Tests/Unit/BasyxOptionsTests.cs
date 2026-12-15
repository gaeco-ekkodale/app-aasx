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
using Gaeco.Aasx.Infrastructure.Basyx;

namespace Gaeco.Aasx.Api.Tests.Unit;

public class BasyxOptionsTests
{
    [Fact]
    public void ViewerUrl_OpensTheShellInTheWebUi()
    {
        var options = new BasyxOptions { UiUrl = "http://localhost:3139/", ExternalUrl = "http://localhost:8082/" };

        options.ViewerUrl("https://example.com/aas/1").ShouldBe(
            "http://localhost:3139/aasviewer?aas=http%3A%2F%2Flocalhost%3A8082%2Fshells%2FaHR0cHM6Ly9leGFtcGxlLmNvbS9hYXMvMQ");
    }

    [Theory]
    [InlineData(null, "http://localhost:8082")]
    [InlineData("http://localhost:3139", null)]
    [InlineData(" ", "http://localhost:8082")]
    public void ViewerUrl_IsNullWithoutConfiguration(string? uiUrl, string? externalUrl)
    {
        new BasyxOptions { UiUrl = uiUrl, ExternalUrl = externalUrl }.ViewerUrl("urn:aas:1").ShouldBeNull();
    }

    [Theory]
    [InlineData("https://files.aasexample.com/path/cadmodel.step", true)]
    [InlineData("http://example.com/a.pdf", true)]
    [InlineData("/aasx/files/datasheet_en.pdf", false)]
    [InlineData("file:///aasx/files/a.pdf", false)]
    public void IsExternal_OnlyForHttpUrls(string path, bool external)
    {
        AasReadService.IsExternal(path).ShouldBe(external);
    }
}
