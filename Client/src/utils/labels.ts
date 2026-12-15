// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import type { BuildingTree, Element, ElementAas, UploadStatus } from '../types'

/** Last segment of a classification URI: ".../class/IfcDoor" -> "IfcDoor". */
export function classLabel(classification: string | null | undefined): string {
  if (!classification) return ''
  const trimmed = classification.replace(/[/#]+$/, '')
  return trimmed.split(/[/#]/).pop() ?? trimmed
}

// German names of the IFC classes an AAS is typically attached to: [singular, plural].
const IFC_NAMES: Record<string, [string, string]> = {
  Actuator: ['Aktor', 'Aktoren'],
  AirTerminal: ['Luftauslass', 'Luftauslässe'],
  Alarm: ['Melder', 'Melder'],
  Beam: ['Träger', 'Träger'],
  Boiler: ['Kessel', 'Kessel'],
  BuildingElementProxy: ['Sonstiges Bauteil', 'Sonstige Bauteile'],
  Chiller: ['Kältemaschine', 'Kältemaschinen'],
  Chimney: ['Schornstein', 'Schornsteine'],
  Column: ['Stütze', 'Stützen'],
  Controller: ['Regler', 'Regler'],
  Covering: ['Bekleidung', 'Bekleidungen'],
  CurtainWall: ['Vorhangfassade', 'Vorhangfassaden'],
  DistributionBoard: ['Verteiler', 'Verteiler'],
  Door: ['Tür', 'Türen'],
  ElectricAppliance: ['Elektrogerät', 'Elektrogeräte'],
  Element: ['Bauteil', 'Bauteile'],
  Fan: ['Ventilator', 'Ventilatoren'],
  FireSuppressionTerminal: ['Löschanlage', 'Löschanlagen'],
  FlowMeter: ['Zähler', 'Zähler'],
  Footing: ['Fundament', 'Fundamente'],
  FurnishingElement: ['Einrichtung', 'Einrichtung'],
  Furniture: ['Möbel', 'Möbel'],
  Lamp: ['Lampe', 'Lampen'],
  LightFixture: ['Leuchte', 'Leuchten'],
  Member: ['Stab', 'Stäbe'],
  Outlet: ['Steckdose', 'Steckdosen'],
  Pile: ['Pfahl', 'Pfähle'],
  Plate: ['Platte', 'Platten'],
  Pump: ['Pumpe', 'Pumpen'],
  Railing: ['Geländer', 'Geländer'],
  Ramp: ['Rampe', 'Rampen'],
  Roof: ['Dach', 'Dächer'],
  SanitaryTerminal: ['Sanitärobjekt', 'Sanitärobjekte'],
  Sensor: ['Sensor', 'Sensoren'],
  ShadingDevice: ['Sonnenschutz', 'Sonnenschutz'],
  Slab: ['Decke', 'Decken'],
  Space: ['Raum', 'Räume'],
  SpaceHeater: ['Heizkörper', 'Heizkörper'],
  Stair: ['Treppe', 'Treppen'],
  StairFlight: ['Treppenlauf', 'Treppenläufe'],
  SwitchingDevice: ['Schalter', 'Schalter'],
  Tank: ['Behälter', 'Behälter'],
  TransportElement: ['Aufzug', 'Aufzüge'],
  UnitaryEquipment: ['Klimagerät', 'Klimageräte'],
  Valve: ['Ventil', 'Ventile'],
  Wall: ['Wand', 'Wände'],
  WallStandardCase: ['Wand', 'Wände'],
  Window: ['Fenster', 'Fenster'],
}

function ifcName(classification: string | null | undefined): [string, string] | undefined {
  const label = classLabel(classification)
  // IFC class names are short; the length cap keeps the suffix regex below linear in practice.
  if (!label.startsWith('Ifc') || label.length > 80) return undefined
  const base = label.slice(3)
  // Predefined types carry their enum value as upper-case suffix: IfcDoorGATE -> Door.
  return IFC_NAMES[base] ?? IFC_NAMES[base.replace(/[A-Z_]{2,}$/, '')]
}

/** German class name for people: "IfcDoor" -> "Tür"; unknown classes without the "Ifc" prefix. */
export function className(classification: string | null | undefined): string {
  const label = classLabel(classification)
  return ifcName(classification)?.[0] ?? label.replace(/^Ifc/, '')
}

/** Plural of className, for groups in the tree: "Türen". */
export function classPlural(classification: string | null | undefined): string {
  return ifcName(classification)?.[1] ?? className(classification)
}

/**
 * Readable element name. Authoring tools export "Family:Type:ElementId", e.g.
 * "TU DF 1 - Haustüre:DL - 900 x 2175:2449829" -> "TU DF 1 - Haustüre · DL - 900 x 2175":
 * the numeric id goes, a type named like its family is shown once.
 */
export function elementName(name: string | null | undefined): string {
  if (!name) return ''
  const parts = name.split(':').map((p) => p.trim()).filter(Boolean)
  if (parts.length > 1 && /^\d+$/.test(parts[parts.length - 1])) parts.pop()
  const unique = parts.filter((p, i) => i === 0 || p !== parts[i - 1])
  return unique.join(' · ') || name
}

/**
 * The element id of the authoring tool that elementName drops ("…:2449829" -> "2449829"); often
 * the only thing that tells two doors of the same type apart.
 */
export function modelId(name: string | null | undefined): string | undefined {
  const last = name?.split(':').pop()?.trim()
  return name?.includes(':') && last && /^\d+$/.test(last) ? last : undefined
}

/** German text per upload result (POST /api/elements/{id}/aasx). */
export const STATUS_TEXT: Record<UploadStatus | 'error', { title: string; text: string; tone: 'ok' | 'info' | 'error' }> = {
  created: {
    title: 'AAS angelegt',
    text: 'Die Verwaltungsschale wurde in BaSyx abgelegt und mit dem Bauteil verknüpft.',
    tone: 'ok',
  },
  updated: {
    title: 'AAS aktualisiert',
    text: 'Die Verwaltungsschale gab es schon; sie wurde durch den neuen Inhalt ersetzt.',
    tone: 'ok',
  },
  linked: {
    title: 'AAS verknüpft',
    text: 'Die Verwaltungsschale lag bereits in BaSyx und ist jetzt zusätzlich mit diesem Bauteil verknüpft.',
    tone: 'ok',
  },
  unchanged: {
    title: 'Keine Änderung',
    text: 'Gleicher Inhalt und Verknüpfung bestehen bereits - es war nichts zu tun.',
    tone: 'info',
  },
  restored: {
    title: 'AAS wiederhergestellt',
    text: 'Ein ausstehendes Entfernen ist aufgehoben; die Verwaltungsschale bleibt in BaSyx und mit dem Bauteil verknüpft.',
    tone: 'ok',
  },
  error: { title: 'Fehler beim Hochladen', text: '', tone: 'error' },
}

/** All elements of a tree, flat (storey elements and space elements). */
export function allElements(tree: BuildingTree | undefined): Element[] {
  if (!tree) return []
  return tree.storeys.flatMap((s) => [...s.elements, ...s.spaces.flatMap((sp) => sp.elements)])
}

export function findElement(tree: BuildingTree | undefined, id: string | null): Element | undefined {
  if (!id) return undefined
  return allElements(tree).find((e) => e.id === id)
}

/** Storey and space an element of the tree sits in. */
export function locate(tree: BuildingTree | undefined, id: string | null): { storey?: string; space?: string } {
  for (const storey of tree?.storeys ?? []) {
    if (storey.elements.some((e) => e.id === id)) return { storey: storey.name }
    const space = storey.spaces.find((sp) => sp.elements.some((e) => e.id === id))
    if (space) return { storey: storey.name, space: space.name }
  }
  return {}
}

/** Number of elements with an AAS below a node. */
export const countAas = (elements: Element[]) => elements.filter((e) => e.hasAas).length

const nameplateValue = (aas: ElementAas, ...keys: string[]) =>
  aas.nameplate.find((f) => keys.includes(f.key) && f.value.trim())?.value.trim()

/**
 * Heading of an AAS: product designation as title and manufacturer as subtitle, so that several
 * AAS at one element (door leaf, door closer, lock cylinder) can be told apart; else the idShort.
 */
export function aasHeading(aas: ElementAas): { title: string; subtitle?: string } {
  const designation = nameplateValue(aas, 'productDesignation', 'ManufacturerProductDesignation')
  const manufacturer = nameplateValue(aas, 'manufacturer', 'ManufacturerName')
  return {
    // || on purpose: an AAS whose link the graph has not confirmed yet comes with aasId ''.
    title: designation || manufacturer || aas.idShort || aas.aasId || 'Verwaltungsschale',
    subtitle: designation ? manufacturer : undefined,
  }
}

// The nameplate values that tell one product from another, in this order: the service's camelCase
// key and the IDTA 02006 idShort (kept when the nameplate arrives as submodel elements).
const KEY_FACTS = [
  ['productType', 'ManufacturerProductType'],
  ['serialNumber', 'SerialNumber'],
  ['yearOfConstruction', 'YearOfConstruction'],
  ['articleNumber', 'ManufacturerArticleNumber'],
  ['orderCode', 'ManufacturerOrderCode', 'OrderCodeOfManufacturer'],
]

/** Up to four nameplate fields for the summary of an AAS. */
export function keyFacts(aas: ElementAas) {
  return KEY_FACTS.map((keys) => aas.nameplate.find((f) => keys.includes(f.key) && f.value.trim()))
    .filter((f): f is NonNullable<typeof f> => !!f)
    .slice(0, 4)
}

export const isAasxFile = (file: File) => /\.aasx$/i.test(file.name)
