// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import type { AssignedUseCase } from '../types'

/** Choice among the use cases assigned to the app; shown only when there are several. */
export function UseCasePicker({
  useCases,
  selectedId,
  onSelect,
}: {
  useCases: AssignedUseCase[]
  selectedId: string | null
  onSelect: (id: string | null) => void
}) {
  if (useCases.length < 2) return null
  return (
    <label className="flex items-center gap-2 text-sm">
      <span className="text-gray-600">Use Case</span>
      <select
        className="min-w-48 rounded-md border border-gray-300 bg-white px-2 py-1.5 text-sm"
        value={selectedId ?? ''}
        onChange={(e) => onSelect(e.target.value || null)}
        aria-label="Use Case auswählen"
      >
        {!selectedId && <option value="">– Use Case wählen –</option>}
        {useCases.map((u) => (
          <option key={u.id} value={u.id}>
            {u.name}
          </option>
        ))}
      </select>
    </label>
  )
}
