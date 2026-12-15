// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import type {
  AasDocument,
  Building,
  BuildingAasEntry,
  BuildingTree,
  Element,
  ElementAas,
  NameplateField,
  Space,
  Storey,
  UploadResult,
  UploadStatus,
} from '../types'

// The service is built in parallel to this client against docs/developer/02-interfaces.md, which fixes
// routes and field names but not every nesting. These functions accept the plausible variants
// (camelCase / PascalCase, arrays or objects, alternative field names) and return the strict
// types the components use. Anything unknown is dropped rather than crashing the UI.

type Raw = Record<string, unknown>

const isObj = (v: unknown): v is Raw => !!v && typeof v === 'object' && !Array.isArray(v)

/** Reads the first present key, case-insensitively. */
function pick(raw: unknown, ...keys: string[]): unknown {
  if (!isObj(raw)) return undefined
  for (const key of keys) {
    if (key in raw && raw[key] !== undefined && raw[key] !== null) return raw[key]
    const found = Object.keys(raw).find((k) => k.toLowerCase() === key.toLowerCase())
    if (found && raw[found] !== undefined && raw[found] !== null) return raw[found]
  }
  return undefined
}

function str(raw: unknown, ...keys: string[]): string | undefined {
  const v = pick(raw, ...keys)
  if (v === undefined) return undefined
  if (typeof v === 'string') return v
  if (typeof v === 'number' || typeof v === 'boolean') return String(v)
  return langText(v)
}

function list(raw: unknown, ...keys: string[]): unknown[] {
  if (Array.isArray(raw)) return raw
  const v = pick(raw, ...keys)
  return Array.isArray(v) ? v : []
}

/** Text of a MultiLanguageProperty value ([{language, text}]); German first, then English. */
export function langText(value: unknown): string | undefined {
  if (typeof value === 'string') return value
  if (!Array.isArray(value)) return isObj(value) ? str(value, 'value', 'text') : undefined
  const entries = value
    .filter(isObj)
    .map((e) => ({ lang: String(pick(e, 'language') ?? '').toLowerCase(), text: str(e, 'text', 'value') }))
    .filter((e) => e.text)
  const byLang = (prefix: string) => entries.find((e) => e.lang.startsWith(prefix))?.text
  return byLang('de') ?? byLang('en') ?? entries[0]?.text
}

export function normalizeBuildings(raw: unknown): Building[] {
  return list(raw, 'buildings', 'items')
    .map((b) => ({ id: str(b, 'id', 'buildingId', 'nodeId') ?? '', name: str(b, 'name') ?? '' }))
    .filter((b) => b.id)
    .map((b) => ({ ...b, name: b.name || b.id }))
}

export function normalizeElement(raw: unknown): Element {
  const id = str(raw, 'id', 'elementId', 'nodeId') ?? ''
  return {
    id,
    name: str(raw, 'name', 'elementName') || id,
    classification: str(raw, 'classification', 'classificationIdentifier', 'classType', 'class') ?? '',
    ifcGlobalId: str(raw, 'ifcGlobalId', 'globalId') ?? null,
    hasAas: pick(raw, 'hasAas') === true || pick(raw, 'hasAas') === 'true',
    storeyName: str(raw, 'storeyName', 'storey') ?? null,
    spaceName: str(raw, 'spaceName', 'space') ?? null,
  }
}

const elements = (raw: unknown) => list(raw, 'elements').map(normalizeElement).filter((e) => e.id)

function normalizeSpace(raw: unknown): Space {
  const id = str(raw, 'id', 'spaceId', 'nodeId') ?? ''
  return { id, name: str(raw, 'name', 'longName') || id, elements: elements(raw) }
}

function normalizeStorey(raw: unknown): Storey {
  const id = str(raw, 'id', 'storeyId', 'nodeId') ?? ''
  return {
    id,
    name: str(raw, 'name') || id,
    spaces: list(raw, 'spaces').map(normalizeSpace).filter((s) => s.id),
    elements: elements(raw),
  }
}

export function normalizeTree(raw: unknown, buildingId: string): BuildingTree {
  return {
    buildingId: str(raw, 'buildingId', 'id') ?? buildingId,
    storeys: list(raw, 'storeys', 'children').map(normalizeStorey).filter((s) => s.id),
  }
}

export function normalizeElements(raw: unknown): Element[] {
  return list(raw, 'elements', 'items', 'results').map(normalizeElement).filter((e) => e.id)
}

const STATUSES: UploadStatus[] = ['created', 'updated', 'linked', 'unchanged']

