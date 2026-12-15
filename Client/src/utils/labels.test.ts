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
import { aasHeading, allElements, className, classLabel, classPlural, elementName, isAasxFile, keyFacts, locate, modelId } from './labels'

const IFC = 'https://identifier.buildingsmart.org/uri/buildingsmart/ifc/4.3/class/'

describe('labels', () => {
  const aas = { elementId: 'e', nodeId: 'n', aasId: 'urn:aas', idShort: 'DoorCloser', available: true, documents: [], nameplate: [] }

  it('heads an AAS by product and manufacturer, else by idShort', () => {
    expect(aasHeading(aas)).toEqual({ title: 'DoorCloser', subtitle: undefined })
    expect(
      aasHeading({
        ...aas,
        nameplate: [
          { key: 'manufacturer', label: 'Hersteller', value: 'Beispiel GmbH' },
          { key: 'productDesignation', label: 'Produktbezeichnung', value: 'TS 4000' },
        ],
      }),
    ).toEqual({ title: 'TS 4000', subtitle: 'Beispiel GmbH' })
    // Link not confirmed yet: empty ids fall through to the generic title.
    expect(aasHeading({ ...aas, idShort: '', aasId: '' }).title).toBe('Verwaltungsschale')
  })
  it('picks up to four key facts in a fixed order', () => {
    const f = (key: string, value = key) => ({ key, label: key, value })
    const facts = keyFacts({ ...aas, nameplate: [f('orderCode'), f('manufacturer'), f('serialNumber'), f('productType'), f('articleNumber'), f('yearOfConstruction')] })
    expect(facts.map((x) => x.key)).toEqual(['productType', 'serialNumber', 'yearOfConstruction', 'articleNumber'])
    const idta = keyFacts({ ...aas, nameplate: [f('SerialNumber'), f('YearOfConstruction')] })
    expect(idta.map((x) => x.key)).toEqual(['SerialNumber', 'YearOfConstruction'])
  })
  it('names IFC classes in German', () => {
    expect(className(IFC + 'IfcDoor')).toBe('Tür')
    expect(classPlural(IFC + 'IfcDoor')).toBe('Türen')
    expect(className(IFC + 'IfcDoorGATE')).toBe('Tür')
    expect(className(IFC + 'IfcBearing')).toBe('Bearing')
    expect(className('https://gaeco.ekkodale.com/ontology/mont#AASResource')).toBe('AASResource')
  })
  it('drops the element id of authoring tool names', () => {
    expect(elementName('TU DF 1 - Haustüre:DL - 900 x 2175:2449829')).toBe('TU DF 1 - Haustüre · DL - 900 x 2175')
    expect(elementName('Tisch 1200x800:Tisch 1200x800:2451266')).toBe('Tisch 1200x800')
    expect(elementName('Pumpe P1')).toBe('Pumpe P1')
    expect(elementName('4711')).toBe('4711')
    expect(modelId('TU DF 1 - Haustüre:DL - 900 x 2175:2449829')).toBe('2449829')
    expect(modelId('Pumpe P1')).toBeUndefined()
    expect(modelId('4711')).toBeUndefined()
  })
  it('does not name absurdly long class labels', () => {
    expect(className(IFC + 'Ifc' + 'X'.repeat(30_000) + 'a')).toHaveLength(30_001)
  })
  it('locates an element in storey and space', () => {
    const e = (id: string) => ({ id, name: id, classification: '', hasAas: false })
    const tree = { buildingId: 'b', storeys: [{ id: 's', name: 'EG', elements: [e('1')], spaces: [{ id: 'r', name: 'Flur', elements: [e('2')] }] }] }
    expect(locate(tree, '1')).toEqual({ storey: 'EG' })
    expect(locate(tree, '2')).toEqual({ storey: 'EG', space: 'Flur' })
    expect(locate(tree, 'x')).toEqual({})
  })
  it('takes the last segment of a classification URI', () => {
    expect(classLabel('https://identifier.buildingsmart.org/uri/buildingsmart/ifc/4.3/class/IfcDoor')).toBe('IfcDoor')
    expect(classLabel('https://gaeco.ekkodale.com/ontology/mont#AASResource')).toBe('AASResource')
    expect(classLabel(undefined)).toBe('')
  })
  it('accepts only .aasx files', () => {
    expect(isAasxFile(new File([''], 'a.AASX'))).toBe(true)
    expect(isAasxFile(new File([''], 'a.zip'))).toBe(false)
  })
  it('flattens storey and space elements', () => {
    const e = (id: string) => ({ id, name: id, classification: '', hasAas: false })
    expect(
      allElements({ buildingId: 'b', storeys: [{ id: 's', name: 's', elements: [e('1')], spaces: [{ id: 'r', name: 'r', elements: [e('2')] }] }] }).map((x) => x.id),
    ).toEqual(['1', '2'])
  })
})
