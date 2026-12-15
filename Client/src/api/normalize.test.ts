// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import { describe, expect, it } from 'vitest'
import {
  langText,
  normalizeBuildingAas,
  normalizeDocuments,
  normalizeElementAas,
  normalizeElementAasList,
  normalizeNameplate,
  normalizeTree,
  normalizeUploadResult,
} from './normalize'
import { documentPath } from './aasx'

describe('normalizeTree', () => {
  it('reads storeys, spaces and elements, also PascalCase', () => {
    const tree = normalizeTree(
      {
        Storeys: [
          {
            Id: 's1',
            Name: 'EG',
            Elements: [{ Id: 'e0', Name: 'Treppe', Classification: 'x/IfcStair', HasAas: false }],
            Spaces: [{ id: 'r1', name: 'Foyer', elements: [{ id: 'e1', name: 'Tür', classification: 'x/IfcDoor', ifcGlobalId: 'g1', hasAas: true }] }],
          },
        ],
      },
      'b1',
    )
    expect(tree.buildingId).toBe('b1')
    expect(tree.storeys[0].elements[0].name).toBe('Treppe')
    expect(tree.storeys[0].spaces[0].elements[0]).toMatchObject({ id: 'e1', hasAas: true, ifcGlobalId: 'g1' })
  })

  it('accepts a bare storey array and drops entries without id', () => {
    const tree = normalizeTree([{ id: 's1', name: 'EG' }, { name: 'ohne id' }], 'b1')
    expect(tree.storeys).toHaveLength(1)
    expect(tree.storeys[0].spaces).toEqual([])
  })
})

describe('normalizeUploadResult', () => {
  it('lower-cases the status', () => {
    expect(normalizeUploadResult({ status: 'Created', aasId: 'a', nodeId: 'n' }).status).toBe('created')
  })
  it('rejects unknown states', () => {
    expect(() => normalizeUploadResult({ status: 'done' })).toThrow()
  })
})

describe('nameplate', () => {
  it('maps an idShort/value object to German labels in template order', () => {
    const fields = normalizeNameplate({ SerialNumber: '42', ManufacturerName: 'GEZE', Foo: '' })
    expect(fields.map((f) => f.label)).toEqual(['Hersteller', 'Seriennummer'])
  })
  it('reads multi-language values, German first', () => {
    expect(langText([{ language: 'en', text: 'Door closer' }, { language: 'de', text: 'Türschließer' }])).toBe('Türschließer')
    const fields = normalizeNameplate([{ idShort: 'ManufacturerProductDesignation', value: [{ language: 'en', text: 'Closer' }] }])
    expect(fields[0]).toMatchObject({ label: 'Produktbezeichnung', value: 'Closer' })
  })
})

describe('documents', () => {
  it('keeps documents with a path or url', () => {
    const docs = normalizeDocuments([{ title: 'A', path: 'x/a.pdf' }, { title: 'B' }, { url: 'http://h/b.pdf' }])
    expect(docs).toHaveLength(2)
    expect(docs[1].url).toBe('http://h/b.pdf')
  })
  it('builds the file proxy path segment-wise', () => {
    expect(documentPath('n 1', { title: 't', path: '/aasx/Doku/Montage Anleitung.pdf' })).toBe(
      '/api/aas/n%201/files/aasx/Doku/Montage%20Anleitung.pdf',
    )
    expect(documentPath('n', { title: 't', url: 'https://x/y.pdf' })).toBe('https://x/y.pdf')
  })
})

describe('normalizeElementAas', () => {
  it('reads link data nested under link and submodels', () => {
    const aas = normalizeElementAas(
      {
        link: { aasId: 'urn:aas', nodeId: 'n1', globalAssetId: 'urn:asset' },
        submodels: { nameplate: { ManufacturerName: 'GEZE' }, documents: [{ title: 'M', path: 'm.pdf' }] },
      },
      'e1',
    )
    expect(aas).toMatchObject({ elementId: 'e1', aasId: 'urn:aas', nodeId: 'n1' })
    expect(aas.nameplate[0].value).toBe('GEZE')
    expect(aas.documents[0].path).toBe('m.pdf')
    expect(aas.basyxViewerUrl).toBeNull()
  })

  it('keeps the BaSyx viewer link of the service', () => {
    const url = 'http://localhost:3139/aasviewer?aas=http%3A%2F%2Flocalhost%3A8082%2Fshells%2FdXJu'
    expect(normalizeElementAas({ aasId: 'urn', nodeId: 'n', basyxViewerUrl: url }, 'e').basyxViewerUrl).toBe(url)
  })
})

describe('normalizeBuildingAas', () => {
  it('accepts flat and nested entries', () => {
    const list = normalizeBuildingAas([
      { elementId: 'e1', elementName: 'Tür', aasId: 'a', nodeId: 'n' },
      { element: { id: 'e2', name: 'Leuchte' }, aas: { aasId: 'b', nodeId: 'm' } },
    ])
    expect(list.map((e) => [e.elementId, e.elementName, e.aasId])).toEqual([
      ['e1', 'Tür', 'a'],
      ['e2', 'Leuchte', 'b'],
    ])
  })
})

describe('service shapes (Gaeco.Aasx.Api DTOs)', () => {
  it('reads the links of GET /api/elements/{id}/aas with nameplate object and document files', () => {
    const links = normalizeElementAasList(
      {
        elementId: 'e1',
        elementName: 'Tür',
        links: [
          {
            nodeId: 'n1',
            aasId: 'urn:aas',
            available: true,
            nameplate: { submodelId: 'urn:sm', manufacturer: 'GEZE', serialNumber: '7', productUri: null },
            documents: [
              {
                title: 'Montage',
                className: '02-02',
                files: [
                  { name: 'm.png', isPreview: true, url: '/api/aas/n1/files/x/p' },
                  { name: 'm.pdf', contentType: 'application/pdf', isPreview: false, idShortPath: 'Documents[0].File', url: '/api/aas/n1/files/x/f' },
                ],
              },
            ],
          },
        ],
      },
      'e1',
    )
    expect(links).toHaveLength(1)
    expect(links[0].nameplate.map((f) => [f.label, f.value])).toEqual([
      ['Hersteller', 'GEZE'],
      ['Seriennummer', '7'],
    ])
    expect(links[0].documents).toEqual([
      expect.objectContaining({ title: 'Montage', documentClass: '02-02', fileName: 'm.pdf', url: '/api/aas/n1/files/x/f' }),
    ])
  })

  it('returns no links for an element without AAS', () => {
    expect(normalizeElementAasList({ elementId: 'e1', links: [] }, 'e1')).toEqual([])
    expect(normalizeElementAasList({ available: false, error: 'x' }, 'e1')).toEqual([])
  })

  it('expands GET /api/buildings/{id}/aas entries with an aas array', () => {
    const list = normalizeBuildingAas([
      { id: 'e1', name: 'Tür', classification: 'IfcDoor', aas: [{ nodeId: 'n1', aasId: 'a1' }, { nodeId: 'n2', aasId: 'a2' }] },
    ])
    expect(list.map((e) => [e.elementId, e.elementName, e.nodeId])).toEqual([
      ['e1', 'Tür', 'n1'],
      ['e1', 'Tür', 'n2'],
    ])
  })
})