export function normalizeUploadResult(raw: unknown): UploadResult {
  const status = (str(raw, 'status') ?? '').toLowerCase() as UploadStatus
  if (!STATUSES.includes(status)) {
    throw new Error(`Unbekannter Status vom Server: "${str(raw, 'status') ?? ''}"`)
  }
  return {
    status,
    aasId: str(raw, 'aasId') ?? '',
    globalAssetId: str(raw, 'globalAssetId') ?? null,
    nodeId: str(raw, 'nodeId', 'aasNodeId') ?? '',
  }
}

/** German labels of the Digital Nameplate (IDTA 02006-3-0) fields - the idShorts of the
 * submodel and the simplified names the AASX service uses. */
const NAMEPLATE_LABELS: Record<string, string> = {
  manufacturer: 'Hersteller',
  productDesignation: 'Produktbezeichnung',
  productFamily: 'Produktfamilie',
  productType: 'Typ',
  orderCode: 'Bestellnummer',
  articleNumber: 'Artikelnummer',
  serialNumber: 'Seriennummer',
  yearOfConstruction: 'Baujahr',
  dateOfManufacture: 'Herstelldatum',
  productUri: 'Produkt-URI',
  URIOfTheProduct: 'Produkt-URI',
  ManufacturerName: 'Hersteller',
  ManufacturerProductDesignation: 'Produktbezeichnung',
  ManufacturerProductRoot: 'Produktgruppe',
  ManufacturerProductFamily: 'Produktfamilie',
  ManufacturerProductType: 'Typ',
  OrderCodeOfManufacturer: 'Bestellnummer',
  ProductArticleNumberOfManufacturer: 'Artikelnummer',
  SerialNumber: 'Seriennummer',
  YearOfConstruction: 'Baujahr',
  DateOfManufacture: 'Herstelldatum',
  HardwareVersion: 'Hardware-Version',
  FirmwareVersion: 'Firmware-Version',
  SoftwareVersion: 'Software-Version',
  CountryOfOrigin: 'Herkunftsland',
  UniqueFacilityIdentifier: 'Werkskennung',
  CompanyLogo: 'Firmenlogo',
}

/** Order the well-known fields like the template; the rest follows alphabetically. */
const NAMEPLATE_ORDER = Object.keys(NAMEPLATE_LABELS)

/** Technical entries of the service's nameplate object, not shown. */
const NAMEPLATE_SKIP = ['submodelId', 'SubmodelId']

export function nameplateLabel(key: string): string {
  return NAMEPLATE_LABELS[key] ?? key.replace(/([a-z])([A-Z])/g, '$1 $2')
}

export function normalizeNameplate(raw: unknown): NameplateField[] {
  let fields: NameplateField[] = []
  if (Array.isArray(raw)) {
    fields = raw
      .filter(isObj)
      .map((f) => {
        const key = str(f, 'key', 'idShort', 'name') ?? ''
        return { key, label: str(f, 'label') ?? nameplateLabel(key), value: str(f, 'value', 'text') ?? '' }
      })
  } else if (isObj(raw)) {
    // A nested submodel ({ submodelElements: [...] }) or a plain { idShort: value } map.
    const elementsOfSubmodel = pick(raw, 'submodelElements', 'fields', 'elements')
    if (Array.isArray(elementsOfSubmodel)) return normalizeNameplate(elementsOfSubmodel)
    fields = Object.entries(raw)
      .filter(([key]) => !NAMEPLATE_SKIP.includes(key))
      .map(([key, value]) => ({
      key,
      label: nameplateLabel(key),
      value: (typeof value === 'string' || typeof value === 'number' ? String(value) : langText(value)) ?? '',
    }))
  }
  const rank = (k: string) => {
    const i = NAMEPLATE_ORDER.indexOf(k)
    return i === -1 ? NAMEPLATE_ORDER.length : i
  }
  return fields
    .filter((f) => f.key && f.value)
    .sort((a, b) => rank(a.key) - rank(b.key) || a.label.localeCompare(b.label, 'de'))
}

