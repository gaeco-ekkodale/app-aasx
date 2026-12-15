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
import { Route, Routes, useSearchParams } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { getBuildingTree, isSetUp } from './api/aasx'
import { BuildingPicker } from './components/BuildingPicker'
import { ElementDetails } from './components/ElementDetails'
import { ElementTree } from './components/ElementTree'
import { SearchResults } from './components/SearchResults'
import { SetupPanel } from './components/SetupPanel'
import { UseCasePicker } from './components/UseCasePicker'
import { AasxProgressSnackbar } from './features/progress/AasxProgressSnackbar'
import { useHost } from './plugin/host'
import type { PluginProps } from './plugin/props'
import { PluginShell } from './shared/PluginShell'
import { DocumentViewerProvider } from './viewer/DocumentViewer'
import { ErrorBox, Hint, Spinner } from './shared/ui'
import { UseCaseContext, useSetup } from './shared/useCase'
import { allElements, countAas, findElement, locate } from './utils/labels'
import type { Element, SetupStatus } from './types'
import './index.css'

/** The last building, per use case: the buildings are nodes of the use case's graph. */
const lastBuildingKey = (useCase: string) => `aasx.lastBuilding.${useCase}`

function readLastBuilding(useCase: string): string | null {
  try {
    return window.localStorage.getItem(lastBuildingKey(useCase))
  } catch {
    return null
  }
}

function rememberBuilding(useCase: string, id: string | null) {
  try {
    if (id) window.localStorage.setItem(lastBuildingKey(useCase), id)
    else window.localStorage.removeItem(lastBuildingKey(useCase))
  } catch {
    // storage blocked - nothing to remember
  }
}

/**
 * Menu entry "AAS Check-in" - exposed via module federation as ./AasxApp. Left: building, search
 * and the storey/space/type/element tree (all elements or only those with an AAS); right: the
 * selected element, its AAS and the .aasx upload. The selected element is the host's selection (shared with
 * the viewers, ?node= in the URL); the building stays in the app's own query (?building=). A host
 * without selection gets the element as ?element=. With several use cases assigned to the app, the
 * header offers them; uploads and removals go to the use case chosen there.
 */
