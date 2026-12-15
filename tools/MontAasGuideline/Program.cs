// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

// Generates _docker/gaeco/mont-aas.guideline (SchemaVersion 3.0) with the classification mont:AASResource.
// Usage: MontAasGuideline <out.guideline>
// Identifiers are fixed so a re-generated file upserts the same guideline in the GuidelineService.
using Guideline.Model.Enums;
using Guideline.Model.Model;
using GuidelineModelIO;

const string Mont = "https://gaeco.ekkodale.com/ontology/mont#";

var output = args.Length > 0 ? args[0] : Path.Combine("..", "..", "_docker", "gaeco", "mont-aas.guideline");

// (identifier, name, description) - identifiers are binding (docs/developer/03-data-model.md). Graph events key
// node properties by exactly these identifiers.
var properties = new (string Id, string Name, string Description)[]
{
    (Mont + "aasId", "aasId", "Identifier (id) of the Asset Administration Shell in BaSyx."),
    (Mont + "globalAssetId", "globalAssetId", "globalAssetId of the asset the AAS describes."),
    (Mont + "aasEndpoint", "aasEndpoint", "URL of the shell in the BaSyx AAS repository."),
    (Mont + "idShort", "idShort", "idShort of the Asset Administration Shell."),
    (Mont + "contentHash", "contentHash", "SHA-256 (hex) of the uploaded .aasx package."),
    // Display name. The InstanceService names a node after the property whose identifier ends in
    // "/Name" (InstanceNaming); a "#name" identifier would not be recognised.
    ("https://gaeco.ekkodale.com/ontology/mont/AASResource/Name", "Name", "Display name of the AAS (e.g. product designation or idShort)."),
};

var guideline = new Guideline.Model.Model.Guideline
{
    SchemaVersion = Guideline.Model.Model.Guideline.CurrentSchemaVersion,
    Identifier = "05405660-5894-496c-b029-7c1cd2199f10",
    ID = "4abd639f-b26a-4060-ae9e-2af4721776cc",
    Name = "mont - AAS extension",
    Description = "Asset Administration Shell link data (AASX app). Extends the mont document ontology.",
    Version = "1.0",
};
guideline.ComplexData.Identifier = StableGuid("complexdata");
guideline.ComplexData.ID = StableGuid("complexdata-id");
guideline.Domain.Identifier = "fd9d38ce-092a-4d3e-9654-a9802d6ed5e5";
guideline.Domain.ID = guideline.Domain.Identifier;
guideline.Domain.Name = "mont AAS";
guideline.Domain.Version = "1.0";

var propertySet = new PropertySet
{
    Identifier = "23be6971-6a9c-4009-912d-1ef1af55cbe4",
    ID = "23be6971-6a9c-4009-912d-1ef1af55cbe4",
    Name = "AAS",
};
guideline.Domain.PropertySets.Add(propertySet);

var classification = new Classification
{
    Identifier = Mont + "AASResource",
    ID = Mont + "AASResource",
    Code = "AASResource",
    Name = "AAS Resource",
    Definition = "Asset Administration Shell held in BaSyx (CRMdig D1 Digital Object, subclass of mont:DigitalResource).",
    Description = "Asset Administration Shell held in BaSyx, linked via mont:isAbout to the nodes it describes (any classification the ontology allows as target).",
    Version = "1.0",
};
// Parent stays empty: a classification can only reference a parent inside the same guideline file,
// and mont:DigitalResource lives in mont.guideline. The subclass edge is in mont-aas.ttl.

var sort = 0;
foreach (var (id, name, description) in properties)
{
    var property = new PropertySimple
    {
        Identifier = id,
        ID = id,
        Code = name,
        Name = name,
        Description = description,
        Definition = description,
        StorageType = StorageType.String,
    };
    guideline.Domain.Properties.Add(property);
    classification.ClassificationProperties.Add(new ClassificationProperty
    {
        // Same identifier as the property, like mont.guideline: whichever of the two a service keys
        // on, it is the identifier the graph events carry.
        Identifier = id,
        ID = id,
        PropertyAssignment = new PropertySimpleAssignment { Property = property, ID = StableGuid("assignment|" + id) },
        PropertySet = propertySet,
        SortNumber = sort++,
    });
}
guideline.Domain.Classifications.Add(classification);

var readerWriter = new GuidelineReaderWriter();
readerWriter.GuidelineWrite(guideline, output);

var check = readerWriter.GuidelineRead(output);
var cls = check.Domain.Classifications.Single();
Console.WriteLine($"Wrote {Path.GetFullPath(output)}: SchemaVersion {check.SchemaVersion}, {cls.Identifier}, {cls.ClassificationProperties.Count} properties");
foreach (var cp in cls.ClassificationProperties)
    Console.WriteLine($"  {cp.Identifier} ({cp.PropertyAssignment.Property.StorageType})");
return 0;

// Deterministic GUID (MD5 of a name) so that every run writes the same file.
static string StableGuid(string name) =>
    new Guid(System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes("mont-aas|" + name))).ToString();
