// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

// DTOs of the AASX service REST API (docs/developer/02-interfaces.md, "REST API"). The contract
// names the fields, not every shape; where it leaves room, the API layer (api/aasx.ts)
// normalises what comes back so the components only ever see these types.

/** GET /api/buildings */
export interface Building {
  id: string
  name: string
}

/** An IFC element (door, luminaire, ...) that an AAS can be attached to. */
export interface Element {
  id: string
  name: string
  /** Full classification URI, e.g. https://identifier.buildingsmart.org/.../IfcDoor */
  classification: string
  ifcGlobalId?: string | null
  hasAas: boolean
  /** Only in search results: where the element sits. */
  storeyName?: string | null
  spaceName?: string | null
}

export interface Space {
  id: string
  name: string
  elements: Element[]
}

export interface Storey {
  id: string
  name: string
  spaces: Space[]
  /** Elements contained directly in the storey (not in a space). */
  elements: Element[]
}

/** GET /api/buildings/{buildingId}/tree */
export interface BuildingTree {
  buildingId: string
  storeys: Storey[]
}

export type UploadStatus = 'created' | 'updated' | 'linked' | 'unchanged' | 'restored'

/** POST /api/elements/{elementId}/aasx */
export interface UploadResult {
  status: UploadStatus
  aasId: string
  globalAssetId?: string | null
  /** Graph node id of the AAS (uuidv5 of the aasId). */
  nodeId: string
}

/** Answer of DELETE /api/elements/{elementId}/aas/{aasNodeId}. */
export interface RemoveResult {
  nodeId: string
  aasId?: string | null
  /** The AAS had no other link: node removed from the graph. */
  nodeDeleted: boolean
  /** pending (deleted in BaSyx once the router has applied the removal) | none */
  basyxAction: string
}

/** One line of the digital nameplate (IDTA 02006). */
export interface NameplateField {
  /** idShort, e.g. ManufacturerName */
  key: string
  /** Display label (German if known, else the idShort). */
  label: string
  value: string
}

/** One document of the handover documentation (IDTA 02004). */
export interface AasDocument {
  title: string
  documentClass?: string | null
  language?: string | null
  contentType?: string | null
  fileName?: string | null
  /** File path inside the AAS, for GET /api/aas/{aasNodeId}/files/{*path}. */
  path?: string | null
  /** Ready-made URL (absolute, or relative to the API) - wins over path. */
  url?: string | null
}

/** One AAS linked to an element - GET /api/elements/{elementId}/aas returns all of them. */
export interface ElementAas {
  elementId: string
  /** Graph node id of the AAS. */
  nodeId: string
  aasId: string
  globalAssetId?: string | null
  idShort?: string | null
  aasEndpoint?: string | null
  contentHash?: string | null
  /** Opens the AAS in the BaSyx Web UI; null when the service has no BaSyx UI configured. */
  basyxViewerUrl?: string | null
  /** False when BaSyx could not deliver the content (then `error` says why). */
  available: boolean
  error?: string | null
  /** A removal waits for the router; until then the link stays. */
  removalPending?: boolean
  nameplate: NameplateField[]
  documents: AasDocument[]
}

/** GET /api/buildings/{buildingId}/aas - one element with its AAS. */
export interface BuildingAasEntry {
  elementId: string
  elementName: string
  classification?: string | null
  ifcGlobalId?: string | null
  storeyName?: string | null
  spaceName?: string | null
  nodeId: string
  aasId: string
  globalAssetId?: string | null
  idShort?: string | null
}

/** One thing the admin has to set up before the app can work (GET /api/setup). */
export interface SetupRequirement {
  key: 'use-case' | 'model' | 'aas-write' | 'element-read' | string
  title: string
  detail: string
  ok: boolean
}

/** A use case assigned to the app (in PlatformConfig); the name is the id while it is not known. */
export interface AssignedUseCase {
  id: string
  name: string
}

/**
 * GET /api/setup?useCase=: what the app needs from the platform. The app creates neither use cases
 * nor rights; the admin assigns and grants them and this tells what is missing.
 */
export interface SetupStatus {
  /**
   * The use case in use: the one asked for, or the only one assigned. choose: several are assigned
   * and none was asked for; not-assigned: the one asked for is not assigned; listing: the service
   * does not know yet which are assigned.
   */
  useCase: { id: string | null; name: string | null; state: 'ok' | 'listing' | 'missing' | 'choose' | 'not-assigned' }
  /** The use cases assigned to the app, ordered by name. */
  useCases: AssignedUseCase[]
  /** Every projection of the service has read up to the end. */
  caughtUp: boolean
  requirements: SetupRequirement[]
  /** What the signed-in user lacks for uploading and removing an AAS. */
  user: { canCheckIn: boolean; missing: string[] }
}
