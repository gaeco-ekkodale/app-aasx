// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Gaeco.Aasx.Domain.Aas;

/// <summary>The <c>mont:</c> IRIs of the AAS link (docs/developer/03-data-model.md, Model).</summary>
public static class AasVocabulary
{
    public const string Namespace = "https://gaeco.ekkodale.com/ontology/mont#";

    public const string AasResource = Namespace + "AASResource";
    public const string IsAbout = Namespace + "isAbout";

    public const string AasId = Namespace + "aasId";
    public const string GlobalAssetId = Namespace + "globalAssetId";
    public const string AasEndpoint = Namespace + "aasEndpoint";
    public const string IdShort = Namespace + "idShort";
    public const string ContentHash = Namespace + "contentHash";

    /// <summary>
    /// The display name of the AAS node. Without it the InstanceService names the node after a
    /// related node, i.e. after the element (a door) instead of the product the AAS describes.
    /// </summary>
    public const string Name = "https://gaeco.ekkodale.com/ontology/mont/AASResource/Name";

    /// <summary>Namespace of the UUIDv5 node ids of AAS nodes.</summary>
    public static readonly Guid NodeIdNamespace = Guid.Parse("6f1c2a4e-8d3b-5e7f-9a0b-1c2d3e4f5a6b");

    /// <summary>The graph node id of an AAS: UUIDv5 over its aasId, lower case with hyphens.</summary>
    public static string NodeId(string aasId) => Uuid.V5(NodeIdNamespace, aasId).ToString("D");

    /// <summary>The properties the AASX app writes on an AAS node; the use case needs Write on each.</summary>
    public static IReadOnlyList<string> AasProperties { get; } = [AasId, GlobalAssetId, IdShort, AasEndpoint, ContentHash, Name];
}

/// <summary>Name-based UUIDs (RFC 9562, version 5).</summary>
public static class Uuid
{
    public static Guid V5(Guid @namespace, string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var namespaceBytes = @namespace.ToByteArray(bigEndian: true);
        var nameBytes = Encoding.UTF8.GetBytes(name);
        var input = new byte[namespaceBytes.Length + nameBytes.Length];
        namespaceBytes.CopyTo(input, 0);
        nameBytes.CopyTo(input, namespaceBytes.Length);

        var hash = SHA1.HashData(input);
        var bytes = hash[..16];
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x50); // version 5
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80); // RFC variant
        return new Guid(bytes, bigEndian: true);
    }
}

/// <summary>Identifier encoding of the AAS HTTP API: base64url without padding over UTF-8.</summary>
public static class AasIdEncoding
{
    public static string Encode(string id) => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(id));

    public static bool TryDecode(string encoded, out string id)
    {
        try
        {
            id = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(encoded));
            return true;
        }
        catch (FormatException)
        {
            id = string.Empty;
            return false;
        }
    }
}
