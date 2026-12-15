// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

using Gaeco.Aasx.Domain.Aas;
using Gaeco.Aasx.Domain.Graph;

namespace Gaeco.Aasx.Api.Tests.Unit;

public class IdentifierTests
{
    [Fact]
    public void UuidV5_MatchesRfcReferenceVector() =>
        // Python: uuid.uuid5(uuid.NAMESPACE_DNS, "python.org")
        Uuid.V5(Guid.Parse("6ba7b810-9dad-11d1-80b4-00c04fd430c8"), "python.org")
            .ShouldBe(Guid.Parse("886313e1-3b8a-5372-9b90-0c9aee199e5d"));

    [Fact]
    public void AasNodeId_IsUuidV5OverAasId_InTheContractNamespace() =>
        AasVocabulary.NodeId("https://example.com/aas/gaeco-test/door-closer/TS4000/SN-DC-000123")
            .ShouldBe("144ab79b-e5dc-5f8d-a467-4aec34559525");

    [Fact]
    public void AasIdEncoding_IsBase64UrlWithoutPadding()
    {
        var encoded = AasIdEncoding.Encode("https://example.com/aas/1?");
        encoded.ShouldNotContain("=");
        encoded.ShouldNotContain("+");
        encoded.ShouldNotContain("/");
        AasIdEncoding.TryDecode(encoded, out var decoded).ShouldBeTrue();
        decoded.ShouldBe("https://example.com/aas/1?");
    }

    [Theory]
    [InlineData("https://identifier.buildingsmart.org/uri/buildingsmart/ifc/4.3/class/IfcDoor", "IfcDoor")]
    [InlineData("https://gaeco.ekkodale.com/ontology/mont#AASResource", "AASResource")]
    public void LocalName_TakesTheLastSegment(string iri, string expected) =>
        NodeValues.LocalName(iri).ShouldBe(expected);

    [Fact]
    public void NodeValues_ReadNameAndGlobalId_ButNotMontIfcGlobalId()
    {
        var properties = new Dictionary<string, string>
        {
            ["https://identifier.buildingsmart.org/uri/buildingsmart/ifc/4.3/prop/Name"] = " Tür 1 ",
            ["https://identifier.buildingsmart.org/uri/buildingsmart/ifc/4.3/prop/GlobalId"] = "013Hjg3znA3ePmEwB5u$35",
        };
        NodeValues.Name(properties).ShouldBe("Tür 1");
        NodeValues.IfcGlobalId(properties).ShouldBe("013Hjg3znA3ePmEwB5u$35");
        NodeValues.IfcGlobalId(new Dictionary<string, string> { ["https://gaeco.ekkodale.com/ontology/mont#ifcGlobalId"] = "x" }).ShouldBeNull();
    }
}
