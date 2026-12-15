// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;
using Gaeco.Aasx.Domain.Submodels;
using AasCore3 = AasCore.Aas3_0;

namespace Gaeco.Aasx.Domain.Aasx;

/// <summary>What the check-in needs to know about an uploaded .aasx.</summary>
/// <param name="ProductDesignation">From the Digital Nameplate in the package, when it has one.</param>
public sealed record AasxPackage(
    string AasId,
    string? IdShort,
    string? GlobalAssetId,
    IReadOnlyList<string> SubmodelIds,
    string ContentHash,
    string SpecPart,
    string Format,
    int ShellCount,
    bool StrictlyValid,
    string? ProductDesignation = null)
{
    /// <summary>What the AAS node is called in the graph: the product, else the shell.</summary>
    public string DisplayName => ProductDesignation ?? IdShort ?? AasId;
}

/// <summary>The file is not a readable AASX package.</summary>
public sealed class AasxFormatException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Reads an AASX package (OPC/zip): finds the AAS spec part through the package relationships
/// (<c>_rels/.rels</c> -> aasx-origin -> aas-spec), deserializes it with AasCore.Aas3_0 (XML or
/// JSON) and returns the first shell. A spec that the strict AasCore deserializer rejects is read
/// leniently (element names only) so slightly non-conformant manufacturer files still check in.
/// </summary>
public static class AasxPackageReader
{
    private const string OriginRelationship = "aasx-origin";
    private const string SpecRelationship = "aas-spec";

    /// <summary>SHA-256 over the raw file bytes, lowercase hex.</summary>
    public static string ContentHash(ReadOnlySpan<byte> bytes) =>
        Convert.ToHexStringLower(SHA256.HashData(bytes));

    public static AasxPackage Read(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        var hash = ContentHash(bytes);

        ZipArchive zip;
        try
        {
            zip = new ZipArchive(new MemoryStream(bytes, writable: false), ZipArchiveMode.Read);
        }
        catch (InvalidDataException ex)
        {
            throw new AasxFormatException("The file is not a zip/OPC package.", ex);
        }

        using (zip)
        {
            var specParts = FindSpecParts(zip);
            if (specParts.Count == 0)
                throw new AasxFormatException("The package contains no AAS spec part (aasx-origin/aas-spec).");

            var errors = new List<string>();
            foreach (var part in specParts)
            {
                var entry = zip.GetEntry(part);
                if (entry is null)
                    continue;

                try
                {
                    var shell = ReadSpec(entry);
                    if (shell is null)
                        continue;
                    return new AasxPackage(shell.AasId, shell.IdShort, shell.GlobalAssetId, shell.SubmodelIds, hash,
                        part, shell.Format, shell.ShellCount, shell.Strict, shell.ProductDesignation);
                }
                catch (Exception ex) when (ex is XmlException or System.Text.Json.JsonException or InvalidOperationException)
                {
                    errors.Add($"{part}: {ex.Message}");
                }
            }

            throw new AasxFormatException(errors.Count > 0
                ? "No asset administration shell could be read: " + string.Join("; ", errors)
                : "The package contains no asset administration shell.");
        }
    }

