// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import { useQuery } from '@tanstack/react-query'
import { searchElements } from '../api/aasx'
import type { Element } from '../types'
import { ErrorBox, Hint, Spinner } from '../shared/ui'
import { useUseCase } from '../shared/useCase'
import { ElementRow } from './ElementTree'

/**
 * Search by name, class or IFC GlobalId (GET /api/elements/search). Without a building the search
 * covers every element of the use case that accepts an AAS.
 */
export function SearchResults({
  buildingId,
  query,
  selectedId,
  onSelect,
}: {
  buildingId: string | null
  query: string
  selectedId: string | null
  onSelect: (element: Element) => void
}) {
  const useCase = useUseCase()
  const { data, isLoading, error } = useQuery({
    queryKey: ['search', buildingId, query, useCase],
    queryFn: () => searchElements(useCase, buildingId, query),
  })

  if (isLoading) return <Spinner label="Suche…" />
  if (error) return <ErrorBox error={error} prefix="Suche fehlgeschlagen" />
  if (!data?.length) return <Hint>Keine Elemente zu „{query}“ gefunden.</Hint>

  return (
    <ul className="py-1 text-sm" role="tree" aria-label="Suchergebnisse">
      {data.map((el) => (
        <ElementRow
          key={el.id}
          element={el}
          selected={el.id === selectedId}
          onSelect={onSelect}
          subtitle={[el.storeyName, el.spaceName].filter(Boolean).join(' / ')}
          showModelId
        />
      ))}
    </ul>
  )
}
