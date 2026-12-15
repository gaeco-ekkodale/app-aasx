// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import type { ComponentType } from 'react'

// The props the PluginHost passes to an app and to a viewer (gaeco v3, S2). Read them defensively:
// a host without the viewer bar passes neither selection, select nor FileViewer, an older host no
// showFile.

export type SnackbarSeverity = 'success' | 'info' | 'warning' | 'error'

export type SnackbarContextType = (message: string, severity?: SnackbarSeverity, options?: Record<string, unknown>) => void

export type Selection = { nodeId: string; classification?: string; useCaseId?: string }

export type FileRef = { url: string; format?: string; mimeType?: string; title?: string }

/** A viewer the host can show; `formats` are the file formats it shows, e.g. pdf. */
export type ViewerInfo = { id: string; title: string; classifications: string[]; formats: string[] }

export type PluginProps = {
  showSnackbar?: SnackbarContextType
  /** What is selected, shared by the app and the viewers. */
  selection?: Selection | null
  /** Changes the selection; showViewers opens the viewer bar. */
  select?: (selection: Selection | null, options?: { showViewers?: boolean }) => void
  /** Shows a file in the matching format viewer (PDF, IFC …). */
  FileViewer?: ComponentType<{ file: FileRef }>
  /**
   * Opens the viewer bar on a tab with the file; the next file replaces it, null removes it. The
   * caller owns the URL and revokes a blob: URL only after replacing or removing it here.
   */
  showFile?: (file: FileRef | null) => void
  /** The viewers the user may open. */
  viewers?: ViewerInfo[]
}

/** A format viewer also gets the file. */
export type ViewerProps = PluginProps & { file?: FileRef }