    /// <summary>The spec parts named by the package relationships, else every plausible AAS part.</summary>
    public static List<string> FindSpecParts(ZipArchive zip)
    {
        var parts = new List<string>();

        var origins = Relationships(zip, "_rels/.rels", OriginRelationship);
        foreach (var origin in origins)
        {
            var directory = origin.Contains('/') ? origin[..origin.LastIndexOf('/')] : string.Empty;
            var file = origin[(origin.LastIndexOf('/') + 1)..];
            var relsPath = (directory.Length > 0 ? directory + "/" : string.Empty) + "_rels/" + file + ".rels";
            parts.AddRange(Relationships(zip, relsPath, SpecRelationship));
        }

        if (parts.Count == 0)
        {
            parts.AddRange(zip.Entries
                .Select(e => e.FullName)
                .Where(n => !n.Contains("_rels/", StringComparison.Ordinal)
                            && !n.Equals("[Content_Types].xml", StringComparison.OrdinalIgnoreCase)
                            && (n.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
                                || n.EndsWith(".json", StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(n => n.Contains(".aas.", StringComparison.OrdinalIgnoreCase)));
        }

        return [.. parts.Distinct(StringComparer.Ordinal)];
    }

    private static IEnumerable<string> Relationships(ZipArchive zip, string relsPath, string typeSuffix)
    {
        var entry = zip.GetEntry(relsPath);
        if (entry is null)
            yield break;

        XDocument document;
        using (var stream = entry.Open())
            document = XDocument.Load(stream);

        foreach (var relationship in document.Descendants().Where(e => e.Name.LocalName == "Relationship"))
        {
            var type = (string?)relationship.Attribute("Type") ?? string.Empty;
            var target = (string?)relationship.Attribute("Target");
            if (target is null || !type.EndsWith(typeSuffix, StringComparison.OrdinalIgnoreCase))
                continue;

            // Targets are absolute part names ("/aasx/data.xml") or relative to the rels' source part.
            if (target.StartsWith('/'))
            {
                yield return Uri.UnescapeDataString(target.TrimStart('/'));
            }
            else
            {
                var sourceDirectory = relsPath.Contains("_rels/") ? relsPath[..relsPath.IndexOf("_rels/", StringComparison.Ordinal)] : string.Empty;
                yield return Uri.UnescapeDataString(sourceDirectory + target);
            }
        }
    }

    private sealed record ShellInfo(string AasId, string? IdShort, string? GlobalAssetId, IReadOnlyList<string> SubmodelIds,
        string Format, int ShellCount, bool Strict, string? ProductDesignation = null);

    private static readonly string[] NameLanguages = ["de", "en"];

    /// <summary>Product designation from the nameplate among <paramref name="submodels"/> (AAS JSON) of the shell.</summary>
    private static string? ProductDesignation(IEnumerable<JsonNode?> submodels, IReadOnlyList<string> submodelIds)
    {
        var nameplate = submodels.OfType<JsonNode>()
            .Where(s => SubmodelReader.Id(s) is { } id && submodelIds.Contains(id))
            .FirstOrDefault(SubmodelReader.IsNameplate);
        var designation = nameplate is null ? null : SubmodelReader.ReadNameplate(nameplate, NameLanguages).ProductDesignation;
        return string.IsNullOrWhiteSpace(designation) ? null : designation.Trim();
    }

    private static ShellInfo? ReadSpec(ZipArchiveEntry entry)
    {
        byte[] content;
        using (var stream = entry.Open())
        using (var buffer = new MemoryStream())
        {
            stream.CopyTo(buffer);
            content = buffer.ToArray();
        }

        var isJson = entry.FullName.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
        return isJson ? ReadJson(content) : ReadXml(content);
    }

    private static ShellInfo? ReadXml(byte[] content)
    {
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(content), new XmlReaderSettings { IgnoreWhitespace = true });
            reader.MoveToContent();
            var environment = AasCore3.Xmlization.Deserialize.EnvironmentFrom(reader);
            return FromEnvironment(environment, "xml");
        }
        catch (AasCore3.Xmlization.Exception)
        {
            return LenientXml(content);
        }
    }

    private static ShellInfo? ReadJson(byte[] content)
    {
        var node = JsonNode.Parse(content) ?? throw new InvalidOperationException("Empty JSON spec.");
        try
        {
            var environment = AasCore3.Jsonization.Deserialize.EnvironmentFrom(node);
            return FromEnvironment(environment, "json");
        }
        catch (AasCore3.Jsonization.Exception)
        {
            return LenientJson(node);
        }
    }

    private static ShellInfo? FromEnvironment(AasCore3.IEnvironment environment, string format)
    {
        var shells = environment.AssetAdministrationShells ?? [];
        var shell = shells.FirstOrDefault();
        if (shell is null)
            return null;

        var submodels = (shell.Submodels ?? [])
            .Select(r => r.Keys.LastOrDefault()?.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!)
            .ToList();

        var submodelJson = (environment.Submodels ?? []).Select(s => (JsonNode?)AasCore3.Jsonization.Serialize.ToJsonObject(s));

        return new ShellInfo(shell.Id, shell.IdShort, shell.AssetInformation.GlobalAssetId, submodels, format,
            shells.Count, Strict: true, ProductDesignation(submodelJson, submodels));
    }

    private static ShellInfo? LenientXml(byte[] content)
    {
        var document = XDocument.Load(new MemoryStream(content));
        var shells = document.Descendants().Where(e => e.Name.LocalName == "assetAdministrationShell").ToList();
        var shell = shells.FirstOrDefault();
        if (shell is null)
            return null;

        string? Child(XElement parent, string name) =>
            parent.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim();

        var id = Child(shell, "id") ?? Child(shell, "identification");
        if (string.IsNullOrWhiteSpace(id))
            throw new InvalidOperationException("The shell has no id.");

        var assetInformation = shell.Elements().FirstOrDefault(e => e.Name.LocalName == "assetInformation");
        var globalAssetId = assetInformation is null ? null : Child(assetInformation, "globalAssetId");

        var submodels = shell.Elements().FirstOrDefault(e => e.Name.LocalName == "submodels")?
            .Descendants().Where(e => e.Name.LocalName == "value" && e.Parent?.Name.LocalName == "key")
            .Select(e => e.Value.Trim()).ToList() ?? [];

        return new ShellInfo(id, Child(shell, "idShort"), string.IsNullOrWhiteSpace(globalAssetId) ? null : globalAssetId,
            submodels, "xml", shells.Count, Strict: false);
    }

    private static ShellInfo? LenientJson(JsonNode node)
    {
        var shells = node["assetAdministrationShells"]?.AsArray();
        var shell = shells?.FirstOrDefault();
        if (shell is null)
            return null;

        var id = shell["id"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(id))
            throw new InvalidOperationException("The shell has no id.");

        var submodels = shell["submodels"]?.AsArray()
            .Select(r => r?["keys"]?.AsArray().LastOrDefault()?["value"]?.GetValue<string>())
            .Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!).ToList() ?? [];

        return new ShellInfo(id, shell["idShort"]?.GetValue<string>(),
            shell["assetInformation"]?["globalAssetId"]?.GetValue<string>(), submodels, "json", shells!.Count, Strict: false,
            ProductDesignation(node["submodels"]?.AsArray() ?? [], submodels));
    }
}
