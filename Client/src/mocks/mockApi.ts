// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

// In-browser fake of the AASX service for standalone development (npm run dev:mock). It answers
// the routes of docs/developer/02-interfaces.md ("REST API") with the shapes the client expects, so
// the UI can be built and tried without the service. Never part of the federated module: only
// main.tsx (standalone entry) imports it, and only when VITE_USE_MOCK=true.

const IFC = 'https://identifier.buildingsmart.org/uri/buildingsmart/ifc/4.3/class/'

interface MockElement {
  id: string
  name: string
  classification: string
  ifcGlobalId: string
}

interface MockAas {
  aasId: string
  globalAssetId: string
  idShort: string
  nodeId: string
  fileName: string
  nameplate: Record<string, string>
  documents: { title: string; documentClass: string; language: string; contentType: string; fileName: string; path: string }[]
}

let seq = 0
const el = (name: string, cls: string): MockElement => {
  seq += 1
  return {
    id: `00000000-0000-4000-8000-${String(seq).padStart(12, '0')}`,
    name,
    classification: IFC + cls,
    ifcGlobalId: `2O2Fr$t4X7Zf8NOew3FL${String(seq).padStart(2, '0')}`,
  }
}

const buildings = [
  {
    id: 'b-hq',
    name: 'ekkodale Headquarter',
    storeys: [
      {
        id: 's-eg',
        name: 'Erdgeschoss',
        spaces: [
          { id: 'sp-1', name: '0.01 Foyer', elements: [el('Eingangstür', 'IfcDoor'), el('Deckenleuchte Foyer', 'IfcLightFixture')] },
          { id: 'sp-2', name: '0.12 Besprechung', elements: [el('Tür 0.12', 'IfcDoor'), el('Leuchte 0.12-1', 'IfcLightFixture'), el('Leuchte 0.12-2', 'IfcLightFixture')] },
        ],
        elements: [el('Treppe Nord', 'IfcStair')],
      },
      {
        id: 's-og',
        name: '1. Obergeschoss',
        spaces: [
          { id: 'sp-3', name: '1.12 Büro', elements: [el('Tür 1.12 (Türschließer)', 'IfcDoor'), el('Heizkörper 1.12', 'IfcSpaceHeater')] },
          { id: 'sp-4', name: '1.20 Technik', elements: [el('Lüftungsgerät', 'IfcUnitaryEquipment')] },
        ],
        elements: [],
      },
    ],
  },
  {
    id: 'b-demo',
    name: 'Musterbau Friedrichstraße',
    storeys: [{ id: 's-d-eg', name: 'EG', spaces: [{ id: 'sp-d1', name: 'Halle', elements: [el('Rolltor', 'IfcDoor')] }], elements: [] }],
  },
]

const links = new Map<string, MockAas>() // elementId -> AAS

function sampleAas(fileName: string): MockAas {
  const base = fileName.replace(/\.aasx$/i, '')
  return {
    aasId: `https://example.com/ids/aas/${base}`,
    globalAssetId: `https://example.com/ids/asset/${base}`,
    idShort: base,
    nodeId: `aas-${base}`,
    fileName,
    nameplate: {
      manufacturer: 'GEZE GmbH',
      productDesignation: 'Obentürschließer TS 5000',
      productFamily: 'TS 5000',
      serialNumber: 'TS5-2024-001234',
      yearOfConstruction: '2024',
      articleNumber: '123456',
    },
    documents: [
      { title: 'Montageanleitung', documentClass: '02-02 Montage', language: 'de', contentType: 'application/pdf', fileName: 'montage.pdf', path: 'aasx/Documentation/montage.pdf' },
      { title: 'Wartungsanleitung', documentClass: '03-01 Wartung', language: 'de', contentType: 'application/pdf', fileName: 'wartung.pdf', path: 'aasx/Documentation/wartung.pdf' },
    ],
  }
}

// One element starts linked, so the AAS panel and the list have something to show.
links.set(buildings[0].storeys[1].spaces[0].elements[0].id, sampleAas('GEZE_TS5000.aasx'))

function locate(elementId: string) {
  for (const b of buildings)
    for (const s of b.storeys) {
      for (const e of s.elements) if (e.id === elementId) return { b, s, sp: null, e }
      for (const sp of s.spaces) for (const e of sp.elements) if (e.id === elementId) return { b, s, sp, e }
    }
  return null
}

// Like the service's TreeElement: full classification URI plus its local name.
const dto = (e: MockElement) => ({
  ...e,
  classificationIdentifier: e.classification,
  classification: e.classification.split('/').pop() ?? e.classification,
  hasAas: links.has(e.id),
})

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

const problem = (status: number, detail: string) =>
  new Response(JSON.stringify({ title: 'Error', status, detail }), {
    status,
    headers: { 'Content-Type': 'application/problem+json' },
  })

