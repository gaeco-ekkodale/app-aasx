// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using System.Text.Json.Nodes;
using Gaeco.Aasx.Api.Options;
using Gaeco.Aasx.Domain.Aas;
using Gaeco.Aasx.Domain.Graph;
using Gaeco.Aasx.Domain.Repositories;
using Gaeco.Aasx.Domain.Submodels;
using Gaeco.Aasx.Domain.UseCases;
using Gaeco.Aasx.Infrastructure.Basyx;
using Microsoft.Extensions.Options;

namespace Gaeco.Aasx.Api.Services;

public sealed record DocumentFileView(string Name, string? Path, string? ContentType, bool IsPreview, string IdShortPath, string Url);

public sealed record DocumentView(string? Title, string? ClassName, string? Identifier, IReadOnlyList<DocumentFileView> Files);

public sealed record AasLinkView(
    string NodeId,
    string? AasId,
    string? GlobalAssetId,
    string? IdShort,
    string? AasEndpoint,
    string? ContentHash,
    string? BasyxViewerUrl,
    bool Available,
    string? Error,
    Nameplate? Nameplate,
    IReadOnlyList<DocumentView> Documents,
    IReadOnlyList<string> SubmodelIds)
{
    /// <summary>A removal of the AAS waits for the router; until it is applied the graph still shows the link.</summary>
    public bool RemovalPending { get; init; }
}

public sealed record ElementAasView(
    string ElementId,
    string? ElementName,
    string Classification,
    string? IfcGlobalId,
    IReadOnlyList<AasLinkView> Links);