export function normalizeDocuments(raw: unknown): AasDocument[] {
  return list(raw, 'documents', 'items')
    .filter(isObj)
    .flatMap((d) => {
      // The service's shape: { title, className, identifier, files: [{ name, path, contentType,
      // isPreview, idShortPath, url }] } - one entry per file, previews only if nothing else.
      const files = pick(d, 'files')
      if (!Array.isArray(files)) return [d]
      const real = files.filter(isObj).filter((f) => pick(f, 'isPreview') !== true)
      const shown = real.length ? real : files.filter(isObj)
      return shown.map((f, i) => ({
        title: shown.length > 1 ? `${str(d, 'title') ?? 'Dokument'} (${i + 1})` : str(d, 'title'),
        documentClass: str(d, 'documentClass', 'className'),
        language: str(f, 'language') ?? str(d, 'language'),
        contentType: str(f, 'contentType'),
        fileName: str(f, 'fileName', 'name'),
        path: str(f, 'idShortPath', 'path'),
        url: str(f, 'url'),
      }))
    })
    .map((d) => {
      const fileName = str(d, 'fileName', 'filename') ?? null
      const path = str(d, 'path', 'filePath', 'idShortPath') ?? null
      return {
        title: str(d, 'title', 'name', 'idShort') || fileName || path || 'Dokument',
        documentClass: str(d, 'documentClass', 'classification', 'className') ?? null,
        language: str(d, 'language', 'languages') ?? null,
        contentType: str(d, 'contentType', 'mimeType') ?? null,
        fileName,
        path,
        url: str(d, 'url', 'href', 'downloadUrl') ?? null,
      }
    })
    .filter((d) => d.path || d.url)
}

/** GET /api/elements/{id}/aas: { elementId, ..., links: [...] }, or a single link object. */
export function normalizeElementAasList(raw: unknown, elementId: string): ElementAas[] {
  const links = pick(raw, 'links')
  if (Array.isArray(links)) {
    return links.filter(isObj).map((l) => normalizeElementAas(l, str(raw, 'elementId') ?? elementId))
  }
  if (Array.isArray(raw)) return raw.filter(isObj).map((l) => normalizeElementAas(l, elementId))
  return str(raw, 'aasId') || isObj(pick(raw, 'link')) ? [normalizeElementAas(raw, elementId)] : []
}

export function normalizeElementAas(raw: unknown, elementId: string): ElementAas {
  // The link data may sit at the top level or under "link"/"aas"; the submodels likewise
  // directly or under "submodels".
  const link = isObj(pick(raw, 'link')) ? pick(raw, 'link') : isObj(pick(raw, 'aas')) ? pick(raw, 'aas') : raw
  const submodels = isObj(pick(raw, 'submodels')) ? pick(raw, 'submodels') : raw
  return {
    elementId: str(raw, 'elementId') ?? elementId,
    nodeId: str(link, 'nodeId', 'aasNodeId') ?? str(raw, 'nodeId', 'aasNodeId') ?? '',
    aasId: str(link, 'aasId', 'id') ?? '',
    globalAssetId: str(link, 'globalAssetId') ?? null,
    idShort: str(link, 'idShort') ?? null,
    aasEndpoint: str(link, 'aasEndpoint', 'endpoint') ?? null,
    contentHash: str(link, 'contentHash') ?? null,
    basyxViewerUrl: str(link, 'basyxViewerUrl') ?? null,
    available: pick(raw, 'available') !== false,
    error: str(raw, 'error') ?? null,
    removalPending: pick(raw, 'removalPending') === true,
    nameplate: normalizeNameplate(pick(submodels, 'nameplate', 'digitalNameplate')),
    documents: normalizeDocuments(pick(submodels, 'documents', 'documentation', 'handoverDocumentation') ?? []),
  }
}

export function normalizeBuildingAas(raw: unknown): BuildingAasEntry[] {
  return list(raw, 'elements', 'items')
    .filter(isObj)
    // The service lists each element once with all its AAS ({ ..., aas: [{ nodeId, aasId }] }).
    .flatMap((e) => {
      const aas = pick(e, 'aas')
      return Array.isArray(aas) && aas.length ? aas.map((a) => ({ e, a })) : [{ e, a: undefined as unknown }]
    })
    .map(({ e, a }) => {
      const element = isObj(pick(e, 'element')) ? pick(e, 'element') : e
      const link = isObj(a) ? a : isObj(pick(e, 'aas')) ? pick(e, 'aas') : e
      const elementId = str(element, 'elementId', 'id') ?? ''
      return {
        elementId,
        elementName: str(element, 'elementName', 'name') || elementId,
        classification: str(element, 'classification', 'classificationIdentifier') ?? null,
        ifcGlobalId: str(element, 'ifcGlobalId', 'globalId') ?? null,
        storeyName: str(e, 'storeyName') ?? null,
        spaceName: str(e, 'spaceName') ?? null,
        nodeId: str(link, 'nodeId', 'aasNodeId') ?? '',
        aasId: str(link, 'aasId') ?? '',
        globalAssetId: str(link, 'globalAssetId') ?? null,
        idShort: str(link, 'idShort') ?? null,
      }
    })
    .filter((e) => e.elementId)
}