function AasxPage({ setup, useCase, onUseCase }: { setup: SetupStatus; useCase: string; onUseCase: (id: string | null) => void }) {
  const host = useHost()
  const [params, setParams] = useSearchParams()
  const buildingId = params.get('building') ?? readLastBuilding(useCase)
  const elementId = host.select ? (host.selection?.nodeId ?? null) : params.get('element')
  const [query, setQuery] = useState('')
  const [debounced, setDebounced] = useState('')
  const [onlyWithAas, setOnlyWithAas] = useState(false)
  // Search the whole use case instead of the building's IFC structure: reaches elements that are
  // not part of an IFC model (e.g. ASHRAE 223 equipment), as far as the ontology lets them take an AAS.
  const [searchAll, setSearchAll] = useState(false)
  // The element as last clicked (search results carry more than the tree knows, e.g. the storey).
  const [picked, setPicked] = useState<Element | null>(null)

  useEffect(() => {
    const t = setTimeout(() => setDebounced(query.trim()), 300)
    return () => clearTimeout(t)
  }, [query])

  useEffect(() => rememberBuilding(useCase, buildingId), [useCase, buildingId])

  const tree = useQuery({
    queryKey: ['tree', buildingId, useCase],
    queryFn: () => getBuildingTree(useCase, buildingId!),
    enabled: !!buildingId,
  })

  const update = (next: { building?: string | null; element?: string | null }) => {
    const p = new URLSearchParams(params)
    for (const [key, value] of Object.entries(next)) {
      if (value) p.set(key, value)
      else p.delete(key)
    }
    setParams(p, { replace: true })
  }

  const selectNode = (id: string | null, classification?: string | null) => {
    if (host.select) host.select(id ? { nodeId: id, classification: classification ?? undefined, useCaseId: useCase } : null)
    else update({ element: id })
  }

  const selectBuilding = (id: string | null) => {
    setPicked(null)
    setQuery('')
    if (host.select) {
      update({ building: id })
      host.select(null)
    } else update({ building: id, element: null })
  }
  const selectUseCase = (id: string | null) => {
    setPicked(null)
    setQuery('')
    if (host.select) {
      update({ building: null })
      host.select(null)
    } else update({ building: null, element: null })
    onUseCase(id)
  }
  const selectElement = (el: Element) => {
    setPicked(el)
    selectNode(el.id, el.classification)
  }

  // The tree is the fresher source for hasAas (it is invalidated after an upload).
  const selected: Element | undefined =
    findElement(tree.data, elementId) ?? (picked && picked.id === elementId ? picked : undefined)

  const elements = allElements(tree.data)
  const withAas = countAas(elements)
  const searching = debounced.length >= 2

  return (
    <>
      <header className="flex flex-wrap items-center gap-x-4 gap-y-2 border-b border-gray-200 bg-white px-4 py-2.5">
        <h1 className="text-base font-semibold text-gray-900">AAS Check-in</h1>
        <UseCasePicker useCases={setup.useCases} selectedId={useCase} onSelect={selectUseCase} />
        <BuildingPicker selectedId={buildingId} onSelect={selectBuilding} />
      </header>

      <DocumentViewerProvider viewerBar>
        {(pane) => (
          // Breakpoint classes in exclusive pairs (max-md: / md:), see index.css.
          <main className="flex min-h-0 flex-1 max-md:flex-col max-md:overflow-y-auto md:overflow-hidden">
            <aside className="flex shrink-0 flex-col border-gray-200 bg-white max-md:max-h-[45vh] max-md:w-full max-md:border-b md:border-r md:max-2xl:w-72 2xl:w-96">
              {!buildingId ? (
                <Hint>Bitte zuerst ein Gebäude auswählen.</Hint>
              ) : (
                <>
                  <div className="space-y-2 border-b border-gray-100 p-3">
                    <input
                      type="search"
                      value={query}
                      onChange={(e) => setQuery(e.target.value)}
                      placeholder="Bauteil suchen (Name, Klasse, GlobalId)…"
                      className="w-full rounded-md border border-gray-300 px-2.5 py-1.5 text-sm"
                      aria-label="Bauteil suchen"
                    />
                    {searching && (
                      <label className="flex items-center gap-1 text-xs text-gray-600">
                        <input type="checkbox" checked={searchAll} onChange={(e) => setSearchAll(e.target.checked)} />
                        In allen Gebäuden suchen
                      </label>
                    )}
                    {!searching && (
                      <div className="flex rounded-md bg-gray-100 p-0.5 text-sm" role="radiogroup" aria-label="Bauteile filtern">
                        {(
                          [
                            [false, `Alle${tree.data ? ` (${elements.length})` : ''}`],
                            [true, `Mit AAS${tree.data ? ` (${withAas})` : ''}`],
                          ] as [boolean, string][]
                        ).map(([value, label]) => (
                          <button
                            key={String(value)}
                            type="button"
                            role="radio"
                            aria-checked={onlyWithAas === value}
                            onClick={() => setOnlyWithAas(value)}
                            className={`flex-1 rounded px-2.5 py-1 font-medium ${
                              onlyWithAas === value ? 'bg-white text-gray-900 shadow-sm' : 'text-gray-600 hover:text-gray-900'
                            }`}
                          >
                            {label}
                          </button>
                        ))}
                      </div>
                    )}
                  </div>
                  <div className="min-h-0 flex-1 overflow-y-auto">
                    {searching ? (
                      <SearchResults buildingId={searchAll ? null : buildingId} query={debounced} selectedId={elementId} onSelect={selectElement} />
                    ) : tree.isLoading ? (
                      <Spinner />
                    ) : tree.error ? (
                      <ErrorBox error={tree.error} prefix="Struktur konnte nicht geladen werden" />
                    ) : tree.data ? (
                      <ElementTree key={String(onlyWithAas)} tree={tree.data} selectedId={elementId} onSelect={selectElement} onlyWithAas={onlyWithAas} />
                    ) : null}
                  </div>
                </>
              )}
            </aside>

            <section className="min-w-0 flex-1 md:overflow-y-auto">
              {!buildingId ? null : selected ? (
                <ElementDetails
                  key={selected.id}
                  element={selected}
                  buildingId={buildingId}
                  location={locate(tree.data, selected.id)}
                  setup={setup}
                />
              ) : elementId && tree.isLoading ? (
                <Spinner />
              ) : (
                <div className="flex h-full items-center justify-center p-8 text-center text-sm text-gray-400">
                  {elementId
                    ? 'Das Bauteil ist in diesem Gebäude nicht (mehr) bekannt.'
                    : 'Links ein Bauteil auswählen, um seine Verwaltungsschale (AAS) hochzuladen oder anzusehen.'}
                </div>
              )}
            </section>
            {pane}
          </main>
        )}
      </DocumentViewerProvider>
    </>
  )
}

/**
 * The app once the platform is set up for it in the use case in use; until then what the admin has
 * to grant, and the choice among several assigned use cases.
 */
function AasxGate() {
  const host = useHost()
  const { setup, choose } = useSetup({ initial: host.selection?.useCaseId })
  if (setup.isLoading) return <Spinner label="Einrichtung wird geprüft…" />
  if (setup.error) return <ErrorBox error={setup.error} prefix="Der AASX-Dienst ist nicht erreichbar" />
  if (!setup.data) return null
  const useCase = setup.data.useCase.state === 'ok' ? setup.data.useCase.id : null
  if (!useCase || !isSetUp(setup.data)) return <SetupPanel setup={setup.data} onUseCase={choose} />
  return (
    <UseCaseContext.Provider value={useCase}>
      <AasxPage key={useCase} setup={setup.data} useCase={useCase} onUseCase={choose} />
    </UseCaseContext.Provider>
  )
}

export default function AasxApp(props: PluginProps) {
  return (
    <PluginShell host={props}>
      <Routes>
        <Route path="/*" element={<AasxGate />} />
      </Routes>
      <AasxProgressSnackbar />
    </PluginShell>
  )
}
