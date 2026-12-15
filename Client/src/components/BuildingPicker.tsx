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
import { getBuildings } from '../api/aasx'
import { useUseCase } from '../shared/useCase'

/** Building selection (GET /api/buildings). */
export function BuildingPicker({
  selectedId,
  onSelect,
}: {
  selectedId: string | null
  onSelect: (id: string | null) => void
}) {
  const useCase = useUseCase()
  const { data, isLoading, error } = useQuery({ queryKey: ['buildings', useCase], queryFn: () => getBuildings(useCase) })
  const buildings = [...(data ?? [])].sort((a, b) => a.name.localeCompare(b.name, 'de'))

  return (
    <label className="flex items-center gap-2 text-sm">
      <span className="text-gray-600">Gebäude</span>
      <select
        className="min-w-64 rounded-md border border-gray-300 bg-white px-2 py-1.5 text-sm disabled:bg-gray-50"
        value={selectedId ?? ''}
        disabled={isLoading || !!error}
        onChange={(e) => onSelect(e.target.value || null)}
        aria-label="Gebäude auswählen"
      >
        <option value="">
          {isLoading ? 'Lädt…' : error ? 'Gebäude konnten nicht geladen werden' : '– Gebäude wählen –'}
        </option>
        {buildings.map((b) => (
          <option key={b.id} value={b.id}>
            {b.name}
          </option>
        ))}
      </select>
    </label>
  )
}
