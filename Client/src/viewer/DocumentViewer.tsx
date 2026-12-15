// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import { Component, useCallback, useEffect, useMemo, useRef, useState, type ReactNode, type SyntheticEvent } from 'react'
import { useHost } from '../plugin/host'
import type { FileRef } from '../plugin/props'
import { linkText, primaryButton, smallButton } from '../shared/ui'
import { documentFile, viewerBarDocuments } from './documentFile'
import { DocumentViewerContext, type OpenDocument } from './documentViewerContext'

/**
 * Shows documents of an AAS next to (`side`, below on narrow screens) or below (`stacked`) the
 * content: in the format viewer the host offers through its FileViewer prop, a PDF without one in
 * the browser's own viewer. With `viewerBar` and a host that offers showFile, PDFs and the formats
 * the host has a viewer for open in the host's viewer bar instead, other files download. The app
 * fetches the file with its own token and hands over a blob: URL, so the viewer needs neither the
 * AASX server nor a token. `children` receives the pane, null while no document is open in it.
 */
export function DocumentViewerProvider({
  children,
  layout = 'side',
  viewerBar = false,
}: {
  children: (pane: ReactNode) => ReactNode
  layout?: 'side' | 'stacked'
  viewerBar?: boolean
}) {
  const { FileViewer, showFile, viewers } = useHost()
  const [file, setFile] = useState<FileRef | null>(null)
  const toBar = viewerBar ? showFile : undefined
  const bar = useMemo(() => (toBar ? viewerBarDocuments(toBar) : null), [toBar])
  useEffect(() => () => bar?.dispose(), [bar])

  // The blob URL lives as long as its document is shown.
  useEffect(
    () => () => {
      if (file) URL.revokeObjectURL(file.url)
    },
    [file],
  )

  const canShow = useCallback(
    (format?: string) =>
      format === 'pdf' ||
      (bar ? !!format && !!viewers?.some((viewer) => viewer.formats.includes(format)) : !!FileViewer),
    [bar, viewers, FileViewer],
  )

  const open = useCallback(
    async (next: OpenDocument) => {
      if (bar) await bar.open(next)
      else setFile(await documentFile(next))
    },
    [bar],
  )
  const close = useCallback(() => setFile(null), [])

  const pane = file ? (
    <DocumentPane key={file.url} file={file} onClose={close} layout={layout}>
      {FileViewer ? (
        <ViewerBoundary
          fallback={(reason) =>
            file.format === 'pdf' ? (
              <BrowserPdf
                url={file.url}
                title={file.title ?? ''}
                note="Der Dateiviewer ist ausgefallen, das PDF wird im Browser angezeigt."
              />
            ) : (
              <Fallback url={file.url} reason={reason} />
            )
          }
        >
          <FileViewer file={file} />
        </ViewerBoundary>
      ) : (
        <BrowserPdf url={file.url} title={file.title ?? ''} />
      )}
    </DocumentPane>
  ) : null

  return <DocumentViewerContext.Provider value={{ canShow, open }}>{children(pane)}</DocumentViewerContext.Provider>
}

function DocumentPane({
  file,
  onClose,
  layout,
  children,
}: {
  file: FileRef
  onClose: () => void
  layout: 'side' | 'stacked'
  children: ReactNode
}) {
  const pane = useRef<HTMLElement>(null)

  // Where the pane sits below the content (narrow screens, stacked hosts) it would open out of
  // sight: bring it into view.
  useEffect(() => {
    if (layout === 'stacked' || !window.matchMedia('(min-width: 768px)').matches)
      pane.current?.scrollIntoView({ behavior: 'smooth', block: 'start' })
  }, [layout])

  return (
    <aside
      ref={pane}
      className={`flex shrink-0 flex-col border-gray-200 bg-white ${
        layout === 'side'
          ? 'max-md:h-[70vh] max-md:w-full max-md:border-t md:w-[40%] md:min-w-[360px] md:border-l'
          : 'h-[70vh] border-t'
      }`}
      aria-label="Dokument"
    >
      <header className="flex items-center gap-2 border-b border-gray-200 px-3 py-2">
        <h2 className="min-w-0 flex-1 truncate text-sm font-semibold text-gray-800" title={file.title}>
          {file.title}
        </h2>
        <a href={file.url} target="_blank" rel="noreferrer" className={`text-xs ${linkText}`}>
          In neuem Tab
        </a>
        <button type="button" onClick={onClose} className={smallButton}>
          Schließen
        </button>
      </header>
      <div className="flex min-h-0 flex-1 flex-col overflow-auto">{children}</div>
    </aside>
  )
}

/**
 * Without a format viewer from the host (or when it fails): the browser renders the PDF itself.
 * A sandbox would stop Chrome and Edge from showing PDFs at all, so instead a link inside the PDF
 * that navigates the frame away from the document is noticed and the document reloaded: no
 * foreign page appears inside gaeco.
 */
function BrowserPdf({ url, title, note }: { url: string; title: string; note?: string }) {
  const [leftDocument, setLeftDocument] = useState(false)

  const onLoad = (e: SyntheticEvent<HTMLIFrameElement>) => {
    const frame = e.currentTarget
    let here: string | undefined
    try {
      here = frame.contentWindow?.location.href.split('#')[0]
    } catch {
      here = undefined // another origin: a link inside the PDF was followed
    }
    if (here === url || here === 'about:blank') return
    setLeftDocument(true)
    frame.src = url
  }

  return (
    <>
      {(note || leftDocument) && (
        <p className="border-b border-amber-200 bg-amber-50 px-3 py-2 text-xs text-amber-900">
          {leftDocument
            ? 'Ein Link im Dokument wurde hier nicht geöffnet. Öffne das PDF in einem neuen Tab, um Links zu folgen.'
            : note}
        </p>
      )}
      {/* Phones often cannot show a PDF inside a page. */}
      <div className="m-3 md:hidden">
        <a href={url} target="_blank" rel="noreferrer" className={primaryButton}>
          PDF öffnen
        </a>
      </div>
      <iframe src={url} title={title} onLoad={onLoad} className="min-h-0 w-full flex-1 border-0" />
    </>
  )
}

function Fallback({ url, reason }: { url: string; reason: string }) {
  return (
    <div className="space-y-2 p-4 text-sm">
      <p className="text-red-700">Das Dokument konnte nicht angezeigt werden: {reason}</p>
      <a href={url} target="_blank" rel="noreferrer" className={linkText}>
        In neuem Tab öffnen
      </a>
    </div>
  )
}

/** Keeps an error inside the viewer from taking the whole app down. */
class ViewerBoundary extends Component<{ children: ReactNode; fallback: (reason: string) => ReactNode }, { error?: string }> {
  state: { error?: string } = {}

  static getDerivedStateFromError(error: unknown) {
    return { error: error instanceof Error ? error.message : String(error) }
  }

  render() {
    return this.state.error ? this.props.fallback(this.state.error) : this.props.children
  }
}
