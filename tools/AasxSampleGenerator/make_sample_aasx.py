#!/usr/bin/env python3
# Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
#
# This file is part of the gaeco platform system.
#
# Use of this file is governed by the terms of the license
# in LICENSE.md at the root of this repository.
# Unauthorized copying, modification, distribution, or use of this file,
# via any medium, is strictly prohibited except as expressly permitted
# under that license.

"""Generate synthetic AAS V3.0 test packages (.aasx) for building products.

Python stdlib only. Produces OPC/AASX packages with
  - one AssetAdministrationShell (assetKind Instance, globalAssetId),
  - submodel Nameplate (IDTA 02006-3-0, https://admin-shell.io/idta/nameplate/3/0/Nameplate),
  - submodel HandoverDocumentation (IDTA 02004-2-0, 0173-1#01-AHF578#003) with one
    Document whose DocumentVersion references an embedded PDF (/aasx/files/<name>.pdf).

All data is fictitious (manufacturers, serial numbers, example.com ids).

Usage:
    python make_sample_aasx.py [OUT_DIR] [--revision N]

--revision N (default 1) changes version/date/text values but keeps all ids,
so a package with revision 2 can be used to test "update existing AAS".
"""
import argparse
import os
import zipfile
from xml.sax.saxutils import escape

AAS_NS = "https://admin-shell.io/aas/3/0"
REL_NS = "http://schemas.openxmlformats.org/package/2006/relationships"
REL_ORIGIN = "http://admin-shell.io/aasx/relationships/aasx-origin"
REL_SPEC = "http://admin-shell.io/aasx/relationships/aas-spec"
REL_SUPPL = "http://admin-shell.io/aasx/relationships/aas-suppl"
FIXED_DATE = (2025, 1, 1, 0, 0, 0)

# --------------------------------------------------------------------------- XML helpers


def x(text):
    return escape(str(text))


def ext_ref(value):
    return ("<type>ExternalReference</type><keys><key><type>GlobalReference</type>"
            f"<value>{x(value)}</value></key></keys>")


def sem(value):
    return f"<semanticId>{ext_ref(value)}</semanticId>" if value else ""


def id_short(name):
    # AASd-120: elements directly inside a SubmodelElementList carry no idShort.
    return f"<idShort>{x(name)}</idShort>" if name else ""


def prop(name, semantic_id, value, value_type="xs:string"):
    return (f"<property>{id_short(name)}{sem(semantic_id)}"
            f"<valueType>{value_type}</valueType><value>{x(value)}</value></property>")


def mlp(name, semantic_id, texts):
    langs = "".join(f"<langStringTextType><language>{l}</language><text>{x(t)}</text></langStringTextType>"
                    for l, t in texts.items())
    return f"<multiLanguageProperty>{id_short(name)}{sem(semantic_id)}<value>{langs}</value></multiLanguageProperty>"


def file_el(name, semantic_id, path, content_type):
    return (f"<file>{id_short(name)}{sem(semantic_id)}"
            f"<value>{x(path)}</value><contentType>{x(content_type)}</contentType></file>")


def smc(name, semantic_id, children):
    return (f"<submodelElementCollection>{id_short(name)}{sem(semantic_id)}"
            f"<value>{''.join(children)}</value></submodelElementCollection>")


def sml(name, semantic_id, type_value, children, list_sem=None, value_type=None):
    out = f"<submodelElementList>{id_short(name)}{sem(semantic_id)}<orderRelevant>true</orderRelevant>"
    if list_sem:
        out += f"<semanticIdListElement>{ext_ref(list_sem)}</semanticIdListElement>"
    out += f"<typeValueListElement>{type_value}</typeValueListElement>"
    if value_type:
        out += f"<valueTypeListElement>{value_type}</valueTypeListElement>"
    out += f"<value>{''.join(children)}</value></submodelElementList>"
    return out


def submodel(id_, name, semantic_id, elements, template_id):
    return (f"<submodel><idShort>{x(name)}</idShort>"
            f"<administration><version>1</version><revision>0</revision>"
            f"<templateId>{x(template_id)}</templateId></administration>"
            f"<id>{x(id_)}</id><kind>Instance</kind>{sem(semantic_id)}"
            f"<submodelElements>{''.join(elements)}</submodelElements></submodel>")


# --------------------------------------------------------------------------- PDF


