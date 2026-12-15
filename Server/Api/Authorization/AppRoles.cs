// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using System.Security.Claims;
using System.Text.Json;
using Gaeco.Aasx.Api.Options;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.Extensions.Options;

namespace Gaeco.Aasx.Api.Authorization;

/// <summary>
/// The client roles of <c>app-aasx</c> in <c>resource_access</c> of the plugin token: <c>user</c>
/// (every user who may open the plugin) and <c>admin</c> (declared by <c>app.client.role.admin</c>).
/// </summary>
public static class AppRoles
{
    public const string User = "user";
    public const string Admin = "admin";

    /// <summary>Reading: role <c>user</c> or <c>admin</c>.</summary>
    public const string ReadPolicy = "AasxRead";

    /// <summary>Checking in and removing AAS: role <c>admin</c>.</summary>
    public const string EditPolicy = "AasxEdit";

    private const string ResourceAccessClaim = "resource_access";

    public static IServiceCollection AddAppRoles(this IServiceCollection services)
    {
        services.AddSingleton<IAuthorizationHandler, AppRoleHandler>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, ForbiddenProblemHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy(ReadPolicy, policy => policy.RequireAuthenticatedUser().AddRequirements(new AppRoleRequirement(User, Admin)))
            .AddPolicy(EditPolicy, policy => policy.RequireAuthenticatedUser().AddRequirements(new AppRoleRequirement(Admin)));
        return services;
    }

    /// <summary>The roles of <paramref name="clientId"/> the user has.</summary>
    public static IReadOnlySet<string> Of(ClaimsPrincipal user, string clientId)
    {
        var roles = new HashSet<string>(StringComparer.Ordinal);
        foreach (var claim in user.FindAll(ResourceAccessClaim))
        {
            try
            {
                using var json = JsonDocument.Parse(claim.Value);
                if (json.RootElement.ValueKind == JsonValueKind.Object
                    && json.RootElement.TryGetProperty(clientId, out var client)
                    && client.ValueKind == JsonValueKind.Object
                    && client.TryGetProperty("roles", out var list)
                    && list.ValueKind == JsonValueKind.Array)
                {
                    foreach (var role in list.EnumerateArray())
                        if (role.ValueKind == JsonValueKind.String)
                            roles.Add(role.GetString()!);
                }
            }
            catch (JsonException)
            {
                // Not a JSON object: no roles from this claim.
            }
        }

        return roles;
    }
}

/// <summary>One of <see cref="Roles"/> of the app's client.</summary>
public sealed class AppRoleRequirement(params string[] roles) : IAuthorizationRequirement
{
    public IReadOnlyList<string> Roles { get; } = roles;
}

public sealed class AppRoleHandler(IOptions<AppClientOptions> client) : AuthorizationHandler<AppRoleRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AppRoleRequirement requirement)
    {
        var roles = AppRoles.Of(context.User, client.Value.ClientId ?? string.Empty);
        if (requirement.Roles.Any(roles.Contains))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

/// <summary>Answers a missing role with 403 and a German detail naming the role.</summary>
public sealed class ForbiddenProblemHandler(IProblemDetailsService problems, IOptions<AppClientOptions> client)
    : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult result)
    {
        if (!result.Forbidden || policy.Requirements.OfType<AppRoleRequirement>().FirstOrDefault() is not { } requirement)
        {
            await _default.HandleAsync(next, context, policy, result);
            return;
        }

        var roles = string.Join(" oder ", requirement.Roles.Select(r => $"„{r}“"));
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails =
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Forbidden",
                Detail = $"Dafür fehlt Ihnen die Rolle {roles} von {client.Value.ClientId}. Ein Administrator vergibt sie in Keycloak.",
            },
        });
    }
}
