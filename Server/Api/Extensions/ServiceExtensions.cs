// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using Gaeco.Aasx.Api.Options;
using Gaeco.Aasx.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Gaeco.Aasx.Api.Extensions;

public static class ServiceExtensions
{
    /// <summary>
    /// JWT bearer against Keycloak. Metadata and keys are fetched from <see cref="KeycloakOptions.ServerUrl"/>
    /// (reachable from the container), the issuer is checked against <see cref="KeycloakOptions.Authority"/>
    /// (what the browser-facing Keycloak writes into the token), and the token must name the app's
    /// client (<c>app-aasx</c>) in <c>aud</c>: the PluginHost exchanges the user's token for one of it.
    /// </summary>
    public static IServiceCollection AddKeycloakAuthentication(this IServiceCollection services, IHostEnvironment environment)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<KeycloakOptions>, IOptions<AppClientOptions>>((bearer, keycloak, client) =>
            {
                var options = keycloak.Value;
                bearer.RequireHttpsMetadata = environment.IsProduction() && options.RealmUrl.StartsWith("https", StringComparison.OrdinalIgnoreCase);
                bearer.IncludeErrorDetails = true;
                bearer.MetadataAddress = $"{options.RealmUrl}/.well-known/openid-configuration";
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateAudience = true,
                    ValidAudience = client.Value.ClientId,
                    ValidateIssuer = true,
                    ValidIssuers = [.. options.ValidIssuers()],
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    NameClaimType = "preferred_username",
                };
            });

        services.AddAuthorization();
        return services;
    }

    public static IServiceCollection AddPostgres(this IServiceCollection services) =>
        services.AddDbContext<AasxDbContext>((provider, builder) =>
            builder.UseNpgsql(provider.GetRequiredService<IOptions<PostgresOptions>>().Value.ConnectionString));
}
