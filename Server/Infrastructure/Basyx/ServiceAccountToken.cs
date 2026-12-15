// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Gaeco.Aasx.Infrastructure.Basyx;

/// <summary>A token of the app's own service account, for BaSyx calls that answer no user request.</summary>
public interface IServiceAccountToken
{
    Task<string> GetAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Client credentials of <c>app-aasx</c> at the realm's token endpoint, cached until shortly before
/// they expire. BaSyx accepts the token when the service account holds the client role <c>admin</c>
/// (<c>tools/setup_keycloak.py</c>). A failed request throws <see cref="HttpRequestException"/>.
/// </summary>
public sealed class ServiceAccountToken(
    IHttpClientFactory httpFactory,
    string tokenEndpoint,
    string clientId,
    string clientSecret,
    TimeProvider clock) : IServiceAccountToken
{
    private static readonly TimeSpan Margin = TimeSpan.FromSeconds(30);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private string? _token;
    private DateTimeOffset _expires;

    public async Task<string> GetAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_token is not null && clock.GetUtcNow() < _expires)
                return _token;

            using var http = httpFactory.CreateClient(nameof(ServiceAccountToken));
            using var response = await http.PostAsync(tokenEndpoint, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = clientId,
                ["client_secret"] = clientSecret,
            }), cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"The token endpoint answered {(int)response.StatusCode} for {clientId}.", null, response.StatusCode);

            var answer = await response.Content.ReadFromJsonAsync<TokenAnswer>(cancellationToken)
                         ?? throw new HttpRequestException($"The token endpoint sent no token for {clientId}.");
            _token = answer.AccessToken;
            _expires = clock.GetUtcNow() + TimeSpan.FromSeconds(answer.ExpiresIn) - Margin;
            return _token;
        }
        finally
        {
            _gate.Release();
        }
    }

    private sealed record TokenAnswer(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
