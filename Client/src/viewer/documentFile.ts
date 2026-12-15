// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import type { FileRef } from '../plugin/props'
import type { OpenDocument } from './documentViewerContext'

/**
 * The document as a file with a new blob: URL, which the caller revokes. The blob URL gets the
 * origin of the host page, so the content type the manufacturer declared is not trusted: a PDF must
 * have a PDF header and is typed as PDF, anything else is typed as octet-stream, so a browser never
 * renders it as HTML or SVG. Rejects when a PDF is no PDF.
 */
export async function documentFile(document: OpenDocument): Promise<FileRef> {
  const pdf = document.format === 'pdf'
  if (pdf && !(await isPdfFile(document.blob))) throw new Error('Die Datei ist kein PDF.')
  const type = pdf ? 'application/pdf' : 'application/octet-stream'
  return {
    url: URL.createObjectURL(new Blob([document.blob], { type })),
    title: document.title,
    format: document.format,
    mimeType: pdf ? type : document.blob.type || undefined,
  }
}

/** PDF files start with "%PDF-" within their first 1024 bytes. */
async function isPdfFile(blob: Blob) {
  const head = new Uint8Array(await blob.slice(0, 1024).arrayBuffer())
  return new TextDecoder('latin1').decode(head).includes('%PDF-')
}

/**
 * Documents shown in the host's viewer bar (prop showFile). The app keeps owning each blob URL: it
 * revokes the one shown only after the bar shows the next file, or after removing it from the bar
 * when the app is done (`dispose`).
 */
export function viewerBarDocuments(showFile: (file: FileRef | null) => void) {
  let shown: string | undefined
  return {
    async open(document: OpenDocument) {
      const file = await documentFile(document)
      showFile(file)
      if (shown) URL.revokeObjectURL(shown)
      shown = file.url
    },
    dispose() {
      if (!shown) return
      showFile(null)
      URL.revokeObjectURL(shown)
      shown = undefined
    },
  }
}
