// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import { createContext, useContext } from 'react'

/** A document to show: fetched by the app with its token and handed over as a blob. */
export interface OpenDocument {
  title: string
  blob: Blob
  /** File extension without dot, e.g. "pdf"; picks the format viewer. */
  format?: string
}

interface DocumentViewer {
  /** True when a document of this format opens next to the content or in the viewer bar (a PDF always); else it is downloaded. */
  canShow: (format?: string) => boolean
  /** Shows the document next to the content or in the viewer bar; rejects when a PDF is no PDF. */
  open: (document: OpenDocument) => Promise<void>
}

export const DocumentViewerContext = createContext<DocumentViewer>({ canShow: () => false, open: async () => {} })

export const useDocumentViewer = () => useContext(DocumentViewerContext)
