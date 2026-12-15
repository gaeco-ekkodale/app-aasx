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
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Gaeco.Aasx.Domain.Aas;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gaeco.Aasx.Infrastructure.Basyx;

public sealed class BasyxOptions
{
    public const string SectionName = "Basyx";

    /// <summary>Where this service reaches the BaSyx Go AAS Environment.</summary>
    public string BaseUrl { get; set; } = "http://aasx-basyx:8082";

    /// <summary>
    /// The base URL written into <c>mont:aasEndpoint</c> on the AAS node (what readers of the graph,
    /// e.g. the aas-mcp-server, use). Defaults to <see cref="BaseUrl"/>.
    /// </summary>
    public string? EndpointBaseUrl { get; set; }

    /// <summary>Multipart field name of <c>POST /upload</c> (BaSyx Go: "file", verified against 1.1.2).</summary>
    public string UploadFieldName { get; set; } = "file";

    public int TimeoutSeconds { get; set; } = 60;

    /// <summary>
    /// Browser address of the BaSyx Web UI (e.g. <c>http://localhost:3139</c>). Without it the
    /// service offers no "open in BaSyx" link.
    /// </summary>
    public string? UiUrl { get; set; }

    /// <summary>
    /// Browser address of the BaSyx AAS Environment, the same one the Web UI is configured with
    /// (e.g. <c>http://localhost:8082</c>).
    /// </summary>
    public string? ExternalUrl { get; set; }

    public string ShellEndpoint(string aasId) =>
        $"{(string.IsNullOrWhiteSpace(EndpointBaseUrl) ? BaseUrl : EndpointBaseUrl).TrimEnd('/')}/shells/{AasIdEncoding.Encode(aasId)}";

    /// <summary>
    /// Deep link that opens the shell in the BaSyx Web UI (<c>/aasviewer?aas={shell endpoint}</c>),
    /// or null when <see cref="UiUrl"/> or <see cref="ExternalUrl"/> is not configured.
    /// </summary>
    public string? ViewerUrl(string aasId)
    {
        if (string.IsNullOrWhiteSpace(UiUrl) || string.IsNullOrWhiteSpace(ExternalUrl))
            return null;

        var shell = $"{ExternalUrl.TrimEnd('/')}/shells/{AasIdEncoding.Encode(aasId)}";
        return $"{UiUrl.TrimEnd('/')}/aasviewer?aas={Uri.EscapeDataString(shell)}";
    }
}

public sealed class BasyxException(string message, HttpStatusCode? status = null, Exception? inner = null)
    : Exception(message, inner)
{
    public HttpStatusCode? Status { get; } = status;
}

/// <summary>An attachment streamed from BaSyx. Dispose to release the response.</summary>
public sealed class BasyxFile(HttpResponseMessage response, Stream content) : IAsyncDisposable
{
    public Stream Content { get; } = content;

    public string ContentType { get; } = response.Content.Headers.ContentType?.ToString() ?? "application/octet-stream";

    public string? FileName { get; } = response.Content.Headers.ContentDisposition?.FileNameStar
                                       ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"');

    public long? Length { get; } = response.Content.Headers.ContentLength;

    public async ValueTask DisposeAsync()
    {
        await Content.DisposeAsync();
        response.Dispose();
    }
}

public interface IBasyxClient
{
    /// <summary>The shell as JSON, or null when BaSyx does not know it (404).</summary>
    Task<JsonNode?> GetShellAsync(string aasId, CancellationToken cancellationToken = default);

    Task<JsonNode?> GetSubmodelAsync(string submodelId, CancellationToken cancellationToken = default);

    /// <summary><c>POST /upload</c> (multipart). BaSyx Go creates or overwrites the shells and submodels of the package.</summary>
    /// <param name="aasx">The package.</param>
    /// <param name="fileName">Original file name.</param>
    /// <param name="specFormat">"xml" or "json": the format of the AAS spec inside, which selects
    /// <c>application/aasx+xml</c> or <c>application/aasx+json</c> (BaSyx Go answers 415 to anything else).</param>
    Task UploadAsync(byte[] aasx, string fileName, string specFormat, CancellationToken cancellationToken = default);

    /// <summary><c>GET /submodels/{id}/submodel-elements/{idShortPath}/attachment</c>; null on 404.</summary>
    Task<BasyxFile?> GetAttachmentAsync(string submodelId, string idShortPath, CancellationToken cancellationToken = default);

    /// <summary><c>DELETE /shells/{id}</c>; false when BaSyx did not know it (404).</summary>
    Task<bool> DeleteShellAsync(string aasId, CancellationToken cancellationToken = default);

