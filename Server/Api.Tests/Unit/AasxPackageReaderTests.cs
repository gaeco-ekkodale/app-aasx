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
using System.Text;
using Gaeco.Aasx.Domain.Aasx;

namespace Gaeco.Aasx.Api.Tests.Unit;

public class AasxPackageReaderTests
{
    private static byte[] TestFile(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestData", name));

    [Fact]
    public void Read_SyntheticDoorCloser_ReturnsShellIdentity()
    {
        var package = AasxPackageReader.Read(TestFile("synthetic_door_closer_TS4000.aasx"));

        package.AasId.ShouldBe("https://example.com/aas/gaeco-test/door-closer/TS4000/SN-DC-000123");
        package.GlobalAssetId.ShouldBe("https://example.com/asset/gaeco-test/door-closer/TS4000/SN-DC-000123");
        package.IdShort.ShouldBe("DoorCloser_TS4000_SN000123");
        package.Format.ShouldBe("xml");
        package.SpecPart.ShouldBe("aasx/DoorCloser_TS4000_SN000123/DoorCloser_TS4000_SN000123.aas.xml");
        package.SubmodelIds.Count.ShouldBe(2);
        package.ContentHash.ShouldBe("a4fd8602c172161f630a117162665f7b4f1ab1a9fb6c9609a44aaec7660a12d2");
    }

    [Fact]
    public void Read_TakesProductDesignationFromNameplate()
    {
        AasxPackageReader.Read(TestFile("synthetic_door_closer_TS4000.aasx")).ProductDesignation
            .ShouldBe("Obentuerschliesser TS 4000 EN 2-5");
        AasxPackageReader.Read(TestFile("synthetic_luminaire_LP625.aasx")).DisplayName
            .ShouldBe("LED-Einbaupanel LP 625 4000K 34W");
    }

    [Fact]
    public void Read_WithoutNameplate_IsNamedByIdShort()
    {
        var package = AasxPackageReader.Read(TestFile("IDTA_02004-2-0_Example_HandoverDocumentation.aasx"));

        package.ProductDesignation.ShouldBeNull();
        package.DisplayName.ShouldBe("HandoverDocumentationAAS");
    }

    [Fact]
    public void Read_IdtaHandoverExample_ReturnsFirstShell()
    {
        var package = AasxPackageReader.Read(TestFile("IDTA_02004-2-0_Example_HandoverDocumentation.aasx"));

        package.AasId.ShouldBe("https://admin-shell.io/idta/aas/HandoverDocumentation/2/0");
        package.IdShort.ShouldBe("HandoverDocumentationAAS");
        package.GlobalAssetId.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Read_JsonSpecWithoutRelationships_FallsBackToPartScan()
    {
        const string json = """
            {"assetAdministrationShells":[{"modelType":"AssetAdministrationShell","id":"urn:test:aas:1","idShort":"Pump",
              "assetInformation":{"assetKind":"Instance","globalAssetId":"urn:test:asset:1"},
              "submodels":[{"type":"ModelReference","keys":[{"type":"Submodel","value":"urn:test:sm:1"}]}]}]}
            """;
        var bytes = Zip(("aasx/pump.aas.json", json));

        var package = AasxPackageReader.Read(bytes);

        package.AasId.ShouldBe("urn:test:aas:1");
        package.GlobalAssetId.ShouldBe("urn:test:asset:1");
        package.Format.ShouldBe("json");
        package.SubmodelIds.ShouldBe(["urn:test:sm:1"]);
    }

    [Fact]
    public void Read_NonConformantXml_IsReadLeniently()
    {
        // assetKind missing: AasCore rejects it, the lenient reader still finds the identity.
        const string xml = """
            <environment xmlns="https://admin-shell.io/aas/3/0"><assetAdministrationShells><assetAdministrationShell>
            <idShort>Lamp</idShort><id>urn:test:aas:lamp</id>
            <assetInformation><globalAssetId>urn:test:asset:lamp</globalAssetId></assetInformation>
            </assetAdministrationShell></assetAdministrationShells></environment>
            """;
        var package = AasxPackageReader.Read(Zip(("aasx/lamp.aas.xml", xml)));

        package.AasId.ShouldBe("urn:test:aas:lamp");
        package.GlobalAssetId.ShouldBe("urn:test:asset:lamp");
        package.StrictlyValid.ShouldBeFalse();
    }

    [Fact]
    public void Read_NotAZip_Throws() =>
        Should.Throw<AasxFormatException>(() => AasxPackageReader.Read(Encoding.UTF8.GetBytes("hello")));

    [Fact]
    public void Read_ZipWithoutSpec_Throws() =>
        Should.Throw<AasxFormatException>(() => AasxPackageReader.Read(Zip(("readme.txt", "nothing"))));

    [Fact]
    public void ContentHash_DiffersForDifferentBytes() =>
        AasxPackageReader.ContentHash([1, 2, 3]).ShouldNotBe(AasxPackageReader.ContentHash([1, 2, 4]));

    private static byte[] Zip(params (string Name, string Content)[] entries)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(content);
            }
        }

        return buffer.ToArray();
    }
}
