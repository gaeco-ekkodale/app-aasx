// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import { HttpTransportType, HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { useEffect, useRef } from 'react'

/** How far the service is with one stream it reads (one entry of ProgressChanged). */
export type StreamProgress = {
  /** usecases, graph, ontology or access. */
  source: string
  /** Messages not applied yet; 0 when caught up. */
  pending: number
  /** The read position the projection saved. */
  applied: number
  /** Not set: the graph stream covers every use case assigned to the app. */
  subjectId: string | null
  /** True while reading keeps failing and is retried. */
  retrying: boolean
  /** True while the stream is read again from its start. */
  rereading: boolean
}

/**
 * Follows the progress hub of the AASX server: `onProgress` gets every stream on connecting and
 * whenever it changed. The connection carries no token (counts and ids only); without the hub the
 * app works, the user only sees no progress.
 */
export function useProgressHub(hubUrl: string, onProgress: (progress: StreamProgress[]) => void) {
  const onProgressRef = useRef(onProgress)

  useEffect(() => {
    onProgressRef.current = onProgress
  })

  useEffect(() => {
    // The in-browser fake API (npm run dev:mock) has no hub.
    if (import.meta.env.VITE_USE_MOCK === 'true') return
    let abandoned = false
    // Web sockets without credentials: the service answers any origin with a wildcard.
    const connection = new HubConnectionBuilder()
      .withUrl(hubUrl, { withCredentials: false, transport: HttpTransportType.WebSockets })
      .configureLogging(LogLevel.Warning)
      .withAutomaticReconnect()
      .build()

    connection.on('ProgressChanged', (progress: StreamProgress[]) => onProgressRef.current(progress))
    connection.start().catch((error) => {
      // Stopping a connection that is still starting rejects the start.
      if (!abandoned) console.warn('AASX progress unavailable:', error)
    })

    return () => {
      abandoned = true
      void connection.stop()
    }
  }, [hubUrl])
}