// A one-page PDF ("AASX Mock-Dokument"), enough for the browser's viewer.
function pdf(title: string): Blob {
  const text = `AASX Mock-Dokument: ${title}`.replace(/[()\\]/g, '')
  const stream = `BT /F1 18 Tf 72 720 Td (${text}) Tj ET`
  const objects = [
    '<< /Type /Catalog /Pages 2 0 R >>',
    '<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
    '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>',
    `<< /Length ${stream.length} >>\nstream\n${stream}\nendstream`,
    '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>',
  ]
  let out = '%PDF-1.4\n'
  const offsets: number[] = []
  objects.forEach((o, i) => {
    offsets.push(out.length)
    out += `${i + 1} 0 obj\n${o}\nendobj\n`
  })
  const xref = out.length
  out += `xref\n0 ${objects.length + 1}\n0000000000 65535 f \n`
  offsets.forEach((o) => (out += `${String(o).padStart(10, '0')} 00000 n \n`))
  out += `trailer\n<< /Size ${objects.length + 1} /Root 1 0 R >>\nstartxref\n${xref}\n%%EOF`
  return new Blob([out], { type: 'application/pdf' })
}

async function handle(method: string, url: URL, body: BodyInit | null | undefined): Promise<Response> {
  const path = decodeURIComponent(url.pathname)
  let m: RegExpMatchArray | null

  if (method === 'GET' && path === '/api/setup') {
    // ?mockSetup=missing shows the setup view as the admin sees it before assigning anything;
    // ?mockSetup=several assigns two use cases to choose from.
    const mode = new URLSearchParams(window.location.search).get('mockSetup')
    const useCases = mode === 'missing' ? [] : [
      { id: '4aa5aa5a-0000-4000-8000-000000000001', name: 'AAS' },
      ...(mode === 'several' ? [{ id: '4aa5aa5a-0000-4000-8000-000000000002', name: 'Bestand' }] : []),
    ]
    const requested = url.searchParams.get('useCase')
    const current = requested ? useCases.find((u) => u.id === requested) : useCases.length === 1 ? useCases[0] : undefined
    const state = current ? 'ok' : requested ? 'not-assigned' : useCases.length ? 'choose' : 'missing'
    const missing = !current
    return json({
      useCase: { id: current?.id ?? null, name: current?.name ?? null, state },
      useCases,
      caughtUp: true,
      requirements: [
        current
          ? { key: 'use-case', title: `Use Case „${current.name}“`, detail: 'Der Use Case ist der App zugewiesen.', ok: true }
          : { key: 'use-case', title: 'Use Case', detail: state === 'missing' ? 'Der App ist kein Use Case zugewiesen.' : 'Bitte einen wählen.', ok: false },
        { key: 'model', title: 'Modell mont-aas', detail: 'mont:isAbout von AAS Resource zu 412 Klassen.', ok: true },
        { key: 'aas-write', title: 'Schreibrecht auf AAS Resource', detail: missing ? 'Wird geprüft, sobald ein zugewiesener Use Case gewählt ist.' : 'Alle 6 Eigenschaften schreibbar.', ok: !missing },
        { key: 'element-read', title: 'Leserecht auf die Bauteile', detail: missing ? 'Wird geprüft, sobald ein zugewiesener Use Case gewählt ist.' : 'Name und GlobalId lesbar.', ok: !missing },
      ],
      user: { canCheckIn: !missing, missing: missing ? ['Ein zugewiesener Use Case'] : [] },
    })
  }
  if (method === 'GET' && path === '/api/buildings') {
    return json(buildings.map(({ id, name }) => ({ id, name })))
  }
  if (method === 'GET' && (m = path.match(/^\/api\/buildings\/([^/]+)\/tree$/))) {
    const b = buildings.find((x) => x.id === m![1])
    if (!b) return problem(404, 'Gebäude nicht gefunden')
    return json({
      buildingId: b.id,
      storeys: b.storeys.map((s) => ({
        id: s.id,
        name: s.name,
        elements: s.elements.map(dto),
        spaces: s.spaces.map((sp) => ({ id: sp.id, name: sp.name, elements: sp.elements.map(dto) })),
      })),
    })
  }
  if (method === 'GET' && path === '/api/elements/search') {
    const buildingId = url.searchParams.get('buildingId')
    const q = (url.searchParams.get('q') ?? '').toLowerCase()
    const scope = buildingId ? buildings.filter((x) => x.id === buildingId) : buildings
    if (!scope.length) return json([])
    const hits = scope.flatMap((b) => b.storeys).flatMap((s) => [
      ...s.elements.map((e) => ({ ...dto(e), storeyName: s.name, spaceName: null })),
      ...s.spaces.flatMap((sp) => sp.elements.map((e) => ({ ...dto(e), storeyName: s.name, spaceName: sp.name }))),
    ])
    return json(hits.filter((e) => [e.name, e.classificationIdentifier, e.ifcGlobalId].some((v) => v.toLowerCase().includes(q))))
  }
  if (method === 'POST' && (m = path.match(/^\/api\/elements\/([^/]+)\/aasx$/))) {
    if (!locate(m[1])) return problem(404, 'Bauteil nicht gefunden')
    const file = body instanceof FormData ? body.get('file') : null
    if (!(file instanceof File)) return problem(400, 'Keine Datei im Feld "file".')
    if (/fehler|error/i.test(file.name)) return problem(422, 'Die Datei ist kein gültiges AASX-Paket (kein AAS gefunden).')
    const aas = sampleAas(file.name)
    const current = links.get(m[1])
    const elsewhere = [...links.values()].some((a) => a.aasId === aas.aasId)
    const status = current?.aasId === aas.aasId ? 'unchanged' : current ? 'updated' : elsewhere ? 'linked' : 'created'
    links.set(m[1], aas)
    return json({ status, aasId: aas.aasId, globalAssetId: aas.globalAssetId, nodeId: aas.nodeId })
  }
  if (method === 'GET' && (m = path.match(/^\/api\/elements\/([^/]+)\/aas$/))) {
    const loc = locate(m[1])
    if (!loc) return problem(404, 'Bauteil nicht gefunden')
    const aas = links.get(m[1])
    return json({
      elementId: m[1],
      elementName: loc.e.name,
      classification: loc.e.classification.split('/').pop(),
      ifcGlobalId: loc.e.ifcGlobalId,
      links: aas
        ? [
            {
              nodeId: aas.nodeId,
              aasId: aas.aasId,
              globalAssetId: aas.globalAssetId,
              idShort: aas.idShort,
              aasEndpoint: `http://aasx-basyx:8082/shells/${btoa(aas.aasId)}`,
              basyxViewerUrl: `http://localhost:3001/aasviewer?aas=${encodeURIComponent(`http://localhost:8082/shells/${btoa(aas.aasId)}`)}`,
              available: true,
              error: null,
              nameplate: { submodelId: 'urn:sm:nameplate', ...aas.nameplate },
              documents: aas.documents.map((d) => ({
                title: d.title,
                className: d.documentClass,
                identifier: null,
                files: [
                  {
                    name: d.fileName,
                    path: d.path,
                    contentType: d.contentType,
                    isPreview: false,
                    idShortPath: d.path,
                    url: `/api/aas/${aas.nodeId}/files/${btoa('urn:sm:doc')}/${encodeURIComponent(d.path)}`,
                  },
                ],
              })),
            },
          ]
        : [],
    })
  }
  if (method === 'GET' && (m = path.match(/^\/api\/buildings\/([^/]+)\/aas$/))) {
    const result = [...links.entries()]
      .map(([elementId, aas]) => ({ loc: locate(elementId), aas }))
      .filter((x) => x.loc?.b.id === m![1])
      .map(({ loc, aas }) => ({
        id: loc!.e.id,
        name: loc!.e.name,
        classification: loc!.e.classification.split('/').pop(),
        ifcGlobalId: loc!.e.ifcGlobalId,
        storeyName: loc!.s.name,
        spaceName: loc!.sp?.name ?? null,
        aas: [{ nodeId: aas.nodeId, aasId: aas.aasId, idShort: aas.idShort, globalAssetId: aas.globalAssetId }],
      }))
    return json(result)
  }
  if (method === 'GET' && (m = path.match(/^\/api\/aas\/([^/]+)\/files\/(.+)$/))) {
    return new Response(pdf(m[2].split('/').pop() ?? 'Dokument'), { headers: { 'Content-Type': 'application/pdf' } })
  }
  if (method === 'DELETE' && (m = path.match(/^\/api\/elements\/([^/]+)\/aas\/([^/]+)$/))) {
    const aas = links.get(m[1])
    if (!aas || aas.nodeId !== m[2]) return problem(404, 'AAS ist nicht mit diesem Bauteil verknüpft')
    links.delete(m[1])
    const nodeDeleted = ![...links.values()].some((a) => a.aasId === aas.aasId)
    return json({ status: 'removed', nodeId: aas.nodeId, aasId: aas.aasId, nodeDeleted, basyxAction: nodeDeleted ? 'pending' : 'none', eventCount: nodeDeleted ? 2 : 1 })
  }
  if (method === 'GET' && path === '/health') return json({ status: 'Healthy' })
  return problem(404, `Mock: ${method} ${path} ist nicht nachgebildet`)
}

export function installMockApi() {
  const realFetch = window.fetch.bind(window)
  window.fetch = async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = new URL(typeof input === 'string' ? input : input instanceof URL ? input.href : input.url, window.location.href)
    if (!url.pathname.startsWith('/api/')) return realFetch(input, init)
    const method = (init?.method ?? (input instanceof Request ? input.method : 'GET')).toUpperCase()
    await new Promise((r) => setTimeout(r, method === 'GET' ? 250 : 800))
    return handle(method, url, init?.body)
  }
  console.info('[aasx] Mock-API aktiv: alle /api/*-Aufrufe werden im Browser beantwortet.')
}
