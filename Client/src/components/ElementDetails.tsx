// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import { useEffect, useState } from 'react'
import { type QueryClient, useQuery, useQueryClient } from '@tanstack/react-query'
import { getElementAas } from '../api/aasx'
import type { Element, ElementAas, RemoveResult, SetupStatus, UploadResult } from '../types'
import { Disclosure, ErrorBox, Fields, Spinner, outlinedButton } from '../shared/ui'
import { className, classLabel, elementName, modelId } from '../utils/labels'
import { AasPanel } from './AasPanel'
import { AasxUpload } from './AasxUpload'
import { UserGrants } from './SetupPanel'
import { useUseCase } from '../shared/useCase'

// After an upload or a removal the link changes once the graph has confirmed it (state event),
// which can take a moment; until then the AAS is polled for this long.
const CONFIRM_POLL_MS = 3_000
const CONFIRM_POLL_TRIES = 20

// since: dataUpdateCount when the change was sent; added / removed: node id of the AAS concerned.
type Awaiting = { since: number; added?: string; removed?: string }

// Waits for the AAS concerned: other AAS already at the element say nothing about it.
const isSettled = (awaiting: Awaiting, data: ElementAas[] | undefined) =>
  awaiting.removed
    ? !!data && !data.some((l) => l.nodeId === awaiting.removed)
    : !!data?.some((l) => l.nodeId === awaiting.added && l.aasId && l.available)

// The tree and the lists read the same projection as the AAS of the element.
function invalidateLists(queryClient: QueryClient, buildingId: string) {
  void queryClient.invalidateQueries({ queryKey: ['tree', buildingId] })
  // Prefix: also the search across all buildings (key ['search', null, query, useCase]).
  void queryClient.invalidateQueries({ queryKey: ['search'] })
}

/**
 * Right pane: the selected element and its AAS. The upload is the main action only while the
 * element has no AAS; after that it sits behind "AAS hinzufügen". Without the right to check in,
 * the AAS are read-only and the pane says which grants are missing.
 */
