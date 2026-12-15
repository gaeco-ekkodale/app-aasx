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
using Gaeco.Aasx.Domain.Submodels;

namespace Gaeco.Aasx.Api.Tests.Unit;

public class SubmodelReaderTests
{
    private static readonly string[] German = ["de", "en"];

    private const string NameplateJson = """
        {"modelType":"Submodel","id":"urn:sm:np","idShort":"Nameplate",
         "semanticId":{"type":"ExternalReference","keys":[{"type":"GlobalReference","value":"https://admin-shell.io/idta/nameplate/3/0/Nameplate"}]},
         "submodelElements":[
           {"modelType":"MultiLanguageProperty","idShort":"ManufacturerName","value":[{"language":"en","text":"Example Ltd"},{"language":"de","text":"Beispiel GmbH"}]},
           {"modelType":"MultiLanguageProperty","idShort":"ManufacturerProductDesignation","value":[{"language":"en","text":"Door closer"}]},
           {"modelType":"Property","idShort":"SerialNumber","valueType":"xs:string","value":"SN-1"},
           {"modelType":"Property","idShort":"YearOfConstruction","valueType":"xs:string","value":"2024"},
           {"modelType":"SubmodelElementCollection","idShort":"AddressInformation","value":[
             {"modelType":"Property","idShort":"OrderCodeOfManufacturer","value":"OC-9"}]}
         ]}
        """;

    // Handover Documentation v2: Documents is a SubmodelElementList whose items carry no idShort.
    private const string HandoverJson = """
        {"modelType":"Submodel","id":"urn:sm:hd","idShort":"HandoverDocumentation",
         "semanticId":{"type":"ExternalReference","keys":[{"type":"GlobalReference","value":"0173-1#01-AHF578#003"}]},
         "submodelElements":[
           {"modelType":"SubmodelElementList","idShort":"Documents","value":[
             {"modelType":"SubmodelElementCollection","value":[
               {"modelType":"SubmodelElementList","idShort":"DocumentIds","value":[
                 {"modelType":"SubmodelElementCollection","value":[{"modelType":"Property","idShort":"DocumentIdentifier","value":"DOC-1"}]}]},
               {"modelType":"SubmodelElementList","idShort":"DocumentVersions","value":[
                 {"modelType":"SubmodelElementCollection","value":[
                   {"modelType":"MultiLanguageProperty","idShort":"Title","value":[{"language":"en","text":"Manual"},{"language":"de","text":"Anleitung"}]},
                   {"modelType":"SubmodelElementList","idShort":"DigitalFiles","value":[
                     {"modelType":"File","contentType":"application/pdf","value":"/aasx/files/manual.pdf"}]},
                   {"modelType":"File","idShort":"PreviewFile","contentType":"image/png","value":"/aasx/files/preview.png"}
                 ]}]}
             ]}
           ]}
         ]}
        """;

    // Handover Documentation v1.2: Document01 / DocumentVersion01 / DigitalFile01.
    private const string HandoverV1Json = """
        {"modelType":"Submodel","id":"urn:sm:hd1","idShort":"Documentation","submodelElements":[
          {"modelType":"SubmodelElementCollection","idShort":"Document01","value":[
            {"modelType":"SubmodelElementCollection","idShort":"DocumentVersion01","value":[
              {"modelType":"MultiLanguageProperty","idShort":"Title","value":[{"language":"en","text":"Datasheet"}]},
              {"modelType":"File","idShort":"DigitalFile01","contentType":"application/pdf","value":"/aasx/suppl/ds.pdf"}]}]}]}
        """;

    [Fact]
    public void Nameplate_IsRecognisedAndSimplified()
    {
        var submodel = JsonNode.Parse(NameplateJson)!;

        SubmodelReader.IsNameplate(submodel).ShouldBeTrue();
        SubmodelReader.IsHandoverDocumentation(submodel).ShouldBeFalse();

        var nameplate = SubmodelReader.ReadNameplate(submodel, German);
        nameplate.Manufacturer.ShouldBe("Beispiel GmbH");
        nameplate.ProductDesignation.ShouldBe("Door closer"); // falls back to the language there is
        nameplate.SerialNumber.ShouldBe("SN-1");
        nameplate.YearOfConstruction.ShouldBe("2024");
        nameplate.OrderCode.ShouldBe("OC-9");
        nameplate.ProductType.ShouldBeNull();
    }

    [Fact]
    public void HandoverV2_ListsDocumentsWithIdShortPaths()
    {
        var submodel = JsonNode.Parse(HandoverJson)!;

        SubmodelReader.IsHandoverDocumentation(submodel).ShouldBeTrue();
        var documents = SubmodelReader.ReadDocumentation(submodel, German).Documents;

        var document = documents.Single();
        document.Title.ShouldBe("Anleitung");
        document.Identifier.ShouldBe("DOC-1");
        document.Files.Select(f => f.IdShortPath).ShouldBe([
            "Documents[0].DocumentVersions[0].DigitalFiles[0]",
            "Documents[0].DocumentVersions[0].PreviewFile"]);
        document.Files[0].Path.ShouldBe("/aasx/files/manual.pdf");
        document.Files[0].IsPreview.ShouldBeFalse();
        document.Files[1].IsPreview.ShouldBeTrue();
    }

    // As in the IDTA 02004-2-0 example: the list items carry idShorts although AASd-120 forbids them.
    private const string HandoverNamedItemsJson = """
        {"modelType":"Submodel","id":"urn:sm:hd2","idShort":"HandoverDocumentation","submodelElements":[
          {"modelType":"SubmodelElementList","idShort":"Documents","value":[
            {"modelType":"SubmodelElementCollection","idShort":"Datasheet","value":[
              {"modelType":"SubmodelElementList","idShort":"DocumentVersions","value":[
                {"modelType":"SubmodelElementCollection","idShort":"DocumentVersion_en","value":[
                  {"modelType":"SubmodelElementList","idShort":"DigitalFiles","value":[
                    {"modelType":"File","idShort":"DigitalFile","contentType":"application/pdf","value":"/aasx/files/datasheet_en.pdf"}]},
                  {"modelType":"File","idShort":"PreviewFile","contentType":"image/jpeg","value":"/aasx/files/preview_en.jpg"}]},
                {"modelType":"SubmodelElementCollection","idShort":"DocumentVersion_de","value":[
                  {"modelType":"SubmodelElementList","idShort":"DigitalFiles","value":[
                    {"modelType":"File","idShort":"DigitalFile","contentType":"application/pdf","value":"/aasx/files/datasheet_de.pdf"}]}]}
              ]}]}]}]}
        """;

    [Fact]
    public void HandoverV2_AddressesListItemsByIndexEvenWithIdShort()
    {
        var document = SubmodelReader.ReadDocumentation(JsonNode.Parse(HandoverNamedItemsJson)!, German).Documents.Single();

        document.Files.Select(f => f.IdShortPath).ShouldBe([
            "Documents[0].DocumentVersions[0].DigitalFiles[0]",
            "Documents[0].DocumentVersions[0].PreviewFile",
            "Documents[0].DocumentVersions[1].DigitalFiles[0]"]);
    }

    [Fact]
    public void HandoverV1_ListsDocumentCollections()
    {
        var documents = SubmodelReader.ReadDocumentation(JsonNode.Parse(HandoverV1Json)!, German).Documents;

        documents.Single().Title.ShouldBe("Datasheet");
        documents.Single().Files.Single().IdShortPath.ShouldBe("Document01.DocumentVersion01.DigitalFile01");
    }
}
