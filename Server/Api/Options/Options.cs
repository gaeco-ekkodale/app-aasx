// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using System.ComponentModel.DataAnnotations;
using Confluent.Kafka;

namespace Gaeco.Aasx.Api.Options;

/// <summary>
/// The Keycloak client of the app (<c>app-aasx</c>): the identity of the server at the broker and the
/// audience of the plugin tokens it accepts. Set by the compose file (the secret is a package
/// variable); locally from appsettings.Development.json or <c>.env</c>.
/// </summary>
public class AppClientOptions
{
    public const string ClientIdVariable = "KEYCLOAK_CLIENT_ID";
    public const string ClientSecretVariable = "KEYCLOAK_CLIENT_SECRET";

    [Required(ErrorMessage = ClientIdVariable + " is missing: the app's Keycloak client, set by the compose file.")]
    public string? ClientId { get; set; }

    [Required(ErrorMessage = ClientSecretVariable + " is missing: the secret of the app's Keycloak client, set by the compose file.")]
    public string? ClientSecret { get; set; }

    public static AppClientOptions From(IConfiguration configuration) => new()
    {
        ClientId = configuration[ClientIdVariable],
        ClientSecret = configuration[ClientSecretVariable],
    };

    /// <summary>The module in the topics and message keys: the full client id, e.g. <c>app-aasx</c>.</summary>
    public string Module => ClientId ?? string.Empty;

    /// <summary>A consumer group or transactional id of the app: the client id, a dot and the purpose.</summary>
    public string Purpose(string purpose) => $"{ClientId}.{purpose}";
}

/// <summary>
/// The broker address and the token endpoint of the login. Consumer groups, transactional ids and
/// topics are fixed in code.
/// </summary>
public class KafkaOptions
{
    public const string SectionName = "Kafka";

    /// <summary>Bootstrap servers (<c>gaeco-broker:29092</c> in Docker, <c>localhost:9092</c> from the host).</summary>
    [Required]
    public string Address { get; set; } = string.Empty;

    /// <summary>The Keycloak token endpoint: <c>&lt;keycloak&gt;/realms/&lt;realm&gt;/protocol/openid-connect/token</c>.</summary>
    [Required]
    public string TokenEndpoint { get; set; } = string.Empty;

    /// <summary>
    /// Adds the login: SASL/OAUTHBEARER with a token of the client's service account and the scope
    /// <c>kafka</c>. Without a client nothing is added (a test broker without login).
    /// </summary>
    public void ApplyLogin(ClientConfig config, AppClientOptions client)
    {
        if (string.IsNullOrEmpty(client.ClientId))
            return;

        config.SecurityProtocol = SecurityProtocol.SaslPlaintext;
        config.SaslMechanism = SaslMechanism.OAuthBearer;
        config.SaslOauthbearerMethod = SaslOauthbearerMethod.Oidc;
        config.SaslOauthbearerTokenEndpointUrl = TokenEndpoint;
        config.SaslOauthbearerClientId = client.ClientId;
        config.SaslOauthbearerClientSecret = client.ClientSecret;
        config.SaslOauthbearerScope = "kafka";
    }
}

/// <summary>
/// Keycloak. Issuer and metadata URL are kept apart: inside Docker the metadata and keys come from
/// <c>http://keycloak-server:8080/realms/gaeco</c> while tokens carry the browser-facing issuer.
/// </summary>
public class KeycloakOptions
{
    public const string SectionName = "Keycloak";

    /// <summary>Base URL used to fetch metadata and signing keys, e.g. <c>http://keycloak-server:8080</c>.</summary>
    [Required]
    public string ServerUrl { get; set; } = string.Empty;

    [Required]
    public string Realm { get; set; } = "gaeco";

    /// <summary>The expected token issuer. Empty: <see cref="RealmUrl"/>.</summary>
    public string? Authority { get; set; }

    /// <summary>Additional accepted issuers (comma separated).</summary>
    public string? AdditionalIssuers { get; set; }

    /// <summary>False only for tests and local experiments: every endpoint becomes anonymous.</summary>
    public bool RequireAuthentication { get; set; } = true;

    public string RealmUrl => $"{ServerUrl.TrimEnd('/')}/realms/{Realm}";

    public IEnumerable<string> ValidIssuers()
    {
        if (!string.IsNullOrWhiteSpace(Authority))
            yield return Authority.TrimEnd('/');
        yield return RealmUrl;
        foreach (var issuer in (AdditionalIssuers ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            yield return issuer.TrimEnd('/');
    }
}

public class PostgresOptions
{
    public const string SectionName = "Database";

    public string Host { get; set; } = "localhost";

    [Range(1, 65535)]
    public int Port { get; set; } = 5432;

    [Required]
    public string Name { get; set; } = "aasx";

    [Required]
    public string User { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;

    public string ConnectionString =>
        $"Host={Host};Port={Port};Database={Name};Username={User};Password={Password}";
}

public class CheckInOptions
{
    public const string SectionName = "CheckIn";

    /// <summary>Largest accepted .aasx.</summary>
    [Range(1024, long.MaxValue)]
    public long MaxFileBytes { get; set; } = 200L * 1024 * 1024;

    /// <summary>Preferred languages for multi-language values in the read endpoints.</summary>
    public string Languages { get; set; } = "de,en";

    public IReadOnlyList<string> LanguageList(string? preferred = null) =>
        [.. (preferred is null ? [] : new[] { preferred })
            .Concat(Languages.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)];
}