export function ElementDetails({
  element,
  buildingId,
  location,
  setup,
}: {
  element: Element
  buildingId: string
  /** Storey and space from the tree (search results bring their own). */
  location: { storey?: string; space?: string }
  setup: SetupStatus
}) {
  const canCheckIn = setup.user.canCheckIn
  const useCase = useUseCase()
  const queryClient = useQueryClient()
  const [awaiting, setAwaiting] = useState<Awaiting | null>(null)
  const [confirmed, setConfirmed] = useState<{ buildingId: string } | null>(null)
  const [adding, setAdding] = useState(false)

  const aas = useQuery({
    queryKey: ['aas', element.id, useCase],
    queryFn: () => getElementAas(useCase, element.id),
    refetchInterval: (q) => {
      if (!awaiting || isSettled(awaiting, q.state.data) || q.state.dataUpdateCount >= awaiting.since + CONFIRM_POLL_TRIES)
        return false
      return CONFIRM_POLL_MS
    },
  })

  const refresh = (await_?: { added?: string; removed?: string }) => {
    if (await_) setAwaiting({ since: (queryClient.getQueryState(['aas', element.id, useCase])?.dataUpdateCount ?? 0) + 1, ...await_ })
    void queryClient.invalidateQueries({ queryKey: ['aas', element.id] })
    invalidateLists(queryClient, buildingId)
  }

  // The tree and the lists read the same projection: reload them once more when the graph has
  // confirmed the change, otherwise they keep the AAS badge of a removed link (or miss a new one).
  const count = queryClient.getQueryState(['aas', element.id, useCase])?.dataUpdateCount ?? 0
  if (awaiting && count >= awaiting.since && (isSettled(awaiting, aas.data) || count >= awaiting.since + CONFIRM_POLL_TRIES)) {
    setAwaiting(null)
    setConfirmed({ buildingId })
  }
  useEffect(() => {
    if (confirmed) invalidateLists(queryClient, confirmed.buildingId)
  }, [confirmed, queryClient])

  const onUploaded = (result: UploadResult) => {
    setAdding(true) // keeps the upload result in view once the element counts as linked
    refresh(result.status !== 'unchanged' ? { added: result.nodeId } : undefined)
  }
  const onRemoved = (result: RemoveResult) => refresh({ removed: result.nodeId })

  // A removed AAS is hidden right away; the graph confirms the removal a moment later.
  const links = (aas.data ?? []).filter((l) => l.nodeId !== awaiting?.removed)
  const linked = aas.data ? links.length > 0 : element.hasAas

  const id = modelId(element.name)
  const where = [
    className(element.classification),
    location.storey ?? element.storeyName,
    location.space ?? element.spaceName,
    id && `ID ${id}`,
  ]
    .filter(Boolean)
    .join(' · ')
  const showUpload = canCheckIn && (adding || (!linked && !aas.isLoading))

  return (
    <div className="mx-auto max-w-4xl space-y-4 p-4">
      <section className="rounded-lg border border-gray-200 bg-white px-4 py-3 shadow-sm">
        <div className="flex flex-wrap items-start gap-3">
          <div className="min-w-0 flex-1">
            <h2 className="text-lg font-semibold text-gray-900" title={element.name}>
              {elementName(element.name)}
            </h2>
            <p className="text-sm text-gray-500">{where}</p>
          </div>
          {linked && canCheckIn && (
            <button type="button" onClick={() => setAdding((a) => !a)} aria-expanded={adding} className={outlinedButton}>
              {adding ? 'Fertig' : '+ AAS hinzufügen'}
            </button>
          )}
        </div>
        <div className="mt-2">
          <Disclosure summary="Technische Details">
            <Fields
              rows={[
                ['Name im Modell', element.name],
                ['IFC-Klasse', classLabel(element.classification) || '—'],
                ['IFC GlobalId', element.ifcGlobalId ?? '—'],
                ['Knoten-ID', <span className="font-mono text-xs">{element.id}</span>],
              ]}
            />
          </Disclosure>
        </div>
      </section>

      {showUpload && (
        <section className="rounded-lg border border-gray-200 bg-white p-4 shadow-sm">
          <h2 className="text-sm font-semibold text-gray-800">{linked ? 'Weitere Verwaltungsschale hinzufügen' : 'Verwaltungsschale hochladen'}</h2>
          <p className="mb-3 mt-0.5 text-sm text-gray-500">
            {linked
              ? 'Zum Beispiel für Türblatt, Türschließer und Schließzylinder. Lädst du dieselbe Verwaltungsschale erneut hoch, wird sie aktualisiert.'
              : 'Die .aasx-Datei des Herstellers mit Typenschild und Dokumenten.'}
          </p>
          <AasxUpload key={element.id} elementId={element.id} onUploaded={onUploaded} />
        </section>
      )}
      {!canCheckIn &&
        !aas.isLoading &&
        (linked ? (
          <UserGrants setup={setup} />
        ) : (
          <section className="space-y-3 rounded-lg border border-gray-200 bg-white p-4 shadow-sm">
            <h2 className="text-sm font-semibold text-gray-800">Noch keine Verwaltungsschale verknüpft</h2>
            <UserGrants setup={setup} />
          </section>
        ))}

      {aas.isLoading && <Spinner label="Verwaltungsschalen werden geladen…" />}
      {aas.error && <ErrorBox error={aas.error} prefix="Verwaltungsschalen konnten nicht geladen werden" />}
      {links.map((link, i) => (
        <AasPanel
          key={link.nodeId || link.aasId}
          aas={link}
          elementId={canCheckIn ? element.id : undefined}
          onRemoved={canCheckIn ? onRemoved : undefined}
          defaultOpen={i === 0}
        />
      ))}
      {!aas.isLoading && !aas.error && !links.length && awaiting && !awaiting.removed && (
        <p className="px-1 text-sm text-gray-500">
          Die Verknüpfung erscheint, sobald der Gebäudegraph sie bestätigt hat…
        </p>
      )}
    </div>
  )
}
