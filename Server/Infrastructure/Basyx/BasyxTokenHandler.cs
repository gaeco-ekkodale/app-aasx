// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using Microsoft.AspNetCore.Http;

namespace Gaeco.Aasx.Infrastructure.Basyx;

/// <summary>
/// Passes the caller's bearer token on to BaSyx. Every BaSyx call of a request answers a user: the
/// token the PluginHost exchanged for <c>app-aasx</c>, whose app roles BaSyx checks (ABAC: <c>user</c>
/// reads, <c>admin</c> may write). A request without a token goes out anonymously. Outside a request
/// (the deletion after a removal batch is applied) the token of the app's service account is sent.
/// </summary>
public sealed class BasyxTokenHandler(IHttpContextAccessor http, IServiceAccountToken? serviceAccount = null) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var context = http.HttpContext;
        if (context is null)
        {
            if (serviceAccount is not null)
                request.Headers.Authorization = new("Bearer", await serviceAccount.GetAsync(cancellationToken));
        }
        else
        {
            var authorization = context.Request.Headers.Authorization.ToString();
            if (!string.IsNullOrEmpty(authorization)
                && System.Net.Http.Headers.AuthenticationHeaderValue.TryParse(authorization, out var header)
                && string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase))
                request.Headers.Authorization = header;
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
