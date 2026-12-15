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

namespace Gaeco.Aasx.Domain.Submodels;

public sealed record Nameplate(
    string SubmodelId,
    string? Manufacturer,
    string? ProductDesignation,
    string? ProductFamily,
    string? ProductType,
    string? SerialNumber,
    string? YearOfConstruction,
    string? DateOfManufacture,
    string? ArticleNumber,
    string? OrderCode,
    string? ProductUri);

public sealed record DocumentFile(string IdShortPath, string? Path, string? ContentType, bool IsPreview);

public sealed record HandoverDocument(string? Title, string? ClassName, string? Identifier, IReadOnlyList<DocumentFile> Files);

public sealed record Documentation(string SubmodelId, IReadOnlyList<HandoverDocument> Documents);

/// <summary>
/// Simplifies the IDTA Digital Nameplate (02006, v2 and v3) and Handover Documentation (02004,
/// v1.2 "Document01.." and v2 "Documents[]") submodels from their AAS JSON form, as BaSyx returns
/// them, into what the UI shows.
/// </summary>
public static class SubmodelReader
{
    public static string? Id(JsonNode submodel) => submodel["id"]?.GetValue<string>();

    public static string? IdShort(JsonNode submodel) => submodel["idShort"]?.GetValue<string>();

    private static IEnumerable<string> SemanticIds(JsonNode submodel) =>
        submodel["semanticId"]?["keys"]?.AsArray()
            .Select(k => k?["value"]?.GetValue<string>())
            .Where(v => v is not null).Select(v => v!) ?? [];

    public static bool IsNameplate(JsonNode submodel) =>
        SemanticIds(submodel).Any(v => v.Contains("nameplate", StringComparison.OrdinalIgnoreCase))
        || (IdShort(submodel)?.Contains("Nameplate", StringComparison.OrdinalIgnoreCase) ?? false);

    public static bool IsHandoverDocumentation(JsonNode submodel) =>
        SemanticIds(submodel).Any(v => v.Contains("AHF578", StringComparison.OrdinalIgnoreCase)
                                       || v.Contains("HandoverDocumentation", StringComparison.OrdinalIgnoreCase))
        || (IdShort(submodel)?.Contains("Documentation", StringComparison.OrdinalIgnoreCase) ?? false);

    public static Nameplate ReadNameplate(JsonNode submodel, IReadOnlyList<string> languages)
    {
        var elements = Elements(submodel["submodelElements"]);

        string? Value(params string[] idShorts)
        {
            foreach (var idShort in idShorts)
            {
                var element = FindRecursive(elements, idShort);
                var value = element is null ? null : Text(element, languages);
                if (!string.IsNullOrWhiteSpace(value))
                    return value;
            }

            return null;
        }

        return new Nameplate(
            Id(submodel) ?? string.Empty,
            Value("ManufacturerName"),
            Value("ManufacturerProductDesignation"),
            Value("ManufacturerProductFamily"),
            Value("ManufacturerProductType"),
            Value("SerialNumber"),
            Value("YearOfConstruction"),
            Value("DateOfManufacture"),
            Value("ProductArticleNumberOfManufacturer"),
            Value("OrderCodeOfManufacturer"),
            Value("URIOfTheProduct"));
    }

    public static Documentation ReadDocumentation(JsonNode submodel, IReadOnlyList<string> languages)
    {
        var elements = Elements(submodel["submodelElements"]);
        var documents = new List<HandoverDocument>();

        // v2: one list "Documents" whose items are the documents.
        var list = elements.FirstOrDefault(e => string.Equals(e["idShort"]?.GetValue<string>(), "Documents", StringComparison.Ordinal));
        if (list is not null)
        {
            var items = Elements(list["value"]);
            for (var i = 0; i < items.Count; i++)
                documents.Add(ReadDocument(items[i], PathOf("Documents", items[i], i, inList: true), languages));
        }

        // v1.2: top-level collections "Document01", "Document02", ...
        foreach (var element in elements.Where(e => e != list))
        {
            var idShort = element["idShort"]?.GetValue<string>();
            if (idShort is not null && idShort.StartsWith("Document", StringComparison.Ordinal)
                && IsContainer(element) && idShort != "Documents")
                documents.Add(ReadDocument(element, idShort, languages));
        }

        return new Documentation(Id(submodel) ?? string.Empty, documents);
    }