    /// <summary><c>DELETE /submodels/{id}</c>; false when BaSyx did not know it (404).</summary>
    Task<bool> DeleteSubmodelAsync(string submodelId, CancellationToken cancellationToken = default);

    Task<bool> IsReachableAsync(CancellationToken cancellationToken = default);
}

public sealed class BasyxClient(HttpClient http, IOptions<BasyxOptions> options, ILogger<BasyxClient> logger) : IBasyxClient
{
    private readonly BasyxOptions _options = options.Value;

    public Task<JsonNode?> GetShellAsync(string aasId, CancellationToken cancellationToken = default) =>
        GetJsonAsync($"shells/{AasIdEncoding.Encode(aasId)}", cancellationToken);

    public Task<JsonNode?> GetSubmodelAsync(string submodelId, CancellationToken cancellationToken = default) =>
        GetJsonAsync($"submodels/{AasIdEncoding.Encode(submodelId)}", cancellationToken);

    public async Task UploadAsync(byte[] aasx, string fileName, string specFormat, CancellationToken cancellationToken = default)
    {
        using var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(aasx);
        file.Headers.ContentType = new MediaTypeHeaderValue(
            string.Equals(specFormat, "json", StringComparison.OrdinalIgnoreCase) ? "application/aasx+json" : "application/aasx+xml");
        content.Add(file, _options.UploadFieldName, string.IsNullOrWhiteSpace(fileName) ? "upload.aasx" : fileName);

        using var response = await Send(() => http.PostAsync(Url("upload"), content, cancellationToken));
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new BasyxException($"BaSyx rejected the upload ({(int)response.StatusCode}): {Truncate(body)}", response.StatusCode);
        }

        logger.LogInformation("Uploaded {FileName} ({Size} bytes) to BaSyx.", fileName, aasx.Length);
    }

    public async Task<BasyxFile?> GetAttachmentAsync(string submodelId, string idShortPath, CancellationToken cancellationToken = default)
    {
        var url = Url($"submodels/{AasIdEncoding.Encode(submodelId)}/submodel-elements/{Uri.EscapeDataString(idShortPath)}/attachment");
        var response = await Send(() => http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken));

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            response.Dispose();
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            var status = response.StatusCode;
            response.Dispose();
            throw new BasyxException($"BaSyx answered {(int)status} for the attachment.", status);
        }

        return new BasyxFile(response, await response.Content.ReadAsStreamAsync(cancellationToken));
    }

    public Task<bool> DeleteShellAsync(string aasId, CancellationToken cancellationToken = default) =>
        DeleteAsync($"shells/{AasIdEncoding.Encode(aasId)}", cancellationToken);

    public Task<bool> DeleteSubmodelAsync(string submodelId, CancellationToken cancellationToken = default) =>
        DeleteAsync($"submodels/{AasIdEncoding.Encode(submodelId)}", cancellationToken);

    public async Task<bool> IsReachableAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await http.GetAsync(Url("description"), cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    private async Task<JsonNode?> GetJsonAsync(string path, CancellationToken cancellationToken)
    {
        using var response = await Send(() => http.GetAsync(Url(path), cancellationToken));
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        if (!response.IsSuccessStatusCode)
            throw new BasyxException($"BaSyx answered {(int)response.StatusCode} for {path}.", response.StatusCode);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonNode.ParseAsync(stream, cancellationToken: cancellationToken);
    }

    private async Task<bool> DeleteAsync(string path, CancellationToken cancellationToken)
    {
        using var response = await Send(() => http.DeleteAsync(Url(path), cancellationToken));
        if (response.StatusCode == HttpStatusCode.NotFound)
            return false;

        if (!response.IsSuccessStatusCode)
            throw new BasyxException($"BaSyx answered {(int)response.StatusCode} when deleting {path}.", response.StatusCode);

        return true;
    }

    private static async Task<HttpResponseMessage> Send(Func<Task<HttpResponseMessage>> call)
    {
        try
        {
            return await call();
        }
        catch (HttpRequestException ex)
        {
            throw new BasyxException($"BaSyx is not reachable: {ex.Message}", inner: ex);
        }
        catch (TaskCanceledException ex) when (!ex.CancellationToken.IsCancellationRequested)
        {
            throw new BasyxException("BaSyx did not answer in time.", inner: ex);
        }
    }

    private Uri Url(string path) => new($"{_options.BaseUrl.TrimEnd('/')}/{path}");

    private static string Truncate(string text) => text.Length > 500 ? text[..500] + "..." : text;
}