/// <summary>Live AAS content (PBI 9796): the link from the graph, the submodels from BaSyx.</summary>
public class AasReadService(
    IGraphReader projection,
    IBasyxClient basyx,
    ICheckInRepository checkIns,
    IAasUseCase useCase,
    IOptions<CheckInOptions> options,
    IOptions<BasyxOptions> basyxOptions,
    ILogger<AasReadService> logger)
{
    public async Task<ElementAasView?> GetElementAasAsync(string elementId, string? language, CancellationToken cancellationToken)
    {
        var element = await projection.GetNodeAsync(elementId, cancellationToken);
        if (element is null)
            return null;

        var edges = await projection.GetEdgesAsync(AasVocabulary.IsAbout, objectId: elementId, subjectClassification: AasVocabulary.AasResource, cancellationToken: cancellationToken);
        var nodes = (await projection.GetNodesAsync(edges.Select(e => e.SubjectId), cancellationToken)).ToDictionary(n => n.Id);
        var languages = options.Value.LanguageList(language);

        var aasNodeIds = edges.Select(e => e.SubjectId).Distinct().ToList();
        var removalPending = await checkIns.PendingDeletionNodesAsync(useCase.RequireId(), aasNodeIds, cancellationToken);

        var links = new List<AasLinkView>();
        foreach (var aasNodeId in aasNodeIds)
        {
            var properties = nodes.GetValueOrDefault(aasNodeId)?.Properties ?? new Dictionary<string, string>(StringComparer.Ordinal);
            links.Add(await LoadLinkAsync(aasNodeId, properties, languages, cancellationToken) with
            {
                RemovalPending = removalPending.Contains(aasNodeId),
            });
        }

        return new ElementAasView(element.Id, element.Name, NodeValues.LocalName(element.ClassificationIdentifier),
            element.IfcGlobalId, links);
    }

    /// <summary>One AAS node with its live content; null when the node is unknown or not an AAS.</summary>
    public async Task<AasLinkView?> GetAasAsync(string aasNodeId, string? language, CancellationToken cancellationToken)
    {
        var node = await projection.GetNodeAsync(aasNodeId, cancellationToken);
        if (node is null || node.ClassificationIdentifier != AasVocabulary.AasResource)
            return null;

        return await LoadLinkAsync(aasNodeId, node.Properties, options.Value.LanguageList(language), cancellationToken);
    }

    private async Task<AasLinkView> LoadLinkAsync(string nodeId, IReadOnlyDictionary<string, string> properties,
        IReadOnlyList<string> languages, CancellationToken cancellationToken)
    {
        var aasId = properties.GetValueOrDefault(AasVocabulary.AasId);
        Nameplate? nameplate = null;
        var documents = new List<DocumentView>();
        var submodelIds = new List<string>();
        string? error = null;
        var available = false;

        if (aasId is null)
        {
            error = "The AAS node has no aasId yet (state event pending).";
        }
        else
        {
            try
            {
                var shell = await basyx.GetShellAsync(aasId, cancellationToken);
                if (shell is null)
                {
                    error = "The shell is not in BaSyx.";
                }
                else
                {
                    available = true;
                    submodelIds = SubmodelIds(shell);
                    foreach (var submodelId in submodelIds)
                    {
                        var submodel = await basyx.GetSubmodelAsync(submodelId, cancellationToken);
                        if (submodel is null)
                            continue;

                        if (nameplate is null && SubmodelReader.IsNameplate(submodel))
                            nameplate = SubmodelReader.ReadNameplate(submodel, languages);
                        else if (SubmodelReader.IsHandoverDocumentation(submodel))
                            documents.AddRange(SubmodelReader.ReadDocumentation(submodel, languages).Documents
                                .Select(d => ToView(nodeId, submodelId, d)));
                    }
                }
            }
            catch (BasyxException ex)
            {
                logger.LogWarning(ex, "Live AAS content of {AasId} not available.", aasId);
                error = ex.Message;
            }
        }

        return new AasLinkView(nodeId, aasId,
            properties.GetValueOrDefault(AasVocabulary.GlobalAssetId),
            properties.GetValueOrDefault(AasVocabulary.IdShort),
            properties.GetValueOrDefault(AasVocabulary.AasEndpoint),
            properties.GetValueOrDefault(AasVocabulary.ContentHash),
            aasId is null ? null : basyxOptions.Value.ViewerUrl(aasId),
            available, error, nameplate, documents, submodelIds);
    }

    private static DocumentView ToView(string nodeId, string submodelId, HandoverDocument document) =>
        new(document.Title, document.ClassName, document.Identifier,
            [.. document.Files.Where(f => !string.IsNullOrWhiteSpace(f.Path)).Select(f => new DocumentFileView(
                FileName(f.Path) ?? f.IdShortPath, f.Path, f.ContentType, f.IsPreview, f.IdShortPath,
                IsExternal(f.Path!) ? f.Path! : FileUrl(nodeId, submodelId, f.IdShortPath)))]);

    /// <summary>A File whose value is an http(s) URL lies outside the package; BaSyx holds no attachment for it.</summary>
    internal static bool IsExternal(string path) =>
        Uri.TryCreate(path, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>The proxy route of <c>GetAasFileEndpoint</c> (relative to the API base).</summary>
    public static string FileUrl(string nodeId, string submodelId, string idShortPath) =>
        $"/api/aas/{nodeId}/files/{AasIdEncoding.Encode(submodelId)}/{Uri.EscapeDataString(idShortPath)}";

    private static string? FileName(string? path) =>
        string.IsNullOrWhiteSpace(path) ? null : path[(path.LastIndexOfAny(['/', '\\']) + 1)..];

    internal static List<string> SubmodelIds(JsonNode shell) =>
        shell["submodels"]?.AsArray()
            .Select(r => r?["keys"]?.AsArray().LastOrDefault()?["value"]?.GetValue<string>())
            .Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!).ToList() ?? [];

    /// <summary>
    /// Streams a file of the AAS. <paramref name="path"/> is <c>{base64url(submodelId)}/{idShortPath}</c>;
    /// the submodel must belong to the shell of the AAS node.
    /// </summary>
    public async Task<(BasyxFile? File, string? Error)> GetFileAsync(string aasNodeId, string path, CancellationToken cancellationToken)
    {
        var slash = path.IndexOf('/');
        if (slash <= 0 || slash == path.Length - 1)
            return (null, "Path must be {base64url(submodelId)}/{idShortPath}.");

        if (!AasIdEncoding.TryDecode(path[..slash], out var submodelId))
            return (null, "The submodel id is not base64url.");
        var idShortPath = Uri.UnescapeDataString(path[(slash + 1)..]);

        var node = await projection.GetNodeAsync(aasNodeId, cancellationToken);
        var aasId = node?.Properties.GetValueOrDefault(AasVocabulary.AasId);
        if (aasId is null)
            return (null, null);

        var shell = await basyx.GetShellAsync(aasId, cancellationToken);
        if (shell is null || !SubmodelIds(shell).Contains(submodelId, StringComparer.Ordinal))
            return (null, null);

        return (await basyx.GetAttachmentAsync(submodelId, idShortPath, cancellationToken), null);
    }
}
