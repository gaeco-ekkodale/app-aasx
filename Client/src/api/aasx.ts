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
  RemoveResult,
  SetupStatus,
  UploadResult,
} from '../types'
import { api, ApiError } from './client'
import {
  normalizeBuildingAas,
  normalizeBuildings,
  normalizeElementAas,
  normalizeElementAasList,
  normalizeElements,
  normalizeTree,
  normalizeUploadResult,
} from './normalize'

const enc = encodeURIComponent

/**
 * Every call names the use case it works in (`?useCase=`), one of those assigned to the app. Without
 * one the service takes the only assigned use case.
 */
const at = (useCase: string | null, path: string) =>
  useCase ? `${path}${path.includes('?') ? '&' : '?'}useCase=${enc(useCase)}` : path

/**
 * The use cases assigned to the app, the one in use, what the admin still has to set up there, and
 * what the user lacks for a check-in.
 */
export const getSetup = (useCase: string | null): Promise<SetupStatus> => api.get(at(useCase, '/api/setup'))

/** True when every requirement of the setup is met. */
export const isSetUp = (setup: SetupStatus | undefined) => !!setup && setup.requirements.every((r) => r.ok)

export const getBuildings = async (useCase: string): Promise<Building[]> =>
  normalizeBuildings(await api.get(at(useCase, '/api/buildings')))

export const getBuildingTree = async (useCase: string, buildingId: string): Promise<BuildingTree> =>
  normalizeTree(await api.get(at(useCase, `/api/buildings/${enc(buildingId)}/tree`)), buildingId)

/**
 * Elements that accept an AAS (the ontology decides which classifications do). With a building:
 * its IFC structure; without (null): the whole use case, including elements outside the IFC model.
 */
export const searchElements = async (useCase: string, buildingId: string | null, q: string): Promise<Element[]> =>
  normalizeElements(
    await api.get(at(useCase, `/api/elements/search?${buildingId ? `buildingId=${enc(buildingId)}&` : ''}q=${enc(q)}`)),
  )

/** Checks the .aasx in at the element, in the use case the service then checks is still assigned. */
export async function uploadAasx(useCase: string, elementId: string, file: File): Promise<UploadResult> {
  const form = new FormData()
  form.append('file', file, file.name)
  return normalizeUploadResult(await api.postForm(at(useCase, `/api/elements/${enc(elementId)}/aasx`), form))
}

/**
 * Removes the AAS from the element. Without other links the service also removes the AAS node
 * and the shell in BaSyx.
 */
export const removeAas = (useCase: string, elementId: string, aasNodeId: string): Promise<RemoveResult> =>
  api.delete(at(useCase, `/api/elements/${enc(elementId)}/aas/${enc(aasNodeId)}`))

/** One AAS node (mont:AASResource) with its live content; empty if the node is no AAS. */
export async function getAas(useCase: string, aasNodeId: string): Promise<ElementAas[]> {
  try {
    return [normalizeElementAas(await api.get(at(useCase, `/api/aas/${enc(aasNodeId)}`)), '')]
  } catch (e) {
    if (e instanceof ApiError && e.status === 404) return []
    throw e
  }
}

/** The AAS linked to an element (usually one); empty if there is none. */
export async function getElementAas(useCase: string, elementId: string): Promise<ElementAas[]> {
  try {
    return normalizeElementAasList(await api.get(at(useCase, `/api/elements/${enc(elementId)}/aas`)), elementId)
  } catch (e) {
    if (e instanceof ApiError && e.status === 404) return []
    throw e
  }
}

/**
 * Every element of a building with its AAS. No view uses it since the "Bauteile mit AAS" tab was
 * folded into the tree filter; kept for the planned overview page (products per building).
 */
export const getBuildingAas = async (useCase: string, buildingId: string): Promise<BuildingAasEntry[]> =>
  normalizeBuildingAas(await api.get(at(useCase, `/api/buildings/${enc(buildingId)}/aas`)))

/** API path of a file inside an AAS: GET /api/aas/{aasNodeId}/files/{*path}. */
export function documentPath(aasNodeId: string, doc: AasDocument): string {
  if (doc.url) return doc.url
  // Keep the slashes of the catch-all path; encode each segment on its own.
  const path = (doc.path ?? '').replace(/^\/+/, '').split('/').map(enc).join('/')
  return `/api/aas/${enc(aasNodeId)}/files/${path}`
}

/** The file through the service's proxy, in the use case; an external file (http/https) as it is. */
export function fetchDocument(useCase: string, aasNodeId: string, doc: AasDocument): Promise<Blob> {
  const path = documentPath(aasNodeId, doc)
  return api.blob(/^https?:\/\//i.test(path) ? path : at(useCase, path))
}