def make_pdf(lines):
    """Build a minimal one-page PDF 1.4 (Helvetica text) with a correct xref table."""
    def pdf_str(s):
        return s.replace("\\", "\\\\").replace("(", "\\(").replace(")", "\\)")
    stream = "BT /F1 12 Tf 72 770 Td 16 TL\n"
    for i, line in enumerate(lines):
        stream += ("" if i == 0 else "T* ") + f"({pdf_str(line)}) Tj\n"
    stream += "ET\n"
    stream_b = stream.encode("latin-1")
    objs = [
        b"<< /Type /Catalog /Pages 2 0 R >>",
        b"<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
        b"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] "
        b"/Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
        b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
        b"<< /Length " + str(len(stream_b)).encode() + b" >>\nstream\n" + stream_b + b"endstream",
    ]
    out = bytearray(b"%PDF-1.4\n%\xe2\xe3\xcf\xd3\n")
    offsets = []
    for n, body in enumerate(objs, start=1):
        offsets.append(len(out))
        out += f"{n} 0 obj\n".encode() + body + b"\nendobj\n"
    xref = len(out)
    out += f"xref\n0 {len(objs) + 1}\n".encode() + b"0000000000 65535 f \n"
    for off in offsets:
        out += f"{off:010d} 00000 n \n".encode()
    out += f"trailer\n<< /Size {len(objs) + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n".encode()
    return bytes(out)


# --------------------------------------------------------------------------- Submodels


def nameplate(p, rev):
    np = p["nameplate"]
    address = smc("AddressInformation",
                  "https://admin-shell.io/zvei/nameplate/1/0/ContactInformations/AddressInformation", [
                      mlp("Street", "0173-1#02-AAO128#002", {"de": np["street"]}),
                      mlp("Zipcode", "0173-1#02-AAO129#002", {"de": np["zip"]}),
                      mlp("CityTown", "0173-1#02-AAO132#002", {"de": np["city"]}),
                      mlp("NationalCode", "0173-1#02-AAO134#002", {"de": "DE"}),
                  ])
    els = [
        prop("URIOfTheProduct", "0112/2///61987#ABN590#002", np["uri"], "xs:anyURI"),
        mlp("ManufacturerName", "0112/2///61987#ABA565#009", {"de": np["manufacturer"], "en": np["manufacturer"]}),
        mlp("ManufacturerProductDesignation", "0112/2///61987#ABA567#009", np["designation"]),
        address,
        mlp("ManufacturerProductRoot", "0112/2///61360_7#AAS011#001", np["root"]),
        mlp("ManufacturerProductFamily", "0112/2///61987#ABP464#002", {"en": np["family"]}),
        prop("ManufacturerProductType", "0112/2///61987#ABA300#008", np["type"]),
        prop("OrderCodeOfManufacturer", "0112/2///61987#ABA950#008", np["order_code"]),
        prop("ProductArticleNumberOfManufacturer", "0112/2///61987#ABA581#007", np["article"]),
        prop("SerialNumber", "0112/2///61987#ABA951#009", np["serial"]),
        prop("YearOfConstruction", "0112/2///61987#ABP000#002", np["year"]),
        prop("DateOfManufacture", "0112/2///61987#ABB757#007", np["date"], "xs:date"),
        prop("HardwareVersion", "0112/2///61987#ABA926#008", f"{rev}.0"),
        prop("CountryOfOrigin", "0112/2///61987#ABP462#001", "DE"),
    ]
    return submodel(p["sm_nameplate"], "Nameplate", "https://admin-shell.io/idta/nameplate/3/0/Nameplate",
                    els, "https://admin-shell.io/IDTA 02006-3-0")


