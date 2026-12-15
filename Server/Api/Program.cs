// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using Gaeco.Aasx.Api.Authorization;
using Gaeco.Aasx.Api.Extensions;
using Gaeco.Aasx.Api.Hubs;
using Gaeco.Aasx.Api.Messaging;
using Gaeco.Aasx.Api.Options;
using Gaeco.Aasx.Api.Services;
using Gaeco.Aasx.Domain.Aas;
using Gaeco.Aasx.Domain.Graph;
using Gaeco.Aasx.Domain.Repositories;
using Gaeco.Aasx.Domain.UseCases;
using Gaeco.Aasx.Infrastructure;
using Gaeco.Aasx.Infrastructure.Basyx;
using Gaeco.Aasx.Infrastructure.Ontology;
using Gaeco.Aasx.Infrastructure.Repositories;
using FastEndpoints;
using FastEndpoints.Swagger;
using Gaeco.Access.Projection;
using Gaeco.Graph.Projection;
using Gaeco.Ontology.Projection;
using Gaeco.UseCase.Projection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

builder.Host.UseSerilog((context, logger) => logger
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}"));

AddValidatedOptions<PostgresOptions>(PostgresOptions.SectionName);
AddValidatedOptions<KeycloakOptions>(KeycloakOptions.SectionName);
AddValidatedOptions<KafkaOptions>(KafkaOptions.SectionName);
AddValidatedOptions<CheckInOptions>(CheckInOptions.SectionName);
builder.Services.AddOptions<BasyxOptions>().Bind(configuration.GetSection(BasyxOptions.SectionName));

// The app's Keycloak client app-aasx: login at the broker and audience of the plugin tokens.
var client = AppClientOptions.From(configuration);
builder.Services.AddOptions<AppClientOptions>()
    .Configure(o => (o.ClientId, o.ClientSecret) = (client.ClientId, client.ClientSecret))
    .ValidateDataAnnotations()
    .ValidateOnStart();

var vocabulary = new GraphVocabulary();
configuration.GetSection(GraphVocabulary.SectionName).Bind(vocabulary);
builder.Services.AddSingleton(vocabulary);

var maxFileBytes = configuration.GetSection(CheckInOptions.SectionName).Get<CheckInOptions>()?.MaxFileBytes ?? new CheckInOptions().MaxFileBytes;
builder.WebHost.ConfigureKestrel(kestrel => kestrel.Limits.MaxRequestBodySize = maxFileBytes + 1024 * 1024);
builder.Services.Configure<FormOptions>(form => form.MultipartBodyLengthLimit = maxFileBytes + 1024 * 1024);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddPostgres();

// The projections of the use case, graph, ontology and access topics in the app's database. The
// packages read no configuration: broker, login and the consumer groups app-aasx.<purpose> are set here.
var kafka = configuration.GetSection(KafkaOptions.SectionName).Get<KafkaOptions>() ?? new KafkaOptions();
void Login(Confluent.Kafka.ClientConfig config) => kafka.ApplyLogin(config, client);

builder.Services.AddUseCaseProjection<AasxDbContext>(o =>
{
    o.ConsumerGroup = client.Purpose("usecase");
    o.BootstrapServers = kafka.Address;
    o.ConfigureKafka = Login;
});
builder.Services.AddGraphProjection<AasxDbContext>(o =>
{
    o.ConsumerGroup = client.Purpose("graph");
    o.BootstrapServers = kafka.Address;
    o.ConfigureKafka = Login;
});
builder.Services.AddOntologyProjection<AasxDbContext>(o =>
{
    o.ConsumerGroup = client.Purpose("ontology");
    o.BootstrapServers = kafka.Address;
    o.ConfigureKafka = Login;
});
builder.Services.AddAccessProjection<AasxDbContext>(o =>
{
    o.ConsumerGroup = client.Purpose("access");
    o.BootstrapServers = kafka.Address;
    o.ConfigureKafka = Login;
});

// The graph projection reads the use cases assigned to app-aasx; a request works in one of them.
builder.Services.AddSingleton<UseCaseNames>();
builder.Services.AddUseCaseProjectionHandler<UseCaseNamesHandler>();
builder.Services.AddScoped<IAasUseCase, AasUseCaseSelection>();
builder.Services.AddGraphProjectionHandler<BasyxDeletionHandler>();