    private static HandoverDocument ReadDocument(JsonNode document, string path, IReadOnlyList<string> languages)
    {
        var children = Elements(document["value"]);
        var title = FindRecursive(children, "Title") is { } t ? Text(t, languages) : null;
        var className = FindRecursive(children, "ClassName") is { } c ? Text(c, languages) : null;
        var identifier = FindRecursive(children, "DocumentIdentifier") is { } d ? Text(d, languages) : null;

        var files = new List<DocumentFile>();
        CollectFiles(children, path, files, preview: false, inList: false);

        return new HandoverDocument(title, className, identifier, files);
    }

    private static void CollectFiles(List<JsonNode> elements, string parentPath, List<DocumentFile> files, bool preview, bool inList)
    {
        for (var i = 0; i < elements.Count; i++)
        {
            var element = elements[i];
            var path = PathOf(parentPath, element, i, inList);
            var idShort = element["idShort"]?.GetValue<string>() ?? string.Empty;
            var isPreview = preview || idShort.StartsWith("Preview", StringComparison.OrdinalIgnoreCase);

            if (ModelType(element) == "File")
                files.Add(new DocumentFile(path, element["value"]?.GetValue<string>(), element["contentType"]?.GetValue<string>(), isPreview));
            else if (IsContainer(element))
                CollectFiles(Elements(element["value"]), path, files, isPreview, ModelType(element) == "SubmodelElementList");
        }
    }

    /// <summary>
    /// The idShortPath of an element: <c>parent.idShort</c>, or <c>parent[i]</c> for the items of a
    /// SubmodelElementList. List items are always addressed by index, even when a package gives them
    /// an idShort anyway (AASd-120 forbids it, the IDTA Handover Documentation example does it).
    /// </summary>
    private static string PathOf(string parentPath, JsonNode element, int index, bool inList)
    {
        var idShort = element["idShort"]?.GetValue<string>();
        if (inList || string.IsNullOrEmpty(idShort))
            return $"{parentPath}[{index}]";
        return string.IsNullOrEmpty(parentPath) ? idShort : $"{parentPath}.{idShort}";
    }

    private static JsonNode? FindRecursive(List<JsonNode> elements, string idShort)
    {
        foreach (var element in elements)
            if (string.Equals(element["idShort"]?.GetValue<string>(), idShort, StringComparison.Ordinal))
                return element;

        foreach (var element in elements.Where(IsContainer))
            if (FindRecursive(Elements(element["value"]), idShort) is { } found)
                return found;

        return null;
    }

    /// <summary>The value of a Property, or of a MultiLanguageProperty in the first preferred language.</summary>
    public static string? Text(JsonNode element, IReadOnlyList<string> languages)
    {
        var value = element["value"];
        if (value is null)
            return null;

        if (value is JsonValue)
            return value.ToString();

        if (value is JsonArray strings && ModelType(element) == "MultiLanguageProperty")
        {
            var texts = strings
                .Select(s => (Language: s?["language"]?.GetValue<string>() ?? string.Empty, Text: s?["text"]?.GetValue<string>()))
                .Where(s => !string.IsNullOrWhiteSpace(s.Text))
                .ToList();

            foreach (var language in languages)
            {
                var match = texts.FirstOrDefault(t => t.Language.StartsWith(language, StringComparison.OrdinalIgnoreCase));
                if (match.Text is not null)
                    return match.Text;
            }

            return texts.FirstOrDefault().Text;
        }

        return null;
    }

    private static string? ModelType(JsonNode element) => element["modelType"]?.GetValue<string>();

    private static bool IsContainer(JsonNode element) =>
        ModelType(element) is "SubmodelElementCollection" or "SubmodelElementList"
        && element["value"] is JsonArray;

    private static List<JsonNode> Elements(JsonNode? array) =>
        array is JsonArray items ? [.. items.Where(i => i is not null).Select(i => i!)] : [];
}