def handover(p, rev):
    d = p["document"]
    doc_id = smc(None, "0173-1#02-ABI501#003/0173-1#01-AHF580#003", [
        prop("DocumentDomainId", "0173-1#02-ABH994#003", p["nameplate"]["uri"]),
        prop("DocumentIdentifier", "0173-1#02-AAO099#004", d["identifier"]),
        prop("DocumentIsPrimary", "0173-1#02-ABH995#003", "true", "xs:boolean"),
    ])
    classification = smc(None, "0173-1#02-ABI502#003/0173-1#01-AHF581#003", [
        prop("ClassId", "0173-1#02-ABH996#003", d["class_id"]),
        mlp("ClassName", "0173-1#02-ABJ219#002", d["class_name"]),
        prop("ClassificationSystem", "0173-1#02-ABH997#003", "VDI2770:2020"),
    ])
    version = smc(None, "0173-1#02-ABI503#003/0173-1#01-AHF582#003", [
        sml("Languages", "0173-1#02-AAN468#008", "Property",
            [prop(None, None, "de"), prop(None, None, "en")], value_type="xs:string"),
        prop("Version", "0173-1#02-AAP003#005", f"{rev}.0"),
        mlp("Title", "0173-1#02-ABG940#003", d["title"]),
        mlp("Description", "0173-1#02-AAN466#004", d["description"]),
        prop("StatusSetDate", "0173-1#02-ABI000#003", f"2025-0{min(rev, 9)}-15", "xs:date"),
        prop("StatusValue", "0173-1#02-ABI001#003", "Released"),
        prop("OrganizationShortName", "0173-1#02-ABI002#003", p["nameplate"]["manufacturer"]),
        prop("OrganizationOfficialName", "0173-1#02-ABI004#003", p["nameplate"]["manufacturer"]),
        sml("DigitalFiles", "0173-1#02-ABK126#002", "File",
            [file_el(None, None, f"/aasx/files/{d['pdf_name']}", "application/pdf")]),
    ])
    document = smc(None, "0173-1#02-ABI500#003/0173-1#01-AHF579#003", [
        sml("DocumentIds", "0173-1#02-ABI501#003", "SubmodelElementCollection", [doc_id],
            "0173-1#02-ABI501#003/0173-1#01-AHF580#003"),
        sml("DocumentClassifications", "0173-1#02-ABI502#003", "SubmodelElementCollection", [classification],
            "0173-1#02-ABI502#003/0173-1#01-AHF581#003"),
        sml("DocumentVersions", "0173-1#02-ABI503#003", "SubmodelElementCollection", [version],
            "0173-1#02-ABI503#003/0173-1#01-AHF582#003"),
    ])
    els = [sml("Documents", "0173-1#02-ABI500#003", "SubmodelElementCollection", [document],
               "0173-1#02-ABI500#003/0173-1#01-AHF579#003")]
    return submodel(p["sm_handover"], "HandoverDocumentation", "0173-1#01-AHF578#003",
                    els, "https://admin-shell.io/idta-02004-2-0")


def environment(p, rev):
    refs = "".join(
        f"<reference><type>ModelReference</type><keys><key><type>Submodel</type>"
        f"<value>{x(i)}</value></key></keys></reference>" for i in (p["sm_nameplate"], p["sm_handover"]))
    aas = (f"<assetAdministrationShell><idShort>{x(p['aas_idshort'])}</idShort>"
           f"<description><langStringTextType><language>en</language>"
           f"<text>Synthetic test AAS (revision {rev}) - fictitious data</text></langStringTextType></description>"
           f"<id>{x(p['aas_id'])}</id>"
           f"<assetInformation><assetKind>Instance</assetKind><globalAssetId>{x(p['global_asset_id'])}</globalAssetId>"
           f"</assetInformation><submodels>{refs}</submodels></assetAdministrationShell>")
    return ('<?xml version="1.0" encoding="utf-8"?>\n'
            f'<environment xmlns="{AAS_NS}"><assetAdministrationShells>{aas}</assetAdministrationShells>'
            f"<submodels>{nameplate(p, rev)}{handover(p, rev)}</submodels></environment>\n")


# --------------------------------------------------------------------------- Package


def rels(entries):
    body = "".join(f'<Relationship Type="{t}" Target="{x(tg)}" Id="{i}" />' for i, t, tg in entries)
    return f'<?xml version="1.0" encoding="utf-8"?><Relationships xmlns="{REL_NS}">{body}</Relationships>'


CONTENT_TYPES = (
    '<?xml version="1.0" encoding="utf-8"?>'
    '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
    '<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml" />'
    '<Default Extension="xml" ContentType="text/xml" />'
    '<Default Extension="pdf" ContentType="application/pdf" />'
    '<Override PartName="/aasx/aasx-origin" ContentType="text/plain" />'
    "</Types>")


def write_package(path, p, rev):
    name = p["aas_idshort"]
    spec = f"aasx/{name}/{name}.aas.xml"
    pdf_part = f"aasx/files/{p['document']['pdf_name']}"
    pdf = make_pdf([l.format(rev=rev) for l in p["document"]["pdf_lines"]])

    def add(zf, arcname, data):
        info = zipfile.ZipInfo(arcname, date_time=FIXED_DATE)
        info.compress_type = zipfile.ZIP_DEFLATED
        zf.writestr(info, data)

    with zipfile.ZipFile(path, "w") as zf:
        add(zf, "[Content_Types].xml", CONTENT_TYPES)
        add(zf, "_rels/.rels", rels([("R1", REL_ORIGIN, "/aasx/aasx-origin")]))
        add(zf, "aasx/aasx-origin", "Intentionally empty.")
        add(zf, "aasx/_rels/aasx-origin.rels", rels([("R1", REL_SPEC, "/" + spec)]))
        add(zf, spec, environment(p, rev))
        add(zf, f"aasx/{name}/_rels/{name}.aas.xml.rels", rels([("R1", REL_SUPPL, "/" + pdf_part)]))
        add(zf, pdf_part, pdf)


# --------------------------------------------------------------------------- Products (fictitious)

