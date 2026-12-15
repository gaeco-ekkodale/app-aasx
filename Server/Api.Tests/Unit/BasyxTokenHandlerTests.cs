// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using System.Net;
using Gaeco.Aasx.Infrastructure.Basyx;
using Microsoft.AspNetCore.Http;

namespace Gaeco.Aasx.Api.Tests.Unit;

public class BasyxTokenHandlerTests
{
    [Fact]
    public async Task Forwards_the_callers_bearer_token()
    {
        var basyx = await Send("Bearer user-token");

        basyx.Headers.Authorization?.ToString().ShouldBe("Bearer user-token");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Basic dXNlcjpwYXNz")]
    public async Task Sends_no_other_credentials(string? authorization)
    {
        var basyx = await Send(authorization);

        basyx.Headers.Authorization.ShouldBeNull();
    }

    [Fact]
    public async Task Sends_the_service_account_token_outside_a_request()
    {
        var basyx = await Send(authorization: null, inRequest: false);

        basyx.Headers.Authorization?.ToString().ShouldBe("Bearer service-token");
    }

    private static async Task<HttpRequestMessage> Send(string? authorization, bool inRequest = true)
    {
        var context = new DefaultHttpContext();
        if (authorization is not null)
            context.Request.Headers.Authorization = authorization;
        var recorder = new Recorder();
        var accessor = new HttpContextAccessor { HttpContext = inRequest ? context : null };
        var client = new HttpClient(new BasyxTokenHandler(accessor, new FixedToken()) { InnerHandler = recorder });

        await client.GetAsync("http://aasx-basyx:8082/shells");
        return recorder.Requests.Single();
    }

    private sealed class FixedToken : IServiceAccountToken
    {
        public Task<string> GetAsync(CancellationToken cancellationToken) => Task.FromResult("service-token");
    }

    private sealed class Recorder : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
