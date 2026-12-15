// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import { useRef, useState } from 'react'
import { useQueryClient, type QueryKey } from '@tanstack/react-query'
import { API_BASE } from '../../api/client'
import ProgressSnackbar from './ProgressSnackbar'
import { GERMAN_PROGRESS_TEXTS, type ProgressActivity } from './progressBoard'
import { useProgressHub, type StreamProgress } from './useProgressHub'

type Source = { busy: string; done: string; refetch: QueryKey[] }

/** The streams of the server's progress hub, in the order of the snackbar. */
const SOURCES: Record<string, Source> = {
  graph: {
    busy: 'Gebäudegraph wird gelesen',
    done: 'Gebäudegraph gelesen',
    refetch: [['tree'], ['buildings'], ['buildingAas'], ['search'], ['aas'], ['viewer'], ['setup']],
  },
  usecases: { busy: 'Use Cases werden gelesen', done: 'Use Cases gelesen', refetch: [['setup']] },
  ontology: { busy: 'Ontologien werden gelesen', done: 'Ontologien gelesen', refetch: [['setup']] },
  access: { busy: 'Rechte werden gelesen', done: 'Rechte gelesen', refetch: [['setup']] },
}

const ORDER = Object.keys(SOURCES)

const isBusy = (p: StreamProgress) => p.pending > 0 || p.rereading || p.retrying

const activityOf = (p: StreamProgress, source: Source): ProgressActivity => ({
  id: p.source,
  kind: 'consume',
  title: p.retrying ? `${source.busy} – hängt` : p.rereading ? `${source.busy} (von vorn)` : source.busy,
  left: p.pending,
  position: p.applied,
  doneTitle: source.done,
  error: p.retrying || undefined,
})

/**
 * What the AASX server reads, from its own progress hub: one line per stream while it catches up.
 * Once a stream is through, the queries that show its data are reloaded.
 */
export function AasxProgressSnackbar() {
  const queryClient = useQueryClient()
  const [activities, setActivities] = useState<ProgressActivity[]>([])
  const seen = useRef(new Map<string, StreamProgress>())

  useProgressHub(`${API_BASE}/hubs/progress`, (streams) => {
    const next: ProgressActivity[] = []
    for (const p of [...streams].sort((a, b) => ORDER.indexOf(a.source) - ORDER.indexOf(b.source))) {
      const source = SOURCES[p.source]
      if (!source) continue
      const previous = seen.current.get(p.source)
      seen.current.set(p.source, p)
      if (isBusy(p)) {
        next.push(activityOf(p, source))
        continue
      }
      // Through: a small change shows only in a moved read position.
      if (previous && (isBusy(previous) || previous.applied !== p.applied))
        for (const queryKey of source.refetch) void queryClient.invalidateQueries({ queryKey })
    }
    setActivities(next)
  })

  return <ProgressSnackbar activities={activities} texts={GERMAN_PROGRESS_TEXTS} locale="de-DE" />
}