// Writing: change batches into the inbox ekkodale.gaeco.graph.inbox.app-aasx.
builder.Services.AddSingleton<IGraphWriter, GraphWriter>();
builder.Services.AddHostedService<GraphWriterStart>();

builder.Services.AddScoped<IGraphReader, GraphReader>();
builder.Services.AddScoped<ICheckInRepository, CheckInRepository>();
builder.Services.AddSingleton<AasTargetCache>();
builder.Services.AddScoped<IAasTargetCatalog, AasTargetCatalog>();

// BaSyx gets the caller's own token (aud app-aasx), so it applies the user's app roles.
builder.Services.AddHttpContextAccessor();
var keycloak = configuration.GetSection(KeycloakOptions.SectionName).Get<KeycloakOptions>() ?? new KeycloakOptions();
builder.Services.AddHttpClient(nameof(ServiceAccountToken));
builder.Services.AddSingleton<IServiceAccountToken>(provider => new ServiceAccountToken(
    provider.GetRequiredService<IHttpClientFactory>(), $"{keycloak.RealmUrl}/protocol/openid-connect/token",
    client.ClientId ?? string.Empty, client.ClientSecret ?? string.Empty, TimeProvider.System));
builder.Services.AddTransient<BasyxTokenHandler>();
builder.Services.AddHttpClient<IBasyxClient, BasyxClient>((provider, http) =>
        http.Timeout = TimeSpan.FromSeconds(provider.GetRequiredService<IOptions<BasyxOptions>>().Value.TimeoutSeconds))
    .AddHttpMessageHandler<BasyxTokenHandler>();

builder.Services.AddScoped<UserRights>();
builder.Services.AddScoped<CheckInPermission>();
builder.Services.AddScoped<CheckInService>();
builder.Services.AddScoped<SetupService>();

// Progress of the projections for the client's snackbar (/hubs/progress, event ProgressChanged).
builder.Services.AddSignalR();
builder.Services.AddSingleton<ConsumptionProgress>();
builder.Services.AddHostedService<ProgressBroadcastWorker>();
builder.Services.AddScoped<BuildingReadService>();
builder.Services.AddScoped<AasReadService>();

builder.Services.AddFastEndpoints();
if (builder.Environment.IsDevelopment())
    builder.Services.SwaggerDocument(o =>
    {
        o.ShortSchemaNames = true;
        o.DocumentSettings = s => s.Title = "AASX Service";
    });

builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));
builder.Services.AddKeycloakAuthentication(builder.Environment);
builder.Services.AddAppRoles();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ProblemHandler>();
builder.Services.AddHealthChecks();

var app = builder.Build();

var forwarded = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedHost | ForwardedHeaders.XForwardedProto };
forwarded.KnownIPNetworks.Clear();
forwarded.KnownProxies.Clear();
app.UseForwardedHeaders(forwarded);

app.UseExceptionHandler();
app.UseSerilogRequestLogging();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

var requireAuthentication = app.Services.GetRequiredService<IOptions<KeycloakOptions>>().Value.RequireAuthentication;
app.UseFastEndpoints(c =>
{
    c.Endpoints.RoutePrefix = "api";
    c.Endpoints.ShortNames = true;
    c.Errors.UseProblemDetails();
    c.Endpoints.Configurator = ep =>
    {
        if (!requireAuthentication)
            ep.AllowAnonymous();
    };
});

if (app.Environment.IsDevelopment())
    app.UseSwaggerGen();

app.MapHealthChecks("/health").AllowAnonymous();

// Anonymous by design: it carries only counts and ids.
app.MapHub<ProgressHub>("/hubs/progress").AllowAnonymous();

// Migrate before the projections read and the first request is handled.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AasxDbContext>();
    if (app.Environment.IsEnvironment("Testing"))
        await db.Database.EnsureCreatedAsync();
    else
        await db.Database.MigrateAsync();
}

await app.RunAsync();

// Binds a configuration section and fails the start, not the first request, when it is invalid.
void AddValidatedOptions<TOptions>(string sectionName) where TOptions : class =>
    builder.Services.AddOptions<TOptions>()
        .Bind(configuration.GetSection(sectionName))
        .ValidateDataAnnotations()
        .ValidateOnStart();

public partial class Program;