PRODUCTS = {
    "synthetic_door_closer_TS4000.aasx": {
        "aas_idshort": "DoorCloser_TS4000_SN000123",
        "aas_id": "https://example.com/aas/gaeco-test/door-closer/TS4000/SN-DC-000123",
        "global_asset_id": "https://example.com/asset/gaeco-test/door-closer/TS4000/SN-DC-000123",
        "sm_nameplate": "https://example.com/sm/gaeco-test/door-closer/TS4000/SN-DC-000123/Nameplate",
        "sm_handover": "https://example.com/sm/gaeco-test/door-closer/TS4000/SN-DC-000123/HandoverDocumentation",
        "nameplate": {
            "uri": "https://example.com/products/door-closer/TS4000",
            "manufacturer": "Beispiel Tuertechnik GmbH",
            "designation": {"de": "Obentuerschliesser TS 4000 EN 2-5", "en": "Overhead door closer TS 4000 EN 2-5"},
            "root": {"de": "Tuerschliesser", "en": "door closer"},
            "family": "TS 4000",
            "type": "TS4000-EN25-SI",
            "order_code": "TS4000-25-SI",
            "article": "DC-4000-2500-01",
            "serial": "SN-DC-000123",
            "year": "2024",
            "date": "2024-05-14",
            "street": "Musterstrasse 1",
            "zip": "12345",
            "city": "Musterstadt",
        },
        "document": {
            "identifier": "DC-TS4000-OM-001",
            "class_id": "03-02",
            "class_name": {"en": "Operation", "de": "Bedienung"},
            "title": {"en": "Operating and installation manual TS 4000", "de": "Montage- und Bedienungsanleitung TS 4000"},
            "description": {"en": "Installation, adjustment and maintenance of the door closer",
                            "de": "Montage, Einstellung und Wartung des Tuerschliessers"},
            "pdf_name": "TS4000_operating_manual.pdf",
            "pdf_lines": ["SYNTHETIC TEST DOCUMENT - fictitious data",
                          "Overhead door closer TS 4000 EN 2-5",
                          "Operating and installation manual, revision {rev}",
                          "Serial number: SN-DC-000123"],
        },
    },
    "synthetic_luminaire_LP625.aasx": {
        "aas_idshort": "Luminaire_LP625_SN004711",
        "aas_id": "https://example.com/aas/gaeco-test/luminaire/LP625/SN-LU-004711",
        "global_asset_id": "https://example.com/asset/gaeco-test/luminaire/LP625/SN-LU-004711",
        "sm_nameplate": "https://example.com/sm/gaeco-test/luminaire/LP625/SN-LU-004711/Nameplate",
        "sm_handover": "https://example.com/sm/gaeco-test/luminaire/LP625/SN-LU-004711/HandoverDocumentation",
        "nameplate": {
            "uri": "https://example.com/products/luminaire/LP625",
            "manufacturer": "Beispiel Licht AG",
            "designation": {"de": "LED-Einbaupanel LP 625 4000K 34W", "en": "LED recessed panel LP 625 4000K 34W"},
            "root": {"de": "Leuchte", "en": "luminaire"},
            "family": "LP Panel",
            "type": "LP625-840-34W",
            "order_code": "LP625840",
            "article": "LU-625-840-34",
            "serial": "SN-LU-004711",
            "year": "2025",
            "date": "2025-02-03",
            "street": "Lichtweg 7",
            "zip": "54321",
            "city": "Leuchtenhausen",
        },
        "document": {
            "identifier": "LU-LP625-DS-001",
            "class_id": "02-01",
            "class_name": {"en": "Technical specification", "de": "Technische Spezifikation"},
            "title": {"en": "Data sheet LP 625", "de": "Datenblatt LP 625"},
            "description": {"en": "Technical data sheet of the LED panel luminaire",
                            "de": "Technisches Datenblatt der LED-Panelleuchte"},
            "pdf_name": "LP625_datasheet.pdf",
            "pdf_lines": ["SYNTHETIC TEST DOCUMENT - fictitious data",
                          "LED recessed panel LP 625 4000K 34W",
                          "Data sheet, revision {rev}",
                          "Serial number: SN-LU-004711"],
        },
    },
}


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("out_dir", nargs="?", default=os.path.join(os.path.dirname(__file__), "..", "..", "testdata", "aasx"))
    ap.add_argument("--revision", type=int, default=1)
    a = ap.parse_args()
    os.makedirs(a.out_dir, exist_ok=True)
    for fname, product in PRODUCTS.items():
        if a.revision != 1:
            fname = fname.replace(".aasx", f"_rev{a.revision}.aasx")
        out = os.path.join(a.out_dir, fname)
        write_package(out, product, a.revision)
        print("wrote", os.path.normpath(out))


if __name__ == "__main__":
    main()
